using GeneralWebApi.Application.Features.Onboarding.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Handlers;

public class CompleteChecklistItemCommandHandler : IRequestHandler<CompleteChecklistItemCommand, ChecklistChangedDto>
{
    private readonly IChecklistService _checklistService;

    public CompleteChecklistItemCommandHandler(IChecklistService checklistService)
    {
        _checklistService = checklistService;
    }

    public Task<ChecklistChangedDto> Handle(CompleteChecklistItemCommand request, CancellationToken cancellationToken) =>
        _checklistService.SetDoneAsync(request.Id, request.ItemId, request.Done, request.UserId, request.IsHr, cancellationToken);
}
