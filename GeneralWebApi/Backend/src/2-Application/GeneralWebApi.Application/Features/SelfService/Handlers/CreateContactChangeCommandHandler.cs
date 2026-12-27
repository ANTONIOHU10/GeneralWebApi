using GeneralWebApi.Application.Features.SelfService.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Handlers;

public class CreateContactChangeCommandHandler : IRequestHandler<CreateContactChangeCommand, ContactChangeSavedDto>
{
    private readonly IContactChangeService _contactChangeService;

    public CreateContactChangeCommandHandler(IContactChangeService contactChangeService)
    {
        _contactChangeService = contactChangeService;
    }

    public Task<ContactChangeSavedDto> Handle(CreateContactChangeCommand request, CancellationToken cancellationToken) =>
        _contactChangeService.CreateAsync(request.UserId, request.Wanted, cancellationToken);
}
