using GeneralWebApi.Application.Features.Budgets.Commands;
using GeneralWebApi.Application.Features.Budgets.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Budgets;
using MediatR;

namespace GeneralWebApi.Application.Features.Budgets.Handlers;

public class BudgetHandlers : IRequestHandler<GetBudgetQuery, BudgetDto>, IRequestHandler<SaveBudgetCommand, BudgetSavedDto>
{
    private readonly IBudgetService _service;

    public BudgetHandlers(IBudgetService service)
    {
        _service = service;
    }

    public Task<BudgetDto> Handle(GetBudgetQuery request, CancellationToken cancellationToken) =>
        _service.GetAsync(request.Year, cancellationToken);

    public Task<BudgetSavedDto> Handle(SaveBudgetCommand request, CancellationToken cancellationToken) =>
        _service.SaveAsync(request.Year, request.Budget, cancellationToken);
}
