using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Ptm.Api.Models;
using Ptm.Api.Tests.Database;
using Ptm.Api.Voltage;

namespace Ptm.Api.Tests.Api;

/// <summary>The voltage chart endpoint, through HTTP, against PostgreSQL.</summary>
public class VoltageApiTests(PostgresContainer postgres) : IAsyncLifetime
{
    private const string Url = "/api/assets/power-transformers/voltage";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly DateTime Day1 = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day2 = Day1.AddDays(1);

    private int first;
    private int second;
    private WebApplicationFactory<Program> factory = null!;
    private HttpClient client = null!;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = PostgresContainer.CreateDbContext(connectionString))
        {
            var t1 = new PowerTransformer { AssetId = 1, Name = "Ashbury Grid T1", Health = TransformerHealth.Good };
            var t2 = new PowerTransformer { AssetId = 2, Name = "Belgate Primary T1", Health = TransformerHealth.Fair };
            db.PowerTransformers.AddRange(t1, t2);
            await db.SaveChangesAsync();
            (first, second) = (t1.Id, t2.Id);

            // First transformer: two days of hourly readings, 33000 + hour on day 1 (05:00 missing) and
            // 34000 + hour on day 2, plus one reading just before and one just after the two days.
            for (var hour = 0; hour < 24; hour++)
            {
                if (hour != 5)
                {
                    db.VoltageReadings.Add(Reading(first, Day1.AddHours(hour), 33000 + hour));
                }

                db.VoltageReadings.Add(Reading(first, Day2.AddHours(hour), 34000 + hour));
            }

            db.VoltageReadings.Add(Reading(first, Day1.AddHours(-1), 1000));
            db.VoltageReadings.Add(Reading(first, Day2.AddDays(1), 1000));

            // Second transformer: a single reading on day 2.
            db.VoltageReadings.Add(Reading(second, Day2.AddHours(12), 30000));
            await db.SaveChangesAsync();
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
    public async Task DailyBuckets_AggregateOnlyReadingsInsideTheRange()
    {
        var chart = await GetAsync($"id={second}&id={first}&bucket=day&from=2026-09-01T00:00:00Z&to=2026-09-03T00:00:00Z");

        // Series in the requested order; the readings just outside [from, to) are not counted.
        Assert.Equal([second, first], chart.Series.Select(s => s.Id));
        var day1 = chart.Series[1].Points[0];
        var day2 = chart.Series[1].Points[1];
        Assert.Equal(2, chart.Series[1].Points.Count);
        Assert.Equal((Day1, 23L, 33000f, 33023f), (day1.Time, day1.Count, day1.Min, day1.Max));
        Assert.Equal(33000 + (276 - 5) / 23.0, day1.Avg, 3);
        Assert.Equal((Day2, 24L, 34011.5), (day2.Time, day2.Count, day2.Avg));

        var single = Assert.Single(chart.Series[0].Points);
        Assert.Equal((Day2, 30000.0), (single.Time, single.Avg));
    }

    [Fact]
    public async Task HourlyBuckets_LeaveOutHoursWithoutReadings()
    {
        var chart = await GetAsync($"id={first}&bucket=hour&from=2026-09-01T03:00:00Z&to=2026-09-01T08:00:00Z");

        Assert.Equal([3, 4, 6, 7], chart.Series[0].Points.Select(p => p.Time.Hour));
    }

    [Fact]
    public async Task WithoutRange_ReturnsTheSevenDaysUpToTheLatestReading()
    {
        var chart = await GetAsync($"id={first}&id={second}&bucket=day");

        // The latest reading is at 2026-09-03 00:00, long before today.
        var to = new DateTime(2026, 9, 3, 1, 0, 0, DateTimeKind.Utc);
        Assert.Equal((to.AddDays(-7), to), (chart.From, chart.To));
        Assert.Equal(Day2.AddDays(1), chart.Series[0].Points[^1].Time);
    }

    [Theory]
    [InlineData("")]                                                                       // no transformer
    [InlineData("id=1&id=2&id=3&id=4&id=5&id=6&id=7&id=8&id=9&id=10&id=11")]               // too many
    [InlineData("id=999")]                                                                 // unknown
    [InlineData("id=1&from=2026-09-01T00:00:00Z")]                                         // only one end
    [InlineData("id=1&bucket=hour&from=2026-08-01T00:00:00Z&to=2026-09-02T00:00:00Z")]     // 32 days of hours
    public async Task InvalidParameters_AreRejectedWith400(string query)
    {
        var response = await client.GetAsync($"{Url}?{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static VoltageReading Reading(int transformerId, DateTime timestamp, float voltage) =>
        new() { TransformerId = transformerId, Timestamp = timestamp, Voltage = voltage };

    private async Task<VoltageChart> GetAsync(string query)
    {
        var result = await client.GetFromJsonAsync<VoltageChart>(
            $"{Url}?{query}", JsonOptions, TestContext.Current.CancellationToken);
        return result!;
    }
}
