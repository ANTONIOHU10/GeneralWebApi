using GeneralWebApi.DTOs.Contract;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// PDF files of contracts. The caller checks who may see the contract
/// </summary>
public interface IContractFileService
{
    Task<List<ContractFileDto>> GetAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractFileContent> OpenAsync(int contractId, int id, CancellationToken cancellationToken = default);
    Task<ContractFileDto> AddAsync(int contractId, string fileName, Stream content, CancellationToken cancellationToken = default);
    Task DeleteAsync(int contractId, int id, CancellationToken cancellationToken = default);
}
