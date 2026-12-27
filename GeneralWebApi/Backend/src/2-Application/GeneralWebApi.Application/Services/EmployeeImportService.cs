using System.Security.Cryptography;
using AutoMapper;
using FluentValidation;
using FluentValidation.Results;
using GeneralWebApi.Caching;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class EmployeeImportService : IEmployeeImportService
{
    private const string Changed = "The data changed since the preview. Please check the file again";
    private const string NumberCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    // Column of each property whose rules are in the validator
    private static readonly Dictionary<string, string> FieldOfProperty = new()
    {
        [nameof(CreateEmployeeDto.EmployeeNumber)] = EmployeeImportFile.EmployeeNumber,
        [nameof(CreateEmployeeDto.FirstName)] = EmployeeImportFile.FirstName,
        [nameof(CreateEmployeeDto.LastName)] = EmployeeImportFile.LastName,
        [nameof(CreateEmployeeDto.Email)] = EmployeeImportFile.Email,
        [nameof(CreateEmployeeDto.PhoneNumber)] = EmployeeImportFile.Phone,
        [nameof(CreateEmployeeDto.TaxCode)] = EmployeeImportFile.TaxCode,
        [nameof(CreateEmployeeDto.HireDate)] = EmployeeImportFile.HireDate,
        [nameof(CreateEmployeeDto.EmploymentType)] = EmployeeImportFile.EmploymentType,
        [nameof(CreateEmployeeDto.CurrentSalary)] = EmployeeImportFile.Salary,
        [nameof(CreateEmployeeDto.SalaryCurrency)] = EmployeeImportFile.SalaryCurrency,
        [nameof(CreateEmployeeDto.Address)] = EmployeeImportFile.Street,
        [nameof(CreateEmployeeDto.City)] = EmployeeImportFile.City,
        [nameof(CreateEmployeeDto.PostalCode)] = EmployeeImportFile.ZipCode,
        [nameof(CreateEmployeeDto.Country)] = EmployeeImportFile.Country,
        [nameof(CreateEmployeeDto.EmergencyContactName)] = EmployeeImportFile.ContactName,
        [nameof(CreateEmployeeDto.EmergencyContactRelation)] = EmployeeImportFile.ContactRelation,
        [nameof(CreateEmployeeDto.EmergencyContactPhone)] = EmployeeImportFile.ContactPhone
    };

    private readonly IEmployeeRepository _employeeRepository;
    private readonly IEmployeeImportRepository _lookup;
    private readonly IValidator<CreateEmployeeDto> _validator;
    private readonly IMapper _mapper;
    private readonly IRedisCacheService _cacheService;
    private readonly ILogger<EmployeeImportService> _logger;

    public EmployeeImportService(
        IEmployeeRepository employeeRepository,
        IEmployeeImportRepository lookup,
        IValidator<CreateEmployeeDto> validator,
        IMapper mapper,
        IRedisCacheService cacheService,
        ILogger<EmployeeImportService> logger)
    {
        _employeeRepository = employeeRepository;
        _lookup = lookup;
        _validator = validator;
        _mapper = mapper;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<EmployeeImportPreviewDto> PreviewAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var (problem, rows) = await CheckAsync(content, cancellationToken);
        return problem ?? new EmployeeImportPreviewDto { Rows = rows.Select(ToPreview).ToList() };
    }

    public async Task<EmployeeImportResultDto> ImportAsync(Stream content, IReadOnlyCollection<int> rows, CancellationToken cancellationToken = default)
    {
        var (problem, all) = await CheckAsync(content, cancellationToken);
        if (problem != null)
            throw new ArgumentException("The file cannot be imported. Please check it again");

        // Exactly what the user has seen and confirmed
        var valid = all.Where(r => r.Issues.Count == 0).ToList();
        if (valid.Count == 0 || !valid.Select(r => r.Number).ToHashSet().SetEquals(rows))
            throw new InvalidOperationException(Changed);

        await AddNumbersAsync(valid, cancellationToken);
        var employees = valid.ToDictionary(r => r, r => _mapper.Map<Employee>(r.Employee));
        foreach (var (row, employee) in employees)
        {
            if (row.ManagerRow == null)
                continue;
            employee.Manager = employees[row.ManagerRow];
            employee.Manager.IsManager = true;
        }

        try
        {
            await _employeeRepository.AddRangeAsync(employees.Values, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Somebody else used the same number or tax code in the meantime
            throw new InvalidOperationException(Changed, ex);
        }
        await _cacheService.RemoveAsync(CacheKeys.EmployeeCount);

        _logger.LogInformation("Imported {Count} employees from a file", employees.Count);
        return new EmployeeImportResultDto { Imported = employees.Count, EmployeeIds = employees.Values.Select(e => e.Id).ToList() };
    }

    private async Task<(EmployeeImportPreviewDto? Problem, List<Row> Rows)> CheckAsync(Stream content, CancellationToken cancellationToken)
    {
        var (problem, fileRows) = EmployeeImportFile.Read(content);
        if (problem != null)
            return (problem, []);

        var rows = fileRows.Select(ReadRow).ToList();
        await CheckUniqueAsync(rows, cancellationToken);
        await FindJobsAsync(rows, cancellationToken);
        await FindManagersAsync(rows, cancellationToken);
        return (null, rows);
    }

    private Row ReadRow(EmployeeImportFileRow file)
    {
        var type = file.Text(EmployeeImportFile.EmploymentType);
        var currency = file.Text(EmployeeImportFile.SalaryCurrency).ToUpperInvariant();
        var hasDate = file.TryGetDate(EmployeeImportFile.HireDate, out var hireDate);
        var hasSalary = file.TryGetAmount(EmployeeImportFile.Salary, out var salary);
        var row = new Row
        {
            Number = file.Number,
            Department = file.Text(EmployeeImportFile.Department),
            Position = file.Text(EmployeeImportFile.Position),
            Manager = file.Text(EmployeeImportFile.Manager),
            Employee = new CreateEmployeeDto
            {
                EmployeeNumber = file.Text(EmployeeImportFile.EmployeeNumber),
                FirstName = file.Text(EmployeeImportFile.FirstName),
                LastName = file.Text(EmployeeImportFile.LastName),
                Email = file.Text(EmployeeImportFile.Email),
                PhoneNumber = file.Text(EmployeeImportFile.Phone),
                TaxCode = file.Text(EmployeeImportFile.TaxCode).ToUpperInvariant(),
                HireDate = hireDate ?? default,
                EmploymentStatus = "Active",
                EmploymentType = EmployeeImportFile.FindEmploymentType(type) ?? string.Empty,
                CurrentSalary = salary,
                SalaryCurrency = currency.Length > 0 ? currency : "EUR",
                Address = file.Text(EmployeeImportFile.Street),
                City = file.Text(EmployeeImportFile.City),
                PostalCode = file.ZipCode(),
                Country = file.Text(EmployeeImportFile.Country),
                EmergencyContactName = file.Text(EmployeeImportFile.ContactName),
                EmergencyContactRelation = file.Text(EmployeeImportFile.ContactRelation),
                EmergencyContactPhone = file.Text(EmployeeImportFile.ContactPhone)
            }
        };

        if (!hasDate)
            row.Add(EmployeeImportFile.HireDate, EmployeeImportIssues.InvalidDate, file.Text(EmployeeImportFile.HireDate));
        if (!hasSalary)
            row.Add(EmployeeImportFile.Salary, EmployeeImportIssues.InvalidNumber, file.Text(EmployeeImportFile.Salary));
        if (row.Employee.EmploymentType.Length == 0)
            row.Add(EmployeeImportFile.EmploymentType, type.Length == 0 ? EmployeeImportIssues.Required : EmployeeImportIssues.UnknownOption, type);
        if (row.Employee.SalaryCurrency.Length != 3 || !row.Employee.SalaryCurrency.All(char.IsAsciiLetter))
            row.Add(EmployeeImportFile.SalaryCurrency, EmployeeImportIssues.InvalidCurrency, currency);

        foreach (var failure in _validator.Validate(row.Employee).Errors)
            AddFailure(row, failure);
        return row;
    }

    private static void AddFailure(Row row, ValidationFailure failure)
    {
        var field = FieldOfProperty.GetValueOrDefault(failure.PropertyName, failure.PropertyName);
        var value = failure.AttemptedValue as string;
        switch (failure.ErrorCode)
        {
            case "NotEmptyValidator":
                row.Add(field, EmployeeImportIssues.Required);
                break;
            case "MaximumLengthValidator":
                row.Add(field, EmployeeImportIssues.TooLong, value, (int)failure.FormattedMessagePlaceholderValues["MaxLength"]);
                break;
            case "EmailValidator":
                row.Add(field, EmployeeImportIssues.InvalidEmail, value);
                break;
            default:
                row.Add(field, field == EmployeeImportFile.HireDate ? EmployeeImportIssues.TooFarAhead : EmployeeImportIssues.InvalidNumber);
                break;
        }
    }

    private async Task CheckUniqueAsync(List<Row> rows, CancellationToken cancellationToken)
    {
        var taken = await _lookup.FindTakenAsync(
            Values(rows, r => r.Employee.EmployeeNumber), Values(rows, r => r.Employee.Email), Values(rows, r => r.Employee.TaxCode), cancellationToken);
        Check(EmployeeImportFile.EmployeeNumber, r => r.Employee.EmployeeNumber, taken.Numbers);
        Check(EmployeeImportFile.Email, r => r.Employee.Email, taken.Emails);
        Check(EmployeeImportFile.TaxCode, r => r.Employee.TaxCode, taken.TaxCodes);

        void Check(string field, Func<Row, string?> value, IEnumerable<string> used)
        {
            var usedValues = used.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var group in rows.Where(r => !string.IsNullOrEmpty(value(r))).GroupBy(r => value(r)!, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var row in group)
                {
                    if (usedValues.Contains(group.Key))
                        row.Add(field, EmployeeImportIssues.AlreadyUsed, group.Key);
                    else if (group.Count() > 1)
                        row.Add(field, EmployeeImportIssues.RepeatedInFile, group.Key);
                }
            }
        }
    }

    private async Task FindJobsAsync(List<Row> rows, CancellationToken cancellationToken)
    {
        var departments = await _lookup.FindDepartmentsAsync(Values(rows, r => r.Department), cancellationToken);
        var positions = await _lookup.FindPositionsAsync(Values(rows, r => r.Position), cancellationToken);
        foreach (var row in rows)
        {
            if (row.Department.Length > 0)
                row.Employee.DepartmentId = Find(row, EmployeeImportFile.Department, row.Department, departments);
            if (row.Position.Length > 0)
            {
                // The same title can exist in several departments
                var inDepartment = positions.Where(p => p.DepartmentId == row.Employee.DepartmentId).ToList();
                var known = inDepartment.Any(p => p.Is(row.Position)) ? inDepartment : positions;
                row.Employee.PositionId = Find(row, EmployeeImportFile.Position, row.Position, known);
            }
        }

        static int? Find(Row row, string field, string text, List<ImportJob> jobs)
        {
            // The code is unique, the name need not be
            var found = jobs.Where(j => Same(j.Code, text)).ToList();
            if (found.Count == 0)
                found = jobs.Where(j => Same(j.Name, text)).ToList();
            if (found.Count == 1)
                return found[0].Id;
            row.Add(field, found.Count == 0 ? EmployeeImportIssues.NotFound : EmployeeImportIssues.SeveralFound, text);
            return null;
        }
    }

    private async Task FindManagersAsync(List<Row> rows, CancellationToken cancellationToken)
    {
        var managers = await _lookup.FindManagersAsync(Values(rows, r => r.Manager), cancellationToken);
        foreach (var row in rows.Where(r => r.Manager.Length > 0))
        {
            var existing = managers.Where(m => Same(m.Email, row.Manager) || Same(m.EmployeeNumber, row.Manager)).ToList();
            if (existing.Count == 1)
            {
                row.Employee.ManagerId = existing[0].Id;
                continue;
            }
            // Or somebody who is new too
            var added = rows.Where(r => Same(r.Employee.Email, row.Manager) || Same(r.Employee.EmployeeNumber, row.Manager)).ToList();
            if (existing.Count == 0 && added.Count == 1)
                row.ManagerRow = added[0];
            else
                row.Add(EmployeeImportFile.Manager, existing.Count + added.Count == 0 ? EmployeeImportIssues.NotFound : EmployeeImportIssues.SeveralFound, row.Manager);
        }

        foreach (var row in rows.Where(IsOwnManager).ToList())
            row.Add(EmployeeImportFile.Manager, EmployeeImportIssues.ManagerCircle, row.Manager);

        // Who is not imported cannot be a manager, and neither can the people below
        List<Row> blocked;
        do
        {
            blocked = rows.Where(r => r.Issues.Count == 0 && r.ManagerRow is { Issues.Count: > 0 }).ToList();
            foreach (var row in blocked)
                row.Add(EmployeeImportFile.Manager, EmployeeImportIssues.ManagerHasProblem, row.Manager);
        } while (blocked.Count > 0);

        static bool IsOwnManager(Row row)
        {
            var seen = new HashSet<Row>();
            for (var manager = row.ManagerRow; manager != null && seen.Add(manager); manager = manager.ManagerRow)
            {
                if (manager == row)
                    return true;
            }
            return false;
        }
    }

    private async Task AddNumbersAsync(List<Row> rows, CancellationToken cancellationToken)
    {
        var used = rows.Select(r => r.Employee.EmployeeNumber!).Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = rows.Where(r => string.IsNullOrEmpty(r.Employee.EmployeeNumber)).ToList();
        while (missing.Count > 0)
        {
            foreach (var row in missing)
            {
                do row.Employee.EmployeeNumber = "EMP" + RandomNumberGenerator.GetString(NumberCharacters, 8);
                while (!used.Add(row.Employee.EmployeeNumber));
            }
            var taken = await _lookup.FindTakenAsync(missing.Select(r => r.Employee.EmployeeNumber!).ToList(), [], [], cancellationToken);
            missing = missing.Where(r => taken.Numbers.Contains(r.Employee.EmployeeNumber!)).ToList();
        }
    }

    private static List<string> Values(IEnumerable<Row> rows, Func<Row, string?> value) =>
        rows.Select(value).Where(v => !string.IsNullOrEmpty(v)).Select(v => v!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static EmployeeImportRowDto ToPreview(Row row) => new()
    {
        Row = row.Number,
        FirstName = row.Employee.FirstName,
        LastName = row.Employee.LastName,
        Email = row.Employee.Email,
        Department = row.Department,
        Position = row.Position,
        Manager = row.Manager,
        HireDate = row.Employee.HireDate == default ? null : row.Employee.HireDate,
        Salary = row.Employee.CurrentSalary,
        SalaryCurrency = row.Employee.SalaryCurrency,
        Issues = row.Issues
    };

    private sealed class Row
    {
        public int Number { get; init; }
        public required CreateEmployeeDto Employee { get; init; }
        public string Department { get; init; } = string.Empty;
        public string Position { get; init; } = string.Empty;
        public string Manager { get; init; } = string.Empty;
        // The manager, when that person is in the file too
        public Row? ManagerRow { get; set; }
        public List<EmployeeImportIssueDto> Issues { get; } = [];

        /// <summary>
        /// One per field: the first says what to correct
        /// </summary>
        public void Add(string field, string code, string? value = null, int? limit = null)
        {
            if (Issues.All(i => i.Field != field))
                Issues.Add(new EmployeeImportIssueDto(field, code, string.IsNullOrEmpty(value) ? null : value, limit));
        }
    }
}
