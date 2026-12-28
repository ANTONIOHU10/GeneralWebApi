using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Benefits;
using GeneralWebApi.Integration.Repository.BenefitsRepository;

namespace GeneralWebApi.Application.Services;

public class BenefitService : IBenefitService
{
    private const int MaxNameLength = 60;
    private const int MaxNoteLength = 200;
    private const decimal MaxAmount = 1_000_000;
    private const int MaxQuantity = 1000;
    private const string DefaultCurrency = "EUR";
    private const int MaxBatch = 2000;

    private readonly IBenefitRepository _repository;
    private readonly ICompanySettingsService _settings;

    public BenefitService(IBenefitRepository repository, ICompanySettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    public Task<List<BenefitTypeDto>> GetTypesAsync(CancellationToken cancellationToken = default) =>
        _repository.GetTypesAsync(cancellationToken);

    public async Task<List<BenefitTypeDto>> CreateTypeAsync(CreateBenefitTypeDto dto, CancellationToken cancellationToken = default)
    {
        if (!BenefitKinds.All.Contains(dto.Kind))
            throw new ArgumentException("Choose how the benefit is counted");

        var types = await _repository.GetTypesAsync(cancellationToken);
        _repository.Add(new BenefitType
        {
            Name = CheckName(dto.Name), Kind = dto.Kind, SortOrder = types.Count + 1, CreatedAt = DateTime.UtcNow
        });
        return await SaveTypeAsync(cancellationToken);
    }

    public async Task<List<BenefitTypeDto>> UpdateTypeAsync(int id, UpdateBenefitTypeDto dto, CancellationToken cancellationToken = default)
    {
        var type = await FindTypeAsync(id, cancellationToken);
        if (dto.Name != null)
        {
            type.Name = CheckName(dto.Name);
            type.Key = null; // Otherwise the translation would still show the old name
        }
        type.IsActive = dto.IsActive;
        type.UpdatedAt = DateTime.UtcNow;
        return await SaveTypeAsync(cancellationToken);
    }

    public async Task<List<BenefitTypeDto>> DeleteTypeAsync(int id, CancellationToken cancellationToken = default)
    {
        var type = await FindTypeAsync(id, cancellationToken);
        if (await _repository.IsTypeUsedAsync(id, cancellationToken))
            throw new InvalidOperationException("Employees have this benefit. Deactivate it instead");
        type.IsDeleted = true;
        type.DeletedAt = DateTime.UtcNow;
        return await SaveTypeAsync(cancellationToken);
    }

    public Task<List<EmployeeBenefitDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default) =>
        _repository.GetByEmployeeAsync(employeeId, cancellationToken);

    public async Task<EmployeeBenefitDto> SaveAsync(int? id, SaveEmployeeBenefitDto dto, int? notForEmployeeId, CancellationToken cancellationToken = default)
    {
        var benefit = id == null
            ? new EmployeeBenefit { EmployeeId = dto.EmployeeId, CreatedAt = DateTime.UtcNow }
            : await FindAsync(id.Value, cancellationToken);
        CheckEmployee(benefit.EmployeeId, notForEmployeeId);
        var employee = await _repository.FindEmployeeAsync(benefit.EmployeeId, cancellationToken)
            ?? throw new KeyNotFoundException($"Employee {benefit.EmployeeId} not found");
        if (employee.AnonymizedAt != null)
            throw new InvalidOperationException("The data of this employee was deleted");

        if (benefit.BenefitTypeId != dto.BenefitTypeId)
            benefit.BenefitType = await FindActiveTypeAsync(dto.BenefitTypeId, cancellationToken);
        var kind = benefit.BenefitType.Kind;
        CheckAmount(kind, dto.Amount, dto.Quantity);
        CheckPeriod(kind, dto.StartDate, dto.EndDate);
        var note = CheckNote(dto.Note);

        benefit.Amount = Math.Round(dto.Amount, 2);
        benefit.Quantity = kind == BenefitKinds.Units ? dto.Quantity : null;
        benefit.StartDate = dto.StartDate;
        benefit.EndDate = kind == BenefitKinds.Monthly ? dto.EndDate : null;
        benefit.Note = note;
        if (id == null)
        {
            benefit.Currency = GetCurrency(employee.SalaryCurrency);
            _repository.Add(benefit);
        }
        else
        {
            benefit.UpdatedAt = DateTime.UtcNow;
        }

        await SaveAsync(benefit, dto.Version, cancellationToken);
        return new EmployeeBenefitDto
        {
            Id = benefit.Id,
            EmployeeId = benefit.EmployeeId,
            BenefitTypeId = benefit.BenefitType.Id,
            TypeName = benefit.BenefitType.Name,
            TypeKey = benefit.BenefitType.Key,
            Kind = kind,
            Amount = benefit.Amount,
            Quantity = benefit.Quantity,
            Currency = benefit.Currency,
            StartDate = benefit.StartDate,
            EndDate = benefit.EndDate,
            Note = benefit.Note,
            Version = benefit.Version
        };
    }

