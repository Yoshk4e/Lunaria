using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class AffinityManager
{
    public uint RemainingInvites => assets.Setting(AffinityConstant.InviteDailyCount) - _state.DailyInvites;
    public void SetSocial(ulong uid, AffinitySocialState value) => _state = Replace(_state, Get(uid) with { Social = value });
    public AffinityLetterState? Letter(uint id) => _state.Letters.FirstOrDefault(row => row.Id == id);

    public void PutLetter(AffinityLetterState letter) => _state = _state with {
        Letters = _state.Letters.Where(row => row.Id != letter.Id).Append(letter).OrderBy(row => row.Id).ToArray()
    };

    public void OpenLetterPage() => _state = _state with { HasOpenedLetterPage = true };

    public AffinityInviteHistory StartInvite(ulong uid, uint location, uint scenario)
    {
        if (RemainingInvites == 0) throw new InvalidOperationException("No daily affinity invites remain");

        var actor = Get(uid);
        var previous = actor.Social.Invites.FirstOrDefault(row => row.Location == location);

        var history = new AffinityInviteHistory(location, checked((previous?.Count ?? 0) + 1),
            (previous?.Scenarios ?? []).Append(scenario).Distinct().Order().ToArray());

        var next = Replace(_state, actor with {
            Social = actor.Social with {
                Invites = actor.Social.Invites.Where(row => row.Location != location).Append(history).OrderBy(row => row.Location).ToArray()
            }
        });
        _state = next with { DailyInvites = next.DailyInvites + 1 };
        return history;
    }

    public void UnlockPhoto(ulong uid, uint photo)
    {
        if (photo == 0) return;

        var actor = Get(uid);

        _state = Replace(_state,
            actor with { Visits = actor.Visits with { Photos = actor.Visits.Photos.Append(photo).Distinct().Order().ToArray() } });
    }

    public void RecordMemory(ulong uid, uint character, AffinityEventType type, uint parameter, DateTimeOffset now)
    {
        var actor = Get(uid);

        _state = Replace(_state, AddMemory(actor, character, new(0, type, parameter,
            Math.Max(now.ToUnixTimeSeconds(), actor.Visits.MeetTimestamp), actor.Visits.CompanionDays)));
    }

    private void ValidateSocial(AffinitySave state, Func<ulong, uint?> character)
    {
        if (state.DailyInvites > assets.Setting(AffinityConstant.InviteDailyCount)
            || state.Letters.Select(row => row.Id).Distinct().Count() != state.Letters.Count
            || state.Letters.Any(row => !ValidLetter(row))
            || state.Characters.Any(actor => !ValidSocial(actor, character(actor.Uid)!.Value)))
            throw new InvalidDataException("Invalid saved affinity social state");
    }

    private bool ValidSocial(AffinityCharacterState actor, uint character)
    {
        var social = actor.Social;

        return social.ReadStage <= (assets.Level(character, actor.Level)?.Stage ?? 0)
               && new[] {
                   social.ReadIntel, social.ReadVoices, social.ReadPhotos, social.AcceptedDates,
                   social.RewardedDates, social.CompletedDateTasks
               }.All(values => values.Distinct().Count() == values.Count)
               && social.ReadIntel.All(assets.Readable(character, actor.Level, AffinityReadKind.Intel).Contains)
               && social.ReadVoices.All(assets.Readable(character, actor.Level, AffinityReadKind.Voice).Contains)
               && social.ReadPhotos.All(actor.Visits.Photos.Contains)
               && (social.CoverPhoto == 0 || actor.Visits.Photos.Contains(social.CoverPhoto))
               && social.Invites.Select(row => row.Location).Distinct().Count() == social.Invites.Count
               && social.Invites.All(row => assets.LocationUnlocked(character, actor.Level, row.Location)
                                            && assets.Scenarios(character, row.Location) is {} pool && row.Count > 0 &&
                                            row.Scenarios.Count > 0 && row.Scenarios.Count <= row.Count
                                            && row.Scenarios.Distinct().Count() == row.Scenarios.Count
                                            && row.Scenarios.All(pool.First.Concat(pool.Repeat).Contains))
               && social.AcceptedDates.All(id => assets.Date(id)?.CharacterId == character)
               && social.RewardedDates.All(id =>
                   social.AcceptedDates.Contains(id) && assets.Date(id)!.DateTaskId.All(social.CompletedDateTasks.Contains))
               && social.CompletedDateTasks.All(task =>
                   assets.Dates.Any(row => row.CharacterId == character && row.DateTaskId.Contains(task)));
    }

    private bool ValidLetter(AffinityLetterState state) => assets.Letters.Get(state.Id) is {} rule && state.QueuedAt > 0
        && new[] { state.QueuedAt, state.DeliveredAt, state.ReadAt, state.ReplyAt }.All(value => value <= uint.MaxValue)
        && state.DeliveredAt >= 0 && (state.DeliveredAt == 0 || state.DeliveredAt >= state.QueuedAt + rule.Delay)
        && state.ReadAt >= 0 && (state.ReadAt == 0 || state.DeliveredAt > 0 && state.ReadAt >= state.DeliveredAt)
        && state.ReplyAt >= 0 && (state.ReplyAt == 0 ?
            state.OptionId == 0 && state.Committed.Count == 0 :
            state.ReadAt > 0 && state.ReplyAt >= state.ReadAt && ValidLetterSubmission(state))
        && (!state.Rewarded || rule.Reward.Count > 0 && state.ReadAt > 0 && (rule.ReplyTemp == 0 || state.ReplyAt > 0));

    private bool ValidLetterSubmission(AffinityLetterState state)
    {
        var option = assets.Letters.Option(state.Id, state.OptionId);
        var items = state.Committed;

        if (option is null || items.Any(item => item.Count == 0) ||
            items.Select(item => item.ItemId).Distinct().Count() != items.Count) return false;
        if (option.OptionType == LetterOptionType.Text) return items.Count == 0;

        if (option.OptionType == LetterOptionType.Item)
            return items.OrderBy(item => item.ItemId).SequenceEqual(assets.Letters.Costs(option.Id).OrderBy(item => item.ItemId));

        return items.Count > 0 && items.Aggregate(0UL, (sum, item) => sum + item.Count) <= (uint)EnmSizeLimit.MaxLetterCommitItemLen
                               && items.All(item => assets.Gift(item.ItemId) is {} gift && (gift.LimitCharacters.Count == 0
                                                                                            || option.TriggerIntArgs.Count > 0 &&
                                                                                            gift.LimitCharacters.Contains(
                                                                                                option.TriggerIntArgs[0])));
    }
}
