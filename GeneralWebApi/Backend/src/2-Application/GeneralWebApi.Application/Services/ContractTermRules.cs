using System.Globalization;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Contract;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Limits of Italian law for fixed terms (D.Lgs. 81/2015, art. 19 and 21) and probation (D.Lgs. 104/2022, art. 7).
/// Errors are limits that no agreement can widen. The rest are warnings, because the collective agreement
/// can say otherwise.
/// </summary>
public static class ContractTermRules
{
    private const int MonthsWithoutReason = 12;
    private const int MaxMonths = 24;
    private const int MaxExtensions = 4;
    private const int MaxProbationMonths = 6;

    // Earlier contracts do not count for the 12 months without a reason (D.L. 48/2023, art. 24)
    private static readonly DateTime ReasonCountStart = new(2023, 5, 5);

    /// <summary>
    /// The law as it was known when this was written. An admin can change it: <see cref="Configuration.CompanySettings.OwnReasonsUntil"/>
    /// </summary>
    public static readonly DateOnly DefaultOwnReasonsUntil = new(2026, 12, 31);

    /// <summary>
    /// Every type with an end is a fixed term, except an internship, which is no employment,
    /// and an indefinite contract that was ended
    /// </summary>
    public static bool IsFixedTerm(Contract contract) => contract.EndDate != null && contract.ContractType is not ("Internship" or "Indefinite");

    /// <param name="contract">The contract as it is or would be saved</param>
    /// <param name="others">The other contracts of the employee</param>
    /// <param name="signedOn">When the terms were or would be agreed</param>
    /// <param name="ownReasonsUntil">Last day for a reason of their own</param>
    public static List<ContractTermIssue> Check(Contract contract, IEnumerable<Contract> others, DateTime signedOn, DateOnly ownReasonsUntil)
    {
        var issues = new List<ContractTermIssue>();
        void Add(string code, bool isError, params (string Name, object Value)[] values) =>
            issues.Add(new(code, isError, values.ToDictionary(v => v.Name, v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)!)));

        if (!IsFixedTerm(contract))
        {
            if (InMonths(contract) > MaxProbationMonths)
                Add("probationTooLong", true, ("max", MaxProbationMonths), ("unit", ContractProbationUnits.Months));
            return issues;
        }

        // A contract that waits for approval may never start
        var earlier = others
            .Where(c => c.Id != contract.Id && c.Status != "Pending" && c.StartDate < contract.StartDate && IsFixedTerm(c))
            .OrderBy(c => c.EndDate)
            .ToList();
        var sameLevel = earlier.Where(c => IsSameLevel(c, contract)).ToList();

        var maxDays = MaxProbationDays(contract.StartDate, contract.EndDate!.Value);
        if (contract.ProbationUnit == ContractProbationUnits.Months ? contract.ProbationLength * 30 > maxDays : contract.ProbationLength > maxDays)
            Add("probationTooLong", true, ("max", maxDays), ("unit", ContractProbationUnits.Days));
        else if (contract.ProbationLength > 0 && sameLevel.Count > 0)
            Add("probationRepeated", false);

        var extensions = contract.ExtensionCount
            + sameLevel.Where(c => c.EndDate >= contract.EndDate.Value.AddMonths(-MaxMonths)).Sum(c => c.ExtensionCount);
        if (extensions > MaxExtensions)
            Add("tooManyExtensions", true, ("count", extensions), ("max", MaxExtensions));

        if (contract.IsSeasonal) return issues;

        if (contract.FixedTermReason == null
            && LastsLongerThan(MonthsWithoutReason, sameLevel.Where(c => c.StartDate >= ReasonCountStart && !c.IsSeasonal).Append(contract)))
            Add("reasonMissing", true, ("max", MonthsWithoutReason));
        if (contract.FixedTermReason == FixedTermReasons.OwnNeeds && DateOnly.FromDateTime(signedOn) > ownReasonsUntil)
            Add("ownNeedsExpired", false, ("date", ownReasonsUntil.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

        if (LastsLongerThan(MaxMonths, sameLevel.Where(c => !c.IsSeasonal).Append(contract)))
            Add("tooLong", false, ("max", MaxMonths));

        // The pause does not depend on the level
        if (earlier.LastOrDefault() is { } last)
        {
            var pause = last.StartDate.AddMonths(6) > last.EndDate!.Value.Date ? 10 : 20;
            if ((contract.StartDate.Date - last.EndDate.Value.Date).Days <= pause)
                Add("pauseTooShort", false, ("days", pause), ("date", last.EndDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }
        return issues;
    }

    /// <summary>
    /// One day of work for every 15 days of the contract: from 2 to 15 up to 6 months, up to 30 below 12 months
    /// </summary>
    public static int MaxProbationDays(DateTime start, DateTime end)
    {
        var after = end.Date.AddDays(1);
        var days = Math.Max(2, (after - start.Date).Days / 15);
        if (after <= start.Date.AddMonths(6)) return Math.Min(days, 15);
        return after < start.Date.AddMonths(12) ? Math.Min(days, 30) : days;
    }

    private static decimal InMonths(Contract contract) =>
        contract.ProbationUnit == ContractProbationUnits.Months ? contract.ProbationLength ?? 0 : (contract.ProbationLength ?? 0) / 30m;

    /// <summary>When the level is not known, the stricter answer</summary>
    private static bool IsSameLevel(Contract one, Contract other) =>
        string.IsNullOrWhiteSpace(one.JobLevel) || string.IsNullOrWhiteSpace(other.JobLevel)
        || string.Equals(one.JobLevel.Trim(), other.JobLevel.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whole months of every period, and the days that are left as 30 for a month</summary>
    private static bool LastsLongerThan(int limit, IEnumerable<Contract> contracts)
    {
        int months = 0, days = 0;
        DateTime? counted = null; // Days in more than one contract count once
        foreach (var contract in contracts.OrderBy(c => c.StartDate))
        {
            var start = counted > contract.StartDate.Date ? counted.Value : contract.StartDate.Date;
            var after = contract.EndDate!.Value.Date.AddDays(1);
            if (after <= start) continue;
            var whole = (after.Year - start.Year) * 12 + after.Month - start.Month;
            if (start.AddMonths(whole) > after) whole--;
            months += whole;
            days += (after - start.AddMonths(whole)).Days;
            counted = after;
        }
        return months + days / 30m > limit;
    }
}
