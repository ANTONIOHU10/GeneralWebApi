using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Commands;

public class DeleteChecklistItemCommand : IRequest<ChecklistChangedDto>
{
    public int Id { get; set; }
    public int ItemId { get; set; }
}
