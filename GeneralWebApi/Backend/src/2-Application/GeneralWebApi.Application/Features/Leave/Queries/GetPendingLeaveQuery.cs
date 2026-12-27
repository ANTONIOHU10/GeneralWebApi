using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Queries;

public class GetPendingLeaveQuery : IRequest<List<LeaveRequestDto>>
{
    public int UserId { get; set; }
    public bool IsAdmin { get; set; }
}
