using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Queries;

public class SearchLeaveQuery : IRequest<PagedResult<LeaveSearchRowDto>>
{
    public int UserId { get; set; }
    public bool IsAdmin { get; set; }
    public LeaveSearchDto SearchDto { get; set; } = null!;
}
