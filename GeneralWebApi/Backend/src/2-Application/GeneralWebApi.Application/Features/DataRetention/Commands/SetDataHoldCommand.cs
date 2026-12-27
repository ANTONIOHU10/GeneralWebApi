using MediatR;

namespace GeneralWebApi.Application.Features.DataRetention.Commands;

public class SetDataHoldCommand : IRequest<Unit>
{
    public int EmployeeId { get; set; }

    /// <summary>
    /// Null or empty to end the hold
    /// </summary>
    public string? Reason { get; set; }
}
