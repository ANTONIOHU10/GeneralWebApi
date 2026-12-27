using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.DataRetention.Queries;

public class GetDataRetentionQuery : IRequest<PagedResult<DataRetentionRowDto>>
{
    public DataRetentionSearchDto SearchDto { get; set; } = new();
}
