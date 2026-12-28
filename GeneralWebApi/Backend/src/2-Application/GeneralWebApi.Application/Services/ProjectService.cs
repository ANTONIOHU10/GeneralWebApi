using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.DTOs.Projects;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using GeneralWebApi.Integration.Repository.ProjectsRepository;

namespace GeneralWebApi.Application.Services;

public class ProjectService : IProjectService
{
    private const int MaxNameLength = 100;
    private const int MaxYears = 10;
    private const int MaxPageSize = 100;
    private const decimal MaxBudget = 10_000_000_000;
    private const string DefaultCurrency = "EUR";
    private const string Changed = "Someone else has changed this project. Please refresh the page";

    private readonly IProjectRepository _repository;
    private readonly IBudgetRepository _budgets;
    private readonly ICompanySettingsService _settings;

    public ProjectService(IProjectRepository repository, IBudgetRepository budgets, ICompanySettingsService settings)
    {
        _repository = repository;
        _budgets = budgets;
        _settings = settings;
    }

    public async Task<PagedResult<ProjectDto>> SearchAsync(string? name, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var page = await _repository.SearchAsync(name, Math.Max(pageNumber, 1), Math.Clamp(pageSize, 1, MaxPageSize), cancellationToken);
        var costs = (await _repository.GetCostsAsync(page.Items, cancellationToken)).ToLookup(c => c.ProjectId);
        var percent = (await _settings.GetAsync(cancellationToken)).ContributionPercent;
        var items = page.Items.ConvertAll(p => Fill(new ProjectDto(), p, [.. costs[p.Id]], percent));
        return new PagedResult<ProjectDto>(items, page.TotalCount, page.PageNumber, page.PageSize);
    }

    public async Task<ProjectDetailDto> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var project = await _repository.GetAsync(id, cancellationToken) ?? throw NotFound(id);
        var costs = await _repository.GetCostsAsync([project], cancellationToken);
        var percent = (await _settings.GetAsync(cancellationToken)).ContributionPercent;
        var byAssignment = costs.ToDictionary(c => c.AssignmentId);

