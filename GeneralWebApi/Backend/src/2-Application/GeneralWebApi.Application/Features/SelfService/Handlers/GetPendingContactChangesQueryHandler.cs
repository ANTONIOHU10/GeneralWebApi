using GeneralWebApi.Application.Features.SelfService.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Handlers;

public class GetPendingContactChangesQueryHandler : IRequestHandler<GetPendingContactChangesQuery, List<PendingContactChangeDto>>
{
    private readonly IContactChangeService _contactChangeService;

    public GetPendingContactChangesQueryHandler(IContactChangeService contactChangeService)
    {
        _contactChangeService = contactChangeService;
    }

    public Task<List<PendingContactChangeDto>> Handle(GetPendingContactChangesQuery request, CancellationToken cancellationToken) =>
        _contactChangeService.GetPendingAsync(request.UserId, cancellationToken);
}
