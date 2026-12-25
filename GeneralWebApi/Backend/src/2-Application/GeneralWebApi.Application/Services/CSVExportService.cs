
using System.Globalization;
using System.Text;
using CsvHelper;
using GeneralWebApi.Integration.Repository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Logging.Templates;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public record UserCsvRow(int Id, string Username, string Email, string? PhoneNumber, string Role, int? EmployeeId, DateTime CreatedAt);

public class CSVExportService(ILogger<CSVExportService> logger, IUserRepository userRepository, IProductRepository productRepository, IFileDocumentRepository fileDocumentRepository) : ICSVExportService
{

    private readonly ILogger<CSVExportService> _logger = logger;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IProductRepository _productRepository = productRepository;
    private readonly IFileDocumentRepository _fileDocumentRepository = fileDocumentRepository;
    public async Task<byte[]> ExportToCSVAsync<T>(IEnumerable<T> data, string? fileName = null) where T : class
    {
        try
        {
            using var memoryStream = new MemoryStream();
            using var streamWriter = new StreamWriter(memoryStream, Encoding.UTF8);
            using var csvWriter = new CsvWriter(streamWriter, CultureInfo.InvariantCulture);

            await csvWriter.WriteRecordsAsync(data);
            await streamWriter.FlushAsync();
            _logger.LogDebug(LogTemplates.CSVExport.ExportCompleted, fileName);

            return memoryStream.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, LogTemplates.CSVExport.ExportFailed, "custom data", ex.Message);
            throw;
        }
    }
    public async Task<byte[]> ExportCustomDataToCSVAsync<T>(Func<Task<IEnumerable<T>>> dataProvider, string fileName) where T : class
    {
        var data = await dataProvider();
        return await ExportToCSVAsync(data, fileName);
    }

    public async Task<byte[]> ExportFileDocumentsToCSVAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug(LogTemplates.CSVExport.ExportStarted, "FileDocuments");
            var fileDocuments = await _fileDocumentRepository.GetAllAsync(cancellationToken);
            return await ExportToCSVAsync(fileDocuments, "fileDocuments.csv");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, LogTemplates.CSVExport.ExportFailed, "FileDocuments", ex.Message);
            throw;
        }
    }

    public async Task<byte[]> ExportProductsToCSVAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug(LogTemplates.CSVExport.ExportStarted, "Products");
            var products = await _productRepository.GetAllAsync(cancellationToken);
            return await ExportToCSVAsync(products, "products.csv");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, LogTemplates.CSVExport.ExportFailed, "Products", ex.Message);
            throw;
        }
    }

    public async Task<byte[]> ExportUsersToCSVAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug(LogTemplates.CSVExport.ExportStarted, "Users");
            var users = await _userRepository.GetAllAsync(cancellationToken);
            // Export an explicit column list so PasswordHash can never end up in the file
            var rows = users.Select(u => new UserCsvRow(u.Id, u.Name, u.Email, u.PhoneNumber, u.Role, u.EmployeeId, u.CreatedAt));
            return await ExportToCSVAsync(rows, "users.csv");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, LogTemplates.CSVExport.ExportFailed, "Users", ex.Message);
            throw;
        }
    }
}