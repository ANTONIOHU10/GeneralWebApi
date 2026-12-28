using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

/// <summary>
/// Only an approval or an admin makes a contract active
/// </summary>
public sealed class ContractRulesTests
{
    private readonly Mock<IContractRepository> _contracts = new();
    private readonly Mock<IContractApprovalRepository> _approvals = new();
    private readonly ContractService _sut;

    public ContractRulesTests()
    {
        _contracts.Setup(r => r.UpdateAsync(It.IsAny<Contract>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Contract c, CancellationToken _) => c);
        _contracts.Setup(r => r.GetForComparisonAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var mapper = new MapperConfiguration(c => c.AddProfile<ContractMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _sut = new ContractService(_contracts.Object, _approvals.Object,
            Mock.Of<ICompanySettingsService>(s => s.GetAsync(It.IsAny<CancellationToken>()) == System.Threading.Tasks.Task.FromResult(new CompanySettings())),
            NullLogger<ContractService>.Instance, mapper);
    }

    [Theory]
    [InlineData("Pending", "Active", 1000, false, null)] // refused
    [InlineData("Expired", "active", 1000, false, null)]
    [InlineData("Pending", "Active", 1000, true, "Active")]
    [InlineData("Active", "Active", 1000, false, "Active")] // only the notes changed
    [InlineData("Active", "Active", 2000, false, "Pending")] // has to be approved again
    [InlineData("Active", "Active", 2000, true, "Active")]
    [InlineData("Active", "Terminated", 1000, false, "Terminated")]
    [InlineData("Pending", "Pending", 2000, false, "Pending")]
    public async Task Update_NeedsAnApprovalToBeActive(string before, string status, int salary, bool isAdmin, string? expected)
    {
        Setup(before);
        var act = () => _sut.UpdateAsync(1, Update(status, salary), isAdmin);

        if (expected == null)
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Only an approval*");
        else
            (await act()).Should().BeEquivalentTo(new { Status = expected, Notes = "new", Salary = (decimal)salary });
    }

    [Theory]
    [InlineData(1000, false)]
    [InlineData(2000, true)]
    public async Task Update_WhileWaitingForApproval_KeepsTheTerms(int salary, bool refused)
    {
        Setup("Pending");
        _approvals.Setup(r => r.GetPendingByContractIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new ContractApproval());
        var act = () => _sut.UpdateAsync(1, Update("Pending", salary), false);

        if (refused)
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*waiting for approval*");
        else
            await act.Should().NotThrowAsync();
    }

    [Theory]
    [InlineData("Active", true)]
    [InlineData("Expired", true)]
    [InlineData("Pending", false)]
    [InlineData("Terminated", false)]
    public async Task Renew_DoesNotReplaceTheApproval(string status, bool allowed)
    {
        Setup(status);
        if (allowed)
            (await _sut.RenewAsync(1)).Should().Match<ContractDto>(c => c.Status == "Active" && c.ExtensionCount == 1);
        else
            await _sut.Invoking(s => s.RenewAsync(1)).Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory] // The contract lasts until 31 December 2026
    [InlineData("Active", 11, 30, null, 0)]
    [InlineData("Active", 12, 31, null, 0)]
    [InlineData("Active", 1, 31, null, 1)] // Of the next year
    [InlineData("Active", 1, 31, 0, 1)] // As the form sends it
    [InlineData("Active", 1, 31, 3, 3)] // Corrected by the user
    [InlineData("Pending", 1, 31, null, 0)] // Not agreed yet
    public async Task LaterEnd_IsAnExtension(string status, int month, int day, int? given, int expected)
    {
        Setup(status);
        var update = Update(status, 1000);
        update.EndDate = new DateTime(month == 1 ? 2027 : 2026, month, day);
        update.ExtensionCount = given;

        (await _sut.UpdateAsync(1, update, isAdmin: true)).ExtensionCount.Should().Be(expected);
    }

    [Theory]
    [InlineData(true, false)] // Only the notes change
    [InlineData(false, true)]
    public async Task IllegalTerms_AreRefused_OnlyWhenTheyChange(bool same, bool refused)
    {
        Setup("Active");
        (await _contracts.Object.GetByIdAsync(1)).FixedTermReason = null;
        (await _contracts.Object.GetByIdAsync(1)).EndDate = new(2027, 6, 30);
        var update = Update("Active", 1000);
        update.FixedTermReason = null;
        update.EndDate = same ? new(2027, 6, 30) : new(2027, 7, 31);
        var act = () => _sut.UpdateAsync(1, update, isAdmin: true);

        if (refused)
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*needs a reason*");
        else
            await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task NewTerms_NeedANewApproval()
    {
        Setup("Active");
        var update = Update("Active", 1000);
        update.JobLevel = "4";
        (await _sut.UpdateAsync(1, update, isAdmin: false)).Status.Should().Be("Pending");
    }

    private void Setup(string status) =>
        _contracts.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Contract
        {
            Id = 1, EmployeeId = 2, ContractType = "Fixed", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Salary = 1000, Status = status,
            FixedTermReason = FixedTermReasons.Replacement
        });

    private static UpdateContractDto Update(string status, int salary) => new()
    {
        Id = 1, EmployeeId = 2, ContractType = "Fixed", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Salary = salary, Status = status, Notes = "new",
        FixedTermReason = FixedTermReasons.Replacement
    };
}
