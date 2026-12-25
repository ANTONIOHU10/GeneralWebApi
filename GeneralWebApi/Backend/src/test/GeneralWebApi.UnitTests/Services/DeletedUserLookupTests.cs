using FluentAssertions;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BasesRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class DeletedUserLookupTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly UserRepository _sut;

    public DeletedUserLookupTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(
            new User { Id = 1, Name = "active", Email = "active@example.com", Role = "User" },
            new User { Id = 2, Name = "deleted", Email = "deleted@example.com", Role = "User", IsDeleted = true });
        _context.SaveChanges();
        _sut = new UserRepository(_context, NullLogger<UserRepository>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData("active", 1, true)]
    [InlineData("deleted", 2, false)]
    public async Task Lookups_IgnoreDeletedUsers(string name, int id, bool found)
    {
        // login, token refresh, password reset
        foreach (var lookup in new Func<Task<User>>[]
                 {
                     () => _sut.ValidateUserAsync(name, "unused"),
                     () => _sut.GetByNameAsync(name),
                     () => _sut.GetByEmailAsync($"{name}@example.com")
                 })
        {
            if (found)
                (await lookup()).Id.Should().Be(id);
            else
                await lookup.Should().ThrowAsync<KeyNotFoundException>();
        }

        // user pages
        ((await _sut.GetUserWithEmployeeAsync(id)) != null).Should().Be(found);
        (await _sut.GetUsersWithEmployeeAsync()).Any(u => u.UserId == id).Should().Be(found);
    }

    [Fact]
    public async Task DeletedName_StaysReserved()
    {
        (await _sut.ExistsByNameAsync("deleted")).Should().BeTrue();
    }
}
