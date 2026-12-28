using GeneralWebApi.Application.Features.Benefits.Commands;
using GeneralWebApi.Application.Features.Benefits.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Benefits;
using MediatR;

namespace GeneralWebApi.Application.Features.Benefits.Handlers;

public class BenefitTypeHandlers :
    IRequestHandler<GetBenefitTypesQuery, List<BenefitTypeDto>>,
    IRequestHandler<CreateBenefitTypeCommand, List<BenefitTypeDto>>,
    IRequestHandler<UpdateBenefitTypeCommand, List<BenefitTypeDto>>,
    IRequestHandler<DeleteBenefitTypeCommand, List<BenefitTypeDto>>
{
    private readonly IBenefitService _service;

    public BenefitTypeHandlers(IBenefitService service)
    {
        _service = service;
    }

    public Task<List<BenefitTypeDto>> Handle(GetBenefitTypesQuery request, CancellationToken cancellationToken) =>
        _service.GetTypesAsync(cancellationToken);

    public Task<List<BenefitTypeDto>> Handle(CreateBenefitTypeCommand request, CancellationToken cancellationToken) =>
        _service.CreateTypeAsync(request.Type, cancellationToken);

    public Task<List<BenefitTypeDto>> Handle(UpdateBenefitTypeCommand request, CancellationToken cancellationToken) =>
        _service.UpdateTypeAsync(request.Id, request.Type, cancellationToken);

    public Task<List<BenefitTypeDto>> Handle(DeleteBenefitTypeCommand request, CancellationToken cancellationToken) =>
        _service.DeleteTypeAsync(request.Id, cancellationToken);
}

public class EmployeeBenefitHandlers :
    IRequestHandler<GetEmployeeBenefitsQuery, List<EmployeeBenefitDto>>,
    IRequestHandler<SaveEmployeeBenefitCommand, EmployeeBenefitDto>,
    IRequestHandler<GetBenefitBatchQuery, BenefitBatchPreviewDto>,
    IRequestHandler<SaveBenefitBatchCommand, BenefitBatchSavedDto>,
    IRequestHandler<DeleteEmployeeBenefitCommand>
{
    private readonly IBenefitService _service;

    public EmployeeBenefitHandlers(IBenefitService service)
    {
        _service = service;
    }

    public Task<List<EmployeeBenefitDto>> Handle(GetEmployeeBenefitsQuery request, CancellationToken cancellationToken) =>
        _service.GetByEmployeeAsync(request.EmployeeId, cancellationToken);

    public Task<EmployeeBenefitDto> Handle(SaveEmployeeBenefitCommand request, CancellationToken cancellationToken) =>
        _service.SaveAsync(request.Id, request.Benefit, request.NotForEmployeeId, cancellationToken);

    public Task<BenefitBatchPreviewDto> Handle(GetBenefitBatchQuery request, CancellationToken cancellationToken) =>
        _service.PreviewBatchAsync(request.BenefitTypeId, request.StartDate, request.EndDate, request.DepartmentId, request.ExceptEmployeeId, cancellationToken);

    public Task<BenefitBatchSavedDto> Handle(SaveBenefitBatchCommand request, CancellationToken cancellationToken) =>
        _service.SaveBatchAsync(request.Batch, request.NotForEmployeeId, cancellationToken);

    public Task Handle(DeleteEmployeeBenefitCommand request, CancellationToken cancellationToken) =>
        _service.DeleteAsync(request.Id, request.NotForEmployeeId, cancellationToken);
}
