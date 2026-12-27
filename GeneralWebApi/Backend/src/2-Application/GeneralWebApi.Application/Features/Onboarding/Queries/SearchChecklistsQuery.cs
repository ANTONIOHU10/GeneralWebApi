using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Queries;

public class SearchChecklistsQuery : IRequest<PagedResult<ChecklistDto>>
{
    public int UserId { get; set; }
    public bool IsHr { get; set; }
    public ChecklistSearchDto SearchDto { get; set; } = new();
}
