using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCLetterReplyRsp ReplyLetter(uint id, uint optionId, IReadOnlyList<ItemGrant> items)
    {
        using var operation = BeginOperation();
        RefreshLetters();
        var reply = new SCLetterReplyRsp { LetterId = id, Result = CheckLetter(id) };
        if (reply.Result != 0) return reply;

        var state = Affinities.Letter(id)!;
        var option = assets.Affinity.Letters.Option(id, optionId);

        reply.Result = state.ReplyAt > 0 ? (int)EnmTextCode.EnmTextLetterAlreadyReplied
            : state.ReadAt == 0 ? (int)EnmTextCode.EnmTextInvalidArgs
            : option is null ? (int)EnmTextCode.EnmTextLetterOptionNotExist : CheckLetterSubmission(option, items);
        if (reply.Result != 0) return reply;

        var reason = option!.OptionType == LetterOptionType.AffinityItem ?
            EnmItemReason.EnmItemChangeLetterOptionAffinityItem :
            EnmItemReason.EnmItemChangeLetterOptionItem;

        reply.Result = Purchase(items, [], () => {
            Affinities.PutLetter(state with {
                ReplyAt = Math.Max(state.ReadAt, UtcNow.ToUnixTimeSeconds()),
                OptionId = optionId,
                Committed = items.OrderBy(item => item.ItemId).ToArray()
            });
            return 0;
        }, reason);
        if (reply.Result != 0) return reply;

        ApplyLetterEffect(option, items);

        if (Characters.All.FirstOrDefault(row => row.CharacterId == LetterCharacter(assets.Affinity.Letters.Get(id)!)) is {} character)
            ApplyAffinityVisitorEvent(character.InstId, AffinityEventType.ReplyLetter);
        RefreshLetters();
        RefreshGlobalUnlocks();
        reply.LetterData = ToLetterData(Affinities.Letter(id)!);
        return reply;
    }

    private int CheckLetterSubmission(PLetterReplyContent option, IReadOnlyList<ItemGrant> items)
    {
        if (items.Any(item => item.Count == 0) || items.Select(item => item.ItemId).Distinct().Count() != items.Count)
            return (int)EnmTextCode.EnmTextInvalidArgs;

        if (option.Event == LetterReplyEffect.Task && (option.TriggerIntArgs.Count != 2
                                                       || !assets.Tasks.TaskExists(option.TriggerIntArgs[0], option.TriggerIntArgs[1])
                                                       || !Tasks.IsProcessing(option.TriggerIntArgs[0], option.TriggerIntArgs[1])
                                                       && !Tasks.IsFinished(option.TriggerIntArgs[0], option.TriggerIntArgs[1])
                                                       && Tasks.ProcessingCount >= Lunaria.Game.Tasks.TaskManager.MaxProcessing))
            return (int)EnmTextCode.EnmTextTaskAcceptFailed;
        if (option.OptionType == LetterOptionType.Text) return items.Count == 0 ? 0 : (int)EnmTextCode.EnmTextLetterNotAllowItem;

        if (option.OptionType == LetterOptionType.Item)
            return items.OrderBy(item => item.ItemId).SequenceEqual(assets.Affinity.Letters.Costs(option.Id).OrderBy(item => item.ItemId)) ?
                0 :
                (int)EnmTextCode.EnmTextLetterCommitItemNotEnough;
        if (items.Count == 0) return (int)EnmTextCode.EnmTextLetterCommitItemEmpty;

        if (items.Aggregate(0UL, (sum, item) => sum + item.Count) > (uint)EnmSizeLimit.MaxLetterCommitItemLen)
            return (int)EnmTextCode.EnmTextLetterCommitItemCntOver;

        var character = option.TriggerIntArgs.FirstOrDefault();

        if (option.Event != LetterReplyEffect.Affinity || Characters.All.FirstOrDefault(row => row.CharacterId == character) is not {} actor
                                                       || CheckAffinityCharacter(actor.InstId) != 0)
            return (int)EnmTextCode.EnmTextAffinityInvalidCharuid;

        return items.All(item => assets.Affinity.Gift(item.ItemId) is {} gift
                                 && (gift.LimitCharacters.Count == 0 || gift.LimitCharacters.Contains(character))) ?
            0 :
            (int)EnmTextCode.EnmTextLetterCommitItemNotGift;
    }

    private void ApplyLetterEffect(PLetterReplyContent option, IReadOnlyList<ItemGrant> items)
    {
        if (option.Event == LetterReplyEffect.Task)
        {
            if (Tasks.StartTask(option.TriggerIntArgs[0], option.TriggerIntArgs[1]) is {} task)
            {
                _changes.Add(new SCTaskProgressUpdateNtf
                    { UpdatedData = task, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew });
                RegisterAffinityDateTask(option.TriggerIntArgs[0], option.TriggerIntArgs[1]);
            }
        } else if (option.Event == LetterReplyEffect.Affinity)
        {
            var character = option.TriggerIntArgs[0];
            var actor = Characters.All.Single(row => row.CharacterId == character);

            var amount = items.Aggregate(0UL, (sum, item) => {
                var gift = assets.Affinity.Gift(item.ItemId)!;

                return checked(sum +
                               item.Count * ((ulong)gift.BasicValue + (gift.PreferCharacters.Contains(character) ? gift.ExtraValue : 0)));
            });
            GainCharacterAffinity(actor.InstId, amount);
        }
    }

    public SCLetterGetRewardRsp ClaimLetterReward(uint id)
    {
        using var operation = BeginOperation();
        RefreshLetters();
        var reply = new SCLetterGetRewardRsp { LetterId = id, Result = CheckLetter(id) };
        if (reply.Result != 0) return reply;

        var state = Affinities.Letter(id)!;
        var rule = assets.Affinity.Letters.Get(id)!;

        reply.Result = state.Rewarded ? (int)EnmTextCode.EnmTextLetterAlreadyReward
            : state.ReadAt == 0 ? (int)EnmTextCode.EnmTextInvalidArgs
            : rule.ReplyTemp > 0 && state.ReplyAt == 0 ? (int)EnmTextCode.EnmTextLetterNotReplied
            : rule.Reward.Count == 0 ? (int)EnmTextCode.EnmTextLetterNotExistReward : 0;
        if (reply.Result != 0) return reply;

        Affinities.PutLetter(state with { Rewarded = true });
        var delivery = GrantRewards(assets.Affinity.Letters.Rewards(id), EnmItemReason.EnmItemChangeLetterReward);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);
        return reply;
    }
}
