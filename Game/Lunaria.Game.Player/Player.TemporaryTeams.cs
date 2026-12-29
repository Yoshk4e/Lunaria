using Lunaria.Common.Tracking;
using Lunaria.Game.Characters;
using Lunaria.Game.Characters.Teams;
using Msg;

namespace Lunaria.Game.Player;

public sealed record TrialVitals(ulong InstanceId, uint TemplateId, int Hp, int Liquid)
{
    public uint CharacterId { get; init; }
}

public sealed record RunVitals(ulong InstanceId, int Hp, int Liquid);

public sealed record TemporaryTeamSelection(EnmTmpTeamType Type, ulong Source, IReadOnlyList<TeamMemberState> Members)
{
    public ulong SourceExt { get; init; }
    public uint TeamId { get; init; }
    public IReadOnlyList<TrialVitals> Trials { get; init; } = [];
}

public sealed record ActiveTemporaryTeam(
    EnmTmpTeamType Type,
    ulong Source,
    uint Slot,
    IReadOnlyList<TeamMemberState> Members,
    IReadOnlyList<TrialVitals> Trials,
    IReadOnlyList<RunVitals>? Runs = null
)
{
    public ulong SourceExt { get; init; }
    public uint TeamId { get; init; }
    public ulong MapId { get; init; }
}

public sealed partial class Player : TrackedObject
{
    private readonly TrackedDictionary<(EnmTmpTeamType, ulong, ulong), TemporaryTeamSelection> __tracked_temporarySelections = [];
    [Tracked]
    private partial TrackedDictionary<(EnmTmpTeamType, ulong, ulong), TemporaryTeamSelection> _temporarySelections { get; }
    public IReadOnlyCollection<TemporaryTeamSelection> TemporarySelections =>
        (IReadOnlyCollection<TemporaryTeamSelection>)_temporarySelections.Values;
    private ActiveTemporaryTeam? __trackedActiveTemporaryTeam = default!;
    [Tracked]
    public partial ActiveTemporaryTeam? ActiveTemporaryTeam { get; private set; }
    private ActiveTemporaryTeam? __trackedSuspendedStoryTeam = default!;
    [Tracked]
    public partial ActiveTemporaryTeam? SuspendedStoryTeam { get; private set; }
    public bool TemporaryTeamDirty => Changes.IsChanged(nameof(_temporarySelections))
                                      || Changes.IsChanged(nameof(ActiveTemporaryTeam)) || Changes.IsChanged(nameof(SuspendedStoryTeam));

    private bool ValidTemporarySource(EnmTmpTeamType type, ulong source, ulong extension) => type switch {
        EnmTmpTeamType.World => assets.TmpTeams.Resolve(type, source, extension) is not null,
        EnmTmpTeamType.Map => source == Map.MapId && assets.TmpTeams.Resolve(type, source, extension) is not null,
        EnmTmpTeamType.Dungeon => extension == 0 && source <= uint.MaxValue && assets.Dungeons.TypeInstance((uint)source) is not null,
        EnmTmpTeamType.Wanted => extension == 0 && source <= uint.MaxValue && assets.Wanted.Entry((uint)source) is not null,
        EnmTmpTeamType.Abyss => extension == 0 && source <= uint.MaxValue && assets.Abyss.LayerForRoom((uint)source) is not null,
        _ => false
    };

    private uint DungeonTeamSource(ulong dungeonId) =>
        assets.Dungeons.Dungeon(dungeonId)?.DungeonTypeId ?? 0;

    public TeamData? QueryTemporaryTeam(int type, ulong source, ulong extension = 0)
    {
        var kind = (EnmTmpTeamType)type;

        if (!ValidTemporarySource(kind, source, extension))
            return null;

        if (ActiveTemporaryTeam is { } active && active.Type == kind && active.Source == source && active.SourceExt == extension)
            return TemporaryTeamData(active);

        var selection = Selection(kind, source, extension);
        return selection is null ? null : TemporaryTeamData(selection);
    }

    private TemporaryTeamSelection? Selection(EnmTmpTeamType type, ulong source, ulong extension)
    {
        if (_temporarySelections.TryGetValue((type, source, extension), out var saved))
            return type == EnmTmpTeamType.Wanted && !Wanted.MatchesRun((uint)source) ?
                saved with { Members = saved.Members.Select(member => member with { Gems = [] }).ToArray() } :
                saved;

        if (type is EnmTmpTeamType.World or EnmTmpTeamType.Map)
            return CreateFixedSelection(type, source, extension);

        var members = type == EnmTmpTeamType.Abyss ? DefaultAbyssMembers((uint)source) : Teams.CurrentTeam()?.Members ?? [];
        if (type == EnmTmpTeamType.Wanted) members = members.Select(member => member with { Gems = [] }).ToArray();
        return new(type, source, members) { SourceExt = extension, TeamId = checked((uint)source) };
    }

