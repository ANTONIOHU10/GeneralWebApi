using System.Security.Claims;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Task = System.Threading.Tasks.Task;

namespace GeneralWebApi.UnitTests.Services;

/// <summary>
/// User 10 is employee 1, user 20 has no employee and approves contract 5 of employee 2
/// </summary>
public sealed class PersonalDataServiceTests : IDisposable
{
    private readonly ApplicationDbContext _context = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly PersonalDataService _sut;

    public PersonalDataServiceTests()
    {
        _context.AddRange(new Employee { Id = 1 }, new Employee { Id = 2 });
        _context.AddRange(new User { Id = 10, Name = "a", EmployeeId = 1 }, new User { Id = 20, Name = "b" });
        _context.Add(new Contract { Id = 5, EmployeeId = 2 });
        _context.Add(new ContractApproval
        {
            ContractId = 5,
            ApprovalSteps = [new() { StepOrder = 1, ApproverRole = "Manager" }, new() { StepOrder = 2, ApproverUserId = "20" }]
        });
        _context.SaveChanges();
        _sut = new PersonalDataService(new UserRepository(_context, NullLogger<UserRepository>.Instance),
            new ContractApprovalRepository(_context, NullLogger<ContractApprovalRepository>.Instance));
    }

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData(10, "User", 1)]
    [InlineData(20, "User", 0)]
    [InlineData(20, "Manager", 2)]
    [InlineData(20, "Admin", 2)]
    public async Task Hide_LeavesTheOwnData_OrAllToManagers(int userId, string role, int visible)
    {
        EmployeeDto[] employees = [CreateEmployee(1), CreateEmployee(2)];
        await _sut.HideAsync(CreateUser(userId, role), employees);

        employees.Where(e => !e.PersonalDataHidden).Select(e => e.Id).Should().Equal(Enumerable.Range(1, visible));
        foreach (var e in employees)
        {
            e.FirstName.Should().Be("Anna");
            e.CurrentSalary.HasValue.Should().Be(!e.PersonalDataHidden);
            new[] { e.Address, e.City, e.PostalCode, e.Country, e.EmergencyContactName, e.EmergencyContactPhone, e.TaxCode }
                .Should().OnlyContain(value => value == (e.PersonalDataHidden ? "" : "x"));
        }
    }

    [Theory]
    [InlineData(10, "User", 1, true)] // own
    [InlineData(10, "User", 2, false)]
    [InlineData(20, "User", 2, true)] // approver
    [InlineData(10, "Manager", 2, true)]
    public async Task Contract_IsForTheEmployeeTheApproversAndManagers(int userId, string role, int employeeId, bool expected)
    {
        (await _sut.CanSeeContractAsync(CreateUser(userId, role), 5, employeeId)).Should().Be(expected);
        if (role == "User" && userId == 20)
            (await _sut.CanSeeContractAsync(CreateUser(userId, role), 6, employeeId)).Should().BeFalse(); // another contract
    }

    private static ClaimsPrincipal CreateUser(int id, string role) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)], "test"));

    private static EmployeeDto CreateEmployee(int id) => new()
    {
        Id = id, FirstName = "Anna", CurrentSalary = 1000, SalaryCurrency = "EUR", Address = "x", City = "x", PostalCode = "x", Country = "x",
        EmergencyContactName = "x", EmergencyContactPhone = "x", TaxCode = "x"
    };
}
