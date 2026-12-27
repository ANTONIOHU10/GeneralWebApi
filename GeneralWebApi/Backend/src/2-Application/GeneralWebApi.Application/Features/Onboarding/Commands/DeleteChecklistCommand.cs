using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Commands;

public class DeleteChecklistCommand : IRequest<ChecklistChangedDto>
{
    public int Id { get; set; }
}
