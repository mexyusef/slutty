namespace Slutty.App.Models;

public sealed class SessionEvent
{
    public required DateTimeOffset Timestamp { get; init; }

    public required string Message { get; init; }
}
