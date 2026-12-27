using GeneralWebApi.Application.Features.Onboarding.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Handlers;

public class SearchChecklistsQueryHandler : IRequestHandler<SearchChecklistsQuery, PagedResult<ChecklistDto>>
{
    private readonly IChecklistService _checklistService;

    public SearchChecklistsQueryHandler(IChecklistService checklistService)
    {
        _checklistService = checklistService;
    }

    public Task<PagedResult<ChecklistDto>> Handle(SearchChecklistsQuery request, CancellationToken cancellationToken) =>
        _checklistService.SearchAsync(request.UserId, request.IsHr, request.SearchDto, cancellationToken);
}