    /// <summary>A layer opens with the teams and gems of the closest layer before it whose teams are complete, else with the
    /// current team in its first room. Characters saved for its other rooms are left out: the client sends nothing for
    /// teams that share a character, and its screen then stops responding.</summary>
    private IReadOnlyList<TeamMemberState> DefaultAbyssMembers(uint room)
    {
        if (assets.Abyss.LayerForRoom(room) is not { } layer) return [];

        var rooms = layer.RoomId;
        var index = rooms.TakeWhile(other => other != room).Count();
        var earlier = assets.Abyss.RoomsBefore(layer).Select(layerRooms => layerRooms.Select(SavedMembers).ToArray())
            .FirstOrDefault(teams => teams.All(team => team.Count > 0));
        var members = earlier is not null ? earlier.ElementAtOrDefault(index) ?? []
            : index == 0 ? Teams.CurrentTeam()?.Members ?? [] : [];

        var placed = rooms.Where(other => other != room).SelectMany(SavedMembers).Select(member => member.InstId).ToHashSet();
        return members.Where(member => !placed.Contains(member.InstId)).ToArray();

        IReadOnlyList<TeamMemberState> SavedMembers(uint other) =>
            _temporarySelections.TryGetValue((EnmTmpTeamType.Abyss, other, 0), out var saved) ? saved.Members : [];
    }

    public (int Result, TeamData? Team) UpdateTemporaryTeam(int type, ulong source, TeamData? data, ulong extension = 0)
    {
        var kind = (EnmTmpTeamType)type;

        if (!ValidTemporarySource(kind, source, extension) || data is null || Battles.Current is not null
            // A run left halfway stays active, and the formation screen saves its teams on every button, close included.
            || kind == EnmTmpTeamType.Abyss && InAbyss
            || kind is EnmTmpTeamType.World or EnmTmpTeamType.Map
            || ActiveTemporaryTeam is { } active && active.Type == kind && active.Source == source && active.SourceExt == extension
            || data.TeamId != source)
            return ((int)EnmTextCode.EnmTextWrongParam, null);

        // An Abyss team can be saved empty. A slot that only kept its gems comes without a character.
        var proposed = data.MemberData.Where(member => kind != EnmTmpTeamType.Abyss || member.InstId != 0).ToArray();
        if (!(kind == EnmTmpTeamType.Abyss && proposed.Length == 0) && !ValidOwnedMembers(proposed))
            return ((int)EnmTextCode.EnmTextWrongParam, null);

        var (code, gems) = Teams.CheckGems(proposed.Select(member =>
                (member.MemberSlotId, member.GemSlots.Select(gem => (gem.GemSlotId, gem.GemItemid)))),
            gem => Bag.CountOf(gem) > 0, assets.Progression.MaxGemCost(Progress.EarnedWorldLevel));

        if (code != 0)
            return (code, null);

        var previous = Selection(kind, source, extension);

        _temporarySelections[(kind, source, extension)] = new(kind, source,
            proposed.OrderBy(member => member.MemberSlotId).Select(member => new TeamMemberState {
                Slot = member.MemberSlotId, InstId = member.InstId, CharacterId = member.CharacterId,
                TemporaryLiquid = previous?.Members.FirstOrDefault(old => old.InstId == member.InstId)?.TemporaryLiquid ?? 0,
                Gems = gems.GetValueOrDefault(member.MemberSlotId) ?? []
            }).ToArray()) { SourceExt = extension, TeamId = data.TeamId };
        if (kind != EnmTmpTeamType.Wanted) RefreshAchievements();
        return (0, QueryTemporaryTeam(type, source, extension));
    }

    private bool ValidOwnedMembers(IEnumerable<TeamMemberData> proposed)
    {
        var members = proposed.ToArray();

        return members.Length is > 0 and <= TeamManager.MaxMembers
               && members.All(member => member.MemberSlotId is >= 1 and <= TeamManager.MaxMembers
                                        && Characters.Get(member.InstId)?.CharacterId == member.CharacterId)
               && members.Select(member => member.MemberSlotId).Distinct().Count() == members.Length
               && members.Select(member => member.InstId).Distinct().Count() == members.Length
               && members.Select(member => member.CharacterId).Distinct().Count() == members.Length;
    }

    public SCCharacterUpdateTmpTeam UpdateTemporaryTeams(int type, IEnumerable<TmpTeamData> proposed)
    {
        var reply = new SCCharacterUpdateTmpTeam { Result = 0, TeamType = type };
        var updates = proposed.ToArray();

        if (updates.Length > (int)EnmSizeLimit.MaxTmpTeamLen || updates.Any(update => update.TeamSrc is null)
                                                             || updates.Select(update => (update.TeamSrc.Src, update.TeamSrc.SrcExt))
                                                                 .Distinct().Count() != updates.Length)
            return new SCCharacterUpdateTmpTeam { Result = (int)EnmTextCode.EnmTextWrongParam, TeamType = type };

        var previous = _temporarySelections.ToArray();

        foreach (var update in updates)
        {
            var (code, team) = UpdateTemporaryTeam(type, update.TeamSrc.Src, update.TeamData, update.TeamSrc.SrcExt);

            if (code != 0)
            {
                _temporarySelections.Clear();

                foreach (var entry in previous)
                    _temporarySelections[entry.Key] = entry.Value;
                reply.Result = code;
                reply.TmpTeamData.Clear();
                break;
            }
            reply.TmpTeamData.Add(new TmpTeamData { TeamSrc = update.TeamSrc.Clone(), TeamData = team });
        }
        return reply;
    }
}
