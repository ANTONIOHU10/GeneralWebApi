using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.DTOs.Benefits;

namespace GeneralWebApi.Integration.Repository.BenefitsRepository;

/// <summary>
/// When a benefit of a type is given. A monthly one lasts from the start until the end, the others count for the month of the start
/// </summary>
public record BenefitPeriod(int TypeId, string Kind, DateOnly Start, DateOnly? End)
{
    public DateOnly FirstDayOfMonth => Start.AddDays(1 - Start.Day);
    public DateOnly LastDayOfMonth => FirstDayOfMonth.AddMonths(1).AddDays(-1);
}

public record BenefitCandidate(
    int EmployeeId, string EmployeeName, string? DepartmentName, string EmploymentType, string? Currency,
    DateTime HireDate, DateTime? TerminationDate, bool AlreadyGiven);

public record LeavePeriod(int EmployeeId, DateOnly StartDate, DateOnly EndDate);

public interface IBenefitRepository
{
    Task<List<BenefitTypeDto>> GetTypesAsync(CancellationToken cancellationToken = default);
    Task<BenefitType?> FindTypeAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> IsTypeUsedAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Latest first</summary>
    Task<List<EmployeeBenefitDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeBenefit?> FindAsync(int id, CancellationToken cancellationToken = default);
    Task<Employee?> FindEmployeeAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Who is employed on at least one day of the month of the start, by name
    /// </summary>
    /// <param name="departmentId">Only those directly in it; null for all</param>
    /// <param name="employeeIds">Only these; null for all</param>
    Task<List<BenefitCandidate>> GetCandidatesAsync(
        BenefitPeriod period, int max, int? departmentId, List<int>? employeeIds, CancellationToken cancellationToken = default);
    Task<List<LeavePeriod>> GetApprovedLeaveAsync(List<int> employeeIds, DateOnly from, DateOnly until, CancellationToken cancellationToken = default);
    Task<decimal?> GetLastAmountAsync(int typeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves all or nothing. Two at the same moment for the same type wait for each other
    /// </summary>
    /// <param name="expected">Employees who may have the benefit already</param>
    /// <returns>False if another employee has it already</returns>
    Task<bool> TrySaveBatchAsync(
        BenefitPeriod period, List<EmployeeBenefit> benefits, HashSet<int> expected, CancellationToken cancellationToken = default);

    void Add(BenefitType type);
    void Add(EmployeeBenefit benefit);

    /// <returns>False if another type has this name</returns>
    Task<bool> TrySaveTypeAsync(CancellationToken cancellationToken = default);

    /// <returns>False if someone else has changed it since the given version</returns>
    Task<bool> TrySaveAsync(EmployeeBenefit benefit, int version, CancellationToken cancellationToken = default);
}
