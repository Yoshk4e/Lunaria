using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked] private bool _refreshingLetters;

    private void RefreshLetters()
    {
        if (_refreshingLetters) return;

        _refreshingLetters = true;

        try
        {
            RefreshAffinityDay();
            var timestamp = Math.Max(UtcNow.ToUnixTimeSeconds(), Affinities.Save.Day);

            foreach (var rule in assets.Affinity.Letters.All)
            {
                var state = Affinities.Letter(rule.Id);

                if (state is null && LetterConditionMet(rule))
                {
                    state = new(rule.Id, timestamp);
                    Affinities.PutLetter(state);
                }
                if (state is null || state.DeliveredAt != 0 || timestamp < state.QueuedAt + rule.Delay) continue;

                state = state with { DeliveredAt = state.QueuedAt + rule.Delay };
                Affinities.PutLetter(state);
                _changes.Add(new SCLetterRecvNtf { LetterData = ToLetterData(state) });

                if (Characters.All.FirstOrDefault(row => row.CharacterId == LetterCharacter(rule)) is {} character)
                    RecordAffinityMemory(character.InstId, AffinityEventType.LetterReceived);
            }
        }
        finally
        {
            _refreshingLetters = false;
        }
    }

    private bool LetterConditionMet(PLetters rule)
    {
        var args = rule.TriggerIntArgs;
        var first = checked((uint)args[0]);
        var second = args.Count > 1 ? checked((uint)args[1]) : 0;

        return rule.Event switch {
            LetterTrigger.Task => args.Count == 2 && Tasks.IsFinished(first, second),
            LetterTrigger.TaskStep => HasReachedTaskStep(args[^1], completed: true),
            LetterTrigger.TaskReceived => args.Count == 2 && (Tasks.IsProcessing(first, second) || Tasks.IsFinished(first, second)),
            LetterTrigger.Achievement => Achievements.Save.Achievements.Any(row => row.Id == first && row.FinishTime > 0),
            LetterTrigger.Affinity => args.Count == 2 &&
                                      Characters.All.Any(row => row.CharacterId == first && Affinities.Level(row.InstId) >= second),
            LetterTrigger.WorldLevel => Progress.EarnedWorldLevel >= first,
            LetterTrigger.PreviousLetter => Affinities.Letter(first)?.DeliveredAt > 0,
            LetterTrigger.ReplyOption => args.Count == 2 && Affinities.Letter(first) is { ReplyAt: > 0 } previous &&
                                         previous.OptionId == second,
            _ => false
        };
    }

    private uint LetterCharacter(PLetters rule)
    {
        var character = assets.Affinity.Letters.Character(rule.Id);
        if (character != 0) return character;

        if (rule.Event is LetterTrigger.Task or LetterTrigger.TaskReceived && rule.TriggerIntArgs.Count == 2)
            return assets.Affinity.Dates.FirstOrDefault(row => row.DateTaskId.Contains(checked((uint)rule.TriggerIntArgs[1])))?.CharacterId ??
                   0;

        return 0;
    }

    private static LetterData ToLetterData(AffinityLetterState state) => new() {
        Id = state.Id, State = state.ReplyAt > 0 ? EnmLetterState.Replied : state.ReadAt > 0 ? EnmLetterState.Read : EnmLetterState.Unread,
        RecvTime = checked((uint)state.DeliveredAt), ReadTime = checked((uint)state.ReadAt), ReplyTime = checked((uint)state.ReplyAt),
        OptionId = state.OptionId, IsRewarded = state.Rewarded,
        CommitItems = { state.Committed.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
    };

    public SCLetterAllRsp LetterData()
    {
        using var operation = BeginOperation();
        RefreshLetters();

        return new() {
            LetterDatas = { Affinities.Save.Letters.Where(row => row.DeliveredAt > 0).Select(ToLetterData) },
            HasOpenedPage = Affinities.Save.HasOpenedLetterPage
        };
    }

    public SCLetterReadRsp ReadLetter(uint id)
    {
        using var operation = BeginOperation();
        RefreshLetters();
        var reply = new SCLetterReadRsp { LetterId = id, Result = CheckLetter(id) };
        if (reply.Result != 0) return reply;

        var state = Affinities.Letter(id)!;
        if (state.ReadAt == 0) Affinities.PutLetter(state with { ReadAt = Math.Max(state.DeliveredAt, UtcNow.ToUnixTimeSeconds()) });
        return reply;
    }

    public SCLetterMarkPageOpenedRsp OpenLetterPage()
    {
        Affinities.OpenLetterPage();
        return new();
    }

    private int CheckLetter(uint id) => assets.Affinity.Letters.Get(id) is null ? (int)EnmTextCode.EnmTextLetterNotExist
        : Affinities.Letter(id) is not {} state ? (int)EnmTextCode.EnmTextLetterNotRecv
        : state.DeliveredAt == 0 ? (int)EnmTextCode.EnmTextLetterInDelay : 0;
}
