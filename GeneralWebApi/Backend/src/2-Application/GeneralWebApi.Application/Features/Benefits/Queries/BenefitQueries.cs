using GeneralWebApi.DTOs.Benefits;
using MediatR;

namespace GeneralWebApi.Application.Features.Benefits.Queries;

public record GetBenefitTypesQuery : IRequest<List<BenefitTypeDto>>;

public record GetEmployeeBenefitsQuery(int EmployeeId) : IRequest<List<EmployeeBenefitDto>>;
