namespace GeneralWebApi.DTOs.Contract;

public class ContractFileDto
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTime CreatedAt { get; set; }
}

public record ContractFileContent(Stream Content, string FileName);
