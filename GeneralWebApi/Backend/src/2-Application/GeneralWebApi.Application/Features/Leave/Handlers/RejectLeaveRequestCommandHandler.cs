using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class RejectLeaveRequestCommandHandler : IRequestHandler<RejectLeaveRequestCommand, LeaveRequestDto>
{
    private readonly ILeaveService _leaveService;

    public RejectLeaveRequestCommandHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<LeaveRequestDto> Handle(RejectLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        return await _leaveService.RejectAsync(request.Id, request.UserId, request.IsAdmin, request.Reason, cancellationToken);
    }
}
