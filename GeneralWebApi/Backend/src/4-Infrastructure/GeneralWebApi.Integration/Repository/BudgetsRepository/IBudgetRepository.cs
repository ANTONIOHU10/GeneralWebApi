using GeneralWebApi.Domain.Entities.Budgets;
using GeneralWebApi.DTOs.Budgets;

namespace GeneralWebApi.Integration.Repository.BudgetsRepository;

public interface IBudgetRepository
{
    /// <summary>
    /// The budget and the costs, without the contributions
    /// </summary>
    Task<BudgetDto> GetWithCostsAsync(int year, DateOnly today, CancellationToken cancellationToken = default);

    /// <summary>With the parts of the departments</summary>
    Task<Budget?> FindAsync(int year, CancellationToken cancellationToken = default);
    Task<List<int>> GetDepartmentIdsAsync(CancellationToken cancellationToken = default);

    /// <summary>The most frequent one among the salaries</summary>
    Task<string?> GetCurrencyAsync(CancellationToken cancellationToken = default);
    void Add(Budget budget);

    /// <returns>False if someone else has changed or created it since the given version</returns>
    Task<bool> TrySaveAsync(Budget budget, int version, CancellationToken cancellationToken = default);
}
