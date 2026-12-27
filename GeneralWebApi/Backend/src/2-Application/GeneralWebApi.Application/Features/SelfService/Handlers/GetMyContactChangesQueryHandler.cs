using GeneralWebApi.Application.Features.SelfService.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Handlers;

public class GetMyContactChangesQueryHandler : IRequestHandler<GetMyContactChangesQuery, MyContactChangesDto>
{
    private readonly IContactChangeService _contactChangeService;

    public GetMyContactChangesQueryHandler(IContactChangeService contactChangeService)
    {
        _contactChangeService = contactChangeService;
    }

    public Task<MyContactChangesDto> Handle(GetMyContactChangesQuery request, CancellationToken cancellationToken) =>
        _contactChangeService.GetMineAsync(request.UserId, cancellationToken);
}
