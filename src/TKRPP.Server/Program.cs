using Microsoft.AspNetCore.Http.Features;
using TKRPP.AI;
using TKRPP.Documents;
using TKRPP.Server.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = ApiEndpoints.MaxUploadBytes;
});

builder.Services.AddSingleton<IDocumentParser, DocumentParser>();

var aiSection = builder.Configuration.GetSection("Ai");
var timeoutSeconds = int.TryParse(aiSection["TimeoutSeconds"], out var parsedSeconds) && parsedSeconds > 0
    ? parsedSeconds
    : 30;
var aiOptions = new AiOptions
{
    ApiKey = aiSection["ApiKey"],
    BaseUrl = aiSection["BaseUrl"],
    Model = aiSection["Model"],
    Timeout = TimeSpan.FromSeconds(timeoutSeconds),
    UseJsonMode = !bool.TryParse(aiSection["UseJsonMode"], out var useJsonMode) || useJsonMode
};
builder.Services.AddSingleton(aiOptions);
builder.Services.AddHttpClient<ICardGenerator, OpenAiCompatibleCardGenerator>(client =>
{
    client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
});

var app = builder.Build();

app.UseExceptionHandler(handler => handler.Run(ApiEndpoints.HandleUnhandledExceptionAsync));

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapApi();
app.MapGenerationApi();

app.Run();

/// <summary>Точка входа для интеграционных тестов (WebApplicationFactory).</summary>
public partial class Program;
