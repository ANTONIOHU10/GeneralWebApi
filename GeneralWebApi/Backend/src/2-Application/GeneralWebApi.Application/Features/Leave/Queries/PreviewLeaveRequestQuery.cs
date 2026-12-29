using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Queries;

/// <summary>Checks a request without saving it. Null when the account is not linked to an employee.</summary>
public class PreviewLeaveRequestQuery : IRequest<LeavePreviewDto?>
{
    public int UserId { get; set; }
    public CreateLeaveRequestDto CreateDto { get; set; } = null!;
}
