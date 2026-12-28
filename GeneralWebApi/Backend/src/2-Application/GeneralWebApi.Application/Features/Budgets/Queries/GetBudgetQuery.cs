using GeneralWebApi.DTOs.Budgets;
using MediatR;

namespace GeneralWebApi.Application.Features.Budgets.Queries;

public record GetBudgetQuery(int Year) : IRequest<BudgetDto>;
