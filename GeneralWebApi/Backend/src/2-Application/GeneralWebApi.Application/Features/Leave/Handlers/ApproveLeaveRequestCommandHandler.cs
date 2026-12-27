using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class ApproveLeaveRequestCommandHandler : IRequestHandler<ApproveLeaveRequestCommand, LeaveRequestDto>
{
    private readonly ILeaveService _leaveService;

    public ApproveLeaveRequestCommandHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<LeaveRequestDto> Handle(ApproveLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        return await _leaveService.ApproveAsync(request.Id, request.UserId, request.IsAdmin, cancellationToken);
    }
}
