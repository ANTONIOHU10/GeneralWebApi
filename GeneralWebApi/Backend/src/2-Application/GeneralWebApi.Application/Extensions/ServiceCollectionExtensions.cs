using FluentValidation;
using GeneralWebApi.Application.Behaviors;
using GeneralWebApi.Application.Features.Employees.Handlers;
using GeneralWebApi.Application.Features.Employees.Validators;
using GeneralWebApi.Application.Features.Education.Validators;
using GeneralWebApi.Application.Features.IdentityDocument.Validators;
using GeneralWebApi.Application.Features.Departments.Validators;
using GeneralWebApi.Application.Features.Positions.Validators;
using GeneralWebApi.Application.Features.Certifications.Validators;
using GeneralWebApi.Application.Features.Contracts.Validators;
using GeneralWebApi.Application.Features.Tasks.Validators;
using GeneralWebApi.Application.Features.Users.Validators;
using GeneralWebApi.DTOs.Users;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Application.Interfaces;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.DTOs.Education;
using GeneralWebApi.DTOs.IdentityDocument;
using GeneralWebApi.DTOs.Department;
using GeneralWebApi.DTOs.Position;
using GeneralWebApi.DTOs.Certification;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Task;
using Microsoft.Extensions.DependencyInjection;
using GeneralWebApi.DTOs.Permissions;
using GeneralWebApi.Application.Features.Permissions.Validators;
using GeneralWebApi.Application.Services.Contracts.Approvals;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Outbox;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.Messaging.Services;

