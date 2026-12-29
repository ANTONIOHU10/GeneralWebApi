namespace GeneralWebApi.DTOs.Policies;

public class SaveCompanyPolicyDto
{
    public string? Title { get; set; }

    /// <summary>all or manager</summary>
    public string? Access { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public string? Text { get; set; }

    /// <summary>The version that was changed, not used for a new policy</summary>
    public int Version { get; set; }
}

public class CompanyPolicyRowDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Access { get; set; } = string.Empty;
    public DateOnly? ValidUntil { get; set; }

    /// <summary>In how many parts the search sees it</summary>
    public int Passages { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class CompanyPolicyDto : CompanyPolicyRowDto
{
    public string Text { get; set; } = string.Empty;
    public int Version { get; set; }
}