    public async Task<BenefitBatchPreviewDto> PreviewBatchAsync(
        int benefitTypeId, DateOnly startDate, DateOnly? endDate, int? departmentId, int? exceptEmployeeId, CancellationToken cancellationToken = default)
    {
        var type = await FindActiveTypeAsync(benefitTypeId, cancellationToken);
        CheckPeriod(type.Kind, startDate, endDate);
        var period = new BenefitPeriod(type.Id, type.Kind, startDate, type.Kind == BenefitKinds.Monthly ? endDate : null);
        var candidates = await _repository.GetCandidatesAsync(period, MaxBatch + 1, departmentId, null, cancellationToken);
        if (candidates.Count > MaxBatch)
            return new BenefitBatchPreviewDto { TooMany = true };

        candidates.RemoveAll(c => c.EmployeeId == exceptEmployeeId);
        var daysOff = new Dictionary<int, HashSet<DateOnly>>();
        HashSet<DateOnly> holidays = [];
        if (type.Kind == BenefitKinds.Units)
        {
            holidays = (await _settings.GetAsync(cancellationToken)).GetHolidays(startDate.Year);
            var leave = await _repository.GetApprovedLeaveAsync(
                candidates.ConvertAll(c => c.EmployeeId), period.FirstDayOfMonth, period.LastDayOfMonth, cancellationToken);
            daysOff = leave.GroupBy(l => l.EmployeeId).ToDictionary(g => g.Key, g => g.SelectMany(l => GetDays(l.StartDate, l.EndDate)).ToHashSet());
        }
        return new BenefitBatchPreviewDto
        {
            LastAmount = await _repository.GetLastAmountAsync(type.Id, cancellationToken),
            Employees = candidates.ConvertAll(candidate =>
            {
                var result = new BenefitBatchCandidateDto
                {
                    EmployeeId = candidate.EmployeeId,
                    EmployeeName = candidate.EmployeeName,
                    DepartmentName = candidate.DepartmentName,
                    Currency = GetCurrency(candidate.Currency),
                    IsPartTime = candidate.EmploymentType == "PartTime",
                    AlreadyGiven = candidate.AlreadyGiven
                };
                if (type.Kind != BenefitKinds.Units)
                    return result;
                var hired = DateOnly.FromDateTime(candidate.HireDate);
                var left = candidate.TerminationDate == null ? DateOnly.MaxValue : DateOnly.FromDateTime(candidate.TerminationDate.Value);
                var (from, until) = (hired > period.FirstDayOfMonth ? hired : period.FirstDayOfMonth, left < period.LastDayOfMonth ? left : period.LastDayOfMonth);
                result.WorkingDays = LeaveRequest.CountWorkingDays(from, until, holidays);
                // Also half a day of leave is a day without a voucher. Two halves are the same day
                if (daysOff.TryGetValue(candidate.EmployeeId, out var days))
                    result.LeaveDays = result.WorkingDays - LeaveRequest.CountWorkingDays(from, until, [.. holidays, .. days]);
                return result;
            })
        };

        static IEnumerable<DateOnly> GetDays(DateOnly from, DateOnly until) =>
            Enumerable.Range(0, until.DayNumber - from.DayNumber + 1).Select(from.AddDays);
    }

