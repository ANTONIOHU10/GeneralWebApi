using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Queries;

public class GetLeaveBalancesQuery : IRequest<List<LeaveBalanceDto>>
{
    public int EmployeeId { get; set; }
    public int UserId { get; set; }
    public bool IsAdmin { get; set; }
}
