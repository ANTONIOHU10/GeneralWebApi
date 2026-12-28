using GeneralWebApi.Domain.Entities.Budgets;
using GeneralWebApi.DTOs.Budgets;
using GeneralWebApi.Integration.Repository.BudgetsRepository;

namespace GeneralWebApi.Application.Services;

public class BudgetService : IBudgetService
{
    private const decimal MaxTotal = 10_000_000_000;
    private const string DefaultCurrency = "EUR";
    private const string Changed = "Someone else has changed this budget. Please refresh the page";

    private readonly IBudgetRepository _repository;
    private readonly ICompanySettingsService _settings;

    public BudgetService(IBudgetRepository repository, ICompanySettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    public async Task<BudgetDto> GetAsync(int year, CancellationToken cancellationToken = default)
    {
        CheckYear(year);
        var percent = (await _settings.GetAsync(cancellationToken)).ContributionPercent;
        var budget = await _repository.GetWithCostsAsync(year, DateOnly.FromDateTime(DateTime.Today), cancellationToken);

        budget.ContributionPercent = percent;
        foreach (var department in budget.Departments)
        {
            // Cents are enough. Rounded only here, so that the errors do not add up
            department.Contributions = Array.ConvertAll(department.Salaries, s => Math.Round(s * percent / 100, 2));
            department.Salaries = Array.ConvertAll(department.Salaries, s => Math.Round(s, 2));
        }
        return budget;
    }

    public async Task<BudgetSavedDto> SaveAsync(int year, SaveBudgetDto dto, CancellationToken cancellationToken = default)
    {
        CheckYear(year);
        var departments = dto.Departments ?? [];
        if (dto.Total is <= 0 or > MaxTotal)
            throw new ArgumentException($"The budget must be more than 0 and at most {MaxTotal:0}");
        if (departments.Any(d => d.Months is not { Length: 12 } || d.Months.Any(m => m is < 0 or > MaxTotal)))
            throw new ArgumentException("A department needs an amount from 0 for each of the twelve months");
        if (departments.DistinctBy(d => d.DepartmentId).Count() < departments.Count)
            throw new ArgumentException("A department can be there only once");

        var total = Math.Round(dto.Total, 2);
        var parts = departments
            .SelectMany(d => d.Months.Select((amount, i) => (d.DepartmentId, Month: i + 1, Amount: Math.Round(amount, 2))))
            .Where(p => p.Amount > 0)
            .ToDictionary(p => (p.DepartmentId, p.Month), p => p.Amount);
        if (parts.Values.Sum() > total)
            throw new ArgumentException("The departments cannot get more than the whole budget");

        var budget = await _repository.FindAsync(year, cancellationToken);
        if ((budget?.Version ?? 0) != dto.Version)
            throw new InvalidOperationException(Changed);
        // A deleted department keeps what it had
        var known = await _repository.GetDepartmentIdsAsync(cancellationToken);
        var allowed = known.Concat(budget?.Departments.Select(d => d.DepartmentId) ?? []).ToHashSet();
        if (parts.Keys.FirstOrDefault(p => !allowed.Contains(p.DepartmentId)) is { DepartmentId: not 0 } unknown)
            throw new KeyNotFoundException($"Department {unknown.DepartmentId} not found");

        if (budget == null)
        {
            budget = new Budget
            {
                Year = year, CreatedAt = DateTime.UtcNow, Currency = await _repository.GetCurrencyAsync(cancellationToken) ?? DefaultCurrency
            };
            _repository.Add(budget);
        }
        else
        {
            budget.UpdatedAt = DateTime.UtcNow;
        }
        budget.Total = total;
        foreach (var part in budget.Departments.ToList())
        {
            if (parts.Remove((part.DepartmentId, part.Month), out var amount))
                part.Amount = amount;
            else
                budget.Departments.Remove(part);
        }
        foreach (var ((departmentId, month), amount) in parts)
            budget.Departments.Add(new DepartmentBudget { DepartmentId = departmentId, Month = month, Amount = amount });

        if (!await _repository.TrySaveAsync(budget, dto.Version, cancellationToken))
            throw new InvalidOperationException(Changed);
        return new BudgetSavedDto(year, budget.Version);
    }

    private static void CheckYear(int year)
    {
        if (year is < 2000 or > 2100)
            throw new ArgumentException("The year must be from 2000 to 2100");
    }
}
