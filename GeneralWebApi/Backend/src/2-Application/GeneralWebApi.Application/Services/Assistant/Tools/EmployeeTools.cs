using System.Text.Json;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Only what everybody may know. The page of the employee decides about the rest.</summary>
public class FindEmployeesTool(IEmployeeDirectoryRepository directory, IDepartmentRepository departments) : IAssistantTool
{
    public const int MaxEmployees = 10;

    public static readonly ToolDefinition Tool = new(
        "find_employees",
        "Looks up colleagues in the directory: who works in a department or has a position, and the department, manager or email of a named person. Not for how many people there are, and not for leave, pay or the home of somebody.",
        new Dictionary<string, JsonElement>
        {
            ["name"] = ToolArguments.Schema(new { type = "string", description = "The name of one person, as written in the question. Leave it out when the question does not name a person." }),
            ["department"] = DepartmentNames.Schema,
            ["position"] = ToolArguments.Schema(new { type = "string", description = "A job title. Leave it out when the question does not name one." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true, Department = arguments.Text("department") };
        if (!await departments.ResolveAsync(result, cancellationToken))
            return result;

        var found = await directory.FindAsync(arguments.Text("name"), result.DepartmentId, arguments.Text("position"), MaxEmployees, cancellationToken);
        result.People = found.Items;
        result.Total = found.TotalCount;
        return result;
    }
}

/// <summary>Says who misses which information, never what the others have. Not for users: also that is private.</summary>
public class MissingDataTool(IEmployeeDirectoryRepository directory, IDepartmentRepository departments) : IAssistantTool
{
    public const int MaxEmployees = 10;

    public static readonly ToolDefinition Tool = new(
        "get_missing_data",
        "Employees whose record in the HR system is not complete, for example without a phone number or an emergency contact.",
        new Dictionary<string, JsonElement>
        {
            ["information"] = ToolArguments.Schema(new { type = "string", @enum = EmployeeInformation.All, description = "What is missing. Leave it out when the question does not name it." }),
            ["department"] = DepartmentNames.Schema
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true, Department = arguments.Text("department") };
        if (!await departments.ResolveAsync(result, cancellationToken))
            return result;

        result.MissingData = await directory.GetMissingDataAsync(arguments.OneOf("information", EmployeeInformation.All), result.DepartmentId, MaxEmployees, cancellationToken);
        result.Total = result.MissingData.Total;
        return result;
    }
}
