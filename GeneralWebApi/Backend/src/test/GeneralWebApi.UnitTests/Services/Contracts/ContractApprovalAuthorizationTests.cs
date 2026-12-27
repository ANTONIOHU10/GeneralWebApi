using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Application.Services.Contracts.Approvals;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace GeneralWebApi.UnitTests.Services.Contracts;

public sealed class ContractApprovalAuthorizationTests
{
    private readonly Mock<IContractRepository> _contracts = new();
    private readonly Mock<IContractApprovalRepository> _approvals = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly ContractApprovalService _sut;

    public ContractApprovalAuthorizationTests()
    {
        _contracts.Setup(r => r.GetByIdAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Contract { Id = 10, Status = "Pending" });
        _users.Setup(r => r.GetByIdAsync(It.IsAny<object>(), It.IsAny<CancellationToken>())).ReturnsAsync(new User());
        _sut = new ContractApprovalService(_contracts.Object, _approvals.Object,
            _users.Object, _notifications.Object, Mock.Of<ILogger<ContractApprovalService>>());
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
        VerifyNothingSaved();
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
        await _sut.Invoking(s => s.ApproveAsync(1, "5", ["Admin"], null)).Should().ThrowAsync<InvalidOperationException>();
        VerifyNothingSaved();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(2, true)] // moves to the next level
    public async Task Decision_ChangedBySomeoneElse_IsRefusedWithoutNotification(int levels, bool approve)
    {
        var approval = Approval(role: "Admin");
        approval.MaxApprovalLevel = levels;
        if (levels == 2)
            approval.ApprovalSteps.Add(new ContractApprovalStep { StepOrder = 2, ApproverUserId = "7" });
        _approvals.Setup(r => r.SaveWithContractAsync(approval, It.IsAny<Contract>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException());

        Func<Task> act = approve ? () => _sut.ApproveAsync(1, "6", ["Admin"], null) : () => _sut.RejectAsync(1, "6", ["Admin"], "no");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*refresh*");
        _notifications.VerifyNoOtherCalls();
    }

    private void VerifyNothingSaved() =>
        _approvals.Verify(r => r.SaveWithContractAsync(It.IsAny<ContractApproval>(), It.IsAny<Contract>(), It.IsAny<CancellationToken>()), Times.Never);

    [Theory]
    [InlineData("5", "", "99", "5", "User", true, true)]
    [InlineData("5", "", "99", "6", "Admin", false, false)]     // assigned to someone else
    [InlineData(null, "Manager", "99", "6", "Manager", true, true)]
    [InlineData(null, "Manager", "6", "6", "Manager", false, true)] // own request
    [InlineData(null, "Manager", "6", "6", "Admin", true, true)]
    [InlineData(null, "Admin", "99", "6", "Manager", false, false)]
    public async Task GetApprovalById_TellsWhatTheCallerMayDo(string? stepUser, string stepRole, string requestedBy, string caller, string callerRole, bool canApprove, bool canReject)
    {
        Approval(stepUser, stepRole, requestedBy).Contract = new Contract { Id = 10 };

        var result = await _sut.GetApprovalByIdAsync(1, caller, [callerRole]);

        result!.CanApprove.Should().Be(canApprove);
        result.CanReject.Should().Be(canReject);
    }

    [Theory]
    [InlineData("Approved", false)] // finished
    [InlineData("Pending", true)]   // contract deleted
    public async Task GetApprovalById_NothingToDecide(string status, bool contractDeleted)
    {
        Approval(role: "Admin", status: status).Contract = new Contract { Id = 10, IsDeleted = contractDeleted };

        var result = await _sut.GetApprovalByIdAsync(1, "6", ["Admin"]);

        result!.CanApprove.Should().BeFalse();
        result.CanReject.Should().BeFalse();
    }

    [Fact]
    public async Task GetApprovalById_ReturnsUserNamesAndContractDates()
    {
        var approval = Approval(role: "Admin", requestedBy: "7");
        approval.Contract = new Contract { Id = 10, StartDate = new DateTime(2027, 1, 1), EndDate = new DateTime(2027, 12, 31) };
        approval.ApprovalSteps.First().ProcessedBy = "8"; // no longer exists
        _users.Setup(r => r.GetByIdAsync((object)7, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Name = "manager" });
        _users.Setup(r => r.GetByIdAsync((object)8, It.IsAny<CancellationToken>())).ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.GetApprovalByIdAsync(1, "6", ["Admin"]);

        result!.RequestedByName.Should().Be("manager");
        result.ApprovalSteps[0].ProcessedByName.Should().BeNull();
        result.ContractStartDate.Should().Be(new DateTime(2027, 1, 1));
        result.ContractEndDate.Should().Be(new DateTime(2027, 12, 31));
    }
}