namespace GeneralWebApi.Application.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCSVExport(this IServiceCollection services)
    {

        // no need to register the mediateR handlers manually, just the the assembly that contains the handlers
        // because all the handlers belong to the same assembly ( same project )
        // but to hold a cleaner structure, we can it as a separate extension methods

        // All handlers, with the behaviors that run around each of them
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CreateEmployeeCommandHandler).Assembly);
            cfg.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
        });

        // CSV export
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(ExportMappingProfile).Assembly));
        services.AddScoped<ICSVExportService, CSVExportService>();

        // Employees
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(EmployeeMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateEmployeeDto>, CreateEmployeeDtoValidator>();
        services.AddScoped<IValidator<UpdateEmployeeDto>, UpdateEmployeeDtoValidator>();
        services.AddScoped<IValidator<EmployeeSearchDto>, EmployeeSearchDtoValidator>();
        services.AddScoped<IValidator<int>, EmployeeIdValidator>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IEmployeeImportService, EmployeeImportService>();

        // Education
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(EducationMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateEducationDto>, CreateEducationDtoValidator>();
        services.AddScoped<IValidator<UpdateEducationDto>, UpdateEducationDtoValidator>();
        services.AddScoped<IEducationService, EducationService>();

        // IdentityDocument
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(IdentityDocumentMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateIdentityDocumentDto>, CreateIdentityDocumentDtoValidator>();
        services.AddScoped<IValidator<UpdateIdentityDocumentDto>, UpdateIdentityDocumentDtoValidator>();
        services.AddScoped<IIdentityDocumentService, IdentityDocumentService>();

        // Department
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(DepartmentMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateDepartmentDto>, CreateDepartmentDtoValidator>();
        services.AddScoped<IValidator<UpdateDepartmentDto>, UpdateDepartmentDtoValidator>();
        services.AddScoped<IValidator<DepartmentSearchDto>, DepartmentSearchDtoValidator>();
        services.AddScoped<IValidator<int>, DepartmentIdValidator>();
        services.AddScoped<IDepartmentService, DepartmentService>();

        // Position
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(PositionMappingProfile).Assembly));
        services.AddScoped<IValidator<CreatePositionDto>, CreatePositionDtoValidator>();
        services.AddScoped<IValidator<UpdatePositionDto>, UpdatePositionDtoValidator>();
        services.AddScoped<IValidator<PositionSearchDto>, PositionSearchDtoValidator>();
        services.AddScoped<IValidator<int>, PositionIdValidator>();
        services.AddScoped<IPositionService, PositionService>();

        // Certification
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(CertificationMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateCertificationDto>, CreateCertificationDtoValidator>();
        services.AddScoped<IValidator<UpdateCertificationDto>, UpdateCertificationDtoValidator>();
        services.AddScoped<ICertificationService, CertificationService>();

        // Contract
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(ContractMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateContractDto>, CreateContractDtoValidator>();
        services.AddScoped<IValidator<UpdateContractDto>, UpdateContractDtoValidator>();
        services.AddScoped<IContractService, ContractService>();
        services.AddScoped<IContractTemplateService, ContractTemplateService>();
        services.AddScoped<IContractFileService, ContractFileService>();
        services.AddScoped<IPersonalDataExportService, PersonalDataExportService>();
        services.AddOptions<DataRetentionSettings>().BindConfiguration(DataRetentionSettings.SectionName)
            .Validate(s => s.CleanUpAfterDays >= 0 && s.AnonymizeAfterYears >= 1, "DataRetention needs CleanUpAfterDays from 0 and AnonymizeAfterYears from 1")
            .ValidateOnStart();
        services.AddScoped<IDataRetentionService, DataRetentionService>();
        services.AddScoped<IWorkforceTrendService, WorkforceTrendService>();
        services.AddScoped<IBenefitService, BenefitService>();
        services.AddScoped<IBudgetService, BudgetService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<IContractReminderService, ContractReminderService>();
        services.AddHostedService<ContractReminderWorker>();
        services.AddScoped<IChecklistService, ChecklistService>();
        services.AddHostedService<ChecklistReminderWorker>();
        services.AddScoped<IContactChangeService, ContactChangeService>();

        // Contract Approvals
        services.AddScoped<IContractApprovalService, ContractApprovalService>();

        // Enum Values Service
        services.AddScoped<IEnumValueService, EnumValueService>();

        // Audit Service
        services.AddScoped<IAuditService, AuditService>();

        // Tasks
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(TaskMappingProfile).Assembly));
        services.AddScoped<IValidator<CreateTaskDto>, CreateTaskDtoValidator>();
        services.AddScoped<IValidator<UpdateTaskDto>, UpdateTaskDtoValidator>();
        services.AddScoped<IValidator<TaskSearchDto>, TaskSearchDtoValidator>();
        services.AddScoped<ITaskService, TaskService>();

        // Users
        services.AddScoped<IValidator<CreateUserRequest>, CreateUserRequestValidator>();
        services.AddScoped<IValidator<UpdateUserRequest>, UpdateUserRequestValidator>();
        services.AddScoped<IUserService, UserService>();

        // Permission Services
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(PermissionMappingProfile).Assembly));

        // Permission Validators
        services.AddScoped<IValidator<CreateRoleDto>, CreateRoleDtoValidator>();
        services.AddScoped<IValidator<UpdateRoleDto>, UpdateRoleDtoValidator>();
        services.AddScoped<IValidator<CreatePermissionDto>, CreatePermissionDtoValidator>();
        services.AddScoped<IValidator<UpdatePermissionDto>, UpdatePermissionDtoValidator>();
        services.AddScoped<IValidator<AssignRoleToEmployeeDto>, AssignRoleToEmployeeDtoValidator>();

        // Leave
        services.AddOptions<LeaveSettings>().BindConfiguration(LeaveSettings.SectionName);
        services.AddScoped<ILeaveService, LeaveService>();
        services.AddScoped<ICompanySettingsService, CompanySettingsService>();
        services.AddScoped<IPersonalDataService, PersonalDataService>();

        // Assistant; the models are registered by AddEmbeddings and AddAnswerModels
        services.AddOptions<AssistantSettings>().BindConfiguration(AssistantSettings.SectionName)
            .Validate(s => Enum.IsDefined(s.Search), $"Assistant:Search must be one of: {string.Join(", ", Enum.GetNames<SearchStrategy>())}")
            .Validate(s => s.Passages is >= 1 and <= AssistantSettings.MaxPassages, $"Assistant:Passages must be 1 to {AssistantSettings.MaxPassages}")
            .Validate(s => Enum.IsDefined(s.Answers.Provider), $"Assistant:Answers:Provider must be one of: {string.Join(", ", Enum.GetNames<AnswerProvider>())}")
            .Validate(s => s.Answers.IsComplete(), "Assistant:Answers: the chosen provider needs its Model, and OpenAiCompatible also an Address with http or https")
            .ValidateOnStart();
        services.AddSingleton<IAssistantSearch, AssistantSearch>();
        services.AddScoped<ICompanyPolicyService, CompanyPolicyService>();
        services.AddScoped<IAssistantTool, MyLeaveBalanceTool>();
        services.AddScoped<IAssistantTool, MyLeaveRequestsTool>();
        services.AddScoped<IAssistantTool, RequestLeaveTool>();
        services.AddScoped<IAssistantTool, StatisticsTool>();
        services.AddScoped<IAssistantTool, FindEmployeesTool>();
        services.AddScoped<IAssistantTool, MissingDataTool>();
        services.AddScoped<IAssistantTool, DepartmentBudgetTool>();
        services.AddScoped<IAssistantTool, ProjectsTool>();
        services.AddScoped<IAssistantTool, MyBenefitsTool>();
        services.AddScoped<IAssistantTool, MyTasksTool>();
        services.AddScoped<IAssistantTool, TeamLeaveTool>();
        services.AddScoped<IAssistantTool, ChecklistsTool>();
        services.AddScoped<IAssistantTool, WithdrawLeaveTool>();
        services.AddScoped<IAssistantTool, CreateTaskTool>();
        services.AddScoped<IAssistantTool, OtherOrderTool>();
        services.AddScoped<IAssistantTool, AbilitiesTool>();
        services.AddSingleton<IProposals<CreateLeaveRequestDto>>(_ => new Proposals<CreateLeaveRequestDto>(() => DateTime.UtcNow));
        services.AddSingleton<IProposals<CreateTaskDto>>(_ => new Proposals<CreateTaskDto>(() => DateTime.UtcNow));
        services.AddScoped<IAssistantTools, AssistantTools>();
        services.AddScoped<IAssistantService, AssistantService>();

        // Outbox: sends what other services saved with their changes
        services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
        services.AddScoped<IEmailDeduplicator, EmailDeduplicator>();
        services.AddHostedService<OutboxWorker>();

        // Notifications
        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(NotificationMappingProfile).Assembly));
        services.AddScoped<INotificationService, NotificationService>();

        return services;
    }
}