using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Settings;
using MediatR;

namespace GeneralWebApi.Application.Features.Settings.Commands;

public class UpdateCompanySettingsCommand : IRequest<CompanySettingsDto>
{
    public CompanySettingsDto Settings { get; set; } = null!;

    /// <summary>
    /// Who changes them
    /// </summary>
    public AuditLog AuditLog { get; set; } = null!;
}
