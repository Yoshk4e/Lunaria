using Lunaria.Game.Characters;
using Lunaria.Game.Characters.Teams;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private TemporaryTeamSelection? CreateFixedSelection(EnmTmpTeamType type, ulong source, ulong extension)
    {
        if (assets.TmpTeams.Resolve(type, source, extension) is not {} config)
            return null;

        return CreateFixedSelection(type, source, extension, config);
    }

    private TemporaryTeamSelection? CreateFixedSelection(EnmTmpTeamType type, ulong source, ulong extension, PTmpTeamTable config)
    {
        var rows = assets.TmpTeams.MembersOf(config).Select(row => row with {
            CharacterId = assets.TmpTeams.CharacterId(row, (EnmGender)(Roles.Active()?.Gender ?? 0))
        }).ToArray();

        if (rows.Any(row => !assets.Characters.Exists(row.CharacterId)))
            return null;

        var members = new List<TeamMemberState>();
        var trials = new List<TrialVitals>();

        foreach (var row in rows)
        {
            var id = Guid.Next();
            var context = TrialContext(row);

            trials.Add(new(id, row.Id, TempTeamManager.Ratio(TempTeams.MaxHp(context), context.Training.HpRate), 0) {
                CharacterId = row.CharacterId
            });

            members.Add(new TeamMemberState {
                Slot = (uint)members.Count + 1, InstId = id, CharacterId = row.CharacterId,
                TemporaryLiquid = Math.Min(config.TemporaryLiquidRatio, (uint)TeamLiquid.MaxBasisPoints)
            });

            if (members.Count == TeamManager.MaxMembers)
                break;
        }

        if (members.Count == 0)
            return null;

        var selection = new TemporaryTeamSelection(type, source, members) {
            SourceExt = extension, TeamId = config.Id, Trials = trials
        };
        _temporarySelections[(type, source, extension)] = selection;
        _changes.Add(new SCTmpCharacterAddNtf { List = { trials.Select(TemporaryCharacterData) } });
        return selection;
    }

    public int SetTemporaryTeam(EnmTmpTeamType type, TeamSrc? source)
    {
        var result = TrySetTemporaryTeam(type, source);
        if (result != 0)
            Log.Flag("temporary team request refused: code {Code} type {Type} source {Source}/{Extension}, battle {BattleUid} started {Started}, active {ActiveType} source {ActiveSource}/{ActiveExtension}, map {MapId} scope {StoryState}",
                result, type, source?.Src, source?.SrcExt, CurrentBattle?.Uid, CurrentBattle?.Started,
                ActiveTemporaryTeam?.Type, ActiveTemporaryTeam?.Source, ActiveTemporaryTeam?.SourceExt, Map.MapId,
                type == EnmTmpTeamType.World && source is not null ? StoryTeamStateOf(source.Src, source.SrcExt) : StoryTeamState.Unmanaged);
        return result;
    }

    private int TrySetTemporaryTeam(EnmTmpTeamType type, TeamSrc? source)
    {
        if (source is null)
            return (int)EnmTextCode.EnmTextWrongParam;

        ExpireStoryTeam(notify: false);
        if (type == EnmTmpTeamType.World)
        {
            var state = StoryTeamStateOf(source.Src, source.SrcExt);
            // An area-exit callback can arrive after its task has advanced. Acknowledge it without restoring the old team.
            if (state == StoryTeamState.Expired) return 0;
            if (state == StoryTeamState.Pending) return (int)EnmTextCode.EnmTextWrongParam;
            if (state == StoryTeamState.Active && IsSupersededStorySource(source)) return 0;
        }

        if (ActiveTemporaryTeam is {} current && current.Type == type
            && current.Source == source.Src && current.SourceExt == source.SrcExt)
            return 0;

        if (Battles.Current is { Started: true } && !CanChangeStoryTeamDuringBattle(type, source))
            return (int)EnmTextCode.EnmTextWrongParam;

        if (type == EnmTmpTeamType.None)
        {
            if (source.Src != 0 || source.SrcExt != 0 || InWantedRun || InAbyss || Dungeons.Current is not null)
                return (int)EnmTextCode.EnmTextWrongParam;

            if (ActiveTemporaryTeam is {} finished)
                SaveActiveSelection(finished);
            ActiveTemporaryTeam = null;
            CaptureBattleTeamChange();
            return 0;
        }

        if (InAbyss && (type != EnmTmpTeamType.Abyss || source.Src != AbyssRoomSource)
            || InWantedRun && (type != EnmTmpTeamType.Wanted || source.Src != Wanted.CurrentEntryId)
            || Dungeons.Current is {} dungeon && !InWantedRun && DungeonUsesTemporaryTeam(dungeon.DungeonId)
            && (type != EnmTmpTeamType.Dungeon || source.Src != DungeonTeamSource(dungeon.DungeonId)))
            return (int)EnmTextCode.EnmTextWrongParam;

        if (type == EnmTmpTeamType.Abyss && !InAbyss
            || type == EnmTmpTeamType.Wanted && !InWantedRun
            || type == EnmTmpTeamType.Dungeon && Dungeons.Current is null)
            return (int)EnmTextCode.EnmTextWrongParam;

        if (!ValidTemporarySource(type, source.Src, source.SrcExt))
            return (int)EnmTextCode.EnmTextWrongParam;

        if (Selection(type, source.Src, source.SrcExt) is not { Members.Count: > 0 } selection)
            return (int)EnmTextCode.EnmTextWrongParam;

        if (ActiveTemporaryTeam is {} previous)
        {
            if (previous.Type == type && previous.Source == source.Src && previous.SourceExt == source.SrcExt)
                return 0;

            SaveActiveSelection(previous);
        }

        ActiveTemporaryTeam = new(type, source.Src, selection.Members.Min(member => member.Slot),
            selection.Members, selection.Trials,
            type == EnmTmpTeamType.Dungeon ? DungeonRunVitals((uint)source.Src, selection.Members)
            : type == EnmTmpTeamType.Abyss ? AbyssRunVitals((uint)source.Src, selection.Members) : null) {
            SourceExt = source.SrcExt, TeamId = selection.TeamId, MapId = Map.MapId
        };
        CaptureBattleTeamChange();
        return 0;
    }

    private void SaveActiveSelection(ActiveTemporaryTeam active) =>
        _temporarySelections[(active.Type, active.Source, active.SourceExt)] = new(active.Type, active.Source, active.Members) {
            SourceExt = active.SourceExt, TeamId = active.TeamId, Trials = active.Trials,
            Members = active.Type == EnmTmpTeamType.Wanted && !Wanted.MatchesRun((uint)active.Source) ?
                active.Members.Select(member => member with { Gems = [] }).ToArray() :
                active.Members
        };

    /// <param name="notify">
    /// False when the client travels to another map on the reply. It builds a team as soon as it is announced, and the
    /// characters it is still loading then outlive the map: they register their attacks before the damage table of the
    /// next map is loaded, and every hit of the team deals 0. The client asks for its teams again on arrival.
    /// </param>
    /// <param name="initializeMapTeam">True on arrival, to activate the fixed team of the map.</param>
    public bool ReconcileTemporaryTeam(bool notify = true, bool initializeMapTeam = false)
    {
        var storyExpired = ExpireStoryTeam(notify);
        if (Battles.Current is not null)
            return storyExpired;

        var type = InAbyss ? EnmTmpTeamType.Abyss
            : InWantedRun ? EnmTmpTeamType.Wanted
            : Dungeons.Current is {} dungeon && DungeonUsesTemporaryTeam(dungeon.DungeonId) ? EnmTmpTeamType.Dungeon : EnmTmpTeamType.None;

        var source = type == EnmTmpTeamType.Abyss ? AbyssRoomSource
            : type == EnmTmpTeamType.Wanted ? Wanted.CurrentEntryId
            : type == EnmTmpTeamType.Dungeon ? DungeonTeamSource(Dungeons.Current!.DungeonId) : 0;

        if (type != EnmTmpTeamType.None)
        {
            if (ActiveTemporaryTeam is {} current && current.Type == type && current.Source == source)
                return storyExpired;

            if (ActiveTemporaryTeam is { Type: EnmTmpTeamType.World or EnmTmpTeamType.Map } story)
                SuspendedStoryTeam = story;

            if (SetTemporaryTeam(type, new TeamSrc { Src = source, SrcExt = 0 }) != 0)
                return storyExpired;
        } else if (ActiveTemporaryTeam is { Type: EnmTmpTeamType.Dungeon or EnmTmpTeamType.Wanted or EnmTmpTeamType.Abyss } finished)
        {
            SaveActiveSelection(finished);
            ActiveTemporaryTeam = SuspendedStoryTeam is {} suspended && suspended.MapId == Map.MapId ? suspended : null;
            SuspendedStoryTeam = null;
        } else if (ActiveTemporaryTeam is { Type: EnmTmpTeamType.Map or EnmTmpTeamType.World } mapTeam && mapTeam.MapId != Map.MapId)
        {
            SaveActiveSelection(mapTeam);
            ActiveTemporaryTeam = null;
        } else if (!initializeMapTeam || !ActivateInitialMapTeam())
            return storyExpired;

        if (ActiveTemporaryTeam is null && initializeMapTeam)
            ActivateInitialMapTeam();

        if (notify)
            _changes.Add(new SCCharacterCurTeamRsp { Result = 0, CurTeam = CurrentTeamData() });
        return true;
    }

    private bool ActivateInitialMapTeam() => ActiveTemporaryTeam is null
                                             && assets.TmpTeams.Resolve(EnmTmpTeamType.Map, Map.MapId, 0) is not null
                                             && SetTemporaryTeam(EnmTmpTeamType.Map, new TeamSrc { Src = Map.MapId, SrcExt = 0 }) == 0;

    private IReadOnlyList<RunVitals> DungeonRunVitals(uint type, IEnumerable<TeamMemberState> members) =>
        assets.Dungeons.TypeInstance(type) is not {} row ?
            [] :
            members.Where(member => Characters.Owns(member.InstId))
                .Select(member => new RunVitals(member.InstId,
                    TempTeamManager.Ratio(Characters.MaxHp(member.InstId), row.CharacterHpRatio),
                    TempTeamManager.Ratio(Characters.PermanentLiquidMax(member.InstId), row.CharacterPermanentLiquidRatio))).ToArray();

    private IReadOnlyList<RunVitals> AbyssRunVitals(uint source, IEnumerable<TeamMemberState> members) =>
        assets.Abyss.RoomById(source) is not {} row ?
            [] :
            members.Where(member => Characters.Owns(member.InstId))
                .Select(member => new RunVitals(member.InstId,
                    TempTeamManager.Ratio(Characters.MaxHp(member.InstId), row.Hp),
                    TempTeamManager.Ratio(Characters.PermanentLiquidMax(member.InstId), row.Energy))).ToArray();
}
