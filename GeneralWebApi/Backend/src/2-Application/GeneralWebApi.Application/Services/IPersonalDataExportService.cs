namespace GeneralWebApi.Application.Services;

/// <summary>
/// Copy of the personal data of an employee (GDPR art. 15 and 20). The caller checks who may have it
/// </summary>
public interface IPersonalDataExportService
{
    /// <summary>
    /// A ZIP with the data as JSON, the PDF files of the contracts and the photo. The stream deletes its file when it is closed
    /// </summary>
    Task<Stream> ExportAsync(int employeeId, CancellationToken cancellationToken = default);
}
