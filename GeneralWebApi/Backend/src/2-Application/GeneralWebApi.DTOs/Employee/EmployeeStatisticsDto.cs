namespace GeneralWebApi.DTOs.Employee;

/// <summary>
/// Figures about all employees, calculated by the database
/// </summary>
public class EmployeeStatisticsDto
{
    /// <summary>
    /// When the figures were calculated: they are kept in the cache for some minutes
    /// </summary>
    public DateTime GeneratedAt { get; set; }

    public int Total { get; set; }
    public int Managers { get; set; }

    /// <summary>
    /// Departments with at least one employee
    /// </summary>
    public int DepartmentCount { get; set; }

    /// <summary>
    /// Average years since the hire date, without terminated employees
    /// </summary>
    public decimal AverageTenureYears { get; set; }

    public List<NamedCountDto> Statuses { get; set; } = [];
    public List<NamedCountDto> EmploymentTypes { get; set; } = [];

    /// <summary>
    /// Hours per week as name, empty when not specified
    /// </summary>
    public List<NamedCountDto> WorkingHours { get; set; } = [];

    /// <summary>
    /// The largest departments
    /// </summary>
    public List<NamedCountDto> Departments { get; set; } = [];

    /// <summary>
    /// The most frequent position titles
    /// </summary>
    public List<NamedCountDto> Positions { get; set; } = [];

    /// <summary>
    /// The last 12 months, oldest first, also those without hires
    /// </summary>
    public List<MonthlyHiresDto> HiresByMonth { get; set; } = [];

    /// <summary>
    /// The last people hired in the past 90 days
    /// </summary>
    public List<RecentHireDto> RecentHires { get; set; } = [];

    /// <summary>
    /// Null when the user may not see salaries, addresses and contracts
    /// </summary>
    public PersonalStatisticsDto? Personal { get; set; }
}

/// <summary>
/// Figures based on data that only managers and admins may see
/// </summary>
public class PersonalStatisticsDto
{
    public List<NamedCountDto> Cities { get; set; } = [];
    public List<NamedCountDto> Countries { get; set; } = [];

    /// <summary>
    /// Active contracts by type
    /// </summary>
    public List<NamedCountDto> ContractTypes { get; set; } = [];

    /// <summary>
    /// Active contracts that end in the next 90 days
    /// </summary>
    public int ExpiringContracts { get; set; }

    /// <summary>
    /// One item per currency, because amounts in different currencies cannot be compared
    /// </summary>
    public List<SalaryStatisticsDto> Salaries { get; set; } = [];
}

/// <param name="Name">Empty when the employee has no value</param>
public record NamedCountDto(string Name, int Count);

public record MonthlyHiresDto(int Year, int Month, int Count);

public record RecentHireDto(int Id, string FullName, string? DepartmentName, string? PositionTitle, DateTime HireDate);

public class SalaryStatisticsDto
{
    public string Currency { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Average { get; set; }
    public decimal Minimum { get; set; }
    public decimal Maximum { get; set; }
    public List<SalaryRangeDto> Ranges { get; set; } = [];

    /// <summary>
    /// The departments with the highest average
    /// </summary>
    public List<DepartmentSalaryDto> Departments { get; set; } = [];
}

/// <param name="To">Not included, null in the last range</param>
public record SalaryRangeDto(int From, int? To, int Count);

public record DepartmentSalaryDto(string Name, int Count, decimal Average, decimal Minimum, decimal Maximum);
