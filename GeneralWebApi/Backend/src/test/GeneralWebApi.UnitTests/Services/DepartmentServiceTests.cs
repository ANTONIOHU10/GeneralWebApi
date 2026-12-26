using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Department;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class DepartmentServiceTests : IDisposable
{
    private const int Tech = 1;
    private const int Research = 2;
    private const int Security = 3;
    private const int Operations = 4;

    private readonly ApplicationDbContext _context;
    private readonly DepartmentService _sut;

    public DepartmentServiceTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(
            new Department { Id = Tech, Name = "Technology", Code = "TECH", Level = 1, Path = "/TECH" },
            new Department { Id = Research, Name = "Research", Code = "RD", ParentDepartmentId = Tech, Level = 2, Path = "/TECH/RD" },
            new Department { Id = Security, Name = "Security", Code = "SEC", ParentDepartmentId = Research, Level = 3, Path = "/TECH/RD/SEC" },
            new Department { Id = Operations, Name = "Operations", Code = "OPS", Level = 1, Path = "/OPS" });
        _context.AddRange(
            new Employee { Id = 1, DepartmentId = Research },
            new Employee { Id = 2, DepartmentId = Research },
            new Employee { Id = 3, DepartmentId = Research, IsActive = false, IsDeleted = true });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<DepartmentMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var repository = new DepartmentRepository(_context, NullLogger<BaseRepository<Department>>.Instance);
        _sut = new DepartmentService(repository, NullLogger<DepartmentService>.Instance, mapper, Mock.Of<IRedisCacheService>());
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Create_SetsLevelAndPathFromParent()
    {
        var child = await _sut.CreateAsync(new CreateDepartmentDto { Name = "Platform", Code = "PLT", ParentDepartmentId = Research });
        var top = await _sut.CreateAsync(new CreateDepartmentDto { Name = "Finance", Code = "FIN" });

        (child.Level, child.Path, child.ParentDepartmentName).Should().Be((3, "/TECH/RD/PLT", "Research"));
        (top.Level, top.Path).Should().Be((1, "/FIN"));
    }

    [Fact]
    public async Task Update_KeepsPlaceInTree_WhenOnlyTextsChange()
    {
        var updated = await _sut.UpdateAsync(Research, Update(Research, "RD", Tech, "New text"));

        updated.Description.Should().Be("New text");
        updated.ParentDepartmentName.Should().Be("Technology");
        (await PlaceOf(Research)).Should().Be((2, "/TECH/RD"));
        (await PlaceOf(Security)).Should().Be((3, "/TECH/RD/SEC"));
    }

    [Theory]
    [InlineData("RD", Operations, 2, "/OPS/RD")]
    [InlineData("RD", null, 1, "/RD")]
    [InlineData("LAB", Tech, 2, "/TECH/LAB")]
    public async Task Update_MovesDepartmentsBelow(string code, int? parentId, int level, string path)
    {
        var updated = await _sut.UpdateAsync(Research, Update(Research, code, parentId));

        updated.ParentDepartmentId.Should().Be(parentId);
        (await PlaceOf(Research)).Should().Be((level, path));
        (await PlaceOf(Security)).Should().Be((level + 1, $"{path}/SEC"));
        (await PlaceOf(Tech)).Should().Be((1, "/TECH"));
    }

    [Theory]
    [InlineData(Research)]
    [InlineData(Security)]
    public async Task Update_RejectsParentBelowItself(int parentId)
    {
        var act = () => _sut.UpdateAsync(Research, Update(Research, "RD", parentId));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*below itself*");
        (await PlaceOf(Research)).Should().Be((2, "/TECH/RD"));
    }

    [Fact]
    public async Task GetByParent_CountsOnlyEmployeesThatAreNotDeleted()
    {
        (await _sut.GetByParentIdAsync(Tech)).Should().ContainSingle(d => d.Id == Research && d.EmployeeCount == 2);
        (await _sut.GetByParentIdAsync(Research)).Should().ContainSingle(d => d.Id == Security && d.EmployeeCount == 0);
    }

    [Fact]
    public async Task Delete_HidesTheDepartment()
    {
        await _sut.DeleteAsync(Operations);

        await _sut.Invoking(s => s.GetByIdAsync(Operations)).Should().ThrowAsync<KeyNotFoundException>();
    }

    private static UpdateDepartmentDto Update(int id, string code, int? parentId, string description = "") =>
        new() { Id = id, Name = "Research", Code = code, ParentDepartmentId = parentId, Description = description };

    private async Task<(int, string)> PlaceOf(int id)
    {
        var department = await _context.Departments.AsNoTracking().SingleAsync(d => d.Id == id);
        return (department.Level, department.Path);
    }
}
