using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.DTOs.Policies;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.PoliciesRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class CompanyPolicyTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public CompanyPolicyTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        // Of its own, because the search reads all policies
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(new SqlConnectionStringBuilder(dbFixture.ConnectionString) { InitialCatalog = "CompanyPolicies" }.ConnectionString)
            .Options;
    }

    [Fact]
    public async Task Vectors_Are_Kept_And_Only_Calculated_For_What_Changed()
    {
        await using (var db = new ApplicationDbContext(_options))
            await db.Database.MigrateAsync();
        var leave = await SaveAsync(null, "Leave", "## Annual\nTwenty days\n\n## Illness\nCall before ten");
        var secret = await SaveAsync(null, "Raises", "## Yearly\nBetween 2 and 4", "manager");

        var model = new CountingModel("one");
        var search = Search(model);
        var retriever = await search.GetAsync(SearchStrategy.Vectors);
        Assert.Equal(["Call before ten", "Twenty days"], retriever.Search("?", "user", 5).Select(p => p.Text).Order());
        Assert.Equal(3, retriever.Search("?", "manager", 5).Count);
        Assert.Equal(3, model.Passages.Count);
        Assert.Same(retriever, await search.GetAsync(SearchStrategy.Vectors));

        // After a restart nothing is calculated again, and the vectors are exactly the same
        var restarted = new CountingModel("one");
        Assert.Equal(Scores(retriever), Scores(await Search(restarted).GetAsync(SearchStrategy.Vectors)));
        Assert.Empty(restarted.Passages);

        // The running search notices the change, and only the changed passage goes through the model
        model.Passages.Clear();
        var changed = await SaveAsync(leave.Id, "Leave", "## Annual\nTwenty-two days\n\n## Illness\nCall before ten", version: leave.Version);
        Assert.Contains((await search.GetAsync(SearchStrategy.Vectors)).Search("?", "user", 5), p => p.Text == "Twenty-two days");
        Assert.Equal(["Leave. Annual. Twenty-two days"], model.Passages);
        Assert.Equal(3, await CountPassagesAsync());

        // Another model needs all vectors again, and the old ones go
        var other = new CountingModel("two");
        await Search(other).GetAsync(SearchStrategy.Vectors);
        Assert.Equal(3, other.Passages.Count);
        Assert.Equal(3, await CountPassagesAsync());

        // Who has opened the old version cannot overwrite the new one
        await Assert.ThrowsAsync<InvalidOperationException>(() => SaveAsync(leave.Id, "Leave", "## Annual\nNone", version: leave.Version));
        Assert.Equal(changed.Text, (await RunAsync(s => s.GetAsync(leave.Id))).Text);

        await RunAsync(async s => { await s.DeleteAsync(secret.Id, "1"); return 0; });
        Assert.Equal(2, (await search.GetAsync(SearchStrategy.Keywords)).Search("between twenty call", "manager", 5).Count);
        Assert.Equal(2, await CountPassagesAsync());

        // The first policies are only for a new database
        await RunAsync(async s => { await s.ImportAsync("does not matter"); return 0; });
        Assert.Single(await RunAsync(s => s.GetAllAsync()));
    }

    private static List<float> Scores(IRetriever retriever) =>
        ((VectorRetriever)retriever).SearchWithScores("?", "manager", 5).Select(p => p.Score).ToList();

    private Task<CompanyPolicyDto> SaveAsync(int? id, string title, string text, string access = "all", int version = 0) =>
        RunAsync(s => s.SaveAsync(id, new SaveCompanyPolicyDto { Title = title, Access = access, Text = text, Version = version }, "1"));

    private async Task<T> RunAsync<T>(Func<ICompanyPolicyService, Task<T>> run)
    {
        await using var db = new ApplicationDbContext(_options);
        return await run(new CompanyPolicyService(new CompanyPolicyRepository(db), NullLogger<CompanyPolicyService>.Instance));
    }

    private async Task<int> CountPassagesAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        return await db.PolicyPassages.CountAsync();
    }

    private AssistantSearch Search(IEmbeddingModel model) => new(
        new ServiceCollection()
            .AddScoped(_ => new ApplicationDbContext(_options))
            .AddScoped<ICompanyPolicyRepository, CompanyPolicyRepository>()
            .BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
        () => model, NullLogger<AssistantSearch>.Instance);

    private sealed class CountingModel(string name) : IEmbeddingModel
    {
        public List<string> Passages { get; } = [];
        public string Name => name;
        public float[] EmbedQuestion(string text) => [0.6f, 0.8f];

        public float[] EmbedPassage(string text)
        {
            Passages.Add(text);
            return [1f / text.Length, 1f / 3];
        }
    }
}
