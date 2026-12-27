using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class SearchLeaveQueryHandler : IRequestHandler<SearchLeaveQuery, PagedResult<LeaveSearchRowDto>>
{
    private readonly ILeaveService _leaveService;

    public SearchLeaveQueryHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<PagedResult<LeaveSearchRowDto>> Handle(SearchLeaveQuery request, CancellationToken cancellationToken)
    {
        return await _leaveService.SearchAsync(request.UserId, request.IsAdmin, request.SearchDto, cancellationToken);
    }
}
