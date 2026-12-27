using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public interface IPersonalDataExportRepository
{
    /// <summary>
    /// Everything stored about an employee, deleted rows included. Null if there is no such employee
    /// </summary>
    Task<PersonalDataExportDto?> GetAsync(int employeeId, CancellationToken cancellationToken = default);
}
