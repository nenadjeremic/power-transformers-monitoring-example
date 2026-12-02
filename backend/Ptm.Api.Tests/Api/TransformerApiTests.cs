using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Ptm.Api.Models;
using Ptm.Api.Tests.Database;
using Ptm.Api.Transformers;

namespace Ptm.Api.Tests.Api;

/// <summary>The transformer table endpoints, through HTTP, against PostgreSQL.</summary>
public class TransformerApiTests(PostgresContainer postgres) : IAsyncLifetime
{
    private const string Url = "/api/assets/power-transformers";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Inserted in this order, so ids (the tie-break of every sort) follow it.
    private static readonly PowerTransformer[] Seed =
    [
        new() { AssetId = 1, Name = "Ashbury Grid T1", Region = "York", Health = TransformerHealth.Good },
        new() { AssetId = 2, Name = "Ashbury Grid T2", Region = "Leeds", Health = TransformerHealth.Critical },
        new() { AssetId = 3, Name = "Belgate Primary T1", Region = null, Health = TransformerHealth.Excellent },
        new() { AssetId = 4, Name = "Cobham 50% Grid", Region = "York", Health = TransformerHealth.Poor },
        new() { AssetId = 5, Name = "Cobham 500 Grid", Region = "Leeds", Health = TransformerHealth.Fair },
        new() { AssetId = 6, Name = "Dunmore Primary T1", Region = "Bristol", Health = TransformerHealth.Critical },
        new() { AssetId = 7, Name = "Elmwood Bulk T1", Region = "Bristol", Health = TransformerHealth.Good },
    ];

    private WebApplicationFactory<Program> factory = null!;
    private HttpClient client = null!;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = PostgresContainer.CreateDbContext(connectionString))
        {
            foreach (var transformer in Seed)
            {
                db.PowerTransformers.Add(transformer);
                await db.SaveChangesAsync();
            }
        }

        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Default", connectionString));
        client = factory.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Paging_ReturnsEveryTransformerExactlyOnceAcrossPages()
    {
        var pages = new[] { await GetAsync("pageSize=3&page=1"), await GetAsync("pageSize=3&page=2"), await GetAsync("pageSize=3&page=3") };

        Assert.All(pages, p => Assert.Equal(7, p.Total));
        Assert.Equal([3, 3, 1], pages.Select(p => p.Items.Count));
        // No row repeated or missing between pages. (The exact name order is the database collation's.)
        Assert.Equal(Seed.Select(t => t.AssetId).Order(), pages.SelectMany(p => p.Items).Select(t => t.AssetId).Order());
    }

    [Theory]
    [InlineData("ashbury GRID", new[] { "Ashbury Grid T1", "Ashbury Grid T2" })]  // case-insensitive substring
    [InlineData("50%", new[] { "Cobham 50% Grid" })]                             // % is literal, not a wildcard
    [InlineData("nothing like this", new string[0])]
    public async Task Search_MatchesPartOfTheNameIgnoringCase(string search, string[] expected)
    {
        var page = await GetAsync($"search={Uri.EscapeDataString(search)}");

        Assert.Equal(expected, Names(page));
        Assert.Equal(expected.Length, page.Total);
    }

    [Fact]
    public async Task Filters_CombineSearchRegionsAndHealth()
    {
        var page = await GetAsync("search=grid&region=York&region=Leeds&health=Poor&health=Critical");

        Assert.Equal(["Ashbury Grid T2", "Cobham 50% Grid"], Names(page));
    }

    [Fact]
    public async Task SortByHealth_OrdersBySeverityNotAlphabetically()
    {
        var page = await GetAsync("sort=health&dir=desc");

        Assert.Equal(
            [TransformerHealth.Critical, TransformerHealth.Critical, TransformerHealth.Poor, TransformerHealth.Fair,
             TransformerHealth.Good, TransformerHealth.Good, TransformerHealth.Excellent],
            page.Items.Select(t => t.Health));
    }

    [Theory]
    [InlineData("asc", new[] { "Bristol", "Bristol", "Leeds", "Leeds", "York", "York", null })]
    [InlineData("desc", new[] { "York", "York", "Leeds", "Leeds", "Bristol", "Bristol", null })]
    public async Task SortByRegion_PutsTransformersWithoutRegionLast(string dir, string?[] expected)
    {
        var page = await GetAsync($"sort=region&dir={dir}");

        Assert.Equal(expected, page.Items.Select(t => t.Region));
    }

    [Theory]
    [InlineData("pageSize=101")]
    [InlineData("sort=voltage")]
    [InlineData("health=7")]
    public async Task InvalidParameters_AreRejectedWith400(string query)
    {
        var response = await client.GetAsync($"{Url}?{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Regions_AreDistinctSortedAndWithoutMissingOnes()
    {
        var regions = await client.GetFromJsonAsync<string[]>($"{Url}/regions", TestContext.Current.CancellationToken);

        Assert.Equal(["Bristol", "Leeds", "York"], regions!);
    }

    private async Task<PagedResult<TransformerListItem>> GetAsync(string query)
    {
        var result = await client.GetFromJsonAsync<PagedResult<TransformerListItem>>(
            $"{Url}?{query}", JsonOptions, TestContext.Current.CancellationToken);
        return result!;
    }

    private static string[] Names(PagedResult<TransformerListItem> page) => page.Items.Select(t => t.Name).ToArray();
}
