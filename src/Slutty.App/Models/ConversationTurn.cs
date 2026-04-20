namespace Slutty.App.Models;

public sealed class ConversationTurn
{
    public required string UserText { get; init; }

    public required string AssistantText { get; init; }
}
