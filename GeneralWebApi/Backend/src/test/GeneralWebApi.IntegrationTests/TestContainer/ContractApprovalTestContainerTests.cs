using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class ContractApprovalTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public ContractApprovalTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString)
            .Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Two_Submissions_At_The_Same_Time_Should_Save_Only_The_First()
    {
        var contractId = await AddContractAsync(1);
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var firstContract = await Contracts(first).GetByIdAsync(contractId);
        var secondContract = await Contracts(second).GetByIdAsync(contractId);

        await Approvals(first).SaveWithContractAsync(NewApproval(contractId), firstContract);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            Approvals(second).SaveWithContractAsync(NewApproval(contractId), secondContract));

        await using var db = new ApplicationDbContext(_options);
        Assert.Equal(1, await db.Set<ContractApproval>().CountAsync(a => a.ContractId == contractId));
    }

    [Fact]
    public async Task Two_Decisions_At_The_Same_Time_Should_Save_Only_The_First()
    {
        var (contractId, approvalId) = await SubmitAsync(2);
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var rejected = (await Approvals(first).GetByIdWithStepsAsync(approvalId))!;
        var approved = (await Approvals(second).GetByIdWithStepsAsync(approvalId))!;

        Decide(rejected, "Rejected", "Pending");
        Decide(approved, "Approved", "Active");
        await Approvals(first).SaveWithContractAsync(rejected, rejected.Contract);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Approvals(second).SaveWithContractAsync(approved, approved.Contract));

        // nothing of the second one: not the contract, not the approval, not its step
        await using var db = new ApplicationDbContext(_options);
        var saved = (await Approvals(db).GetByIdWithStepsAsync(approvalId))!;
        Assert.Equal(("Rejected", "Rejected", "Pending"), (saved.Status, saved.ApprovalSteps.Single().Status, saved.Contract.Status));
    }

    [Fact]
    public async Task Approval_Should_Fail_When_The_Terms_Changed_Meanwhile()
    {
        var (contractId, approvalId) = await SubmitAsync(3);
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var approved = (await Approvals(second).GetByIdWithStepsAsync(approvalId))!;

        var contract = await Contracts(first).GetByIdAsync(contractId);
        contract.Salary = 9000;
        await Contracts(first).UpdateAsync(contract);

        Decide(approved, "Approved", "Active");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Approvals(second).SaveWithContractAsync(approved, approved.Contract));

        await using var db = new ApplicationDbContext(_options);
        var saved = (await Approvals(db).GetByIdWithStepsAsync(approvalId))!;
        Assert.Equal(("Pending", "Pending", 9000m), (saved.Status, saved.Contract.Status, saved.Contract.Salary));
    }

    [Fact]
    public async Task Two_Servers_Should_Remind_Of_A_Contract_Once()
    {
        var contractId = await AddContractAsync(5);
        await using (var db = new ApplicationDbContext(_options))
        {
            var contract = await Contracts(db).GetByIdAsync(contractId);
            contract.Status = "Active";
            contract.RenewalReminderDate = DateTime.Today;
            await Contracts(db).UpdateAsync(contract);
        }

        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var firstDue = await Contracts(first).GetReminderDueAsync(DateTime.Today);
        var secondDue = await Contracts(second).GetReminderDueAsync(DateTime.Today);
        Assert.Contains(firstDue, c => c.Id == contractId);
        new OutboxRepository(second, NullLogger<BaseRepository<OutboxMessage>>.Instance).Enqueue(new { ContractId = contractId });

        await Contracts(first).SaveRemindedAsync(firstDue);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Contracts(second).SaveRemindedAsync(secondDue));

        // and no email of the second one
        await using var check = new ApplicationDbContext(_options);
        Assert.False(await check.OutboxMessages.AnyAsync(m => m.Payload.Contains($"\"ContractId\":{contractId}")));
        Assert.DoesNotContain(await Contracts(check).GetReminderDueAsync(DateTime.Today), c => c.Id == contractId);
    }

    [Fact]
    public async Task Deleting_A_Contract_Should_Delete_Its_Approvals_Or_Nothing()
    {
        var (contractId, approvalId) = await SubmitAsync(4);
        await using (var first = new ApplicationDbContext(_options))
        await using (var second = new ApplicationDbContext(_options))
        {
            await Contracts(second).GetByIdAsync(contractId);
            var approved = (await Approvals(first).GetByIdWithStepsAsync(approvalId))!;
            Decide(approved, "Approved", "Active");
            await Approvals(first).SaveWithContractAsync(approved, approved.Contract);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Contracts(second).DeleteAsync(contractId));
        }

        await using var db = new ApplicationDbContext(_options);
        Assert.False((await db.Set<ContractApproval>().AsNoTracking().SingleAsync(a => a.Id == approvalId)).IsDeleted);

        await Contracts(db).DeleteAsync(contractId);
        Assert.True((await db.Set<ContractApproval>().AsNoTracking().SingleAsync(a => a.Id == approvalId)).IsDeleted);
        Assert.True((await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contractId)).IsDeleted);
    }

    private async Task<int> AddContractAsync(int number)
    {
        await using var db = new ApplicationDbContext(_options);
        return (await Contracts(db).AddAsync(new Contract
        {
            Employee = new Employee
            {
                FirstName = "Approval",
                LastName = "Test",
                EmployeeNumber = $"EMPAPPR{number}",
                Email = $"approval{number}.test@example.com",
                TaxCode = $"APPROVALTEST000{number}",
                HireDate = DateTime.UtcNow,
                IsActive = true,
            },
            ContractType = "Fixed",
            StartDate = new DateTime(2027, 1, 1),
            Salary = 1000,
            Status = "Pending",
        })).Id;
    }

    private async Task<(int ContractId, int ApprovalId)> SubmitAsync(int number)
    {
        var contractId = await AddContractAsync(number);
        await using var db = new ApplicationDbContext(_options);
        var approval = await Approvals(db).SaveWithContractAsync(NewApproval(contractId), await Contracts(db).GetByIdAsync(contractId));
        return (contractId, approval.Id);
    }

    private static ContractApproval NewApproval(int contractId) => new()
    {
        ContractId = contractId,
        RequestedBy = "1",
        ApprovalSteps = [new ContractApprovalStep { StepOrder = 1, StepName = "HR", ApproverRole = "Admin" }]
    };

    private static void Decide(ContractApproval approval, string status, string contractStatus)
    {
        approval.Status = status;
        approval.ApprovalSteps.Single().Status = status;
        approval.Contract.Status = contractStatus;
    }

    private static ContractRepository Contracts(ApplicationDbContext db) =>
        new(db, NullLogger<BaseRepository<Contract>>.Instance);

    private static ContractApprovalRepository Approvals(ApplicationDbContext db) =>
        new(db, NullLogger<BaseRepository<ContractApproval>>.Instance);
}
