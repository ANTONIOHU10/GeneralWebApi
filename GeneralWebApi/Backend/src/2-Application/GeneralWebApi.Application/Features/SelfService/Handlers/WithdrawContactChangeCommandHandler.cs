using GeneralWebApi.Application.Features.SelfService.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Handlers;

public class WithdrawContactChangeCommandHandler : IRequestHandler<WithdrawContactChangeCommand, ContactChangeSavedDto>
{
    private readonly IContactChangeService _contactChangeService;

    public WithdrawContactChangeCommandHandler(IContactChangeService contactChangeService)
    {
        _contactChangeService = contactChangeService;
    }

    public Task<ContactChangeSavedDto> Handle(WithdrawContactChangeCommand request, CancellationToken cancellationToken) =>
        _contactChangeService.WithdrawAsync(request.Id, request.UserId, cancellationToken);
}
