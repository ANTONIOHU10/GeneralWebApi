using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Handlers;

public class GetEmploymentHistoryQueryHandler : IRequestHandler<GetEmploymentHistoryQuery, List<EmploymentChangeDto>>
{
    private readonly IEmployeeService _employeeService;

    public GetEmploymentHistoryQueryHandler(IEmployeeService employeeService)
    {
        _employeeService = employeeService;
    }

    public async Task<List<EmploymentChangeDto>> Handle(GetEmploymentHistoryQuery request, CancellationToken cancellationToken)
    {
        return await _employeeService.GetHistoryAsync(request.EmployeeId, cancellationToken);
    }
}
