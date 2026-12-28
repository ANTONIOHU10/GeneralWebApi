using GeneralWebApi.DTOs.Benefits;

namespace GeneralWebApi.Application.Services;

public interface IBenefitService
{
    Task<List<BenefitTypeDto>> GetTypesAsync(CancellationToken cancellationToken = default);
    Task<List<BenefitTypeDto>> CreateTypeAsync(CreateBenefitTypeDto dto, CancellationToken cancellationToken = default);
    Task<List<BenefitTypeDto>> UpdateTypeAsync(int id, UpdateBenefitTypeDto dto, CancellationToken cancellationToken = default);
    Task<List<BenefitTypeDto>> DeleteTypeAsync(int id, CancellationToken cancellationToken = default);

    Task<List<EmployeeBenefitDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default);

    /// <param name="id">Null for a new one</param>
    /// <param name="notForEmployeeId">The employee who may not be changed: a manager does not decide on the own pay</param>
    Task<EmployeeBenefitDto> SaveAsync(int? id, SaveEmployeeBenefitDto dto, int? notForEmployeeId, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, int? notForEmployeeId, CancellationToken cancellationToken = default);
}
