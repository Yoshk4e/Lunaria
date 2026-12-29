using System.Globalization;
using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private sealed record CompanionFollow(ulong CharacterUid, long StartedAt);

    [Untracked] private CompanionFollow? _companionFollow;

    public SCResAffinityEvent TriggerAffinityEvent(uint type, ulong uid, uint count, ulong parameter)
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();
        var reply = new SCResAffinityEvent { Result = CheckAffinityCharacter(uid) };
        if (reply.Result != 0) return reply;

        // Lua reports chat here. Other activity rewards must come from accepted server gameplay.
        if (type != (uint)AffinityEventType.Chat || count != 1 || parameter != 0)
        {
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return reply;
        }
        ApplyAffinityVisitorEvent(uid, AffinityEventType.Chat);
        RefreshLetters();
        RefreshGlobalUnlocks();
        return reply;
    }

    public SCResAffinityCoupleAction CompleteAffinityCoupleAction(ulong uid, uint action)
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();
        var reply = new SCResAffinityCoupleAction { Result = CheckAffinityCharacter(uid), CharUid = uid, CoupleActionId = action };
        if (reply.Result != 0) return reply;

        var character = Characters.Get(uid)!;

        if (!assets.Affinity.AnimationUnlocked(character.CharacterId, Affinities.Level(uid), action))
        {
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return reply;
        }
        reply.MemoirPhotoId = Affinities.CompleteCoupleAction(uid, character.CharacterId, action);
        if (assets.Affinity.IsFollowAction(action) && _companionFollow?.CharacterUid != uid)
            _companionFollow = new(uid, UtcNow.ToUnixTimeSeconds());

        if (!ApplyAffinityVisitorEvent(uid, AffinityEventType.CoupleAction))
            _changes.Add(new SCAffinityUpdateNtf { UpdateType = EnmAffinityUpdateType.Character, AffinityList = { ToAffinityInfo(uid) } });
        RefreshGlobalUnlocks();
        RefreshLetters();
        return reply;
    }

    private int ReportCompanionTime(IReadOnlyList<string> args)
    {
        if (args is not [var characterArg, var durationArg]
            || !uint.TryParse(characterArg, NumberStyles.None, CultureInfo.InvariantCulture, out var characterId)
            || !uint.TryParse(durationArg, NumberStyles.None, CultureInfo.InvariantCulture, out var duration) || duration == 0
            || Characters.InstanceOf(characterId) is not { } character || CheckAffinityCharacter(character.InstId) != 0)
            return (int)EnmTextCode.EnmTextAchievementInvalidEvent;

        if (_companionFollow is not { } follow)
            return 0;
        if (follow.CharacterUid != character.InstId)
            return (int)EnmTextCode.EnmTextAchievementInvalidEvent;

        _companionFollow = null;
        var elapsed = Math.Max(0, UtcNow.ToUnixTimeSeconds() - follow.StartedAt);
        var seconds = (uint)Math.Min(duration, elapsed);
        if (seconds > 0)
        {
            Affinities.RecordCompanionTime(character.InstId, seconds);
            RefreshAchievements();
        }

        return 0;
    }

    private bool ApplyAffinityVisitorEvent(ulong uid, AffinityEventType type, uint parameter = 0, uint count = 1)
    {
        var before = Affinities.Get(uid);

        if (!Affinities.ApplyEvent(new(uid, Characters.Get(uid)!.CharacterId, type, parameter, UtcNow), AffinityTaskFinished, count))
            return false;

        PublishAffinityMemories(uid, before.Visits.Memories.Count);
        RecordAffinityStages(uid, before.Level);
        _changes.Add(new SCAffinityUpdateNtf { UpdateType = EnmAffinityUpdateType.Character, AffinityList = { ToAffinityInfo(uid) } });

        if (Affinities.Level(uid) > before.Level)
            RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.AffinityLevelUp), Affinities.Level(uid) - before.Level);
        return true;
    }

    private static MemoirEventInfo ToAffinityMemory(ulong uid, AffinityMemory row) => new() {
        CharUid = uid, Id = row.Id, EventType = (uint)row.Event, Param = row.Parameter,
        CreateTs = checked((uint)row.CreatedAt), CompanionDays = row.CompanionDays, IsFavorite = row.IsFavorite, IsRead = row.IsRead
    };

    private void PublishAffinityMemories(ulong uid, int previousCount)
    {
        foreach (var memory in Affinities.Get(uid).Visits.Memories.Skip(previousCount))
            _changes.Add(new SCAffinityMemoirEventAddNtf { MemoirEvent = ToAffinityMemory(uid, memory) });
    }
}