        var result = Fill(new ProjectDetailDto(), project, costs, percent);
        var months = Enumerable.Range(0, CountMonths(project.StartDate, project.EndDate)).ToList();
        result.MonthsBegun = CountBegun(project);
        result.ContributionPercent = percent;
        result.Salaries = [.. months.Select(i => RoundMonth(costs.Sum(c => c.Salaries[i])))];
        result.Contributions = [.. months.Select(i => RoundMonth(costs.Sum(c => c.Salaries[i]) * percent / 100))];
        result.Benefits = [.. months.Select(i => RoundMonth(costs.Sum(c => c.Benefits[i])))];
        result.Assignments = project.Assignments
            .Select(a => new ProjectAssignmentDto
            {
                Id = a.Id,
                EmployeeId = a.EmployeeId,
                EmployeeName = $"{a.Employee.FirstName} {a.Employee.LastName}",
                DepartmentName = a.Employee.Department?.Name,
                Percent = a.Percent,
                StartDate = a.StartDate,
                EndDate = a.EndDate,
                ExpectedCost = Round(SumCosts([byAssignment[a.Id]], percent, int.MaxValue)),
                Version = a.Version
            })
            .OrderBy(a => a.EmployeeName, StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.StartDate).ThenBy(a => a.Id)
            .ToList();
        return result;
    }

    public async Task<ProjectSavedDto> SaveAsync(int? id, SaveProjectDto dto, CancellationToken cancellationToken = default)
    {
        var name = dto.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > MaxNameLength)
            throw new ArgumentException($"The name is required and can have {MaxNameLength} characters");
        if (dto.Budget is <= 0 or > MaxBudget)
            throw new ArgumentException($"The budget must be more than 0 and at most {MaxBudget:0}");
        if (dto.StartDate.Year is < 2000 or > 2100)
            throw new ArgumentException("Enter a valid day");
        if (dto.EndDate < dto.StartDate || dto.EndDate >= dto.StartDate.AddYears(MaxYears))
            throw new ArgumentException($"The end cannot be before the start, and a project can last {MaxYears} years");

        Project project;
        if (id == null)
        {
            project = new Project { CreatedAt = DateTime.UtcNow, Currency = await _budgets.GetCurrencyAsync(cancellationToken) ?? DefaultCurrency };
            _repository.Add(project);
        }
        else
        {
            project = await _repository.FindAsync(id.Value, cancellationToken) ?? throw NotFound(id.Value);
            if (project.Assignments.Any(a => a.StartDate < dto.StartDate || a.EndDate > dto.EndDate))
                throw new InvalidOperationException("Employees are assigned outside of these days. Change their periods first");
            project.UpdatedAt = DateTime.UtcNow;
        }
        if (await _repository.IsNameUsedAsync(name, id, cancellationToken))
            throw new InvalidOperationException("There is already a project with this name");

        (project.Name, project.StartDate, project.EndDate, project.Budget) = (name, dto.StartDate, dto.EndDate, Round(dto.Budget));
        if (!await _repository.TrySaveAsync(project, dto.Version, cancellationToken))
            throw new InvalidOperationException(Changed);
        return new ProjectSavedDto(project.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var project = await _repository.FindAsync(id, cancellationToken) ?? throw NotFound(id);
        if (project.Assignments.Count > 0)
            throw new InvalidOperationException("Employees are assigned to this project. Remove them first");
        project.IsDeleted = true;
        project.DeletedAt = DateTime.UtcNow;
        if (!await _repository.TrySaveAsync(project, project.Version, cancellationToken))
            throw new InvalidOperationException(Changed);
    }

    public async Task<ProjectSavedDto> SaveAssignmentAsync(int? id, SaveProjectAssignmentDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.Percent is < 1 or > 100)
            throw new ArgumentException("The percentage must be from 1 to 100");

        ProjectAssignment assignment;
        Project project;
        if (id == null)
        {
            project = await _repository.FindAsync(dto.ProjectId, cancellationToken) ?? throw NotFound(dto.ProjectId);
            var employee = await _repository.FindEmployeeAsync(dto.EmployeeId, cancellationToken)
                ?? throw new KeyNotFoundException($"Employee {dto.EmployeeId} not found");
            if (employee.AnonymizedAt != null)
                throw new InvalidOperationException("The data of this employee was deleted");
            assignment = new ProjectAssignment { ProjectId = project.Id, EmployeeId = employee.Id, CreatedAt = DateTime.UtcNow };
        }
        else
        {
            assignment = await FindAssignmentAsync(id.Value, cancellationToken);
            assignment.UpdatedAt = DateTime.UtcNow;
            project = assignment.Project;
        }
        if (dto.EndDate < dto.StartDate || dto.StartDate < project.StartDate || dto.EndDate > project.EndDate)
            throw new ArgumentException("The period must be within the project");

        (assignment.Percent, assignment.StartDate, assignment.EndDate) = (dto.Percent, dto.StartDate, dto.EndDate);
        return await _repository.TrySaveAsync(assignment, dto.Version, cancellationToken) switch
        {
            AssignmentSaveResult.Saved => new ProjectSavedDto(assignment.Id),
            AssignmentSaveResult.MoreThanAllTime => throw new InvalidOperationException(
                "On some days the employee would work more than 100 % for all projects"),
            _ => throw new InvalidOperationException(Changed)
        };
    }

    public async Task DeleteAssignmentAsync(int id, CancellationToken cancellationToken = default)
    {
        var assignment = await FindAssignmentAsync(id, cancellationToken);
        assignment.IsDeleted = true;
        assignment.DeletedAt = DateTime.UtcNow;
        if (!await _repository.TryDeleteAsync(assignment, cancellationToken))
            throw new InvalidOperationException(Changed);
    }

    private async Task<ProjectAssignment> FindAssignmentAsync(int id, CancellationToken cancellationToken) =>
        await _repository.FindAssignmentAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Assignment {id} not found");

    private static KeyNotFoundException NotFound(int id) => new($"Project {id} not found");

    private static T Fill<T>(T dto, Project project, List<AssignmentCost> costs, int percent) where T : ProjectDto
    {
        dto.Id = project.Id;
        dto.Name = project.Name;
        dto.StartDate = project.StartDate;
        dto.EndDate = project.EndDate;
        dto.Budget = project.Budget;
        dto.Currency = project.Currency;
        dto.EmployeeCount = project.Assignments.Select(a => a.EmployeeId).Distinct().Count();
        dto.CostSoFar = Round(SumCosts(costs, percent, CountBegun(project)));
        dto.ExpectedCost = Round(SumCosts(costs, percent, int.MaxValue));
        dto.Version = project.Version;
        return dto;
    }

    private static decimal SumCosts(IEnumerable<AssignmentCost> costs, int percent, int months) =>
        costs.Sum(c => c.Salaries.Take(months).Sum() * (100 + percent) / 100 + c.Benefits.Take(months).Sum());

    private static int CountMonths(DateOnly from, DateOnly until) => (until.Year - from.Year) * 12 + until.Month - from.Month + 1;

    private static int CountBegun(Project project) =>
        Math.Clamp(CountMonths(project.StartDate, DateOnly.FromDateTime(DateTime.Today)), 0, CountMonths(project.StartDate, project.EndDate));

    // Only at the end, so that the errors do not add up
    private static decimal Round(decimal amount) => Math.Round(amount, 2);

    // More exact, because the page adds them up
    private static decimal RoundMonth(decimal amount) => Math.Round(amount, 4);
}
