namespace GeneralWebApi.DTOs.Employee;

/// <summary>
/// What an Excel file would add. Nothing is saved
/// </summary>
public class EmployeeImportPreviewDto
{
    /// <summary>
    /// Why the file cannot be read, one of <see cref="EmployeeImportProblems"/>. Null if it can
    /// </summary>
    public string? Problem { get; set; }
    /// <summary>
    /// Fields without a column, for the problem MissingColumns
    /// </summary>
    public List<string> MissingColumns { get; set; } = [];
    public List<EmployeeImportRowDto> Rows { get; set; } = [];
}

public class EmployeeImportRowDto
{
    /// <summary>
    /// Number of the row in Excel
    /// </summary>
    public int Row { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public string Manager { get; set; } = string.Empty;
    public DateTime? HireDate { get; set; }
    public decimal? Salary { get; set; }
    public string? SalaryCurrency { get; set; }
    /// <summary>
    /// Empty if the row can be imported
    /// </summary>
    public List<EmployeeImportIssueDto> Issues { get; set; } = [];
}

/// <param name="Field">Name of the column, as in the texts of the frontend</param>
/// <param name="Code">One of <see cref="EmployeeImportIssues"/></param>
/// <param name="Value">What is in the file, where it helps to find the mistake</param>
/// <param name="Limit">The longest text allowed, for TooLong</param>
public record EmployeeImportIssueDto(string Field, string Code, string? Value = null, int? Limit = null);

public class EmployeeImportResultDto
{
    public int Imported { get; set; }
    public List<int> EmployeeIds { get; set; } = [];
}

public static class EmployeeImportProblems
{
    public const string Unreadable = "unreadable";
    public const string Empty = "empty";
    public const string TooManyRows = "tooManyRows";
    public const string MissingColumns = "missingColumns";
}

public static class EmployeeImportIssues
{
    public const string Required = "required";
    public const string TooLong = "tooLong";
    public const string InvalidEmail = "invalidEmail";
    public const string InvalidDate = "invalidDate";
    public const string TooFarAhead = "tooFarAhead";
    public const string InvalidNumber = "invalidNumber";
    public const string InvalidCurrency = "invalidCurrency";
    public const string UnknownOption = "unknownOption";
    public const string RepeatedInFile = "repeatedInFile";
    public const string AlreadyUsed = "alreadyUsed";
    public const string NotFound = "notFound";
    public const string SeveralFound = "severalFound";
    public const string ManagerHasProblem = "managerHasProblem";
    public const string ManagerCircle = "managerCircle";
}
