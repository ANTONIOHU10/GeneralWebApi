using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Application.Services.Contracts.Approvals;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.Extensions.Logging;
using Moq;

namespace GeneralWebApi.UnitTests.Services.Contracts;

public sealed class ContractApprovalAuthorizationTests
{
    private readonly Mock<IContractRepository> _contracts = new();
    private readonly Mock<IContractApprovalRepository> _approvals = new();
    private readonly ContractApprovalService _sut;

    public ContractApprovalAuthorizationTests()
    {
        _contracts.Setup(r => r.GetByIdAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Contract { Id = 10, Status = "Pending" });
        _sut = new ContractApprovalService(_contracts.Object, _approvals.Object,
            Mock.Of<INotificationService>(), Mock.Of<ILogger<ContractApprovalService>>());
    }

    private ContractApproval Approval(string? userId = null, string role = "", string requestedBy = "99", string status = "Pending")
    {
        var approval = new ContractApproval
        {
            Id = 1, ContractId = 10, Status = status, RequestedBy = requestedBy,
            CurrentApprovalLevel = 1, MaxApprovalLevel = 1
        };
        approval.ApprovalSteps.Add(new ContractApprovalStep
        {
            StepOrder = 1, Status = status, ApproverUserId = userId, ApproverRole = role
        });
        _approvals.Setup(r => r.GetByIdWithStepsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(approval);
        return approval;
    }

    [Theory]
    [InlineData("5", "", "6", "User")]            // assigned to someone else
    [InlineData("5", "", "6", "Admin")]           // even admins respect a named approver
    [InlineData(null, "Manager", "6", "User")]    // missing role
    [InlineData(null, "Admin", "6", "Manager")]   // wrong role
    [InlineData(null, "", "6", "Manager")]        // no approver configured
    public async Task UnauthorizedCaller_CanNeitherApproveNorReject(string? stepUser, string stepRole, string caller, string callerRole)
    {
        var approval = Approval(stepUser, stepRole);

        await _sut.Invoking(s => s.ApproveAsync(1, caller, [callerRole], null)).Should().ThrowAsync<UnauthorizedAccessException>();
        await _sut.Invoking(s => s.RejectAsync(1, caller, [callerRole], "no")).Should().ThrowAsync<UnauthorizedAccessException>();

        approval.Status.Should().Be("Pending");
        _approvals.Verify(r => r.UpdateAsync(It.IsAny<ContractApproval>(), It.IsAny<CancellationToken>()), Times.Never);
        _contracts.Verify(r => r.UpdateAsync(It.IsAny<Contract>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("5", "", "5", "User")]
    [InlineData(null, "Manager", "6", "Manager")]
    [InlineData(null, "HRManager", "6", "Admin")] // requests created with the old default workflow
    [InlineData(null, "", "6", "Admin")]
    public async Task AuthorizedCaller_CanApproveAndReject(string? stepUser, string stepRole, string caller, string callerRole)
    {
        var approved = Approval(stepUser, stepRole);
        await _sut.ApproveAsync(1, caller, [callerRole], null);
        approved.Status.Should().Be("Approved");

        var rejected = Approval(stepUser, stepRole);
        await _sut.RejectAsync(1, caller, [callerRole], "no");
        rejected.Status.Should().Be("Rejected");
    }

    [Fact]
    public async Task Requester_CannotApproveOwnRequest_UnlessAdmin()
    {
        Approval(userId: "5", requestedBy: "5");
        await _sut.Invoking(s => s.ApproveAsync(1, "5", ["Manager"], null)).Should().ThrowAsync<UnauthorizedAccessException>();

        var approval = Approval(userId: "5", requestedBy: "5");
        await _sut.ApproveAsync(1, "5", ["Admin"], null);
        approval.Status.Should().Be("Approved");
    }

    [Fact]
    public async Task Reject_FinishedApproval_IsRefused()
    {
        Approval(status: "Approved");
        await _sut.Invoking(s => s.RejectAsync(1, "5", ["Admin"], "late")).Should().ThrowAsync<InvalidOperationException>();
        _contracts.Verify(r => r.UpdateAsync(It.IsAny<Contract>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
