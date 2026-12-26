namespace LibApp.Core.Policies;

/// <summary>
/// Структурированная ошибка политики: код и аргументы подстановки.
/// Текст собирается в слое представления через <see cref="PolicyErrorFormatter"/>.
/// </summary>
public sealed record PolicyError(PolicyErrorCode Code, params object?[] Args);
