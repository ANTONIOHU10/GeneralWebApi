using System.Text;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Common.Helpers;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class ContractFileServiceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("contract-files").FullName;
    private readonly ApplicationDbContext _context;
    private readonly ContractFileService _sut;

    public ContractFileServiceTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var employee = new Employee { Id = 1, FirstName = "Anna", LastName = "Rossi" };
        _context.AddRange(new Contract { Id = 1, Employee = employee }, new Contract { Id = 2, Employee = employee });
        _context.SaveChanges();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["FileStorage:BasePath"] = _folder }).Build();
        _sut = new ContractFileService(
            new ContractRepository(_context, NullLogger<ContractRepository>.Instance),
            new ContractFileRepository(_context, NullLogger<ContractFileRepository>.Instance),
            new LocalFileStorageService(configuration, NullLogger<LocalFileStorageService>.Instance),
            new DocumentChecks(configuration, NullLogger<DocumentChecks>.Instance),
            NullLogger<ContractFileService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Added_CanBeDownloadedWithItsName()
    {
        var added = await _sut.AddAsync(1, @"C:\docs\合同 Anna.PDF", Pdf());

        (await _sut.GetAsync(1)).Should().ContainSingle().Which.FileName.Should().Be("合同 Anna.PDF");
        var file = await _sut.OpenAsync(1, added.Id);
        using var reader = new StreamReader(file.Content);
        (await reader.ReadToEndAsync()).Should().Be("%PDF-1.7 text");
        Path.GetFileName(StoredFiles().Single()).Should().StartWith("contract-1_"); // not the name of the user
    }

    [Theory]
    [InlineData("contract.pdf", "<script>")]
    [InlineData("contract.exe", "%PDF-1.7")]
    [InlineData("contract.pdf", "")]
    public async Task OtherFiles_AreRefused(string name, string content)
    {
        await FluentActions.Awaiting(() => _sut.AddAsync(1, name, Text(content))).Should().ThrowAsync<ArgumentException>();
        StoredFiles().Should().BeEmpty();
    }

    [Fact]
    public async Task TooLargeFile_OrMissingContract_IsRefused()
    {
        var large = Pdf();
        large.SetLength(ContractFileService.MaxSize + 1);
        await FluentActions.Awaiting(() => _sut.AddAsync(1, "a.pdf", large)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => _sut.AddAsync(9, "a.pdf", Pdf())).Should().ThrowAsync<KeyNotFoundException>();
        StoredFiles().Should().BeEmpty();
    }

    [Fact]
    public async Task FileOfAnotherContract_IsNotFound()
    {
        // The access is checked for the contract in the URL
        var added = await _sut.AddAsync(1, "a.pdf", Pdf());
        await FluentActions.Awaiting(() => _sut.OpenAsync(2, added.Id)).Should().ThrowAsync<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _sut.DeleteAsync(2, added.Id)).Should().ThrowAsync<KeyNotFoundException>();
        StoredFiles().Should().ContainSingle();
    }

    [Fact]
    public async Task Deleted_IsRemovedFromTheDisk()
    {
        var added = await _sut.AddAsync(1, "a.pdf", Pdf());
        await _sut.DeleteAsync(1, added.Id);

        (await _sut.GetAsync(1)).Should().BeEmpty();
        StoredFiles().Should().BeEmpty();
        (await _context.ContractFiles.SingleAsync()).IsDeleted.Should().BeTrue();
    }

    private string[] StoredFiles() => Directory.GetFiles(_folder, "*", SearchOption.AllDirectories);

    private static MemoryStream Pdf() => Text("%PDF-1.7 text");

    private static MemoryStream Text(string text)
    {
        var stream = new MemoryStream();
        stream.Write(Encoding.UTF8.GetBytes(text));
        stream.Position = 0;
        return stream;
    }
}
