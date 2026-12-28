using GeneralWebApi.DTOs.Budgets;

namespace GeneralWebApi.Application.Services;

public interface IBudgetService
{
    Task<BudgetDto> GetAsync(int year, CancellationToken cancellationToken = default);
    Task<BudgetSavedDto> SaveAsync(int year, SaveBudgetDto dto, CancellationToken cancellationToken = default);
}
