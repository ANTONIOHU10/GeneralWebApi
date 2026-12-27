using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class GetUpcomingLeaveQueryHandler : IRequestHandler<GetUpcomingLeaveQuery, List<LeaveRequestDto>>
{
    private readonly ILeaveService _leaveService;

    public GetUpcomingLeaveQueryHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<List<LeaveRequestDto>> Handle(GetUpcomingLeaveQuery request, CancellationToken cancellationToken)
    {
        return await _leaveService.GetUpcomingAsync(request.UserId, request.IsAdmin, cancellationToken);
    }
}
