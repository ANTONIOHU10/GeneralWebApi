namespace GeneralWebApi.Application.Configuration;

/// <summary>
/// How long the data of a person is kept after the end of the job. Nothing is deleted without an admin who confirms it.
/// These are defaults: what applies is in <see cref="CompanySettings"/>
/// </summary>
public class DataRetentionSettings
{
    public const string SectionName = "DataRetention";

    /// <summary>
    /// Then documents, emergency contact, photo and account can be deleted
    /// </summary>
    public int CleanUpAfterDays { get; set; } = 30;

    /// <summary>
    /// Then everything else can be removed
    /// </summary>
    public int AnonymizeAfterYears { get; set; } = 10;
}
