using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class EmploymentHistoryTests : IDisposable
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    private readonly ApplicationDbContext _context;
    private readonly EmployeeRepository _repository;
    private readonly EmployeeService _sut;

    public EmploymentHistoryTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(new Department { Id = 1, Name = "Sales" }, new Department { Id = 2, Name = "Research" });
        _context.SaveChanges();

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<EmployeeMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _repository = new EmployeeRepository(_context, NullLogger<EmployeeRepository>.Instance);
        _sut = new EmployeeService(_repository, NullLogger<EmployeeService>.Instance, mapper, Mock.Of<IRedisCacheService>());
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Changes_AreRecordedWithTheirDay()
    {
        var id = await CreateAsync();
        await UpdateAsync(id, 1200, 1, Today.AddDays(-60));
        await UpdateAsync(id, 1200, 2, null);

        (await _sut.GetHistoryAsync(id)).Select(c => (c.EffectiveDate, c.Salary, c.DepartmentName)).Should().Equal(
            (null, 1000m, "Sales"),
            (Today.AddDays(-60), 1200m, "Sales"),
            (Today, 1200m, "Research"));
    }

    [Fact]
    public async Task OtherFields_AreNotAChange_AndTheirDayIsIgnored()
    {
        var id = await CreateAsync();
        await UpdateAsync(id, 1000, 1, Today.AddDays(5), city: "Rome");

        (await _sut.GetHistoryAsync(id)).Should().BeEmpty();
        (await _context.Employees.SingleAsync()).City.Should().Be("Rome");
    }

    [Theory]
    [InlineData(1, "*future*")]
    [InlineData(-31, "*latest one*")]
    [InlineData(-401, "*hire date*")]
    public async Task WrongDay_IsRefused_AndNothingIsSaved(int days, string message)
    {
        var id = await CreateAsync();
        await UpdateAsync(id, 1200, 1, Today.AddDays(-30));

        await FluentActions.Awaiting(() => UpdateAsync(id, 1500, 1, Today.AddDays(days)))
            .Should().ThrowAsync<ArgumentException>().WithMessage(message);

        _context.ChangeTracker.Clear();
        (await _sut.GetHistoryAsync(id)).Should().HaveCount(2);
        (await _context.Employees.SingleAsync()).CurrentSalary.Should().Be(1200);
    }

    [Fact]
    public async Task SameDay_IsACorrection()
    {
        var id = await CreateAsync();
        await UpdateAsync(id, 12000, 1, Today.AddDays(-30));
        await UpdateAsync(id, 1200, 1, Today.AddDays(-30));

        (await _sut.GetHistoryAsync(id)).Last().Salary.Should().Be(1200);
    }

    [Fact]
    public async Task UpdatesOutsideOfTheEmployeeForm_AreRecordedToo()
    {
        var id = await CreateAsync();
        var employee = await _repository.GetByIdAsync(id);
        employee.DepartmentId = 2; // What UserService does
        await _repository.UpdateAsync(employee);

        (await _sut.GetHistoryAsync(id)).Last().Should().BeEquivalentTo(new { EffectiveDate = Today, DepartmentName = "Research" });
    }

    [Fact]
    public async Task DeletedEmployee_HasNoHistory()
    {
        var id = await CreateAsync();
        await UpdateAsync(id, 1200, 1, null);
        await _sut.DeleteAsync(id);

        (await _sut.GetHistoryAsync(id)).Should().BeEmpty();
    }

    private async Task<int> CreateAsync()
    {
        var id = (await _sut.CreateAsync(new CreateEmployeeDto
        {
            FirstName = "Anna",
            LastName = "Conti",
            EmployeeNumber = "E1",
            Email = "anna@example.com",
            HireDate = DateTime.Today.AddDays(-400),
            EmploymentStatus = "Active",
            EmploymentType = "FullTime",
            DepartmentId = 1,
            CurrentSalary = 1000
        })).Id;
        _context.ChangeTracker.Clear();
        return id;
    }

    private async Task UpdateAsync(int id, decimal salary, int departmentId, DateOnly? effectiveDate, string city = "")
    {
        await _sut.UpdateAsync(id, new UpdateEmployeeDto
        {
            Id = id,
            FirstName = "Anna",
            LastName = "Conti",
            EmployeeNumber = "E1",
            Email = "anna@example.com",
            HireDate = DateTime.Today.AddDays(-400),
            EmploymentStatus = "Active",
            EmploymentType = "FullTime",
            DepartmentId = departmentId,
            CurrentSalary = salary,
            SalaryCurrency = "", // The form sends this for no currency
            City = city,
            EffectiveDate = effectiveDate
        });
        _context.ChangeTracker.Clear();
    }
}
