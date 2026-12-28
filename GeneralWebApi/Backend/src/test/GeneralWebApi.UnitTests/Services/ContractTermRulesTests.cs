using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Documents;

namespace GeneralWebApi.UnitTests.Services;

public sealed class ContractTermRulesTests
{
    private static readonly DateTime SignedOn = new(2026, 1, 1);

    [Theory]
    [InlineData("2026-01-01", "2026-12-31", null, "")]
    [InlineData("2026-01-31", "2027-01-30", null, "")]
    [InlineData("2026-01-01", "2027-01-01", null, "reasonMissing")]
    [InlineData("2026-01-01", "2027-01-01", "Replacement", "")]
    [InlineData("2026-01-01", "2027-12-31", "OwnNeeds", "")]
    [InlineData("2026-01-01", "2028-01-01", "CollectiveAgreement", "tooLong")]
    public void OneContract(string start, string end, string? reason, string expected) =>
        Codes(New(start, end, c => c.FixedTermReason = reason)).Should().Be(expected);

    [Theory] // After one from 1 January to 30 June 2025, level 4
    [InlineData("2025-07-11", "2026-01-10", "4", "")]
    [InlineData("2025-07-10", "2026-01-09", "4", "pauseTooShort")]
    [InlineData("2025-09-01", "2026-03-01", "4", "reasonMissing")]
    [InlineData("2025-09-01", "2026-03-01", " 4 ", "reasonMissing")]
    [InlineData("2025-09-01", "2026-03-01", null, "reasonMissing")] // The level is not known
    [InlineData("2025-09-01", "2026-03-01", "3", "")]
    [InlineData("2025-07-01", "2026-03-01", "3", "pauseTooShort")]
    [InlineData("2025-04-01", "2025-12-31", "4", "pauseTooShort")] // The same days count once
    public void SecondContract(string start, string end, string? level, string expected) =>
        Codes(New(start, end, c => c.JobLevel = level), New("2025-01-01", "2025-06-30", c => c.JobLevel = "4")).Should().Be(expected);

    [Theory] // After one from 1 January to 31 August 2025: more than 6 months
    [InlineData("2025-09-20", "pauseTooShort")]
    [InlineData("2025-09-21", "")]
    public void Pause_IsLongerAfterALongContract(string start, string expected) =>
        Codes(New(start, "2025-12-31"), New("2025-01-01", "2025-08-31")).Should().Be(expected);

    [Fact]
    public void Together_NotMoreThan24Months() =>
        Codes(New("2026-01-01", "2026-12-31", c => c.FixedTermReason = "Replacement"), New("2024-06-01", "2025-08-31"))
            .Should().Be("tooLong");

    [Fact]
    public void WhatDoesNotCount()
    {
        var contract = New("2026-01-01", "2026-12-31");
        Codes(contract, New("2025-01-01", "2025-12-31", c => c.Status = "Pending"), New("2026-02-01", "2026-12-31"),
            New("2024-01-01", "2024-12-31", c => c.IsSeasonal = true), New("2022-01-01", "2022-12-31"),
            New("2021-01-01", null), New("2021-01-01", "2025-12-31", c => c.ContractType = "Internship")).Should().BeEmpty();
        Codes(New("2026-01-01", "2028-12-31", c => c.IsSeasonal = true), New("2025-01-01", "2025-12-31")).Should().BeEmpty();
        Codes(New("2026-01-01", "2028-12-31", c => c.ContractType = "Internship")).Should().BeEmpty();
        Codes(New("2026-01-01", null), New("2025-01-01", "2025-12-31")).Should().BeEmpty();
        // Dismissed or resigned
        Codes(contract, New("2024-01-01", "2025-06-30", c => c.ContractType = "Indefinite")).Should().BeEmpty();
        Codes(New("2024-01-01", "2026-06-30", c => c.ContractType = "Indefinite")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(4, 0, "")]
    [InlineData(5, 0, "tooManyExtensions")]
    [InlineData(2, 3, "tooManyExtensions")]
    public void Extensions_AreCountedTogether(int here, int before, string expected) =>
        Codes(New("2026-01-01", "2026-06-30", c => c.ExtensionCount = here), New("2025-03-01", "2025-06-30", c => c.ExtensionCount = before))
            .Should().Be(expected);

    [Theory]
    [InlineData("2026-12-31", "")]
    [InlineData("2027-01-01", "ownNeedsExpired")]
    public void OwnReason_IsPossibleUntilTheEndOf2026(string signedOn, string expected) =>
        Codes(New("2026-06-01", "2027-10-31", c => c.FixedTermReason = "OwnNeeds"), DateTime.Parse(signedOn)).Should().Be(expected);

    [Theory]
    [InlineData("2026-01-01", "2026-01-15", 2)] // Never less than 2
    [InlineData("2026-01-01", "2026-02-28", 3)] // 59 days
    [InlineData("2026-01-01", "2026-06-30", 12)] // 181 days
    [InlineData("2026-01-01", "2026-11-30", 22)]
    [InlineData("2026-01-01", "2026-12-31", 24)]
    [InlineData("2026-01-01", "2027-12-31", 48)]
    public void Probation_DependsOnTheLength(string start, string end, int max)
    {
        ContractTermRules.MaxProbationDays(DateTime.Parse(start), DateTime.Parse(end)).Should().Be(max);
        Contract Probation(int days) => New(start, end, c => (c.ProbationLength, c.ProbationUnit, c.FixedTermReason) = (days, "Days", "Replacement"));
        Codes(Probation(max)).Should().BeEmpty();
        Codes(Probation(max + 1)).Should().Be("probationTooLong");
    }

    [Theory]
    [InlineData(6, "Months", null, "")]
    [InlineData(7, "Months", null, "probationTooLong")]
    [InlineData(180, "Days", null, "")]
    [InlineData(181, "Days", null, "probationTooLong")]
    [InlineData(1, "Months", "2026-12-31", "probationTooLong")]
    public void Probation_InMonths(int length, string unit, string? end, string expected) =>
        Codes(New("2026-01-01", end, c => (c.ProbationLength, c.ProbationUnit) = (length, unit))).Should().Be(expected);

    [Fact]
    public void Probation_NotAgainForTheSameJob() =>
        Codes(New("2026-01-01", "2026-06-30", c => (c.ProbationLength, c.ProbationUnit) = (5, "Days")), New("2025-01-01", "2025-06-30"))
            .Should().Be("probationRepeated");

    private static string Codes(Contract contract, params Contract[] others) => Codes(contract, SignedOn, others);

    private static string Codes(Contract contract, DateTime signedOn, params Contract[] others) =>
        string.Join(",", ContractTermRules.Check(contract, others.Append(contract), signedOn, ContractTermRules.DefaultOwnReasonsUntil).Select(i => i.Code));

    private static int _id;

    private static Contract New(string start, string? end, Action<Contract>? change = null)
    {
        var contract = new Contract { Id = Interlocked.Increment(ref _id), ContractType = "Fixed", StartDate = DateTime.Parse(start), EndDate = end == null ? null : DateTime.Parse(end) };
        change?.Invoke(contract);
        return contract;
    }
}
