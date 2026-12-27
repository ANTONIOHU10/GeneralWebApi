using GeneralWebApi.Application.Features.Onboarding.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Handlers;

public class DeleteChecklistItemCommandHandler : IRequestHandler<DeleteChecklistItemCommand, ChecklistChangedDto>
{
    private readonly IChecklistService _checklistService;

    public DeleteChecklistItemCommandHandler(IChecklistService checklistService)
    {
        _checklistService = checklistService;
    }

    public Task<ChecklistChangedDto> Handle(DeleteChecklistItemCommand request, CancellationToken cancellationToken) =>
        _checklistService.DeleteItemAsync(request.Id, request.ItemId, cancellationToken);
}
