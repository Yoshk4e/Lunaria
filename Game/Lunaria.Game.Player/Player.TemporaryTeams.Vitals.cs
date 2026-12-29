using Lunaria.Game.Characters;
using Lunaria.Game.Characters.Teams;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private IEnumerable<TrialVitals> KnownTrials() => (ActiveTemporaryTeam?.Trials ?? [])
        .Concat(SuspendedStoryTeam?.Trials ?? []).Concat(_temporarySelections.Values.SelectMany(selection => selection.Trials))
        .DistinctBy(trial => trial.InstanceId);

    public IReadOnlyList<TmpCharacterData> TemporaryCharacters() => KnownTrials().Select(TemporaryCharacterData).ToArray();

    private TmpCharacterData TemporaryCharacterData(TrialVitals trial)
    {
        return new TmpCharacterData {
            InstId = trial.InstanceId, TmpCharacterId = trial.TemplateId,
            Source = (uint)EnmTmpCharacterSource.EnmTmpCharaSourceTmpTeam,
            AttribData = { TempTeams.AttribDataOf(TrialContext(trial), trial.InstanceId, trial.Hp, trial.Liquid).AttribData }
        };
    }

    public CurTeamData? CurrentTeamData() => ActiveTemporaryTeam is {} active ?
        new CurTeamData {
            TeamType = (int)active.Type,
            TeamSrc = new TemporaryTeamSource(active.Source, active.SourceExt).ToProto(active.Type),
            UsingMemberSlot = active.Slot,
            TeamData = TemporaryTeamData(active),
            CharacterTemporaryLiquid = { CurrentCharacterLiquid() },
            AttribData = { active.Members.Select(member => OutsideAttributes(member.InstId)) }
        } :
        Teams.CurTeamData(Characters);

    public IReadOnlyList<ulong> CurrentTeamMembers() =>
        ActiveTemporaryTeam?.Members.Select(member => member.InstId).ToArray() ?? Teams.CurrentMemberInstIds();

    public IReadOnlyList<CharacterTemporaryLiquid> CurrentCharacterLiquid() =>
        ActiveTemporaryTeam is {} active ?
            active.Members.Select(member => new CharacterTemporaryLiquid {
                CharaUid = member.InstId, Value = member.TemporaryLiquid
            }).ToArray() :
            Teams.CharacterLiquid(Teams.Current);

    private bool ApplyCurrentCharacterLiquid(IEnumerable<CharacterTemporaryLiquid> values)
    {
        if (ActiveTemporaryTeam is not {} active)
            return Teams.ApplyCharacterLiquid(values);

        var updates = values.DistinctBy(value => value.CharaUid)
            .ToDictionary(value => value.CharaUid, value => Math.Min(value.Value, (uint)TeamLiquid.MaxBasisPoints));

        var members = active.Members
            .Select(member => updates.TryGetValue(member.InstId, out var value) ? member with { TemporaryLiquid = value } : member).ToArray();

        if (members.SequenceEqual(active.Members))
            return false;

        ActiveTemporaryTeam = active with { Members = members };
        return true;
    }

    private TrialVitals? Trial(ulong id) => ActiveTemporaryTeam?.Trials.FirstOrDefault(trial => trial.InstanceId == id);
    private RunVitals? Run(ulong id) => ActiveTemporaryTeam?.Runs?.FirstOrDefault(run => run.InstanceId == id);

    public PBCharacterAttribData OutsideAttributes(ulong id) => Trial(id) is {} trial ?
        TempTeams.AttribDataOf(TrialContext(trial), id, trial.Hp, trial.Liquid) :
        Characters.AttribData(id, Run(id)?.Hp, Run(id)?.Liquid);

    public int TeamCharacterHp(ulong id) => Trial(id)?.Hp ?? Run(id)?.Hp ?? Characters.Hp(id);
    public int TeamCharacterLiquid(ulong id) => Trial(id)?.Liquid ?? Run(id)?.Liquid ?? Characters.PermanentLiquid(id);

    public int TeamCharacterMaxHp(ulong id)
    {
        if (Trial(id) is not {} trial)
            return Characters.MaxHp(id);

        return TempTeams.MaxHp(TrialContext(trial));
    }

    public int TeamCharacterMaxLiquid(ulong id) =>
        Trial(id) is {} trial ? TempTeams.MaxLiquid(TrialContext(trial)) : Characters.PermanentLiquidMax(id);

    public void SetTeamCharacterVitals(ulong id, int hp = -1, int liquid = -1)
    {
        if (Trial(id) is {} trial)
        {
            var next = trial with {
                Hp = hp < 0 ? trial.Hp : Math.Clamp(hp, 0, TeamCharacterMaxHp(id)),
                Liquid = liquid < 0 ? trial.Liquid : Math.Clamp(liquid, 0, TeamCharacterMaxLiquid(id))
            };

            ActiveTemporaryTeam = ActiveTemporaryTeam! with {
                Trials = ActiveTemporaryTeam.Trials.Select(value => value.InstanceId == id ? next : value).ToArray()
            };
        } else if (Run(id) is {} run)
            ActiveTemporaryTeam = ActiveTemporaryTeam! with {
                Runs = ActiveTemporaryTeam.Runs!.Select(value => value.InstanceId == id ?
                    value with {
                        Hp = hp < 0 ? run.Hp : Math.Clamp(hp, 0, TeamCharacterMaxHp(id)),
                        Liquid = liquid < 0 ? run.Liquid : Math.Clamp(liquid, 0, TeamCharacterMaxLiquid(id))
                    } :
                    value).ToArray()
            };
        else
        {
            if (hp >= 0) Characters.SetHp(id, hp);
            if (liquid >= 0) Characters.SetPermanentLiquid(id, liquid);
        }
    }

    public int SetCurrentTeamSlot(uint slot)
    {
        if (ActiveTemporaryTeam is not {} active)
            return Teams.SetUsingMemberSlot(slot);

        if (active.Members.All(member => member.Slot != slot))
            return (int)EnmTextCode.EnmTextWrongParam;

        ActiveTemporaryTeam = active with { Slot = slot };
        return 0;
    }

    private bool AddCurrentTeamLiquid(int element, long amount)
    {
        if (amount <= 0 || element is < 1 or > 7)
            return false;

        var members = ActiveTemporaryTeam?.Members ?? Teams.CurrentTeam()?.Members ?? [];

        return ApplyCurrentCharacterLiquid(members.Where(member => assets.Characters.ElementOf(member.CharacterId) == element)
            .Select(member => new CharacterTemporaryLiquid {
                CharaUid = member.InstId,
                Value = (uint)Math.Min((long)member.TemporaryLiquid + amount, TeamLiquid.MaxBasisPoints)
            }));
    }

    public SCTemporaryLiquidPoolNtf CurrentLiquidNotification() => new() {
        TeamType = (int)(ActiveTemporaryTeam?.Type ?? EnmTmpTeamType.None),
        TeamSrc = ActiveTemporaryTeam is {} active ?
            new TemporaryTeamSource(active.Source, active.SourceExt).ToProto(active.Type) :
            new TeamSrc { Src = Teams.Current, SrcExt = 0 },
        CharacterTemporaryLiquid = { CurrentCharacterLiquid() }
    };
}
