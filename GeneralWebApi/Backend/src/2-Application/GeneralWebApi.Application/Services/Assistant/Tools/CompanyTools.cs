using System.Text.Json;
using GeneralWebApi.Application.Features.Budgets.Queries;
using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Features.Projects.Queries;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Budgets;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.DTOs.Projects;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using MediatR;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Only what everybody sees on the page of the statistics: no salaries, leave or benefits, and cities only for managers and admins</summary>
public class StatisticsTool(IMediator mediator, IDepartmentRepository departments) : IAssistantTool
{
    /// <summary>With less people a city nearly tells where somebody lives</summary>
    public const int SmallestCity = 3;

    private static readonly string[] Splits = [nameof(WorkforceSplit.Department), nameof(WorkforceSplit.EmploymentType), nameof(WorkforceSplit.City)];

    public static readonly ToolDefinition Tool = new(
        "get_statistics",
        "Present figures of the company or of one department, counted in the HR system: how many people work there, how many were hired or left, and the turnover, also by department, type of employment or city. Not for leave, and not for what a report or a policy says.",
        new Dictionary<string, JsonElement>
        {
            ["department"] = DepartmentNames.Schema,
            ["group_by"] = ToolArguments.Schema(new { type = "string", @enum = Splits, description = "Only when the question is about every department, every type of employment or every city, and how they compare." }),
            ["year"] = ToolArguments.Schema(new { type = "integer", description = "Only when the question names a year other than this one." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true, Year = arguments.Year(question) ?? DateTime.Today.Year, Department = arguments.Text("department") };
        var split = Enum.Parse<WorkforceSplit>(arguments.OneOf("group_by", Splits) ?? nameof(WorkforceSplit.None));
        result.GroupBy = split == WorkforceSplit.None ? null : split.ToString();
        if (split == WorkforceSplit.City && user.Role is not (nameof(Role.Manager) or nameof(Role.Admin)))
        {
            // Where the others live is private, like on the page of the statistics
            result.IsPrivate = true;
            return result;
        }
        if (!await departments.ResolveAsync(result, cancellationToken))
            return result;

        result.Statistics = await mediator.Send(new GetWorkforceTrendQuery(new(split, result.DepartmentId, null), IncludePersonal: false), cancellationToken);
        if (split == WorkforceSplit.City)
            result.Statistics.Groups = JoinSmall(result.Statistics.Groups);
        return result;
    }

    private static List<WorkforceTrendGroupDto> JoinSmall(List<WorkforceTrendGroupDto> groups)
    {
        // The group without a rank has all others already
        var small = groups.Where(g => g.Rank == null || (g.Name != string.Empty && g.Headcount[^1] < SmallestCity)).ToList();
        if (small.Count == 0)
            return groups;
        return
        [
            .. groups.Except(small),
            new() { Headcount = Add(g => g.Headcount), Hires = Add(g => g.Hires), Leavers = Add(g => g.Leavers) }
        ];

        int[] Add(Func<WorkforceTrendGroupDto, int[]> values) =>
            small.Select(values).Aggregate((a, b) => a.Zip(b, (x, y) => x + y).ToArray());
    }
}

/// <summary>Not for users: the costs of a small department show a salary</summary>
public class DepartmentBudgetTool(IMediator mediator) : IAssistantTool
{
    public const int MaxDepartments = 10;

    public static readonly ToolDefinition Tool = new(
        "get_department_budget",
        "The budget of the company or of one department for a year, what its employees have cost, and what is left. Not for the training budget of an employee.",
        new Dictionary<string, JsonElement>
        {
            ["department"] = DepartmentNames.Schema,
            ["year"] = ToolArguments.Schema(new { type = "integer", description = "Only when the question names a year other than this one." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true, Year = arguments.Year(question) ?? DateTime.Today.Year, Department = arguments.Text("department") };
        var budget = await mediator.Send(new GetBudgetQuery(result.Year.Value), cancellationToken);
        var rows = budget.Departments
            .Select(d => Row(d.DepartmentId == null ? "NoDepartment" : "Department", d.Name, d.Budget.Sum(), [d], budget.MonthsBegun))
            .Where(r => r.Budget != 0 || r.ExpectedCost != 0)
            .OrderBy(r => r.Budget - r.ExpectedCost)
            .ToList();
        if (result.Department == null)
        {
            result.Total = rows.Count;
            rows = [Row("Company", string.Empty, budget.Total ?? 0, budget.Departments, budget.MonthsBegun), .. rows.Take(MaxDepartments)];
        }
        else
        {
            var named = budget.Departments.Where(d => d.DepartmentId != null).ToList();
            var found = DepartmentNames.Find(named, d => d.Name, result.Department);
            if (found == null)
            {
                var similar = named.Where(d => DepartmentNames.IsSimilar(d.Name, result.Department)).ToList();
                result.DepartmentNames = (similar.Count > 0 ? similar : named).Select(d => d.Name).Order().Take(MaxDepartments).ToList();
                return result;
            }
            result.Department = found.Name;
            rows = [Row("Department", found.Name, found.Budget.Sum(), [found], budget.MonthsBegun)];
        }
        result.Budget = new AssistantBudgetDto
        {
            Exists = budget.Total != null,
            Currency = budget.Currency,
            ContributionPercent = budget.ContributionPercent,
            Rows = rows
        };
        return result;
    }

    private static AssistantBudgetRowDto Row(string kind, string name, decimal budget, List<DepartmentCostDto> departments, int monthsBegun)
    {
        var months = Enumerable.Range(0, 12).Select(i => departments.Sum(d => d.Salaries[i] + d.Contributions[i] + d.Benefits[i])).ToList();
        return new(kind, name, budget, months.Take(monthsBegun).Sum(), months.Sum());
    }
}

/// <summary>Not for users, like the page of the projects</summary>
public class ProjectsTool(IMediator mediator) : IAssistantTool
{
    public const int MaxProjects = 10;
    private const int PageSize = 100;

    public static readonly ToolDefinition Tool = new(
        "get_projects",
        "The projects of the company with their budget and cost: for example how much of the budget of a project is left, or which projects cost more than their budget.",
        new Dictionary<string, JsonElement>
        {
            ["name"] = ToolArguments.Schema(new { type = "string", description = "The name of one project, without the word project. Leave it out when the question does not name one." }),
            ["over_budget"] = ToolArguments.Schema(new { type = "boolean", description = "true only when the question is about projects that cost more than their budget." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var name = arguments.Text("name");
        var onlyOver = arguments.IsTrue("over_budget");
        var projects = new List<ProjectDto>();
        int total, page = 1;
        do
        {
            var found = await mediator.Send(new SearchProjectsQuery(name, page++, PageSize), cancellationToken);
            projects.AddRange(found.Items);
            total = found.TotalCount;
            if (found.Items.Count == 0)
                break;
        } while (onlyOver && projects.Count < total); // The costs are calculated, so the database cannot filter by them

        var shown = onlyOver ? projects.Where(p => p.ExpectedCost > p.Budget).OrderBy(p => p.Budget - p.ExpectedCost).ToList() : projects;
        return new AssistantToolResultDto
        {
            Tool = Tool.Name,
            HasEmployee = true,
            Status = onlyOver ? "OverBudget" : null,
            Projects = shown.Take(MaxProjects).ToList(),
            Total = onlyOver ? shown.Count : total
        };
    }
}

internal static class DepartmentNames
{
    private const int MaxNames = 10;

    /// <summary>
    /// Sets the id and the name of the department that the question names. False when it is not clear which one was
    /// meant: then the result has the names to choose from.
    /// </summary>
    public static async Task<bool> ResolveAsync(this IDepartmentRepository departments, AssistantToolResultDto result, CancellationToken cancellationToken)
    {
        if (result.Department == null)
            return true;
        var similar = (await departments.GetPagedAsync(1, MaxNames, name: result.Department, sortBy: "name", cancellationToken: cancellationToken)).Items;
        if (Find(similar, d => d.Name, result.Department) is { } found)
        {
            (result.DepartmentId, result.Department) = (found.Id, found.Name);
            return true;
        }
        if (similar.Count == 0)
            similar = (await departments.GetPagedAsync(1, MaxNames, sortBy: "name", cancellationToken: cancellationToken)).Items;
        result.DepartmentNames = similar.Select(d => d.Name).ToList();
        return false;
    }

    public static readonly JsonElement Schema = ToolArguments.Schema(new { type = "string", description = "The name of one department, without the word department. Leave it out when the question is about the whole company." });

    public static bool IsSimilar(string name, string text) => name.Contains(text, StringComparison.OrdinalIgnoreCase);

    /// <summary>The one with this name, or the only one with a similar name. Never a guess between several.</summary>
    public static T? Find<T>(IReadOnlyList<T> departments, Func<T, string> name, string text) where T : class
    {
        var same = departments.Where(d => string.Equals(name(d), text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (same.Count == 0)
            same = departments.Where(d => IsSimilar(name(d), text)).ToList();
        return same.Count == 1 ? same[0] : null;
    }
}
