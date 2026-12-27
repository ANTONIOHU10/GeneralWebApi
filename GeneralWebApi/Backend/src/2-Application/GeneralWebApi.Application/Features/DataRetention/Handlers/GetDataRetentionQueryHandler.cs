using GeneralWebApi.Application.Features.DataRetention.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.DataRetention.Handlers;

public class GetDataRetentionQueryHandler : IRequestHandler<GetDataRetentionQuery, PagedResult<DataRetentionRowDto>>
{
    private readonly IDataRetentionService _retentionService;

    public GetDataRetentionQueryHandler(IDataRetentionService retentionService)
    {
        _retentionService = retentionService;
    }

    public Task<PagedResult<DataRetentionRowDto>> Handle(GetDataRetentionQuery request, CancellationToken cancellationToken) =>
        _retentionService.GetDueAsync(request.SearchDto, cancellationToken);
}
