using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TKRPP.AI;
using TKRPP.Server.Contracts;

namespace TKRPP.Server.Endpoints;

public static class GenerationEndpoints
{
    private static readonly JsonSerializerOptions RequestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static void MapGenerationApi(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/v1").MapPost("/generate", GenerateAsync);
    }

    private static async Task<IResult> GenerateAsync(
        HttpContext context,
        ICardGenerator generator,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!context.Request.HasJsonContentType())
        {
            return ApiErrors.Validation();
        }

        string body;
        using (var reader = new StreamReader(
                   context.Request.Body,
                   Encoding.UTF8,
                   detectEncodingFromByteOrderMarks: true,
                   leaveOpen: true))
        {
            body = await reader.ReadToEndAsync(cancellationToken);
        }

        GenerationRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<GenerationRequest>(body, RequestJsonOptions);
        }
        catch (JsonException)
        {
            return ApiErrors.Validation();
        }

        if (!GenerationRequestValidator.TryValidate(request, out var input) || input is null)
        {
            return ApiErrors.Validation();
        }

        GenerationResult result;
        try
        {
            result = await generator.GenerateAsync(input, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Results.Empty;
        }

        if (result.IsSuccess && result.Draft is not null)
        {
            var draft = result.Draft;
            return Results.Ok(new CardDraftResponse(
                draft.Topic,
                draft.Summary,
                draft.Conspect,
                draft.Tasks,
                draft.Keywords));
        }

        var logger = loggerFactory.CreateLogger("Api.Generate");
        if (result.Error == GenerationErrorCode.NotConfigured)
        {
            logger.LogError("Generation is not configured: set Ai__ApiKey, Ai__BaseUrl and Ai__Model");
        }
        else
        {
            logger.LogWarning("Generation failed with {Error}", result.Error);
        }

        return MapError(result.Error);
    }

    private static IResult MapError(GenerationErrorCode error) => error switch
    {
        GenerationErrorCode.Network => ApiErrors.Network(),
        GenerationErrorCode.InvalidResponse => ApiErrors.AiResponse(),
        GenerationErrorCode.Timeout => ApiErrors.Timeout(),
        GenerationErrorCode.NotConfigured => ApiErrors.AiNotConfigured(),
        _ => ApiErrors.Internal()
    };
}
