using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.DocumentsRepository;

public interface IContractFileRepository : IBaseRepository<ContractFile>
{
    /// <summary>
    /// Files of a contract, latest first
    /// </summary>
    Task<List<ContractFile>> GetByContractIdAsync(int contractId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Null if the file does not exist or belongs to another contract
    /// </summary>
    Task<ContractFile?> GetAsync(int contractId, int id, CancellationToken cancellationToken = default);
}
