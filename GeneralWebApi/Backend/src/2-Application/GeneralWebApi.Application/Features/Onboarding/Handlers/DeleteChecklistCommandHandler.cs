using GeneralWebApi.Application.Features.Onboarding.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Handlers;

public class DeleteChecklistCommandHandler : IRequestHandler<DeleteChecklistCommand, ChecklistChangedDto>
{
    private readonly IChecklistService _checklistService;

    public DeleteChecklistCommandHandler(IChecklistService checklistService)
    {
        _checklistService = checklistService;
    }

    public Task<ChecklistChangedDto> Handle(DeleteChecklistCommand request, CancellationToken cancellationToken) =>
        _checklistService.DeleteAsync(request.Id, cancellationToken);
}
