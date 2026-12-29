using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class ConfirmLeaveProposalCommandHandler : IRequestHandler<ConfirmLeaveProposalCommand, LeaveRequestDto>
{
    private readonly IProposals<CreateLeaveRequestDto> _proposals;
    private readonly IMediator _mediator;

    public ConfirmLeaveProposalCommandHandler(IProposals<CreateLeaveRequestDto> proposals, IMediator mediator)
    {
        _proposals = proposals;
        _mediator = mediator;
    }

    public Task<LeaveRequestDto> Handle(ConfirmLeaveProposalCommand request, CancellationToken cancellationToken)
    {
        var createDto = _proposals.Take(request.ProposalId, request.UserId)
            ?? throw new InvalidOperationException("This proposal has expired or was used already. Look at your leave before you ask again");
        // Checks everything again: the days left can have changed since the preview
        return _mediator.Send(new CreateLeaveRequestCommand { UserId = request.UserId, CreateDto = createDto }, cancellationToken);
    }
}
