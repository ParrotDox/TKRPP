using TKRPP.Documents;

namespace TKRPP.Server.Contracts;

public sealed record HealthResponse(string Status);

public sealed record ParseResponse(string Text);

/// <summary>
/// Тело любой ошибки API. <see cref="Message"/> – готовый текст для показа пользователю.
/// </summary>
public sealed record ApiError(string Error, string Message);

public static class ApiErrorCodes
{
    public const string NoFile = "ERR_NO_FILE";
    public const string UnsupportedFormat = "ERR_UNSUPPORTED_FORMAT";
    public const string BadFile = "ERR_BAD_FILE";
    public const string EmptyFile = "ERR_EMPTY_FILE";
    public const string NoText = "ERR_NO_TEXT";
    public const string TooLarge = "ERR_TOO_LARGE";
    public const string Validation = "ERR_VALIDATION";
    public const string Network = "ERR_NETWORK";
    public const string AiResponse = "ERR_AI_RESPONSE";
    public const string Timeout = "ERR_TIMEOUT";
    public const string NotFound = "ERR_NOT_FOUND";
    public const string Internal = "ERR_INTERNAL";
}

/// <summary>
/// Готовые ответы с ошибками: код, HTTP-статус и сообщение для UI.
/// Коды зафиксированы в docs/architecture/module-interfaces.md.
/// </summary>
public static class ApiErrors
{
    public static ApiError NoFileError { get; } = new(
        ApiErrorCodes.NoFile, "Файл не передан. Выберите файл PDF или TXT.");

    public static ApiError UnsupportedFormatError { get; } = new(
        ApiErrorCodes.UnsupportedFormat, "Поддерживаются только файлы PDF и TXT.");

    public static ApiError BadFileError { get; } = new(
        ApiErrorCodes.BadFile, "Не удалось прочитать файл: он повреждён или не является PDF/TXT.");

    public static ApiError EmptyFileError { get; } = new(
        ApiErrorCodes.EmptyFile, "Файл пуст.");

    public static ApiError NoTextError { get; } = new(
        ApiErrorCodes.NoText, "Не удалось извлечь текст из файла.");

    public static ApiError TooLargeError { get; } = new(
        ApiErrorCodes.TooLarge, "Файл больше 25 Мб.");

    public static ApiError ValidationError { get; } = new(
        ApiErrorCodes.Validation, "Проверьте обязательные поля, длину и формат значений.");

    public static ApiError NetworkError { get; } = new(
        ApiErrorCodes.Network, "Сервис ИИ недоступен.");

    public static ApiError AiResponseError { get; } = new(
        ApiErrorCodes.AiResponse, "Сервис ИИ вернул неполную карточку.");

    public static ApiError TimeoutError { get; } = new(
        ApiErrorCodes.Timeout, "Сервис ИИ не ответил за отведённое время (30 секунд).");

    public static ApiError AiNotConfiguredError { get; } = new(
        ApiErrorCodes.Internal, "Сервис ИИ не настроен.");

    public static ApiError NotFoundError { get; } = new(
        ApiErrorCodes.NotFound, "Колода или карточка не найдена.");

    public static ApiError InternalError { get; } = new(
        ApiErrorCodes.Internal, "Внутренняя ошибка сервера.");

    public static IResult Validation() => Fail(StatusCodes.Status400BadRequest, ValidationError);

    public static IResult NotFound() => Fail(StatusCodes.Status404NotFound, NotFoundError);

    public static IResult NoFile() => Fail(StatusCodes.Status400BadRequest, NoFileError);

    public static IResult UnsupportedFormat() => Fail(StatusCodes.Status400BadRequest, UnsupportedFormatError);

    public static IResult TooLarge() => Fail(StatusCodes.Status413PayloadTooLarge, TooLargeError);

    public static IResult Network() => Fail(StatusCodes.Status502BadGateway, NetworkError);

    public static IResult AiResponse() => Fail(StatusCodes.Status502BadGateway, AiResponseError);

    public static IResult Timeout() => Fail(StatusCodes.Status504GatewayTimeout, TimeoutError);

    public static IResult AiNotConfigured() => Fail(StatusCodes.Status500InternalServerError, AiNotConfiguredError);

    public static IResult Internal() => Fail(StatusCodes.Status500InternalServerError, InternalError);

    public static IResult FromParseError(ParseErrorCode error) => error switch
    {
        ParseErrorCode.BadFile => Fail(StatusCodes.Status400BadRequest, BadFileError),
        ParseErrorCode.EmptyFile => Fail(StatusCodes.Status400BadRequest, EmptyFileError),
        ParseErrorCode.NoText => Fail(StatusCodes.Status400BadRequest, NoTextError),
        ParseErrorCode.UnsupportedFormat => Fail(StatusCodes.Status400BadRequest, UnsupportedFormatError),
        _ => Fail(StatusCodes.Status500InternalServerError, InternalError)
    };

    private static IResult Fail(int statusCode, ApiError error) =>
        Results.Json(error, statusCode: statusCode);
}
