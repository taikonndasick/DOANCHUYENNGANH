namespace QuanLyKTX.Services;

public sealed record GeminiConnectionSnapshot(string Outcome, DateTimeOffset? CheckedAtUtc, int? HttpStatus);

// Operational status only. Never retain keys, prompts, model output or user identifiers here.
public sealed class GeminiConnectionHealth
{
    private readonly object gate = new();
    private GeminiConnectionSnapshot latest = new("ChuaGoiApi", null, null);
    public GeminiConnectionSnapshot Snapshot { get { lock (gate) return latest; } }
    public void Record(string outcome, int? httpStatus = null)
    {
        lock (gate) latest = new(outcome, DateTimeOffset.UtcNow, httpStatus);
    }
}
