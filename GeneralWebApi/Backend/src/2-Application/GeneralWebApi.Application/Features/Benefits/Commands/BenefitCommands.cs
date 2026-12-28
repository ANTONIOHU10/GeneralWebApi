using GeneralWebApi.DTOs.Benefits;
using MediatR;

namespace GeneralWebApi.Application.Features.Benefits.Commands;

// The commands for the types return all of them

public record CreateBenefitTypeCommand(CreateBenefitTypeDto Type) : IRequest<List<BenefitTypeDto>>;

public record UpdateBenefitTypeCommand(int Id, UpdateBenefitTypeDto Type) : IRequest<List<BenefitTypeDto>>;

public record DeleteBenefitTypeCommand(int Id) : IRequest<List<BenefitTypeDto>>;

/// <param name="Id">Null for a new one</param>
/// <param name="NotForEmployeeId">The employee who may not be changed</param>
public record SaveEmployeeBenefitCommand(int? Id, SaveEmployeeBenefitDto Benefit, int? NotForEmployeeId) : IRequest<EmployeeBenefitDto>;

/// <param name="NotForEmployeeId">The employee who may not be changed</param>
public record SaveBenefitBatchCommand(SaveBenefitBatchDto Batch, int? NotForEmployeeId) : IRequest<BenefitBatchSavedDto>;

public record DeleteEmployeeBenefitCommand(int Id, int? NotForEmployeeId) : IRequest;
