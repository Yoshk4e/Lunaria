using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Microsoft.EntityFrameworkCore;
using Msg;

namespace Lunaria.Game.Player.Persistence;

public sealed class ChatRepository(IDbContextFactory<GameDbContext> factory, GameData assets)
{
    public async Task<IReadOnlyList<ChatConvBrief>> ListAsync(long role)
    {
        await using var db = await factory.CreateDbContextAsync();

        var rows = await db.ChatConversations.AsNoTracking().Where(row => row.RoleId == role && !row.Hidden)
            .OrderByDescending(row => row.LastMessageTime).ThenBy(row => row.PeerId).ToArrayAsync();
        return rows.Select(Brief).ToArray();
    }

    public async Task<ChatConvBrief> CreateAsync(long role, long peer)
    {
        await using var db = await factory.CreateDbContextAsync();
        var row = await ConversationAsync(db, role, peer);
        row.Hidden = false;
        await db.SaveChangesAsync();
        return Brief(row);
    }

    public async Task<SCChatDelConv> DeleteAsync(long role, long peer)
    {
        await using var db = await factory.CreateDbContextAsync();
        var row = await db.ChatConversations.FindAsync(role, peer);
        if (row is null || row.Hidden) return new() { Result = (int)EnmTextCode.EnmTextChatConvNotExist, PeerRoleId = (ulong)peer };

        row.Hidden = true;
        row.LastRead = row.LastReceived;
        await db.SaveChangesAsync();
        return new() { PeerRoleId = (ulong)peer };
    }

    public async Task<SCChatGetMsgList> HistoryAsync(long role, long peer, ulong before, uint count)
    {
        await using var db = await factory.CreateDbContextAsync();

        if (!await db.ChatConversations.AnyAsync(row => row.RoleId == role && row.PeerId == peer && !row.Hidden))
            return new() { Result = (int)EnmTextCode.EnmTextChatConvNotExist, PeerRoleId = (ulong)peer };

        var limit = count == 0 ?
            before == 0 ? assets.Chat.InitialHistoryCount : assets.Chat.HistoryPageCount :
            (int)Math.Min(count, (uint)assets.Chat.InitialHistoryCount);

        var query = db.ChatMessages.AsNoTracking()
            .Where(row => row.Sender == role && row.Receiver == peer || row.Sender == peer && row.Receiver == role);
        if (before != 0 && before <= long.MaxValue) query = query.Where(row => row.Id < (long)before);
        var messages = await query.OrderByDescending(row => row.Id).Take(limit + 1).ToArrayAsync();

        return new() {
            PeerRoleId = (ulong)peer, HasMore = messages.Length > limit,
            Msgs = { messages.Take(limit).Reverse().Select(Message) }
        };
    }

    public async Task<SCChatSendMsg> SendAsync(long role, long peer, CSChatSendMsg request, DateTimeOffset now)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var relation = await db.SocialRelations.FindAsync(role, peer, SocialRelationKind.Friend);

        if (relation is null || await db.SocialRelations.AnyAsync(row => row.Kind == SocialRelationKind.Block
                                                                         && (row.RoleId == role && row.PeerId == peer ||
                                                                             row.RoleId == peer && row.PeerId == role)))
            return new() { Result = (int)EnmTextCode.EnmTextChatNotFriend, PeerRoleId = (ulong)peer };

        var recent = now.ToUnixTimeMilliseconds() - (long)assets.Chat.SendCooldown.TotalMilliseconds;

        if (await db.ChatConversations.AnyAsync(row => row.RoleId == role && row.LastSentMilliseconds > recent))
            return new() { Result = (int)EnmTextCode.EnmTextFriendReqTooFrequent, PeerRoleId = (ulong)peer };

        var sender = await ConversationAsync(db, role, peer);
        var receiver = await ConversationAsync(db, peer, role);

        var message = new ChatMessage {
            Sender = role, Receiver = peer, Content = request.Content, Type = request.MsgType,
            Emoji = request.EmojiId, SentAt = checked((uint)now.ToUnixTimeSeconds())
        };
        db.ChatMessages.Add(message);
        await db.SaveChangesAsync();
        sender.Hidden = receiver.Hidden = false;
        sender.LastMessageTime = receiver.LastMessageTime = message.SentAt;
        receiver.LastReceived = message.Id;
        sender.LastSentMilliseconds = now.ToUnixTimeMilliseconds();
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new() { PeerRoleId = (ulong)peer, Msg = Message(message) };
    }

    public async Task<SCChatClearUnread> ReadAsync(long role, long peer)
    {
        await using var db = await factory.CreateDbContextAsync();
        var row = await db.ChatConversations.FindAsync(role, peer);
        if (row is null || row.Hidden) return new() { Result = (int)EnmTextCode.EnmTextChatConvNotExist, PeerRoleId = (ulong)peer };

        row.LastRead = row.LastReceived;
        await db.SaveChangesAsync();
        return new() { PeerRoleId = (ulong)peer, LastReadSeq = (ulong)row.LastRead };
    }

    private static async Task<ChatConversation> ConversationAsync(GameDbContext db, long role, long peer)
    {
        if (await db.ChatConversations.FindAsync(role, peer) is {} existing) return existing;

        var row = new ChatConversation { RoleId = role, PeerId = peer };
        db.ChatConversations.Add(row);
        return row;
    }

    private static ChatConvBrief Brief(ChatConversation row) => new() {
        PeerRoleId = (ulong)row.PeerId,
        LastRecvSeq = (ulong)row.LastReceived, LastReadSeq = (ulong)row.LastRead, LastMsgTime = row.LastMessageTime
    };

    private static ChatMsg Message(ChatMessage row) => new() {
        Seq = (ulong)row.Id, SenderRoleId = (ulong)row.Sender,
        ReceiverRoleId = (ulong)row.Receiver, MsgType = row.Type, Content = row.Content, EmojiId = row.Emoji, SendTime = row.SentAt
    };
}
