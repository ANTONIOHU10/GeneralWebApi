using System.Text.Json;
using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Email.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class ContractReminderTests : IDisposable
{
    private static readonly DateTime Today = DateTime.Today;

    private readonly ApplicationDbContext _context;
    private readonly ContractRepository _contracts;
    private readonly List<CreateNotificationDto> _notifications = [];
    private readonly ContractReminderService _sut;

    public ContractReminderTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(
            new Employee { Id = 1, FirstName = "Anna", LastName = "Rossi" },
            NewUser(1, "Admin"), NewUser(2, "Manager"), NewUser(3, "User"), NewUser(4, "Manager", isActive: false));
        _context.SaveChanges();

        var notifications = new Mock<INotificationService>();
        notifications.Setup(n => n.CreateAsync(It.IsAny<CreateNotificationDto>(), It.IsAny<CancellationToken>()))
            .Callback((CreateNotificationDto n, CancellationToken _) => _notifications.Add(n));
        _contracts = new ContractRepository(_context, NullLogger<ContractRepository>.Instance);
        _sut = new ContractReminderService(
            _contracts,
            new UserRepository(_context, NullLogger<UserRepository>.Instance),
            new OutboxRepository(_context, NullLogger<OutboxRepository>.Instance),
            notifications.Object,
            NullLogger<ContractReminderService>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async System.Threading.Tasks.Task Due_IsReportedOnce_ToAdminsAndManagers()
    {
        await AddAsync(Today, Today.AddDays(30));
        await _sut.SendDueAsync();
        await _sut.SendDueAsync();

        (await EmailsAsync()).Select(e => e.ToEmail).Should().BeEquivalentTo("1@example.com", "2@example.com");
        _notifications.Select(n => (n.UserId, n.ActionUrl)).Should().Equal(("1", "/contracts/1"), ("2", "/contracts/1"));
    }

    [Theory]
    [InlineData("Active", 1)] // not yet
    [InlineData("Active", null)] // never
    [InlineData("Pending", 0)]
    [InlineData("Terminated", 0)]
    public async System.Threading.Tasks.Task Others_AreNotReported(string status, int? reminderInDays)
    {
        await AddAsync(reminderInDays is int days ? Today.AddDays(days) : null, Today.AddDays(30), status);
        await _sut.SendDueAsync();
        (await EmailsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async System.Threading.Tasks.Task Many_AreReportedTogether()
    {
        for (var i = 25; i > 0; i--)
            await AddAsync(Today, Today.AddDays(i));
        await _sut.SendDueAsync();

        var email = (await EmailsAsync()).First();
        (email.Total, email.Contracts.Count, email.Contracts[0].EndDate).Should().Be((25, 20, DateOnly.FromDateTime(Today.AddDays(1))));
        _notifications.Should().HaveCount(2).And.OnlyContain(n => n.ActionUrl == "/contract-reminders");
    }

    [Theory]
    [InlineData("renew", true)]
    [InlineData("reminder", true)]
    [InlineData("notes", false)]
    public async System.Threading.Tasks.Task IsReportedAgain_AfterItsDaysChanged(string change, bool expected)
    {
        await AddAsync(Today, Today.AddDays(30));
        await _sut.SendDueAsync();

        var service = new ContractService(_contracts, Mock.Of<IContractApprovalRepository>(),
            Mock.Of<ICompanySettingsService>(s => s.GetAsync(It.IsAny<CancellationToken>()) == System.Threading.Tasks.Task.FromResult(new CompanySettings())),
            NullLogger<ContractService>.Instance,
            new MapperConfiguration(c => c.AddProfile<ContractMappingProfile>(), NullLoggerFactory.Instance).CreateMapper());
        if (change == "renew")
        {
            await service.RenewAsync(1);
        }
        else
        {
            await service.UpdateAsync(1, new UpdateContractDto
            {
                Id = 1,
                EmployeeId = 1,
                ContractType = "Fixed",
                StartDate = Today.AddDays(30).AddMonths(-6),
                EndDate = Today.AddDays(30),
                FixedTermReason = FixedTermReasons.Replacement,
                RenewalReminderDate = change == "reminder" ? Today.AddDays(-1) : Today,
                Notes = "changed"
            }, isAdmin: true);
        }

        ((await _context.Contracts.SingleAsync()).RenewalReminderSentAt == null).Should().Be(expected);
    }

    [Fact]
    public void Templates_ListTheContracts()
    {
        var templates = new RazorTemplateService();
        var model = new SendContractReminderEmailMessage("a@example.com", "Li D'Amico",
            [new(7, "Anna <Rossi>", new(2027, 3, 1)), new(8, "Marco Bianchi", null)], 5).ToContractReminder();

        templates.RenderHtmlTemplate("ContractReminderEmail", model).Should()
            .Contain("Anna &lt;Rossi&gt;").And.Contain("1 Mar 2027").And.Contain("And 3 more");
        templates.RenderTextTemplate("ContractReminderEmailText", model).Should()
            .Contain("Hello Li D'Amico,").And.Contain("- Anna <Rossi> (contract #7), end date: 1 Mar 2027")
            .And.Contain("- Marco Bianchi (contract #8), end date: none").And.Contain("And 3 more.");
    }

    private static User NewUser(int id, string role, bool isActive = true) =>
        new() { Id = id, Name = $"user{id}", Email = $"{id}@example.com", Role = role, IsActive = isActive };

    private async System.Threading.Tasks.Task AddAsync(DateTime? reminder, DateTime end, string status = "Active")
    {
        _context.Add(new Contract { EmployeeId = 1, ContractType = "Fixed", Status = status, StartDate = end.AddMonths(-6), EndDate = end, FixedTermReason = FixedTermReasons.Replacement, RenewalReminderDate = reminder });
        await _context.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task<List<SendContractReminderEmailMessage>> EmailsAsync() =>
        (await _context.OutboxMessages.ToListAsync()).Select(m => JsonSerializer.Deserialize<SendContractReminderEmailMessage>(m.Payload)!).ToList();
}
