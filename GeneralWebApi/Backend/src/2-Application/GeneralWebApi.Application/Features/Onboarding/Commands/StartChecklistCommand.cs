using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Commands;

public class StartChecklistCommand : IRequest<ChecklistChangedDto>
{
    public StartChecklistDto StartDto { get; set; } = null!;
}
