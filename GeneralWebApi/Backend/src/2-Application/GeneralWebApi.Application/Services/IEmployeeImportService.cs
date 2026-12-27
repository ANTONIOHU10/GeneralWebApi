using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// New employees from an Excel file. The file is not stored: it is checked for the preview, and again when it is imported
/// </summary>
public interface IEmployeeImportService
{
    Task<EmployeeImportPreviewDto> PreviewAsync(Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Add the employees of all rows without problems, or nobody
    /// </summary>
    /// <param name="rows">The rows without problems in the preview. Refused if they are not the same anymore</param>
    Task<EmployeeImportResultDto> ImportAsync(Stream content, IReadOnlyCollection<int> rows, CancellationToken cancellationToken = default);
}
