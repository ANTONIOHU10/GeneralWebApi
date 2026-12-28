using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Queries;

public class GetUpcomingLeaveQuery : IRequest<PagedResult<LeaveRequestDto>>
{
    public int UserId { get; set; }
    public bool IsAdmin { get; set; }
    public LeaveListDto ListDto { get; set; } = null!;
}
