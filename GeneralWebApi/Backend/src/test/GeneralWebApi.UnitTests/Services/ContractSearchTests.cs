using FluentAssertions;
using GeneralWebApi.Application.Features.Contracts.Validators;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class ContractSearchTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly ContractRepository _contracts;
    private readonly ContractApprovalRepository _approvals;

    public ContractSearchTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var anna = new Employee { Id = 1, FirstName = "Anna", LastName = "Conti" };
        var bruno = new Employee { Id = 2, FirstName = "Bruno", LastName = "Rossi" };
        var contracts = new[]
        {
            new Contract { Id = 1, Employee = bruno, ContractType = "FullTime", Salary = 1000 },
            new Contract { Id = 2, Employee = anna, ContractType = "Fixed", Salary = 3000 },
            new Contract { Id = 3, Employee = bruno, ContractType = "Fixed", Salary = 2000 },
            new Contract { Id = 4, Employee = anna, IsActive = false, IsDeleted = true }
        };
        _context.AddRange(contracts);
        _context.AddRange(
            Approval(1, contracts[0], "Pending"),
            Approval(2, contracts[1], "Rejected"),
            Approval(3, contracts[2], "Approved"),
            Approval(4, contracts[3], "Rejected"));
        _context.SaveChanges();
        _contracts = new ContractRepository(_context, NullLogger<ContractRepository>.Instance);
        _approvals = new ContractApprovalRepository(_context, NullLogger<ContractApprovalRepository>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData("Conti", new[] { 2 })]
    [InlineData("Bruno Rossi", new[] { 1, 3 })]
    [InlineData("Fixed", new[] { 2, 3 })]
    [InlineData("nobody", new int[0])]
    public async Task Contracts_AreFoundByEmployeeNameOrType(string term, int[] expected)
    {
        var result = await _contracts.GetPagedAsync(1, 10, term);

        result.TotalCount.Should().Be(expected.Length);
        result.Items.Select(c => c.Id).Should().BeEquivalentTo(expected);
    }

    [Theory]
    [InlineData("EmployeeName", false, new[] { 2, 1, 3 })]
    [InlineData("EmployeeName", true, new[] { 1, 3, 2 })]
    [InlineData("Salary", true, new[] { 2, 3, 1 })]
    public async Task Contracts_AreSorted(string sortBy, bool descending, int[] expected)
    {
        new ContractSearchDtoValidator().Validate(new ContractSearchDto { SortBy = sortBy }).IsValid.Should().BeTrue();

        var result = await _contracts.GetPagedAsync(1, 10, sortBy: sortBy, sortDescending: descending);

        result.Items.Select(c => c.Id).Should().Equal(expected);
    }

    [Theory]
    [InlineData(null, null, new[] { 1, 2, 3 })]
    [InlineData(null, "Rejected", new[] { 2 })]       // the other one belongs to a deleted contract
    [InlineData("Rossi", null, new[] { 1, 3 })]
    [InlineData("Rossi", "Approved", new[] { 3 })]
    public async Task Approvals_AreFilteredByStatusAndEmployee(string? term, string? status, int[] expected)
    {
        var result = await _approvals.GetPagedAsync(1, 10, term, status);

        result.TotalCount.Should().Be(expected.Length);
        result.Items.Select(a => a.Id).Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Approvals_AreFilteredByContractType()
    {
        var result = await _approvals.GetPagedAsync(1, 10, contractType: "Fixed");

        result.Items.Select(a => a.Id).Should().BeEquivalentTo([2, 3]);
    }

    [Fact]
    public async Task ApprovalCounts_UseTheSameFiltersAsTheList()
    {
        // The rejected approval of the deleted contract is not counted
        (await _approvals.GetStatusCountsAsync()).Should().BeEquivalentTo(
            new Dictionary<string, int> { ["Pending"] = 1, ["Rejected"] = 1, ["Approved"] = 1 });
        (await _approvals.GetStatusCountsAsync("Rossi", "Fixed")).Should().BeEquivalentTo(
            new Dictionary<string, int> { ["Approved"] = 1 });
    }

    [Fact]
    public async Task PendingApprovals_OnlyIncludeTheStepThatIsDue()
    {
        var approval = await _context.Set<ContractApproval>().Include(a => a.ApprovalSteps).SingleAsync(a => a.Id == 1);
        approval.MaxApprovalLevel = 2;
        approval.ApprovalSteps.Add(new ContractApprovalStep { StepOrder = 2, ApproverUserId = "7" });
        await _context.SaveChangesAsync();

        (await _approvals.GetPendingForApproverAsync("7", ["User"], 1, 10)).Items.Should().BeEmpty();
        (await _approvals.GetPendingForApproverAsync("5", ["Manager"], 1, 10)).Items.Should().ContainSingle();
    }

    private static ContractApproval Approval(int id, Contract contract, string status) => new()
    {
        Id = id,
        Contract = contract,
        Status = status,
        ApprovalSteps = [new ContractApprovalStep { Id = id, StepOrder = 1, ApproverRole = "Manager", Status = status }]
    };
}
