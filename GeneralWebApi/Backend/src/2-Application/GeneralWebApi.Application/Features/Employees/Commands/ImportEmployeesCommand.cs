using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Commands;

public class ImportEmployeesCommand : IRequest<EmployeeImportResultDto>
{
    public required Stream Content { get; set; }
    public required IReadOnlyCollection<int> Rows { get; set; }
}
