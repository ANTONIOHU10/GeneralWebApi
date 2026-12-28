using GeneralWebApi.DTOs.Benefits;
using MediatR;

namespace GeneralWebApi.Application.Features.Benefits.Queries;

public record GetBenefitTypesQuery : IRequest<List<BenefitTypeDto>>;

/// <param name="ExceptEmployeeId">The employee who may not be changed</param>
public record GetBenefitBatchQuery(int BenefitTypeId, DateOnly StartDate, DateOnly? EndDate, int? DepartmentId, int? ExceptEmployeeId)
    : IRequest<BenefitBatchPreviewDto>;

public record GetEmployeeBenefitsQuery(int EmployeeId) : IRequest<List<EmployeeBenefitDto>>;
