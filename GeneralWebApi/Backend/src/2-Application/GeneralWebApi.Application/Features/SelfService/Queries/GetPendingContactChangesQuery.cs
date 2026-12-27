using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Queries;

public class GetPendingContactChangesQuery : IRequest<List<PendingContactChangeDto>>
{
    public int UserId { get; set; }
}
