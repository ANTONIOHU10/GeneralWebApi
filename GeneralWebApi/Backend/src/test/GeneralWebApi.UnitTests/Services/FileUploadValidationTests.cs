using System.Text;
using FluentAssertions;
using GeneralWebApi.Common.Helpers;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Integration.Repository;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class FileUploadValidationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("upload-tests").FullName;
    private readonly Mock<IFileDocumentRepository> _files = new();
    private readonly FileUploadService _sut;

    public FileUploadValidationTests()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FileStorage:BasePath"] = _folder,
            ["DocumentCheck:MaxFileSize"] = "1048576",
            ["DocumentCheck:PermittedExtensions:0"] = ".pdf",
            ["DocumentCheck:PermittedExtensions:1"] = ".jpg",
            ["DocumentCheck:PermittedExtensions:2"] = ".jpeg",
            ["DocumentCheck:PermittedExtensions:3"] = ".png"
        }).Build();
        _files.Setup(r => r.AddFileDocumentAsync(It.IsAny<FileDocument>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FileDocument f, CancellationToken _) => f);

        _sut = new FileUploadService(
            new DocumentChecks(configuration, NullLogger<DocumentChecks>.Instance),
            Mock.Of<IProgressService>(),
            Mock.Of<IMultipartRequestHelper>(),
            _files.Object,
            new LocalFileStorageService(configuration, NullLogger<LocalFileStorageService>.Instance));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static IFormFile CreateFile(string name, byte[] header)
    {
        var content = header.Concat(new byte[64]).ToArray();
        return new FormFile(new MemoryStream(content), 0, content.Length, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/octet-stream"
        };
    }

    [Theory]
    [InlineData("scan.pdf", "255044462D")]
    [InlineData("photo.jpg", "FFD8FFE0")] // JFIF
    [InlineData("PHONE.JPG", "FFD8FFE1")] // Exif
    [InlineData("raw.jpeg", "FFD8FFDB")]
    [InlineData("logo.png", "89504E470D0A1A0A")]
    public async Task RealFile_IsSavedCompletely(string name, string header)
    {
        var file = CreateFile(name, Convert.FromHexString(header));

        var saved = await _sut.UploadFileAsync(file);

        new FileInfo(saved.FilePath).Length.Should().Be(file.Length);
    }

    [Theory]
    [InlineData("page.html", "not allowed")]
    [InlineData("tool.exe", "not allowed")]
    [InlineData("photo.png", "does not match")]
    [InlineData("contract.pdf", "does not match")]
    public async Task ForbiddenOrDisguisedFile_IsRejected(string name, string reason)
    {
        var upload = () => _sut.UploadFileAsync(CreateFile(name, Encoding.UTF8.GetBytes("<script>")));

        await upload.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{reason}*");
        Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }
}
