using FluentAssertions;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class DeletedContractApprovalTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly ContractApprovalRepository _sut;

    public DeletedContractApprovalTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var employee = new Employee { Id = 1, FirstName = "Anna", LastName = "Conti" };
        _context.AddRange(
            Approval(1, new Contract { Id = 1, Employee = employee }),
            Approval(2, new Contract { Id = 2, Employee = employee, IsActive = false, IsDeleted = true }));
        _context.SaveChanges();
        _sut = new ContractApprovalRepository(_context, NullLogger<ContractApprovalRepository>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task PendingApprovals_LeaveOutDeletedContracts()
    {
        var byUser = await _sut.GetPendingForApproverAsync("5", 1, 10);
        var byRole = await _sut.GetPendingForApproverAsync("5", ["Manager"], 1, 10);

        foreach (var result in new[] { byUser, byRole })
        {
            result.TotalCount.Should().Be(1);
            result.Items.Should().ContainSingle(a => a.ContractId == 1);
        }
    }

    private static ContractApproval Approval(int id, Contract contract) => new()
    {
        Id = id,
        Contract = contract,
        ApprovalSteps = [new ContractApprovalStep { Id = id, StepOrder = 1, ApproverRole = "Manager" }]
    };
}
