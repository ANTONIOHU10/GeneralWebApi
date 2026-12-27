using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Queries;

public class GetEmployeeStatisticsQuery : IRequest<EmployeeStatisticsDto>
{
    public bool IncludePersonal { get; set; }
}
