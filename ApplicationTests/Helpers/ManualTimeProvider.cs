namespace LibApp.ApplicationTests.Helpers;

/// <summary>
/// Управляемые UTC-часы для тестов сценариев с задержкой (срок брони, сроки выдачи).
/// Позволяет сдвигать время без реального ожидания.
/// </summary>
public sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _utcNow = start;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow += delta;
}
