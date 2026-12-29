using GeneralWebApi.DTOs.Task;
using MediatR;

namespace GeneralWebApi.Application.Features.Tasks.Commands;

/// <summary>Creates the task that the assistant has prepared</summary>
public class ConfirmTaskProposalCommand : IRequest<TaskDto>
{
    public string ProposalId { get; set; } = string.Empty;
    public int UserId { get; set; }
}
