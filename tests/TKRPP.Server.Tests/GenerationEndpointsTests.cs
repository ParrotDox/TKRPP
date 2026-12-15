using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TKRPP.AI;
using TKRPP.Server.Contracts;

namespace TKRPP.Server.Tests;

public sealed class GenerationEndpointsTests
{
    private static readonly CardDraft ValidDraft = new()
    {
        Topic = "Круговорот воды",
        Summary = "Вода меняет состояние.",
        Conspect = "Испарение сменяется конденсацией.",
        Tasks = ["Объясните, как образуются облака."],
        Keywords = ["конденсация"]
    };

    [Fact]
    public async Task Generate_ValidRequest_ReturnsCardDraftAndUsesDefaults()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/v1/generate",
            JsonContent("""{"text":"  Вода испаряется под действием тепла.  "}"""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        using (var document = JsonDocument.Parse(raw))
        {
            var propertyNames = document.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
            Assert.Equal(["topic", "summary", "conspect", "tasks", "keywords"], propertyNames);
        }

        var payload = JsonSerializer.Deserialize<CardDraftResponse>(raw, WebJson);
        Assert.NotNull(payload);
        Assert.Equal("Круговорот воды", payload.Topic);
        Assert.Equal("Вода меняет состояние.", payload.Summary);
        Assert.Equal("Испарение сменяется конденсацией.", payload.Conspect);
        Assert.Equal(["Объясните, как образуются облака."], payload.Tasks);
        Assert.Equal(["конденсация"], payload.Keywords);
        Assert.Equal(1, generator.Calls);
        Assert.Equal("Вода испаряется под действием тепла.", generator.LastInput?.Text);
        Assert.Equal(PreferenceValues.Brief, generator.LastInput?.Preferences.DetailLevel);
        Assert.Equal(PreferenceValues.Formal, generator.LastInput?.Preferences.WritingStyle);
        Assert.Equal(PreferenceValues.Conspect, generator.LastInput?.Preferences.OutputFormat);
        Assert.Equal(string.Empty, generator.LastInput?.Preferences.UserPrompt);
    }

    [Fact]
    public async Task Generate_ValidSettings_PassesThemToGenerator()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/v1/generate",
            JsonContent("""
                {
                  "text": "Текст лекции",
                  "promptSettings": {
                    "detailLevel": "detailed",
                    "writingStyle": "conversational",
                    "outputFormat": "qa",
                    "userPrompt": "Объясни термин «конденсация»."
                  }
                }
                """));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PreferenceValues.Detailed, generator.LastInput?.Preferences.DetailLevel);
        Assert.Equal(PreferenceValues.Conversational, generator.LastInput?.Preferences.WritingStyle);
        Assert.Equal(PreferenceValues.Qa, generator.LastInput?.Preferences.OutputFormat);
        Assert.Equal("Объясни термин «конденсация».", generator.LastInput?.Preferences.UserPrompt);
    }

    [Fact]
    public async Task Generate_MaxTextLength_IsAccepted()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();
        var maxText = new string('a', GenerationRequestValidator.MaxTextLength);

        var response = await client.PostAsync(
            "/api/v1/generate",
            JsonContent(JsonSerializer.Serialize(new { text = maxText })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(maxText, generator.LastInput?.Text);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"text":null}""")]
    [InlineData("""{"text":""}""")]
    [InlineData("""{"text":"   "}""")]
    [InlineData("""{"text":"ok","promptSettings":{"detailLevel":"huge"}}""")]
    [InlineData("""{"text":"ok","promptSettings":{"writingStyle":"rude"}}""")]
    [InlineData("""{"text":"ok","promptSettings":{"outputFormat":"markdown"}}""")]
    [InlineData("""{"text":"ok","extra":1}""")]
    [InlineData("""{"text":"ok","promptSettings":{"unknown":1}}""")]
    public async Task Generate_InvalidRequest_ReturnsValidationError(string json)
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/v1/generate", JsonContent(json));

        await AssertValidationError(response, generator);
    }

    [Fact]
    public async Task Generate_TextTooLong_ReturnsValidationError()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();
        var tooLong = new string('a', GenerationRequestValidator.MaxTextLength + 1);

        var response = await client.PostAsync(
            "/api/v1/generate",
            JsonContent(JsonSerializer.Serialize(new { text = tooLong })));

        await AssertValidationError(response, generator);
    }

    [Fact]
    public async Task Generate_UserPromptTooLong_ReturnsValidationError()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();
        var tooLong = new string('a', GenerationRequestValidator.MaxUserPromptLength + 1);

        var response = await client.PostAsync(
            "/api/v1/generate",
            JsonContent(JsonSerializer.Serialize(new
            {
                text = "ok",
                promptSettings = new { userPrompt = tooLong }
            })));

        await AssertValidationError(response, generator);
    }

    [Fact]
    public async Task Generate_MalformedJson_ReturnsValidationError()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/v1/generate", JsonContent("{broken"));

        await AssertValidationError(response, generator);
    }

    [Fact]
    public async Task Generate_NonJsonContentType_ReturnsValidationError()
    {
        var generator = new FakeCardGenerator(GenerationResult.Ok(ValidDraft));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/v1/generate",
            new StringContent("""{"text":"ok"}""", Encoding.UTF8, "text/plain"));

        await AssertValidationError(response, generator);
    }

    [Theory]
    [InlineData(GenerationErrorCode.Network, HttpStatusCode.BadGateway, ApiErrorCodes.Network)]
    [InlineData(GenerationErrorCode.InvalidResponse, HttpStatusCode.BadGateway, ApiErrorCodes.AiResponse)]
    [InlineData(GenerationErrorCode.Timeout, HttpStatusCode.GatewayTimeout, ApiErrorCodes.Timeout)]
    [InlineData(GenerationErrorCode.NotConfigured, HttpStatusCode.InternalServerError, ApiErrorCodes.Internal)]
    public async Task Generate_GeneratorError_IsMappedToContractError(
        GenerationErrorCode generatorError,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        var generator = new FakeCardGenerator(GenerationResult.Fail(generatorError));
        using var factory = CreateFactory(generator);
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/v1/generate",
            JsonContent("""{"text":"Вода испаряется."}"""));

        Assert.Equal(expectedStatus, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal(expectedCode, error?.Error);
        Assert.False(string.IsNullOrWhiteSpace(error?.Message));
    }

    private static async Task AssertValidationError(HttpResponseMessage response, FakeCardGenerator generator)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal(ApiErrorCodes.Validation, error?.Error);
        Assert.False(string.IsNullOrWhiteSpace(error?.Message));
        Assert.Equal(0, generator.Calls);
    }

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static StringContent JsonContent(string json) =>
        new(json, Encoding.UTF8, "application/json");

    private static WebApplicationFactory<Program> CreateFactory(ICardGenerator generator) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ICardGenerator>();
                services.AddSingleton(generator);
            }));

    private sealed class FakeCardGenerator(GenerationResult result) : ICardGenerator
    {
        public int Calls { get; private set; }

        public GenerationInput? LastInput { get; private set; }

        public Task<GenerationResult> GenerateAsync(
            GenerationInput input,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastInput = input;
            return Task.FromResult(result);
        }
    }
}
