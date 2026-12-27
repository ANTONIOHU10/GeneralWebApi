using System.IO.Compression;
using System.Text.Json;
using FluentAssertions;
using GeneralWebApi.Application.Features.Employees.Commands;
using GeneralWebApi.Application.Features.Employees.Handlers;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Notifications;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class PersonalDataExportServiceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("personal-data").FullName;
    private readonly ApplicationDbContext _context;
    private readonly PersonalDataExportService _sut;

    public PersonalDataExportServiceTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["FileStorage:BasePath"] = _folder }).Build();
        _sut = new PersonalDataExportService(
            new PersonalDataExportRepository(_context),
            new LocalFileStorageService(configuration, NullLogger<LocalFileStorageService>.Instance),
            NullLogger<PersonalDataExportService>.Instance);

        _context.AddRange(
            new Employee { Id = 1, FirstName = "Niccolò", LastName = "Rossi", TaxCode = "RSSNCL", Avatar = "/api/v1/document/files/download/5" },
            new Employee { Id = 2, FirstName = "Anna", LastName = "Bianchi", TaxCode = "BNCNNA" },
            new User { Id = 10, Name = "niccolo", PasswordHash = "secret-hash", EmployeeId = 1 },
            new FileDocument { Id = 5, FileContentType = "image/png", FilePath = Store("photo.png", "png") },
            new Contract { Id = 1, EmployeeId = 1, Notes = "mine" },
            new Contract { Id = 2, EmployeeId = 1, IsDeleted = true, DeletedAt = DateTime.UtcNow },
            new Contract { Id = 3, EmployeeId = 2, Notes = "of Anna" },
            new ContractFile { Id = 1, ContractId = 1, FileName = @"..\..\contratto.pdf", FilePath = Store("a.pdf", "%PDF one") },
            new ContractFile { Id = 2, ContractId = 2, FileName = "old.pdf", FilePath = Store("b.pdf", "%PDF two") },
            new ContractFile { Id = 3, ContractId = 1, FileName = "lost.pdf", FilePath = Path.Combine(_folder, "lost.pdf") },
            new ContractFile { Id = 4, ContractId = 3, FileName = "anna.pdf", FilePath = Store("c.pdf", "%PDF three") },
            new LeaveRequest { Id = 1, EmployeeId = 1, Reason = "trip" },
            new LeaveRequest { Id = 2, EmployeeId = 2, Reason = "surgery" },
            new Notification { UserId = "10", Type = "leave", Title = "Leave", Message = "Anna asks for surgery" },
            new UserSession { UserId = 10, AccessToken = "secret-token", RefreshToken = "secret-refresh", CreatedFromIp = "10.0.0.1" },
            new AuditLog { UserId = "10", Action = "Update", EntityType = "Employees", EntityId = "2", NewValues = "BNCNNA" });
        _context.SaveChanges();
    }

    public void Dispose()
    {
        _context.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Archive_HasAllDataAndFiles_OfThisPersonOnly()
    {
        using var archive = new ZipArchive(await _sut.ExportAsync(1));

        archive.Entries.Select(e => e.FullName).Should().BeEquivalentTo(
            "contracts/1/1-.._.._contratto.pdf", "contracts/2/2-old.pdf", "photo.png", PersonalDataExportService.DataFileName);
        Read(archive, "contracts/2/2-old.pdf").Should().Be("%PDF two");

        var json = Read(archive, PersonalDataExportService.DataFileName);
        json.Should().Contain("Niccolò").And.NotContain("secret").And.NotContain("BNCNNA").And.NotContain("surgery").And.NotContain(_folder);
        var data = JsonDocument.Parse(json).RootElement;
        data.GetProperty("contracts").GetArrayLength().Should().Be(2);
        data.GetProperty("contracts")[0].GetProperty("notes").GetString().Should().Be("mine");
        data.GetProperty("leaveRequests")[0].GetProperty("reason").GetString().Should().Be("trip");
        data.GetProperty("sessions")[0].GetProperty("ipAddress").GetString().Should().Be("10.0.0.1");
        data.GetProperty("activity").GetArrayLength().Should().Be(1);
        data.GetProperty("notifications").GetArrayLength().Should().Be(1);
        data.GetProperty("employee").GetProperty("photo").GetString().Should().Be("photo.png");
    }

    [Fact]
    public async Task MissingFile_IsNotedAndDoesNotStopTheExport()
    {
        using var archive = new ZipArchive(await _sut.ExportAsync(1));
        Read(archive, PersonalDataExportService.DataFileName).Should().Contain("The content of the file lost.pdf of contract 1 was not found");
    }

    [Fact]
    public async Task ClosedArchive_LeavesNoFileBehind()
    {
        var archive = (FileStream)await _sut.ExportAsync(1);
        await archive.DisposeAsync();
        File.Exists(archive.Name).Should().BeFalse();
    }

    [Fact]
    public async Task UnknownEmployee_IsNotFound() =>
        await FluentActions.Awaiting(() => _sut.ExportAsync(99)).Should().ThrowAsync<KeyNotFoundException>();

    [Fact]
    public async Task Nothing_IsReturned_WhenTheAuditLogFails()
    {
        var stream = new MemoryStream();
        var export = new Mock<IPersonalDataExportService>();
        export.Setup(e => e.ExportAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(stream);
        var audit = new Mock<IAuditService>();
        audit.SetReturnsDefault(Task.FromException(new InvalidOperationException()));

        await FluentActions.Awaiting(() => new ExportPersonalDataCommandHandler(export.Object, audit.Object)
            .Handle(new ExportPersonalDataCommand { EmployeeId = 1 }, default)).Should().ThrowAsync<InvalidOperationException>();
        stream.CanRead.Should().BeFalse();
    }

    private string Store(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