    public async Task<BenefitBatchSavedDto> SaveBatchAsync(SaveBenefitBatchDto dto, int? notForEmployeeId, CancellationToken cancellationToken = default)
    {
        var rows = dto.Employees ?? [];
        if (rows.Count is 0 or > MaxBatch)
            throw new ArgumentException($"Choose from 1 to {MaxBatch} employees");
        if (rows.DistinctBy(r => r.EmployeeId).Count() != rows.Count)
            throw new ArgumentException("An employee is there twice");
        var type = await FindActiveTypeAsync(dto.BenefitTypeId, cancellationToken);
        CheckPeriod(type.Kind, dto.StartDate, dto.EndDate);
        var note = CheckNote(dto.Note);
        foreach (var row in rows)
        {
            CheckEmployee(row.EmployeeId, notForEmployeeId);
            CheckAmount(type.Kind, row.Amount, row.Quantity);
        }

        var period = new BenefitPeriod(type.Id, type.Kind, dto.StartDate, type.Kind == BenefitKinds.Monthly ? dto.EndDate : null);
        var employees = (await _repository.GetCandidatesAsync(period, MaxBatch, null, rows.ConvertAll(r => r.EmployeeId), cancellationToken))
            .ToDictionary(c => c.EmployeeId);
        if (employees.Count != rows.Count)
            throw new InvalidOperationException("Some of the employees do not work here in this month. Please load the list again");

        var now = DateTime.UtcNow;
        var benefits = rows.ConvertAll(row => new EmployeeBenefit
        {
            EmployeeId = row.EmployeeId,
            BenefitTypeId = type.Id,
            Amount = Math.Round(row.Amount, 2),
            Quantity = type.Kind == BenefitKinds.Units ? row.Quantity : null,
            Currency = GetCurrency(employees[row.EmployeeId].Currency),
            StartDate = dto.StartDate,
            EndDate = period.End,
            Note = note,
            CreatedAt = now
        });
        var expected = rows.Where(r => r.AlreadyGiven).Select(r => r.EmployeeId).ToHashSet();
        if (!await _repository.TrySaveBatchAsync(period, benefits, expected, cancellationToken))
            throw new InvalidOperationException("Some of the employees have got this benefit in the meantime. Please load the list again");
        return new BenefitBatchSavedDto(type.Id, dto.StartDate, benefits.Count);
    }

    public async Task DeleteAsync(int id, int? notForEmployeeId, CancellationToken cancellationToken = default)
    {
        var benefit = await FindAsync(id, cancellationToken);
        CheckEmployee(benefit.EmployeeId, notForEmployeeId);
        benefit.IsDeleted = true;
        benefit.DeletedAt = DateTime.UtcNow;
        await SaveAsync(benefit, benefit.Version, cancellationToken);
    }

    private async Task<BenefitType> FindTypeAsync(int id, CancellationToken cancellationToken) =>
        await _repository.FindTypeAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Benefit type {id} not found");

    private async Task<BenefitType> FindActiveTypeAsync(int id, CancellationToken cancellationToken)
    {
        var type = await FindTypeAsync(id, cancellationToken);
        return type.IsActive ? type : throw new InvalidOperationException("This benefit cannot be given anymore");
    }

    private async Task<EmployeeBenefit> FindAsync(int id, CancellationToken cancellationToken) =>
        await _repository.FindAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Benefit {id} not found");

    private async Task<List<BenefitTypeDto>> SaveTypeAsync(CancellationToken cancellationToken)
    {
        if (!await _repository.TrySaveTypeAsync(cancellationToken))
            throw new InvalidOperationException("There is already a benefit with this name");
        return await _repository.GetTypesAsync(cancellationToken);
    }

    private async Task SaveAsync(EmployeeBenefit benefit, int version, CancellationToken cancellationToken)
    {
        if (!await _repository.TrySaveAsync(benefit, version, cancellationToken))
            throw new InvalidOperationException("Someone else has changed this benefit. Please refresh the page");
    }

    private static string GetCurrency(string? ofSalary) => string.IsNullOrWhiteSpace(ofSalary) ? DefaultCurrency : ofSalary;

    private static void CheckAmount(string kind, decimal amount, int? quantity)
    {
        if (amount is <= 0 or > MaxAmount)
            throw new ArgumentException($"The amount must be more than 0 and at most {MaxAmount:0}");
        if (kind == BenefitKinds.Units && quantity is null or < 1 or > MaxQuantity)
            throw new ArgumentException($"The number must be from 1 to {MaxQuantity}");
    }

    private static void CheckPeriod(string kind, DateOnly start, DateOnly? end)
    {
        if (start.Year is < 1950 or > 2100)
            throw new ArgumentException("Enter a valid day");
        if (kind == BenefitKinds.Monthly && end < start)
            throw new ArgumentException("The end cannot be before the start");
    }

    private static string? CheckNote(string? note)
    {
        note = note?.Trim();
        if (note?.Length > MaxNoteLength)
            throw new ArgumentException($"The note can have {MaxNoteLength} characters");
        return string.IsNullOrEmpty(note) ? null : note;
    }

    private static void CheckEmployee(int employeeId, int? notForEmployeeId)
    {
        if (employeeId == notForEmployeeId)
            throw new UnauthorizedAccessException("You cannot change your own benefits");
    }

    private static string CheckName(string? name)
    {
        name = name?.Trim() ?? string.Empty;
        return name.Length is > 0 and <= MaxNameLength
            ? name
            : throw new ArgumentException($"The name is required and can have {MaxNameLength} characters");
    }
}
