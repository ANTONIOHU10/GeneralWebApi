using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public partial class PersonalDataExportService : IPersonalDataExportService
{
    public const string DataFileName = "personal-data.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        // The file is read by people: no \u00e8 instead of è
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IPersonalDataExportRepository _repository;
    private readonly LocalFileStorageService _storage;
    private readonly ILogger<PersonalDataExportService> _logger;

    public PersonalDataExportService(
        IPersonalDataExportRepository repository,
        LocalFileStorageService storage,
        ILogger<PersonalDataExportService> logger)
    {
        _repository = repository;
        _storage = storage;
        _logger = logger;
    }

    public async Task<Stream> ExportAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        var data = await _repository.GetAsync(employeeId, cancellationToken)
            ?? throw new KeyNotFoundException($"Employee with ID {employeeId} not found");
        data.ExportedAt = DateTime.UtcNow;
        data.Notes.Add("Rows with a value in deletedAt were deleted in the application but are still stored.");
        data.Notes.Add("Left out: passwords and tokens, the text of notifications and the data changed in the audit log, "
            + "which can be about other people, and who decided about contracts and leave.");

        // On disk, because the PDF files can be many
        var archiveStream = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None,
            bufferSize: 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        try
        {
            using (var archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var contract in data.Contracts)
                {
                    foreach (var file in contract.Files)
                    {
                        var path = $"contracts/{contract.Id}/{file.Id}-{SafeName(file.FileName)}";
                        if (await TryAddAsync(archive, path, file.StoragePath, cancellationToken))
                            file.File = path;
                        else if (file.DeletedAt == null)
                        {
                            _logger.LogError("The content of contract file {FileId} is missing in the storage", file.Id);
                            data.Notes.Add($"The content of the file {file.FileName} of contract {contract.Id} was not found.");
                        }
                    }
                }
                if (data.Employee.PhotoStoragePath is { } photo)
                {
                    var path = "photo" + Path.GetExtension(photo);
                    if (await TryAddAsync(archive, path, photo, cancellationToken))
                        data.Employee.Photo = path;
                }

                await using var entry = archive.CreateEntry(DataFileName).Open();
                await JsonSerializer.SerializeAsync(entry, data, JsonOptions, cancellationToken);
            }
            archiveStream.Position = 0;
            return archiveStream;
        }
        catch
        {
            await archiveStream.DisposeAsync();
            throw;
        }
    }

    private async Task<bool> TryAddAsync(ZipArchive archive, string path, string storagePath, CancellationToken cancellationToken)
    {
        if (!_storage.FileExists(storagePath))
            return false;

        await using var content = await _storage.GetFileStreamAsync(storagePath, cancellationToken);
        await using var entry = archive.CreateEntry(path).Open();
        await content.CopyToAsync(entry, cancellationToken);
        return true;
    }

    /// <summary>
    /// Without characters that Windows refuses or that would lead out of the folder
    /// </summary>
    private static string SafeName(string name) => UnsafeCharacters().Replace(name, "_");

    [GeneratedRegex(@"[\x00-\x1f<>:""/\\|?*]")]
    private static partial Regex UnsafeCharacters();
}
