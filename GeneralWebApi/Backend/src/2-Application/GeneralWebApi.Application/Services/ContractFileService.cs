using GeneralWebApi.Common.Helpers;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class ContractFileService : IContractFileService
{
    public const long MaxSize = 10 * 1024 * 1024;
    private const int MaxNameLength = 255;
    private const string Extension = ".pdf";

    private readonly IContractRepository _contractRepository;
    private readonly IContractFileRepository _fileRepository;
    private readonly LocalFileStorageService _storage;
    private readonly IDocumentChecks _checks;
    private readonly ILogger<ContractFileService> _logger;

    public ContractFileService(
        IContractRepository contractRepository,
        IContractFileRepository fileRepository,
        LocalFileStorageService storage,
        IDocumentChecks checks,
        ILogger<ContractFileService> logger)
    {
        _contractRepository = contractRepository;
        _fileRepository = fileRepository;
        _storage = storage;
        _checks = checks;
        _logger = logger;
    }

    public async Task<List<ContractFileDto>> GetAsync(int contractId, CancellationToken cancellationToken = default) =>
        (await _fileRepository.GetByContractIdAsync(contractId, cancellationToken)).Select(MapToDto).ToList();

    public async Task<ContractFileContent> OpenAsync(int contractId, int id, CancellationToken cancellationToken = default)
    {
        var file = await GetFileAsync(contractId, id, cancellationToken);
        if (!_storage.FileExists(file.FilePath))
        {
            _logger.LogError("The content of contract file {FileId} is missing in the storage", id);
            throw new KeyNotFoundException($"The content of file {id} is missing");
        }
        return new ContractFileContent(await _storage.GetFileStreamAsync(file.FilePath, cancellationToken), file.FileName);
    }

    public async Task<ContractFileDto> AddAsync(int contractId, string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        var name = Path.GetFileName(fileName);
        if (!string.Equals(Path.GetExtension(name), Extension, StringComparison.OrdinalIgnoreCase) || name.Length > MaxNameLength)
            throw new ArgumentException($"The file must be a PDF, with a name of at most {MaxNameLength} characters");
        if (content.Length > MaxSize)
            throw new ArgumentException($"The file cannot be larger than {MaxSize / 1024 / 1024} MB");
        if (!_checks.IsValidTypeSignature(content, Extension))
            throw new ArgumentException("The file is not a valid PDF");

        await _contractRepository.GetByIdAsync(contractId, cancellationToken); // Fails if there is no such contract

        content.Position = 0;
        // The name in the storage does not come from the user
        var path = await _storage.SaveFileFromStreamAsync(content, $"contract-{contractId}{Extension}", "contracts", cancellationToken);
        try
        {
            var file = await _fileRepository.AddAsync(
                new ContractFile { ContractId = contractId, FileName = name, FilePath = path, Size = content.Length }, cancellationToken);
            return MapToDto(file);
        }
        catch
        {
            await _storage.DeleteFileAsync(path, CancellationToken.None);
            throw;
        }
    }

    public async Task DeleteAsync(int contractId, int id, CancellationToken cancellationToken = default)
    {
        var file = await GetFileAsync(contractId, id, cancellationToken);
        await _fileRepository.DeleteAsync(id, cancellationToken);
        // The row stays, as everywhere, but personal data must not stay on the disk
        await _storage.DeleteFileAsync(file.FilePath, CancellationToken.None);
    }

    private async Task<ContractFile> GetFileAsync(int contractId, int id, CancellationToken cancellationToken) =>
        await _fileRepository.GetAsync(contractId, id, cancellationToken)
            ?? throw new KeyNotFoundException($"File with ID {id} not found");

    private static ContractFileDto MapToDto(ContractFile file) => new()
    {
        Id = file.Id,
        FileName = file.FileName,
        Size = file.Size,
        CreatedAt = file.CreatedAt
    };
}
