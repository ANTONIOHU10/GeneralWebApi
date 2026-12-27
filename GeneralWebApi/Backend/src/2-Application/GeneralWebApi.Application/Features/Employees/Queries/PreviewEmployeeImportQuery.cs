using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Queries;

public class PreviewEmployeeImportQuery : IRequest<EmployeeImportPreviewDto>
{
    public required Stream Content { get; set; }
}
