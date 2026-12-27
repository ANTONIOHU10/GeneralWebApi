using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class CreateLeaveRequestCommandHandler : IRequestHandler<CreateLeaveRequestCommand, LeaveRequestDto>
{
    private readonly ILeaveService _leaveService;

    public CreateLeaveRequestCommandHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<LeaveRequestDto> Handle(CreateLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        return await _leaveService.CreateAsync(request.UserId, request.CreateDto, cancellationToken);
    }
}
