using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class ChatAssets
{
    private readonly HashSet<uint> _emojis;
    public int TextLengthLimit { get; }
    public int InitialHistoryCount { get; }
    public int HistoryPageCount { get; }
    public TimeSpan SendCooldown { get; }
    public TimeSpan PullCooldown { get; }

    internal ChatAssets(GameData assets)
    {
        var constants =
            assets.PChatConstConfig.Values.ToDictionary(row => row.Key, row => decimal.Parse(row.Value, CultureInfo.InvariantCulture));
        TextLengthLimit = checked((int)constants[ChatConstant.TextLengthLimit]);
        InitialHistoryCount = checked((int)constants[ChatConstant.InitialHistoryMessageCount]);
        HistoryPageCount = checked((int)constants[ChatConstant.HistoryPageMessageCount]);
        SendCooldown = TimeSpan.FromSeconds((double)constants[ChatConstant.SendMessageCooldownSeconds]);
        PullCooldown = TimeSpan.FromSeconds((double)constants[ChatConstant.PullMessageCooldownSeconds]);
        _emojis = assets.CChatEmojiTable.Values.Select(row => row.Id).ToHashSet();

        if (TextLengthLimit <= 0 || InitialHistoryCount <= 0 || HistoryPageCount <= 0 || SendCooldown <= TimeSpan.Zero ||
            PullCooldown <= TimeSpan.Zero)
            throw new ResourceException("P_ChatConstConfig", "Invalid chat limits");
    }

    public int Validate(CSChatSendMsg request)
    {
        var type = (EnmChatMsgType)request.MsgType;
        if (type is not (EnmChatMsgType.Text or EnmChatMsgType.Emoji)) return (int)EnmTextCode.EnmTextChatMsgTypeInvalid;

        return type == EnmChatMsgType.Text ? string.IsNullOrWhiteSpace(request.Content)
                                             || request.Content.EnumerateRunes().Count() > TextLengthLimit ||
                                             request.Content.Any(char.IsControl) || request.EmojiId != 0 ?
                (int)EnmTextCode.EnmTextChatContentInvalid :
                0
            : !_emojis.Contains(request.EmojiId) || request.Content.Length != 0 ? (int)EnmTextCode.EnmTextChatContentInvalid : 0;
    }
}
