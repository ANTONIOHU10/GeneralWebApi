using FluentValidation;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Contract;

namespace GeneralWebApi.Application.Features.Contracts.Validators;

/// <summary>
/// Format of the Italian terms, the same for new and changed contracts. The limits of the law are in ContractTermRules.
/// </summary>
public class ContractTermsValidator : AbstractValidator<IContractTerms>
{
    public ContractTermsValidator()
    {
        RuleFor(x => x.CollectiveAgreement)
            .MaximumLength(200).WithMessage("Collective agreement cannot exceed 200 characters");

        RuleFor(x => x.JobLevel)
            .MaximumLength(20).WithMessage("Level cannot exceed 20 characters");

        RuleFor(x => x.ProbationLength)
            .InclusiveBetween(1, 365).WithMessage("Probation must be between 1 and 365");

        RuleFor(x => x.ProbationUnit)
            .Must(unit => ContractProbationUnits.All.Contains(unit)).WithMessage("Probation must be in days or months")
            .When(x => x.ProbationLength != null);

        RuleFor(x => x.FixedTermReason)
            .Must(reason => reason == null || FixedTermReasons.All.Contains(reason)).WithMessage("Invalid reason of the fixed term");

        RuleFor(x => x.FixedTermReasonDetails)
            .MaximumLength(500).WithMessage("Details of the reason cannot exceed 500 characters")
            .NotEmpty().When(x => x.FixedTermReason != null, ApplyConditionTo.CurrentValidator).WithMessage("Describe the reason of the fixed term");
    }
}
