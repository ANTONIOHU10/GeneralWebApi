using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class CancelLeaveRequestCommandHandler : IRequestHandler<CancelLeaveRequestCommand, LeaveRequestDto>
{
    private readonly ILeaveService _leaveService;

    public CancelLeaveRequestCommandHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<LeaveRequestDto> Handle(CancelLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        return await _leaveService.CancelAsync(request.Id, request.UserId, request.IsAdmin, cancellationToken);
    }
}
