using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class GetLeaveBalancesQueryHandler : IRequestHandler<GetLeaveBalancesQuery, List<LeaveBalanceDto>>
{
    private readonly ILeaveService _leaveService;

    public GetLeaveBalancesQueryHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<List<LeaveBalanceDto>> Handle(GetLeaveBalancesQuery request, CancellationToken cancellationToken)
    {
        return await _leaveService.GetBalancesAsync(request.EmployeeId, request.UserId, request.IsAdmin, cancellationToken);
    }
}
