namespace Lunaria.Game.Player.Persistence.Entities;

public enum SocialRelationKind
{
    Friend,
    Application,
    Block
}

public sealed class SocialRelation
{
    public long RoleId { get; set; }
    public long PeerId { get; set; }
    public SocialRelationKind Kind { get; set; }
    public long Since { get; set; }
    public byte[] Remark { get; set; } = [];
}

public sealed class ChatConversation
{
    public long RoleId { get; set; }
    public long PeerId { get; set; }
    public long LastReceived { get; set; }
    public long LastRead { get; set; }
    public uint LastMessageTime { get; set; }
    public long LastSentMilliseconds { get; set; }
    public bool Hidden { get; set; }
}

public sealed class ChatMessage
{
    public long Id { get; set; }
    public long Sender { get; set; }
    public long Receiver { get; set; }
    public uint Type { get; set; }
    public string Content { get; set; } = "";
    public uint Emoji { get; set; }
    public uint SentAt { get; set; }
}
