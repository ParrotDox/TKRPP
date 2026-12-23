using Microsoft.AspNetCore.Http.Features;
using TKRPP.AI;
using TKRPP.Documents;
using TKRPP.Server.Endpoints;
using TKRPP.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = ApiEndpoints.MaxUploadBytes;
});

builder.Services.AddSingleton<IDocumentParser, DocumentParser>();

var aiSection = builder.Configuration.GetSection("Ai");
var timeoutSeconds = int.TryParse(aiSection["TimeoutSeconds"], out var parsedSeconds) && parsedSeconds > 0
    ? Math.Min(parsedSeconds, AiOptions.MaximumTimeoutSeconds)
    : AiOptions.MaximumTimeoutSeconds;
var aiOptions = new AiOptions
{
    ApiKey = aiSection["ApiKey"],
    BaseUrl = aiSection["BaseUrl"],
    Model = aiSection["Model"],
    Timeout = TimeSpan.FromSeconds(timeoutSeconds),
    UseJsonMode = !bool.TryParse(aiSection["UseJsonMode"], out var useJsonMode) || useJsonMode,
    LogResponses = bool.TryParse(aiSection["LogResponses"], out var logResponses) && logResponses
};
builder.Services.AddSingleton(aiOptions);
builder.Services.AddHttpClient<ICardGenerator, OpenAiCompatibleCardGenerator>(client =>
{
    client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
});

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
app.MapGenerationApi();
app.MapLibraryApi();

app.Run();

/// <summary>Точка входа для интеграционных тестов (WebApplicationFactory).</summary>
public partial class Program;
