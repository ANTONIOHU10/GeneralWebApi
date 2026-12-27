using GeneralWebApi.Application.Features.SelfService.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Handlers;

public class ApproveContactChangeCommandHandler : IRequestHandler<ApproveContactChangeCommand, ContactChangeSavedDto>
{
    private readonly IContactChangeService _contactChangeService;

    public ApproveContactChangeCommandHandler(IContactChangeService contactChangeService)
    {
        _contactChangeService = contactChangeService;
    }

    public Task<ContactChangeSavedDto> Handle(ApproveContactChangeCommand request, CancellationToken cancellationToken) =>
        _contactChangeService.ApproveAsync(request.Id, request.UserId, cancellationToken);
}
