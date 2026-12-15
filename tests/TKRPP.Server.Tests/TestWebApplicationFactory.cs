using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TKRPP.Documents;

namespace TKRPP.Server.Tests;

internal sealed class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly IDocumentParser? _parser;
    private readonly bool _deleteDatabase;

    public TestWebApplicationFactory(IDocumentParser? parser = null, string? databasePath = null)
    {
        _parser = parser;
        DatabasePath = databasePath ?? Path.Combine(
            Path.GetTempPath(),
            "tkrpp-api-tests",
            $"{Guid.NewGuid():N}.db");
        _deleteDatabase = databasePath is null;
    }

    public string DatabasePath { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:DatabasePath", DatabasePath);

        if (_parser is not null)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDocumentParser>();
                services.AddSingleton(_parser);
            });
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (_deleteDatabase)
        {
            TryDelete(DatabasePath);
            TryDelete(DatabasePath + "-wal");
            TryDelete(DatabasePath + "-shm");
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Temp file cleanup is best-effort.
        }
    }
}
