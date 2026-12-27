using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.DocumentsRepository;

public class ContractFileRepository : BaseRepository<ContractFile>, IContractFileRepository
{
    public ContractFileRepository(ApplicationDbContext context, ILogger<BaseRepository<ContractFile>> logger) : base(context, logger)
    {
    }

    public async Task<List<ContractFile>> GetByContractIdAsync(int contractId, CancellationToken cancellationToken = default) =>
        await GetActiveEntities().Where(f => f.ContractId == contractId).OrderByDescending(f => f.Id).ToListAsync(cancellationToken);

    public async Task<ContractFile?> GetAsync(int contractId, int id, CancellationToken cancellationToken = default) =>
        await GetActiveEntities().FirstOrDefaultAsync(f => f.Id == id && f.ContractId == contractId, cancellationToken);
}
