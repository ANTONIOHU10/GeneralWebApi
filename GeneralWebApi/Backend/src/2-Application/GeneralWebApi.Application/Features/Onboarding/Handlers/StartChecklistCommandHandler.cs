using GeneralWebApi.Application.Features.Onboarding.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Handlers;

public class StartChecklistCommandHandler : IRequestHandler<StartChecklistCommand, ChecklistChangedDto>
{
    private readonly IChecklistService _checklistService;

    public StartChecklistCommandHandler(IChecklistService checklistService)
    {
        _checklistService = checklistService;
    }

    public Task<ChecklistChangedDto> Handle(StartChecklistCommand request, CancellationToken cancellationToken) =>
        _checklistService.StartAsync(request.StartDto, cancellationToken);
}
