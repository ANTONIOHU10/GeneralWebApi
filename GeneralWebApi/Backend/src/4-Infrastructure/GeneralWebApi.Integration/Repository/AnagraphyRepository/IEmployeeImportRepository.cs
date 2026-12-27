namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

/// <summary>
/// Looks up everything that a file with employees refers to, with one query each
/// </summary>
public interface IEmployeeImportRepository
{
    /// <summary>
    /// Which of these another employee has already
    /// </summary>
    Task<ImportTaken> FindTakenAsync(List<string> numbers, List<string> emails, List<string> taxCodes, CancellationToken cancellationToken = default);

    /// <param name="texts">Names or codes</param>
    Task<List<ImportJob>> FindDepartmentsAsync(List<string> texts, CancellationToken cancellationToken = default);

    /// <param name="texts">Titles or codes</param>
    Task<List<ImportJob>> FindPositionsAsync(List<string> texts, CancellationToken cancellationToken = default);

    /// <summary>
    /// Employees who have not left, by email or number
    /// </summary>
    Task<List<ImportManager>> FindManagersAsync(List<string> texts, CancellationToken cancellationToken = default);
}

public record ImportTaken(List<string> Numbers, List<string> Emails, List<string> TaxCodes);

/// <param name="DepartmentId">Of a position, null for a department</param>
public record ImportJob(int Id, string Code, string Name, int? DepartmentId)
{
    public bool Is(string text) =>
        string.Equals(Code, text, StringComparison.OrdinalIgnoreCase) || string.Equals(Name, text, StringComparison.OrdinalIgnoreCase);
}

public record ImportManager(int Id, string Email, string EmployeeNumber);
