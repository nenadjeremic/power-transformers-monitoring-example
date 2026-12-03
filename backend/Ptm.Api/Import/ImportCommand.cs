using Ptm.Api.Import.Persistence;

namespace Ptm.Api.Import;

/// <summary>The "import &lt;path&gt;" command-line mode: runs the import, prints the report and exits.</summary>
public static class ImportCommand
{
    public static bool IsRequested(string[] args) => args.Length > 0 && args[0] == "import";

    /// <summary>Checks the arguments; returns an exit code when the command cannot run, otherwise null.</summary>
    public static int? CheckArguments(string[] args)
    {
        if (args.Length >= 2)
        {
            return null;
        }

        Console.Error.WriteLine("Usage: Ptm.Api import <path-to-json-file>");
        return 1;
    }

    /// <summary>Arguments after the file path are passed on as configuration.</summary>
    public static string[] ConfigurationArguments(string[] args) => args[2..];

    public static void ConfigureServices(WebApplicationBuilder builder)
    {
        // Keep the command output readable: only EF Core warnings and errors, not every SQL statement.
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);

        builder.Services.AddScoped<TransformerImporter>();
        builder.Services.AddScoped<TransformerWriter>();
        builder.Services.AddScoped<ReadingBulkWriter>();
    }

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        var path = args[1];
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"File not found: {Path.GetFullPath(path)}");
            return 1;
        }

        using var scope = services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<TransformerImporter>().ImportAsync(path);
        report.Print(Console.Out);

        // A non-zero exit code marks the import as failed, so docker compose does not start the API on partial data.
        return report.FileError is null ? 0 : 1;
    }
}
