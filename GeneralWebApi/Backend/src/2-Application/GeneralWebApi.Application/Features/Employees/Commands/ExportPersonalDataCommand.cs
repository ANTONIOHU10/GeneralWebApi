using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Commands;

/// <summary>
/// Creates a ZIP with the personal data of an employee and writes to the audit log who asked for it
/// </summary>
public class ExportPersonalDataCommand : IRequest<Stream>
{
    public int EmployeeId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string RequestPath { get; set; } = string.Empty;
}
