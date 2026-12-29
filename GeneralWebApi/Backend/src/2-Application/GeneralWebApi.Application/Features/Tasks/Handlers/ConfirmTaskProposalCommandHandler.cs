using GeneralWebApi.Application.Features.Tasks.Commands;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.DTOs.Task;
using MediatR;

namespace GeneralWebApi.Application.Features.Tasks.Handlers;

public class ConfirmTaskProposalCommandHandler : IRequestHandler<ConfirmTaskProposalCommand, TaskDto>
{
    private readonly IProposals<CreateTaskDto> _proposals;
    private readonly IMediator _mediator;

    public ConfirmTaskProposalCommandHandler(IProposals<CreateTaskDto> proposals, IMediator mediator)
    {
        _proposals = proposals;
        _mediator = mediator;
    }

    public Task<TaskDto> Handle(ConfirmTaskProposalCommand request, CancellationToken cancellationToken)
    {
        var createDto = _proposals.Take(request.ProposalId, request.UserId)
            ?? throw new InvalidOperationException("This proposal has expired or was used already. Look at your tasks before you ask again");
        return _mediator.Send(new CreateTaskCommand { CreateTaskDto = createDto }, cancellationToken);
    }
}
