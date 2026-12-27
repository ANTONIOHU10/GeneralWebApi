using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.DataRetention.Commands;

public class CleanUpPersonalDataCommand : IRequest<CleanUpResultDto>
{
    public int EmployeeId { get; set; }

    /// <summary>
    /// See <see cref="DataRetentionSteps"/>
    /// </summary>
    public string Step { get; set; } = string.Empty;

    /// <summary>
    /// Who confirmed it
    /// </summary>
    public AuditLog AuditLog { get; set; } = null!;
}
