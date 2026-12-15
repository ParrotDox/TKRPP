namespace TKRPP.AI;

/// <summary>
/// Проверенный вход генерации: извлечённый из файла текст и настройки.
/// </summary>
public sealed record GenerationInput(string Text, GenerationPreferences Preferences);
