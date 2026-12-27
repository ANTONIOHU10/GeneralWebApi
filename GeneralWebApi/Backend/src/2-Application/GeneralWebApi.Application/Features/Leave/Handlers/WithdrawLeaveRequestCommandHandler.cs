using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class WithdrawLeaveRequestCommandHandler : IRequestHandler<WithdrawLeaveRequestCommand, LeaveRequestDto>
{
    private readonly ILeaveService _leaveService;

    public WithdrawLeaveRequestCommandHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<LeaveRequestDto> Handle(WithdrawLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        return await _leaveService.WithdrawAsync(request.Id, request.UserId, cancellationToken);
    }
}
