using System.Threading;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Controllers.Base;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using GeneralWebApi.Common.Attributes;
using GeneralWebApi.Contracts.Responses;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Application.Services;

namespace GeneralWebApi.Controllers.v1;

[ApiController]
[Route("api/v1/[controller]")]
[ApiVersion("1.0")]
[Authorize] // Require authentication for document operations
public class DocumentController : BaseController
{
    private readonly IFileUploadService _fileUploadService;
    private readonly IFileCommonService _fileCommonService;

    private readonly ICSVExportService _csvExportService;

    public DocumentController(
        IFileUploadService fileUploadService,
        IFileCommonService fileCommonService,
        ICSVExportService csvExportService)
    {
        _fileUploadService = fileUploadService;
        _fileCommonService = fileCommonService;
        _csvExportService = csvExportService;
    }

    [HttpPost("upload")]
    [EnableRateLimiting("Default")]
    [DisableFormValueModelBinding]
    [Authorize(Policy = "AllRoles")]
    // Upload file to local file system using multipart/form-data
    public async Task<ActionResult<ApiResponse<FileUploadResponse>>> UploadDocumentAsync()
    {
        // Get the file from multipart/form-data request
        var file = Request.Form.Files.FirstOrDefault();

        if (file == null || file.Length == 0)
        {
            return BadRequest(DocumentResponse.UploadFailed("No file provided"));
        }

        // Upload file to local file system and save metadata to database
        var fileDocument = await _fileUploadService.UploadFileAsync(file);

        if (fileDocument == null)
        {
            return BadRequest(DocumentResponse.UploadFailed("Upload failed"));
        }

        return Ok(DocumentResponse.UploadSuccess(
            fileDocument.FileName,
            fileDocument.FileSize,
            fileDocument.FileContentType,
            fileDocument.Id));
    }



    [HttpPost("streamUpload")]
    [DisableFormValueModelBinding]
    [Authorize(Policy = "AllRoles")]
    // Stream upload for large files using multipart/form-data
    public async Task<IActionResult> StreamUploadAsync(CancellationToken cancellationToken)
    {
        var fileDocument = await _fileUploadService.StreamUploadAsync(HttpContext, cancellationToken);

        return Ok(DocumentResponse.UploadSuccess(
            fileDocument.FileName,
            fileDocument.FileSize,
            fileDocument.FileContentType,
            fileDocument.Id));
    }

    #region File Management Operations

    [HttpGet("files")]
    [Authorize(Policy = "ManagerOrAdmin")]
    // Get all files
    public async Task<ActionResult<ApiResponse<FileListResponse>>> GetAllFilesAsync(CancellationToken cancellationToken = default)
    {
        var files = await _fileCommonService.GetAllFilesAsync(cancellationToken);
        var totalCount = await _fileCommonService.GetFileCountAsync(cancellationToken);

        return Ok(DocumentResponse.FileListSuccess(files, totalCount));
    }

    [HttpPost("files/{id}/content")]
    [EnableRateLimiting("Default")]
    [DisableFormValueModelBinding]
    [Authorize(Policy = "ManagerOrAdmin")]
    // Update file content (multipart/form-data)
    public async Task<ActionResult<ApiResponse<FileDocument>>> UpdateFileContentAsync(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return BadRequest(ApiResponse<FileDocument>.ErrorResult("Invalid file ID"));
        }

