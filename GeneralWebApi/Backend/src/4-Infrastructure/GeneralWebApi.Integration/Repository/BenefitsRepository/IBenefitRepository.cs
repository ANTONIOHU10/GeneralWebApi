using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.DTOs.Benefits;

namespace GeneralWebApi.Integration.Repository.BenefitsRepository;

public interface IBenefitRepository
{
    Task<List<BenefitTypeDto>> GetTypesAsync(CancellationToken cancellationToken = default);
    Task<BenefitType?> FindTypeAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> IsTypeUsedAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Latest first</summary>
    Task<List<EmployeeBenefitDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeBenefit?> FindAsync(int id, CancellationToken cancellationToken = default);
    Task<Employee?> FindEmployeeAsync(int id, CancellationToken cancellationToken = default);

    void Add(BenefitType type);
    void Add(EmployeeBenefit benefit);

    /// <returns>False if another type has this name</returns>
    Task<bool> TrySaveTypeAsync(CancellationToken cancellationToken = default);

    /// <returns>False if someone else has changed it since the given version</returns>
    Task<bool> TrySaveAsync(EmployeeBenefit benefit, int version, CancellationToken cancellationToken = default);
}
