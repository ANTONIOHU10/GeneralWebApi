using GeneralWebApi.Application.Features.Settings.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Settings;
using MediatR;

namespace GeneralWebApi.Application.Features.Settings.Handlers;

public class GetCompanySettingsQueryHandler : IRequestHandler<GetCompanySettingsQuery, CompanySettingsDto>
{
    private readonly ICompanySettingsService _settingsService;

    public GetCompanySettingsQueryHandler(ICompanySettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public Task<CompanySettingsDto> Handle(GetCompanySettingsQuery request, CancellationToken cancellationToken) =>
        _settingsService.GetForEditAsync(cancellationToken);
}
