using GeneralWebApi.Application.Features.Onboarding.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Handlers;

public class AddChecklistItemCommandHandler : IRequestHandler<AddChecklistItemCommand, ChecklistChangedDto>
{
    private readonly IChecklistService _checklistService;

    public AddChecklistItemCommandHandler(IChecklistService checklistService)
    {
        _checklistService = checklistService;
    }

    public Task<ChecklistChangedDto> Handle(AddChecklistItemCommand request, CancellationToken cancellationToken) =>
        _checklistService.AddItemAsync(request.Id, request.ItemDto, cancellationToken);
}
