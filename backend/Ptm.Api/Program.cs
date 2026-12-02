using System.Text.Json.Serialization;
using Ptm.Api.Data;
using Ptm.Api.Import;
using Microsoft.EntityFrameworkCore;

// "import <path>" runs the data import and exits; without arguments the API starts.
var isImport = ImportCommand.IsRequested(args);
if (isImport && ImportCommand.CheckArguments(args) is { } exitCode)
{
    return exitCode;
}

var builder = WebApplication.CreateBuilder(isImport ? ImportCommand.ConfigurationArguments(args) : args);
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddDbContext<AppDbContext>(options =>
    options
        .UseNpgsql(builder.Configuration.GetConnectionString("Default"))
        .UseSnakeCaseNamingConvention());
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
if (isImport)
{
    ImportCommand.ConfigureServices(builder);
}

var app = builder.Build();

// Apply pending migrations first, so the schema is up to date for both the API and the import.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

if (isImport)
{
    return await ImportCommand.RunAsync(app.Services, args);
}

app.MapControllers();

// 200 "Healthy" when the API runs and can reach the database; 503 otherwise. Used by docker compose.
app.MapHealthChecks("/api/health");

app.Run();
return 0;

// Lets the API tests start the application with WebApplicationFactory<Program>.
public partial class Program;
