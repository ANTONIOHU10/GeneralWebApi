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

    /// <summary>
    /// The employees of a department, or all, who are employed in the month, with an estimated number of pieces
    /// </summary>
    Task<BenefitBatchPreviewDto> PreviewBatchAsync(
        int benefitTypeId, DateOnly startDate, DateOnly? endDate, int? departmentId, int? exceptEmployeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives a benefit to many employees: all of them or, after an error, nobody
    /// </summary>
    Task<BenefitBatchSavedDto> SaveBatchAsync(SaveBenefitBatchDto dto, int? notForEmployeeId, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, int? notForEmployeeId, CancellationToken cancellationToken = default);
}