        // Get the file from multipart/form-data request
        var file = Request.Form.Files.FirstOrDefault();

        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<FileDocument>.ErrorResult("No file provided"));
        }

        // Check if file exists
        var existingFile = await _fileCommonService.GetFileByIdAsync(id, cancellationToken);

        // Update file content
        var updatedFile = await _fileUploadService.UpdateFileContentAsync(id, file, cancellationToken);

        if (updatedFile == null)
        {
            return BadRequest(ApiResponse<FileDocument>.ErrorResult("File content update failed"));
        }

        return Ok(DocumentResponse.FileUpdateSuccess(updatedFile));
    }


    [HttpGet("files/download/{id}")]
    [Authorize(Policy = "AllRoles")]
    // Download file by ID
    public async Task<IActionResult> DownloadFileByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return BadRequest(ApiResponse<object>.ErrorResult("Invalid file ID"));
        }

        var fileDocument = await _fileCommonService.GetFileByIdAsync(id, cancellationToken);

        // Everybody sees the photos of the others, but only managers and admins their other files
        if (!fileDocument.FileContentType.StartsWith("image/") && !User.IsInRole("Admin") && !User.IsInRole("Manager"))
        {
            return Forbid();
        }

        // Check if file exists in local storage
        if (!await _fileCommonService.FileExistsAsync(id, cancellationToken))
        {
            return NotFound(ApiResponse<object>.NotFound($"File with ID {id} not found in storage"));
        }

        var fileStream = await _fileCommonService.GetFileStreamAsync(id, cancellationToken);

        // Create a safe filename for download (handle Chinese characters)
        var safeFileName = GetSafeFileName(fileDocument.OriginalFileName);

        // Use FileStreamResult for better control
        var result = new FileStreamResult(fileStream, fileDocument.FileContentType)
        {
            FileDownloadName = safeFileName
        };

        return result;
    }

    private string GetSafeFileName(string originalFileName)
    {
        try
        {
            // Remove or replace problematic characters
            var safeName = originalFileName
                .Replace("\\", "_")
                .Replace("/", "_")
                .Replace(":", "_")
                .Replace("*", "_")
                .Replace("?", "_")
                .Replace("\"", "_")
                .Replace("<", "_")
                .Replace(">", "_")
                .Replace("|", "_");

            // If the filename contains Chinese characters, use a simplified approach
            if (safeName.Any(c => c > 127))
            {
                var extension = Path.GetExtension(safeName);
                var nameWithoutExt = Path.GetFileNameWithoutExtension(safeName);

                // Keep only ASCII characters and replace others with underscore
                var asciiName = new string(nameWithoutExt.Select(c => c <= 127 ? c : '_').ToArray());

                return asciiName + extension;
            }

            return safeName;
        }
        catch
        {
            // Fallback to a simple name if anything goes wrong
            return $"file_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf";
        }
    }




    [HttpDelete("files/{id}")]
    [Authorize(Policy = "AdminOnly")]
    // Delete file by ID (both database record and local file)
    public async Task<ActionResult<ApiResponse<FileDeleteResponse>>> DeleteFileByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return BadRequest(ApiResponse<FileDeleteResponse>.ErrorResult("Invalid file ID"));
        }

        var deletedFile = await _fileCommonService.DeleteFileByIdAsync(id, cancellationToken);
        return Ok(DocumentResponse.FileDeleteSuccess());
    }

    [HttpGet("export/csv/{entityType}")]
    [Authorize(Policy = "ManagerOrAdmin")]
    [EnableRateLimiting("Default")]
    public async Task<IActionResult> ExportCSVAsync(string entityType, CancellationToken cancellationToken = default)
    {
        byte[] csvData;
        string fileName;

        // format the type to lowercase
        switch (entityType.ToLower())
        {
            case "users":
                csvData = await _csvExportService.ExportUsersToCSVAsync(cancellationToken);
                fileName = $"users_{DateTime.UtcNow:yyyyMMddHHmmss}.csv";
                break;
            case "filedocuments":
                csvData = await _csvExportService.ExportFileDocumentsToCSVAsync(cancellationToken);
                fileName = $"fileDocuments_{DateTime.UtcNow:yyyyMMddHHmmss}.csv";
                break;
            default:
                return BadRequest(ApiResponse<object>.ErrorResult($"Invalid entity type '{entityType}'. Supported types: users, fileDocuments"));
        }

        return File(csvData, "text/csv", fileName);
    }

    #endregion
}



