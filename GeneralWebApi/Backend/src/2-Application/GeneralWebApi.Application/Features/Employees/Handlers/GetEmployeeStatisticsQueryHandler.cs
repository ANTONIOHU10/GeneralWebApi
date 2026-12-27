using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Handlers;

public class GetEmployeeStatisticsQueryHandler : IRequestHandler<GetEmployeeStatisticsQuery, EmployeeStatisticsDto>
{
    private readonly IEmployeeService _employeeService;

    public GetEmployeeStatisticsQueryHandler(IEmployeeService employeeService)
    {
        _employeeService = employeeService;
    }

    public async Task<EmployeeStatisticsDto> Handle(GetEmployeeStatisticsQuery request, CancellationToken cancellationToken) =>
        await _employeeService.GetStatisticsAsync(request.IncludePersonal, cancellationToken);
}
