using GeneralWebApi.Application.Features.Employees.Commands;
using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Handlers;

public class EmployeeImportHandlers :
    IRequestHandler<PreviewEmployeeImportQuery, EmployeeImportPreviewDto>,
    IRequestHandler<ImportEmployeesCommand, EmployeeImportResultDto>
{
    private readonly IEmployeeImportService _importService;

    public EmployeeImportHandlers(IEmployeeImportService importService)
    {
        _importService = importService;
    }

    public Task<EmployeeImportPreviewDto> Handle(PreviewEmployeeImportQuery request, CancellationToken cancellationToken) =>
        _importService.PreviewAsync(request.Content, cancellationToken);

    public Task<EmployeeImportResultDto> Handle(ImportEmployeesCommand request, CancellationToken cancellationToken) =>
        _importService.ImportAsync(request.Content, request.Rows, cancellationToken);
}
