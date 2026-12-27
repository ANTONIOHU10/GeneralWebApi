using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Documents;

/// <summary>
/// A PDF of a contract. Not a FileDocument: every user can download those, but a contract only who may see it
/// </summary>
public class ContractFile : BaseEntity
{
    public int ContractId { get; set; }

    /// <summary>
    /// Name the file had when it was uploaded, only used to show and download it
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    public string FilePath { get; set; } = string.Empty;
    public long Size { get; set; }

    public Contract Contract { get; set; } = null!;
}
