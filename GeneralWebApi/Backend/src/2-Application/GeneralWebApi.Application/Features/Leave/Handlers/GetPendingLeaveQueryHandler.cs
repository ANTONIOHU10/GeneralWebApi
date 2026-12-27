using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class GetPendingLeaveQueryHandler : IRequestHandler<GetPendingLeaveQuery, List<LeaveRequestDto>>
{
    private readonly ILeaveService _leaveService;

    public GetPendingLeaveQueryHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<List<LeaveRequestDto>> Handle(GetPendingLeaveQuery request, CancellationToken cancellationToken)
    {
        return await _leaveService.GetPendingAsync(request.UserId, request.IsAdmin, cancellationToken);
    }
}
