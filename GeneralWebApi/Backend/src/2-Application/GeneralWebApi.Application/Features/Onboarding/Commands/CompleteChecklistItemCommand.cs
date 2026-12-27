using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Commands;

public class CompleteChecklistItemCommand : IRequest<ChecklistChangedDto>
{
    public int Id { get; set; }
    public int ItemId { get; set; }

    /// <summary>
    /// False to open it again
    /// </summary>
    public bool Done { get; set; }
    public int UserId { get; set; }
    public bool IsHr { get; set; }
}
