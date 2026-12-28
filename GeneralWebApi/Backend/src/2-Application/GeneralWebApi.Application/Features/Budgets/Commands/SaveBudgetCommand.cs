using GeneralWebApi.DTOs.Budgets;
using MediatR;

namespace GeneralWebApi.Application.Features.Budgets.Commands;

public record SaveBudgetCommand(int Year, SaveBudgetDto Budget) : IRequest<BudgetSavedDto>;
