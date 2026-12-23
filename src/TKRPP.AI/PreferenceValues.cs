namespace TKRPP.AI;

/// <summary>
/// Допустимые значения настроек генерации из контракта PromptSettings.
/// </summary>
public static class PreferenceValues
{
    public const string Brief = "brief";
    public const string Detailed = "detailed";

    public const string Conversational = "conversational";
    public const string Formal = "formal";

    public const string Conspect = "conspect";
    public const string Qa = "qa";

    public static bool IsDetailLevel(string value) => value is Brief or Detailed;

    public static bool IsWritingStyle(string value) => value is Conversational or Formal;

    public static bool IsOutputFormat(string value) => value is Conspect or Qa;
}
