using System.Net;
using System.Text;
using System.Text.Json;
using TKRPP.AI;

namespace TKRPP.AI.Tests;

public sealed class OpenAiCompatibleCardGeneratorTests
{
    private const string ValidDraftJson =
        """{"topic":"Тема","summary":"Итог","conspect":"Конспект","tasks":["Задание"],"keywords":["ключ"]}""";

    private static readonly GenerationInput Input = new(
        "Вода испаряется под действием тепла.",
        new GenerationPreferences { UserPrompt = "Кратко" });

    [Fact]
    public async Task GenerateAsync_NotConfigured_DoesNotCallHttp()
    {
        var handler = new StubHandler((_, _) => throw new InvalidOperationException("HTTP не должен вызываться"));
        using var client = new HttpClient(handler);
        var generator = new OpenAiCompatibleCardGenerator(client, new AiOptions());

        var result = await generator.GenerateAsync(Input);

        Assert.False(result.IsSuccess);
        Assert.Equal(GenerationErrorCode.NotConfigured, result.Error);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task GenerateAsync_Success_SendsOpenAiCompatibleRequestAndReturnsDraft()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(Envelope(ValidDraftJson))));
        using var client = new HttpClient(handler);
        var generator = new OpenAiCompatibleCardGenerator(client, CreateOptions());

        var result = await generator.GenerateAsync(Input);

        Assert.True(result.IsSuccess);
        Assert.Equal(GenerationErrorCode.None, result.Error);
        Assert.Equal("Тема", result.Draft?.Topic);
        Assert.Equal("Итог", result.Draft?.Summary);
        Assert.Equal("Конспект", result.Draft?.Conspect);
        Assert.Equal(["Задание"], result.Draft?.Tasks);
        Assert.Equal(["ключ"], result.Draft?.Keywords);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(
            new Uri("https://llm.example.test/v1/chat/completions"),
            handler.LastRequest?.RequestUri);
        Assert.Equal("Bearer test-key", handler.LastRequest?.Headers.Authorization?.ToString());
        Assert.NotNull(handler.LastBody);
        using var payload = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("test-model", payload.RootElement.GetProperty("model").GetString());
        Assert.Equal("json_object", payload.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        var messages = payload.RootElement.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Contains("Вода испаряется", messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task GenerateAsync_JsonModeDisabled_OmitsResponseFormat()
    {
        var options = new AiOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://llm.example.test/v1",
            Model = "test-model",
            UseJsonMode = false
        };
        var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(Envelope(ValidDraftJson))));
        using var client = new HttpClient(handler);
        var generator = new OpenAiCompatibleCardGenerator(client, options);

        var result = await generator.GenerateAsync(Input);

        Assert.True(result.IsSuccess);
        using var payload = JsonDocument.Parse(handler.LastBody!);
        Assert.False(payload.RootElement.TryGetProperty("response_format", out _));
    }

    [Fact]
    public async Task GenerateAsync_HttpError_ReturnsNetwork()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var client = new HttpClient(handler);
        var generator = new OpenAiCompatibleCardGenerator(client, CreateOptions());

        var result = await generator.GenerateAsync(Input);

        Assert.False(result.IsSuccess);
        Assert.Equal(GenerationErrorCode.Network, result.Error);
    }

    [Fact]
    public async Task GenerateAsync_RequestException_ReturnsNetwork()
    {
        var handler = new StubHandler((_, _) => throw new HttpRequestException("DNS error"));
        using var client = new HttpClient(handler);
        var generator = new OpenAiCompatibleCardGenerator(client, CreateOptions());

        var result = await generator.GenerateAsync(Input);

        Assert.False(result.IsSuccess);
        Assert.Equal(GenerationErrorCode.Network, result.Error);
    }

    [Fact]
    public async Task GenerateAsync_MalformedProviderResponse_ReturnsInvalidResponse()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse("не JSON")));
        using var client = new HttpClient(handler);
        var generator = new OpenAiCompatibleCardGenerator(client, CreateOptions());

        var result = await generator.GenerateAsync(Input);

        Assert.False(result.IsSuccess);
        Assert.Equal(GenerationErrorCode.InvalidResponse, result.Error);
    }

    [Fact]
    public async Task GenerateAsync_Timeout_ReturnsTimeout()
    {
        var options = new AiOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://llm.example.test/v1",
            Model = "test-model",
            Timeout = TimeSpan.FromMilliseconds(50)
        };
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return JsonResponse(Envelope(ValidDraftJson));
        });
        using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        var generator = new OpenAiCompatibleCardGenerator(client, options);

        var result = await generator.GenerateAsync(Input);

        Assert.False(result.IsSuccess);
        Assert.Equal(GenerationErrorCode.Timeout, result.Error);
    }

    [Fact]
    public async Task GenerateAsync_CallerCancelled_PropagatesCancellation()
    {
        var options = new AiOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://llm.example.test/v1",
            Model = "test-model",
            Timeout = TimeSpan.FromSeconds(5)
        };
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return JsonResponse(Envelope(ValidDraftJson));
        });
        using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        var generator = new OpenAiCompatibleCardGenerator(client, options);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => generator.GenerateAsync(Input, cts.Token));
    }

    private static AiOptions CreateOptions() => new()
    {
        ApiKey = "test-key",
        BaseUrl = "https://llm.example.test/v1",
        Model = "test-model"
    };

    private static HttpResponseMessage JsonResponse(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private static string Envelope(string content) =>
        JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new { message = new { content } }
            }
        });

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public HttpRequestMessage? LastRequest { get; private set; }

        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return await handler(request, cancellationToken);
        }
    }
}
