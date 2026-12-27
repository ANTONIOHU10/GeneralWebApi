using GeneralWebApi.Application.Features.SelfService.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Handlers;

public class RejectContactChangeCommandHandler : IRequestHandler<RejectContactChangeCommand, ContactChangeSavedDto>
{
    private readonly IContactChangeService _contactChangeService;

    public RejectContactChangeCommandHandler(IContactChangeService contactChangeService)
    {
        _contactChangeService = contactChangeService;
    }

    public Task<ContactChangeSavedDto> Handle(RejectContactChangeCommand request, CancellationToken cancellationToken) =>
        _contactChangeService.RejectAsync(request.Id, request.UserId, request.Reason, cancellationToken);
}
