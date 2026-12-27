using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.DTOs.SelfService;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.SelfServiceRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public sealed class ContactChangeTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly string _key = Guid.NewGuid().ToString("N")[..8];
    private readonly List<CreateNotificationDto> _notifications = [];
    private int _number;

    public ContactChangeTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, o => o.EnableRetryOnFailure()).Options;
    }

    [Fact]
    public async Task OnlyWhatChanged_IsRequestedAndSavedAfterApproval()
    {
        var (employee, user) = await AddPersonAsync("User");
        var (_, hr) = await AddPersonAsync("Manager");

        var id = (await RunAsync(s => s.CreateAsync(user, Details(phone: "+39 333 1234567")))).Id;
        (await FindEmployeeAsync(employee)).PhoneNumber.Should().Be("111111", "nothing changes before the approval");
        var pending = (await RunAsync(s => s.GetPendingAsync(hr))).Single(r => r.Id == id);
        pending.Requested.Should().BeEquivalentTo(new ContactDetailsDto { PhoneNumber = "+39 333 1234567" });
        pending.Current.Address.Should().Be("Via Vecchia 1");
        _notifications.Should().Contain(n => n.UserId == hr.ToString()).And.NotContain(n => n.UserId == user.ToString());

        await RunAsync(s => s.ApproveAsync(id, hr));
        var saved = await FindEmployeeAsync(employee);
        (saved.PhoneNumber, saved.Address, saved.City).Should().Be(("+39 333 1234567", "Via Vecchia 1", "Roma"));
        _notifications.Should().Contain(n => n.UserId == user.ToString() && n.Title.EndsWith("Approved"));
        (await RunAsync(s => s.GetPendingAsync(hr))).Should().NotContain(r => r.Id == id);
    }

    [Fact]
    public async Task Address_IsAlwaysComplete()
    {
        var (employee, user) = await AddPersonAsync("User");
        var (_, hr) = await AddPersonAsync("Admin");

        await FailsAsync<ArgumentException>(s => s.CreateAsync(user, Details(city: " ")));
        var id = (await RunAsync(s => s.CreateAsync(user, Details(address: " Via Nuova 2 ")))).Id;
        // Changed by HR in the meantime: the new address must not be mixed with this one
        await using (var db = new ApplicationDbContext(_options))
            await db.Employees.Where(e => e.Id == employee).ExecuteUpdateAsync(s => s.SetProperty(e => e.City, "Milano"));

        await RunAsync(s => s.ApproveAsync(id, hr));
        var saved = await FindEmployeeAsync(employee);
        (saved.PhoneNumber, saved.Address, saved.City, saved.PostalCode).Should().Be(("111111", "Via Nuova 2", "Roma", "00100"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("+39 1")]
    [InlineData("111111")] // The same as now
    public async Task InvalidPhone_IsRefused(string phone)
    {
        var (_, user) = await AddPersonAsync("User");
        await FailsAsync<ArgumentException>(s => s.CreateAsync(user, Details(phone: phone)));
    }

    [Fact]
    public async Task OnlyOneRequest_CanBeOpen()
    {
        var (_, user) = await AddPersonAsync("User");

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
        {
            try { return (await RunAsync(s => s.CreateAsync(user, Details(phone: $"22222{i}")))).Id; }
            catch (InvalidOperationException) { return 0; }
        }));
        var id = results.Single(r => r != 0);

        await RunAsync(s => s.WithdrawAsync(id, user));
        await RunAsync(s => s.CreateAsync(user, Details(phone: "333333")));
        (await RunAsync(s => s.GetMineAsync(user))).Requests.Select(r => r.Status)
            .Should().Equal(ContactChangeStatuses.Pending, ContactChangeStatuses.Withdrawn);
    }

    [Fact]
    public async Task Decision_IsNotForTheEmployee_AndOnlyOnce()
    {
        var (employee, user) = await AddPersonAsync("Manager");
        var (_, other) = await AddPersonAsync("Manager");
        var id = (await RunAsync(s => s.CreateAsync(user, Details(phone: "444444")))).Id;

        (await RunAsync(s => s.GetPendingAsync(user))).Should().NotContain(r => r.Id == id);
        await FailsAsync<UnauthorizedAccessException>(s => s.ApproveAsync(id, user));
        await FailsAsync<UnauthorizedAccessException>(s => s.WithdrawAsync(id, other));
        await FailsAsync<ArgumentException>(s => s.RejectAsync(id, other, " "));

        // Both read it as pending
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var late = await new ContactChangeRepository(second).FindAsync(id);
        await Service(first).RejectAsync(id, other, "Not your number");
        late!.Status = ContactChangeStatuses.Approved;
        late.Employee.PhoneNumber = "444444";
        (await new ContactChangeRepository(second).TrySaveAsync(late)).Should().BeFalse();

        (await FindEmployeeAsync(employee)).PhoneNumber.Should().Be("111111");
        await FailsAsync<InvalidOperationException>(s => s.ApproveAsync(id, other));
        (await RunAsync(s => s.GetMineAsync(user))).Requests.Single().RejectionReason.Should().Be("Not your number");
    }

    [Fact]
    public async Task AccountWithoutEmployee_HasNothingToChange()
    {
        await using var db = new ApplicationDbContext(_options);
        var user = NewUser("Admin", null);
        db.Add(user);
        await db.SaveChangesAsync();

        (await RunAsync(s => s.GetMineAsync(user.Id))).HasEmployee.Should().BeFalse();
        await FailsAsync<InvalidOperationException>(s => s.CreateAsync(user.Id, Details(phone: "555555")));
    }

    private static ContactDetailsDto Details(string phone = "111111", string address = "Via Vecchia 1", string city = "Roma") =>
        new() { PhoneNumber = phone, Address = address, City = city, PostalCode = "00100", Country = "Italia" };

    private async Task<(int Employee, int User)> AddPersonAsync(string role)
    {
        await using var db = new ApplicationDbContext(_options);
        var current = Details();
        var employee = new Employee
        {
            FirstName = "Anna", LastName = _key, EmployeeNumber = $"{_key}-{++_number}", Email = $"{_key}{_number}@test.local",
            HireDate = DateTime.Today, EmploymentStatus = "Active", EmploymentType = "FullTime", PhoneNumber = current.PhoneNumber!,
            Address = current.Address!, City = current.City!, PostalCode = current.PostalCode!, Country = current.Country!
        };
        var user = NewUser(role, employee);
        db.Add(user);
        await db.SaveChangesAsync();
        return (employee.Id, user.Id);
    }

    private User NewUser(string role, Employee? employee) =>
        new() { Name = $"{_key}{++_number}", Email = "x", PasswordHash = "x", Role = role, Employee = employee };

    private async Task<Employee> FindEmployeeAsync(int id)
    {
        await using var db = new ApplicationDbContext(_options);
        return await db.Employees.AsNoTracking().SingleAsync(e => e.Id == id);
    }

    private async Task<T> RunAsync<T>(Func<ContactChangeService, Task<T>> action)
    {
        await using var db = new ApplicationDbContext(_options);
        return await action(Service(db));
    }

    private Task FailsAsync<TException>(Func<ContactChangeService, Task> action) where TException : Exception =>
        FluentActions.Awaiting(() => RunAsync(async s => { await action(s); return 0; })).Should().ThrowAsync<TException>();

    private ContactChangeService Service(ApplicationDbContext db)
    {
        var notifications = new Mock<INotificationService>();
        notifications.Setup(n => n.CreateAsync(It.IsAny<CreateNotificationDto>(), It.IsAny<CancellationToken>()))
            .Callback((CreateNotificationDto n, CancellationToken _) => { lock (_notifications) _notifications.Add(n); });
        return new ContactChangeService(new ContactChangeRepository(db), new UserRepository(db, NullLogger<UserRepository>.Instance),
            notifications.Object, NullLogger<ContactChangeService>.Instance);
    }
}
