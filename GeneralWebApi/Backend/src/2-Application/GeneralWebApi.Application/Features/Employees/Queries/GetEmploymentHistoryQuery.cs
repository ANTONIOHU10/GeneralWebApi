using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Queries;

public class GetEmploymentHistoryQuery : IRequest<List<EmploymentChangeDto>>
{
    public int EmployeeId { get; set; }
}
