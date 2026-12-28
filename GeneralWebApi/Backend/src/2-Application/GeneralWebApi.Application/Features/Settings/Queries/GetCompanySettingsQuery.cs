using GeneralWebApi.DTOs.Settings;
using MediatR;

namespace GeneralWebApi.Application.Features.Settings.Queries;

public class GetCompanySettingsQuery : IRequest<CompanySettingsDto>
{
}
