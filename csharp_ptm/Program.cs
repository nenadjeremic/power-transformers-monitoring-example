using System.Text.Json.Serialization;
using csharp_ptm.Data;
using csharp_ptm.Import;
using Microsoft.EntityFrameworkCore;

// "import <path>" runs the data import and exits; without arguments the API starts.
var isImport = args.Length > 0 && args[0] == "import";
if (isImport && args.Length < 2)
{
    Console.Error.WriteLine("Usage: csharp_ptm import <path-to-json-file>");
    return 1;
}

var builder = WebApplication.CreateBuilder(isImport ? args[2..] : args);
if (isImport)
{
    // Keep the command output readable: only EF Core warnings and errors, not every SQL statement.
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
}

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddDbContext<AppDbContext>(options =>
    options
        .UseNpgsql(builder.Configuration.GetConnectionString("Default"))
        .UseSnakeCaseNamingConvention());
builder.Services.AddScoped<TransformerImporter>();

var app = builder.Build();

// Apply pending migrations first, so the schema is up to date for both the API and the import.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

if (isImport)
{
    var path = args[1];
    if (!File.Exists(path))
    {
        Console.Error.WriteLine($"File not found: {Path.GetFullPath(path)}");
        return 1;
    }

    using var scope = app.Services.CreateScope();
    var report = await scope.ServiceProvider.GetRequiredService<TransformerImporter>().ImportAsync(path);
    report.Print(Console.Out);
    return 0;
}

app.MapControllers();
app.Run();
return 0;
