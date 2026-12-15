using Microsoft.AspNetCore.Http.Features;
using TKRPP.Documents;
using TKRPP.Server.Endpoints;
using TKRPP.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = ApiEndpoints.MaxUploadBytes;
});

builder.Services.AddSingleton<IDocumentParser, DocumentParser>();

var configuredDatabasePath = builder.Configuration["Storage:DatabasePath"];
var databasePath = string.IsNullOrWhiteSpace(configuredDatabasePath)
    ? Path.Combine(builder.Environment.ContentRootPath, "data", "tkrpp.db")
    : Path.GetFullPath(configuredDatabasePath, builder.Environment.ContentRootPath);
builder.Services.AddSingleton<ILibraryStore>(_ => new SqliteLibraryStore(databasePath));

var app = builder.Build();

// Инициализируем SQLite при старте приложения: файл и схема создаются при первом запуске.
app.Services.GetRequiredService<ILibraryStore>();

app.UseExceptionHandler(handler => handler.Run(ApiEndpoints.HandleUnhandledExceptionAsync));

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapApi();
app.MapLibraryApi();

app.Run();

/// <summary>Точка входа для интеграционных тестов (WebApplicationFactory).</summary>
public partial class Program;
