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

public sealed class EmployeeManagerFlagTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly EmployeeService _sut;

    public EmployeeManagerFlagTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        // 1 has an active report, but is not the manager of the first employees of the table
        _context.AddRange(
            Create(1), Create(2), Create(3), Create(4, 1),
            Create(5, 2, "Terminated"), Create(6, 3, deleted: true));
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<EmployeeMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var repository = new EmployeeRepository(_context, NullLogger<EmployeeRepository>.Instance);
        _sut = new EmployeeService(repository, NullLogger<EmployeeService>.Instance, mapper, Mock.Of<IRedisCacheService>());
    }

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData(1, false, true)] // has an active report
    [InlineData(2, false, false)] // the only report has left
    [InlineData(3, false, false)] // the only report is deleted
    [InlineData(2, true, true)] // set by hand
    public async Task Update_SetsIsManagerFromTheDirectReports(int id, bool isManager, bool expected)
    {
        await _sut.UpdateAsync(id, new UpdateEmployeeDto
        {
            Id = id,
            FirstName = "X",
            LastName = "X",
            EmployeeNumber = $"E{id}",
            Email = $"e{id}@example.com",
            EmploymentStatus = "Active",
            IsManager = isManager
        });

        _context.ChangeTracker.Clear();
        (await _context.Set<Employee>().SingleAsync(e => e.Id == id)).IsManager.Should().Be(expected);
    }

    private static Employee Create(int id, int? managerId = null, string status = "Active", bool deleted = false) => new()
    {
        Id = id,
        ManagerId = managerId,
        FirstName = "X",
        LastName = "X",
        EmployeeNumber = $"E{id}",
        Email = $"e{id}@example.com",
        EmploymentStatus = status,
        IsActive = true,
        IsDeleted = deleted
    };
}
