namespace Dalan.Admin.Contact;

/// <summary>A reply in a support conversation. The admin actor is kept for audit and omitted from user responses.</summary>
public sealed class SupportReply
{
    public long Id { get; set; }
    public long ConversationId { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset At { get; set; }
    public long? AdminId { get; set; }
    public Guid? RequestId { get; set; }
}
