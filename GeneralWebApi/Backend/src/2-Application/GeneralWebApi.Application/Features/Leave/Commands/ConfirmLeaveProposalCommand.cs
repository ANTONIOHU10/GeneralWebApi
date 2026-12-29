using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Commands;

/// <summary>Requests the leave that the assistant has prepared</summary>
public class ConfirmLeaveProposalCommand : IRequest<LeaveRequestDto>
{
    public string ProposalId { get; set; } = string.Empty;
    public int UserId { get; set; }
}
