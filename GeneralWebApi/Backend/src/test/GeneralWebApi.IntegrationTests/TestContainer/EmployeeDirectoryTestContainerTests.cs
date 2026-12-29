using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class EmployeeDirectoryTestContainerTests
{
    private readonly SqlServerTestcontainerFixture _dbFixture;

    public EmployeeDirectoryTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Directory_Finds_Who_Works_Here_And_What_Is_Missing()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_dbFixture.ConnectionString)
            .Options);
        await using var transaction = await db.Database.BeginTransactionAsync(); // rolled back at the end

        // The other tests share the database: start from no employees
        await db.Employees.ExecuteUpdateAsync(s => s.SetProperty(e => e.IsDeleted, true));

        var sales = new Department { Name = "Directory Sales", Code = "DIRSA", Level = 1, Path = "/DIRSA" };
        var anna = New(1, "Anna Maria", "Neri", sales);
        var marco = New(2, "Marco", "Neri", null);
        marco.Manager = anna;
        marco.PhoneNumber = string.Empty;
        marco.EmergencyContactPhone = string.Empty;
        var soon = New(3, "Soon", "Rossi", sales);
        soon.HireDate = DateTime.Today.AddDays(5);
        soon.City = string.Empty;
        var gone = New(4, "Gone", "Neri", sales);
        gone.TerminationDate = DateTime.Today.AddDays(-1);
        gone.PhoneNumber = string.Empty;
        var unknownDay = New(5, "Unknown", "Neri", sales);
        unknownDay.EmploymentStatus = "Terminated";
        var lastDay = New(6, "Last", "Day", sales);
        lastDay.TerminationDate = DateTime.Today;
        db.AddRange(anna, marco, soon, gone, unknownDay, lastDay);
        await db.SaveChangesAsync();
        var repository = new EmployeeDirectoryRepository(db);

        Assert.Equal(["Anna Maria Neri", "Marco Neri"], (await repository.FindAsync("neri", null, null, 10)).Items.Select(e => e.Name));
        Assert.Equal("Anna Maria Neri", Assert.Single((await repository.FindAsync("Neri Anna", null, null, 10)).Items).Name);
        Assert.Equal("Anna Maria Neri", Assert.Single((await repository.FindAsync("marco", null, null, 10)).Items).Manager);
        var inSales = await repository.FindAsync(null, sales.Id, null, 2);
        Assert.Equal((3, 2), (inSales.TotalCount, inSales.Items.Count));
        Assert.Equal(soon.HireDate, Assert.Single((await repository.FindAsync("Soon", null, null, 10)).Items).StartsOn);

        var all = await repository.GetMissingDataAsync(null, null, 10);
        Assert.Equal(4, all.Total); // Nobody has a position
        Assert.Equal(
            [new(EmployeeInformation.Phone, 1), new(EmployeeInformation.Address, 1), new(EmployeeInformation.EmergencyContact, 1), new(EmployeeInformation.Department, 1), new(EmployeeInformation.Position, 4)],
            all.Counts);
        var phone = await repository.GetMissingDataAsync(EmployeeInformation.Phone, null, 10);
        Assert.Equal([EmployeeInformation.Phone], Assert.Single(phone.Rows).Missing);
        Assert.Equal(new NamedCountDto(EmployeeInformation.Phone, 1), Assert.Single(phone.Counts));
        Assert.Equal(0, (await repository.GetMissingDataAsync(EmployeeInformation.Phone, sales.Id, 10)).Total);
        foreach (var information in EmployeeInformation.All)
            Assert.Equal(all.Counts.SingleOrDefault(c => c.Name == information)?.Count ?? 0, (await repository.GetMissingDataAsync(information, null, 10)).Total);
    }

    private static Employee New(int number, string firstName, string lastName, Department? department) => new()
    {
        FirstName = firstName,
        LastName = lastName,
        EmployeeNumber = $"EMPDIR{number}",
        Email = $"directory{number}@example.com",
        PhoneNumber = "1",
        Address = "Via Roma 1",
        City = "Milan",
        EmergencyContactName = "Somebody",
        EmergencyContactPhone = "2",
        TaxCode = $"DIRECTORY000000{number}",
        Department = department,
        HireDate = new DateTime(2020, 1, 1),
        EmploymentStatus = "Active",
        EmploymentType = "FullTime",
        IsActive = true,
    };
}
