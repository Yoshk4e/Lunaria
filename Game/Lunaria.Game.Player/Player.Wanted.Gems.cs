using Google.Protobuf;
using Lunaria.Game.Characters;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private WantedGemEquipment WantedEquipment(uint entryId) => new(assets.WantedGems,
        assets.Wanted.Poster(assets.Wanted.Entry(entryId)!.WantedPosterId)!.GemLimit);

    private TeamData TemporaryTeamData(TemporaryTeamSelection selection)
    {
        var data = Teams.ToTeamData(selection.TeamId, TeamManager.DefaultTeamName, selection.Members);

        if (selection.Type == EnmTmpTeamType.Wanted)
        {
            var inventory = Wanted.Gems.Select(gem => gem.GemId).ToHashSet();

            foreach (var member in data.MemberData)
                foreach (var gem in member.GemSlots)
                    gem.GemState = inventory.Contains(gem.GemItemid) ? EnmGemStatus.Valid : EnmGemStatus.Invalid;
        }
        return data;
    }

    private TeamData TemporaryTeamData(ActiveTemporaryTeam active) => TemporaryTeamData(new TemporaryTeamSelection(
        active.Type, active.Source, active.Members) { TeamId = active.TeamId, SourceExt = active.SourceExt });

    private (int Code, IReadOnlyDictionary<uint, IReadOnlyList<uint>> Gems) CheckWantedGems(uint entryId, TeamData data)
    {
        var result = new Dictionary<uint, IReadOnlyList<uint>>();
        if (!Wanted.MatchesRun(entryId)) return ((int)EnmTextCode.EnmTextWantedNotInWanted, result);

        var limits = assets.Wanted.Poster(assets.Wanted.Entry(entryId)!.WantedPosterId)!.GemLimit;

        foreach (var member in data.MemberData)
        {
            if (member.MemberSlotId == 0 || member.MemberSlotId > limits.Count
                                         || member.GemSlots.Select(gem => gem.GemSlotId).Distinct().Count() != member.GemSlots.Count
                                         || member.GemSlots.Any(gem =>
                                             gem.GemSlotId == 0 || gem.GemSlotId > limits[(int)member.MemberSlotId - 1]))
                return ((int)EnmTextCode.EnmTextCharacterTeamGemSizeNotMatch, result);

            var gems = new uint[limits[(int)member.MemberSlotId - 1]];
            foreach (var slot in member.GemSlots) gems[slot.GemSlotId - 1] = slot.GemItemid;
            result.Add(member.MemberSlotId, gems);
        }

        var members = data.MemberData
            .Select(member => new WantedGemMember(member.MemberSlotId, member.CharacterId, result[member.MemberSlotId])).ToArray();

        return WantedEquipment(entryId).Valid(members, Wanted.Gems.Select(gem => gem.GemId).ToHashSet()) ?
            (0, result) :
            ((int)EnmTextCode.EnmTextCharacterTeamGemNotOwned, result);
    }

    internal void SyncWantedGems(CmdWantedResource before, EWantedAwardType? type, PlayerChanges changes)
    {
        var inventory = Wanted.Gems;

        if (!inventory.SequenceEqual(before.Gems))
        {
            changes.Add(new SCWantedGemsNtf { Gems = { inventory } });
            EquipWantedGems();
        }
        var results = Wanted.DrainGemResults();
        var discoveries = results.Where(change => Wanted.ObtainedGems.Add(change.Result.Id)).Select(change => change.Result.Id).ToArray();
        RedPoints.Add((uint)ServerRedPoint.GemNew, discoveries.Select(id => (ulong)id));
        var obtained = results.Where(change => !change.Transformation).Select(change => change.Result).ToArray();

        if (obtained.Length > 0)
            changes.Add(new SCWantedObtainGemsNtf {
                Type = (uint)(type ?? EWantedAwardType.AddGemRandom), Gems = { obtained.Select(result => result.ToProto()) },
                NewGemIds = { discoveries.Where(id => obtained.Any(result => result.Id == id)) }
            });

        if (results.Count > 0) RefreshAchievements();

        if (Wanted.IsRunning)
        {
            if (!Wanted.ToResource().EffectIds.SequenceEqual(before.EffectIds))
                changes.Add(new SCWantedEffectNtf {
                    AddIds = { Wanted.ActiveEffectIds.Except(before.EffectIds) },
                    DeleteIds = { before.EffectIds.Except(Wanted.ActiveEffectIds) }
                });

            // The client opens the choice screen on this message only, the step notification does not open it.
            if (Wanted.TakeAwardOffer() is {} award)
                changes.Add(new SCWantedAwardNtf { AwardList = { award } });
            foreach (var offer in WantedGemOffers()) changes.Add(offer);
        }
    }

    /// <summary>
    /// The client opens a screen for each of these notices, even for an empty list, and that screen only closes on a
    /// transformation. Send one only when it offers something.
    /// </summary>
    public IEnumerable<IMessage> WantedGemOffers()
    {
        var evolutions = Wanted.GemEvolutions();
        if (evolutions.Count > 0) yield return new SCWantedGemEvolveNtf { EvolveList = { evolutions } };

        var merges = Wanted.GemMerges();
        if (merges.Count > 0) yield return new SCWantedGemMergeNtf { MergeList = { merges } };
    }

    private void EquipWantedGems(bool notify = true)
    {
        if (ActiveTemporaryTeam is not { Type: EnmTmpTeamType.Wanted } active) return;

        var equipped = WantedEquipment(Wanted.CurrentEntryId).Equip(active.Members
                .Select(member => new WantedGemMember(member.Slot, member.CharacterId, member.Gems)).ToArray(),
            Wanted.Gems.Select(gem => gem.GemId).ToHashSet(), Wanted.GemAutoEquipOff);
        var members = active.Members.Select(member => member with { Gems = equipped.Single(row => row.Slot == member.Slot).Gems }).ToArray();
        if (members.Zip(active.Members).All(pair => pair.First.Gems.SequenceEqual(pair.Second.Gems))) return;

        ActiveTemporaryTeam = active with { Members = members };
        SaveActiveSelection(ActiveTemporaryTeam);
        // The Catalyst screen reads its slots from this notice, a team update leaves them empty.
        if (notify)
            _changes.Add(new SCTmpTeamUpdateGemNtf {
                TeamType = (uint)active.Type,
                TmpTeamData = new TmpTeamData {
                    TeamSrc = new TeamSrc { Src = active.Source, SrcExt = active.SourceExt },
                    TeamData = TemporaryTeamData(ActiveTemporaryTeam)
                }
            });
    }

    public SCWantedGemAutoEquipRsp SetWantedGemAutoEquip(uint wantedId, bool off)
    {
        using var operation = BeginOperation();

        if (Battles.Current is not null)
            return new SCWantedGemAutoEquipRsp { Result = (int)EnmTextCode.EnmTextWrongParam, Off = Wanted.GemAutoEquipOff };

        var result = Wanted.SetGemAutoEquip(wantedId, off);
        if (result == 0 && !off) EquipWantedGems();
        return new SCWantedGemAutoEquipRsp { Result = result, Off = Wanted.GemAutoEquipOff };
    }

    public SCWantedGemEvolveRsp EvolveWantedGem(WantedGemEvolve? request)
    {
        using var operation = BeginOperation();
        if (Battles.Current is not null) return new() { Result = (int)EnmTextCode.EnmTextWrongParam };

        var before = Wanted.ToResource();
        var result = Wanted.EvolveGem(request);
        if (result.Result == 0) Gameplay.Publish(new WantedResourcesChanged(before));
        return result;
    }

    public SCWantedGemMergeRsp MergeWantedGem(WantedGemMerge? request)
    {
        using var operation = BeginOperation();
        if (Battles.Current is not null) return new() { Result = (int)EnmTextCode.EnmTextWrongParam };

        var before = Wanted.ToResource();
        var result = Wanted.MergeGem(request);
        if (result.Result == 0) Gameplay.Publish(new WantedResourcesChanged(before));
        return result;
    }
}
