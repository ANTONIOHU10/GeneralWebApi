using GeneralWebApi.Domain.Entities.Benefits;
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

    private readonly IBenefitRepository _repository;

    public BenefitService(IBenefitRepository repository)
    {
        _repository = repository;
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
        {
            benefit.BenefitType = await FindTypeAsync(dto.BenefitTypeId, cancellationToken);
            if (!benefit.BenefitType.IsActive)
                throw new InvalidOperationException("This benefit cannot be given anymore");
        }
        var kind = benefit.BenefitType.Kind;
        var note = dto.Note?.Trim();
        if (dto.Amount is <= 0 or > MaxAmount)
            throw new ArgumentException($"The amount must be more than 0 and at most {MaxAmount:0}");
        if (dto.StartDate.Year is < 1950 or > 2100)
            throw new ArgumentException("Enter a valid day");
        if (kind == BenefitKinds.Monthly && dto.EndDate < dto.StartDate)
            throw new ArgumentException("The end cannot be before the start");
        if (kind == BenefitKinds.Units && dto.Quantity is null or < 1 or > MaxQuantity)
            throw new ArgumentException($"The number must be from 1 to {MaxQuantity}");
        if (note?.Length > MaxNoteLength)
            throw new ArgumentException($"The note can have {MaxNoteLength} characters");

        benefit.Amount = Math.Round(dto.Amount, 2);
        benefit.Quantity = kind == BenefitKinds.Units ? dto.Quantity : null;
        benefit.StartDate = dto.StartDate;
        benefit.EndDate = kind == BenefitKinds.Monthly ? dto.EndDate : null;
        benefit.Note = string.IsNullOrEmpty(note) ? null : note;
        if (id == null)
        {
            benefit.Currency = string.IsNullOrWhiteSpace(employee.SalaryCurrency) ? DefaultCurrency : employee.SalaryCurrency;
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
