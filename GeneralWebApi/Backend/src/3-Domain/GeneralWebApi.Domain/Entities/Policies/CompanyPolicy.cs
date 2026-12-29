using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Policies;

/// <summary>A document of the company from which the assistant answers. Never one with data of a person.</summary>
public class CompanyPolicy : BaseEntity
{
    public string Title { get; set; } = string.Empty;

    /// <summary>Who can read it: all, or only manager</summary>
    public string Access { get; set; } = string.Empty;

    /// <summary>Last day of a version that was replaced</summary>
    public DateOnly? ValidUntil { get; set; }

    /// <summary>Markdown, a passage for each "## " title</summary>
    public string Text { get; set; } = string.Empty;

    public List<PolicyPassage> Passages { get; set; } = [];
}

/// <summary>
/// A part of a policy with its vector. Always made from the policy, so it can be deleted and calculated again.
/// </summary>
public class PolicyPassage
{
    public int Id { get; set; }
    public int PolicyId { get; set; }
    public CompanyPolicy Policy { get; set; } = null!;
    public string Heading { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;

    /// <summary>Hash of the embedding model and of the text it read: with another one the vector is not valid</summary>
    public string VectorKey { get; set; } = string.Empty;

    /// <summary>The numbers of the vector, 4 bytes each (float32)</summary>
    public byte[] Vector { get; set; } = [];
}
