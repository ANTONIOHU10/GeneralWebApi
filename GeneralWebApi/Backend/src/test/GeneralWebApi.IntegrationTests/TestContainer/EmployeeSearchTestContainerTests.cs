using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class EmployeeSearchTestContainerTests
{
    private readonly SqlServerTestcontainerFixture _dbFixture;

    public EmployeeSearchTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Search_Should_Ignore_Case_And_Match_Any_Part()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_dbFixture.ConnectionString)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(); // rolled back at the end

        db.Employees.Add(new Employee
        {
            FirstName = "Niccolò",
            LastName = "Verdi_X",
            EmployeeNumber = "EMPSEARCH1",
            Email = "n.verdi@example.com",
            TaxCode = "SEARCHTEST000001",
            HireDate = DateTime.UtcNow,
            IsActive = true,
        });
        await db.SaveChangesAsync();

        var repository = new EmployeeRepository(db, NullLogger<BaseRepository<Employee>>.Instance);

        foreach (var term in new[] { "niccolò", "CCOLÒ", "verdi_x", "empsearch", "N.VERDI@" })
        {
            var found = await repository.GetPagedAsync(1, 5, term);
            Assert.Equal("EMPSEARCH1", Assert.Single(found.Items).EmployeeNumber);
        }

        // wildcards are plain text, and no match gives an empty page
        foreach (var term in new[] { "verdi%x", "nobody-has-this-name" })
        {
            var none = await repository.GetPagedAsync(1, 5, term);
            Assert.Empty(none.Items);
            Assert.Equal(0, none.TotalCount);
        }
    }
}
