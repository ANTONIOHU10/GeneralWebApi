using GeneralWebApi.Application.Features.Employees.Commands;
using GeneralWebApi.Application.Services;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Handlers;

public class ExportPersonalDataCommandHandler : IRequestHandler<ExportPersonalDataCommand, Stream>
{
    private readonly IPersonalDataExportService _exportService;
    private readonly IAuditService _auditService;

    public ExportPersonalDataCommandHandler(IPersonalDataExportService exportService, IAuditService auditService)
    {
        _exportService = exportService;
        _auditService = auditService;
    }

    public async Task<Stream> Handle(ExportPersonalDataCommand request, CancellationToken cancellationToken)
    {
        var archive = await _exportService.ExportAsync(request.EmployeeId, cancellationToken);
        try
        {
            // The audit middleware ignores GET. Nobody gets the data if this cannot be saved.
            await _auditService.LogSystemEventAsync(
                "ExportPersonalData", "Employees", request.EmployeeId.ToString(), "Employees",
                request.UserId, request.UserName, request.IpAddress, request.RequestPath,
                cancellationToken: cancellationToken);
            return archive;
        }
        catch
        {
            await archive.DisposeAsync();
            throw;
        }
    }
}
