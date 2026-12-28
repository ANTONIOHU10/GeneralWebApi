using GeneralWebApi.Application.Features.Settings.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Settings;
using MediatR;

namespace GeneralWebApi.Application.Features.Settings.Handlers;

public class UpdateCompanySettingsCommandHandler : IRequestHandler<UpdateCompanySettingsCommand, CompanySettingsDto>
{
    private readonly ICompanySettingsService _settingsService;

    public UpdateCompanySettingsCommandHandler(ICompanySettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public Task<CompanySettingsDto> Handle(UpdateCompanySettingsCommand request, CancellationToken cancellationToken) =>
        _settingsService.UpdateAsync(request.Settings, request.AuditLog, cancellationToken);
}
