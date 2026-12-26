using System.Text.Json;
using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Department;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.DTOs.Position;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class LookupCacheTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly Dictionary<string, string> _store = [];
    private readonly DepartmentService _departments;
    private readonly PositionService _positions;
    private readonly EmployeeService _employees;

    public LookupCacheTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(
            new Department { Id = 1, Name = "Research", Code = "RD", Level = 1, Path = "/RD" },
            new Position { Id = 1, Title = "Engineer", Code = "ENG", DepartmentId = 1 },
            NewEmployee("E1"), NewEmployee("E2"));
        Save();

        var mapper = new MapperConfiguration(cfg => cfg.AddMaps(typeof(DepartmentMappingProfile).Assembly), NullLoggerFactory.Instance).CreateMapper();
        var cache = CreateCache();
        _departments = new DepartmentService(new DepartmentRepository(_context, NullLogger<DepartmentRepository>.Instance), NullLogger<DepartmentService>.Instance, mapper, cache);
        _positions = new PositionService(new PositionRepository(_context, NullLogger<PositionRepository>.Instance), NullLogger<PositionService>.Instance, mapper, cache);
        _employees = new EmployeeService(new EmployeeRepository(_context, NullLogger<EmployeeRepository>.Instance), NullLogger<EmployeeService>.Instance, mapper, cache);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task DepartmentLookup_ComesFromTheCacheUntilADepartmentChanges()
    {
        (await DepartmentNames()).Should().Equal("Research");
        AddBehindTheCache(new Department { Name = "Hidden", Code = "H", Level = 1, Path = "/H" });
        (await DepartmentNames()).Should().Equal("Research");

        await _departments.CreateAsync(new CreateDepartmentDto { Name = "Sales", Code = "S" });
        (await DepartmentNames()).Should().Equal("Hidden", "Research", "Sales");

        await _departments.DeleteAsync(1);
        (await DepartmentNames()).Should().Equal("Hidden", "Sales");
    }

    [Fact]
    public async Task FilteredOrOtherPages_AreNotCached()
    {
        await _departments.GetPagedAsync(new DepartmentSearchDto { PageSize = 100, SearchTerm = "Res" });
        await _departments.GetPagedAsync(new DepartmentSearchDto { PageSize = 100, Level = 1 });
        await _departments.GetPagedAsync(new DepartmentSearchDto { PageSize = 10 });
        await _departments.GetPagedAsync(new DepartmentSearchDto { PageSize = 100, PageNumber = 2 });
        await _departments.GetPagedAsync(new DepartmentSearchDto { PageSize = 100, SortDescending = true });
        await _positions.GetPagedAsync(new PositionSearchDto { PageSize = 100, DepartmentId = 1 });
        await _positions.GetPagedAsync(new PositionSearchDto { PageSize = 100, IsManagement = false });
        await _employees.GetPagedAsync(new EmployeeSearchDto { DepartmentId = 1 });
        await _employees.GetPagedAsync(new EmployeeSearchDto { IsManager = false });

        _store.Should().BeEmpty();
    }

    [Fact]
    public async Task RenamedDepartment_IsShownInThePositionLookup()
    {
        (await PositionLookup()).Should().Equal(("Engineer", "Research"));

        await _departments.UpdateAsync(1, new UpdateDepartmentDto { Id = 1, Name = "Science", Code = "RD" });

        (await PositionLookup()).Should().Equal(("Engineer", "Science"));
    }

    [Fact]
    public async Task PositionLookup_ChangesWithThePositions()
    {
        await PositionLookup();
        await _positions.CreateAsync(new CreatePositionDto { Title = "Tester", Code = "T", DepartmentId = 1 });
        (await PositionLookup()).Should().HaveCount(2);

        await _positions.UpdateAsync(1, new UpdatePositionDto { Id = 1, Title = "Architect", Code = "ENG", DepartmentId = 1 });
        (await PositionLookup()).Select(p => p.Title).Should().Equal("Architect", "Tester");

        await _positions.DeleteAsync(1);
        (await PositionLookup()).Select(p => p.Title).Should().Equal("Tester");
    }

    [Fact]
    public async Task EmployeeCount_ComesFromTheCacheUntilAnEmployeeIsAddedOrDeleted()
    {
        (await EmployeeCount()).Should().Be(2);
        AddBehindTheCache(NewEmployee("E3"));
        (await EmployeeCount()).Should().Be(2);

        var created = await _employees.CreateAsync(new CreateEmployeeDto { FirstName = "X", LastName = "X", EmployeeNumber = "E4", Email = "e4@example.com" });
        (await EmployeeCount()).Should().Be(4);

        await _employees.DeleteAsync(created.Id);
        (await EmployeeCount()).Should().Be(3);
    }

    private async Task<IEnumerable<string>> DepartmentNames() =>
        (await _departments.GetPagedAsync(new DepartmentSearchDto { PageSize = 100, SearchTerm = "" })).Items.Select(d => d.Name);

    private async Task<IEnumerable<(string Title, string? Department)>> PositionLookup() =>
        (await _positions.GetPagedAsync(new PositionSearchDto { PageSize = 100 })).Items.Select(p => (p.Title, p.DepartmentName));

    private async Task<int> EmployeeCount() => (await _employees.GetPagedAsync(new EmployeeSearchDto())).TotalCount;

    private void AddBehindTheCache(object entity)
    {
        _context.Add(entity);
        Save();
    }

    private void Save()
    {
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    private static Employee NewEmployee(string number) => new()
    {
        FirstName = "X",
        LastName = "X",
        EmployeeNumber = number,
        Email = $"{number}@example.com",
        EmploymentStatus = "Active"
    };

    /// <summary>Stores JSON like Redis, so values must survive serialization</summary>
    private IRedisCacheService CreateCache()
    {
        var database = new Mock<StackExchange.Redis.IDatabase>();
        database.Setup(d => d.StringGetAsync(It.IsAny<StackExchange.Redis.RedisKey>(), It.IsAny<StackExchange.Redis.CommandFlags>()))
            .ReturnsAsync((StackExchange.Redis.RedisKey key, StackExchange.Redis.CommandFlags _) =>
                _store.TryGetValue(key!, out var value) ? value : StackExchange.Redis.RedisValue.Null);
        database.Setup(d => d.KeyDeleteAsync(It.IsAny<StackExchange.Redis.RedisKey>(), It.IsAny<StackExchange.Redis.CommandFlags>()))
            .ReturnsAsync((StackExchange.Redis.RedisKey key, StackExchange.Redis.CommandFlags _) => _store.Remove(key!));
        database.DefaultValueProvider = DefaultValueProvider.Empty;
        return new StoringCache(new RedisCacheService(database.Object), _store);
    }

    /// <summary>StringSetAsync has overloads that differ between driver versions, so only writing is replaced</summary>
    private sealed class StoringCache(RedisCacheService inner, Dictionary<string, string> store) : IRedisCacheService
    {
        public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
        {
            expiry.Should().NotBeNull();
            store[key] = JsonSerializer.Serialize(value, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            return Task.CompletedTask;
        }

        public Task<T?> GetAsync<T>(string key) => inner.GetAsync<T>(key);
        public Task RemoveAsync(string key) => inner.RemoveAsync(key);
        public Task<bool> ExistsAsync(string key) => inner.ExistsAsync(key);
        public Task<TimeSpan?> GetTimeToLiveAsync(string key) => inner.GetTimeToLiveAsync(key);
        public Task<bool> SetExpiryAsync(string key, TimeSpan expiry) => inner.SetExpiryAsync(key, expiry);
        public Task<long> IncrementAsync(string key, long value = 1) => inner.IncrementAsync(key, value);
        public Task<double> IncrementAsync(string key, double value = 1) => inner.IncrementAsync(key, value);
        public Task<StackExchange.Redis.IDatabase> GetDatabase() => inner.GetDatabase();
        public bool IsCacheAvailable() => inner.IsCacheAvailable();
        public Task<bool> TryRecoverCacheAsync() => inner.TryRecoverCacheAsync();
    }
}
