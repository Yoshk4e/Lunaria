using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class TmpTeamAssets
{
    private readonly Dictionary<uint, PTmpTeamTable> _teams;
    private readonly Dictionary<(uint Type, ulong Source), uint> _worldTeams = [];
    private readonly Dictionary<(uint Type, ulong Source), PTaskPersistentTable> _worldObjects = [];
    private readonly Dictionary<uint, PTmpCharacterTable> _members;
    private readonly Dictionary<uint, PMapTeamTable> _mapTeams;
    private readonly Dictionary<uint, PTmpTrainingGroupTable[]> _training;
    private readonly MapAssets _maps;
    private readonly uint _femaleMainCharacter;
    private readonly uint _maleMainCharacter;

    public TmpTeamAssets(IReadOnlyDictionary<string, PTmpTeamTable> teams,
        IReadOnlyDictionary<string, PTmpCharacterTable> members,
        IReadOnlyDictionary<string, PTmpTrainingGroupTable> training,
        IReadOnlyDictionary<string, PMapTeamTable> mapTeams, MapAssets maps,
        IReadOnlyDictionary<string, PCharacterConstConfig> constants,
        IEnumerable<PTaskPersistentTable>? taskObjects = null)
    {
        _teams = teams.Values.ToDictionary(row => row.Id);
        _members = members.Values.ToDictionary(row => row.Id);
        _training = training.Values.GroupBy(row => row.GroupId)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.WorldLevel).ToArray());
        _mapTeams = mapTeams.Values.ToDictionary(row => row.Id);
        _maps = maps;
        var characterConstants = new ConstantTable<CharacterConstant, uint>("P_CharacterConstConfig.json",
            constants.Values.ToDictionary(row => row.Key, row => row.Value));
        _femaleMainCharacter = characterConstants[CharacterConstant.FemaleMainCharacterID];
        _maleMainCharacter = characterConstants[CharacterConstant.MaleMainCharacterID];
        foreach (var team in _teams.Values)
            if (team.TmpCharacters.Any(id => !_members.ContainsKey(id)))
                throw new ResourceException("P_TmpTeamTable.json", $"team {team.Id} has an unknown temporary character");

        foreach (var row in taskObjects ?? [])
        {
            if ((TaskObjectSystem)row.SystemType != TaskObjectSystem.AreaControl)
                continue;
            if (!uint.TryParse(row.ObjectParam, out var teamId) || !_teams.ContainsKey(teamId))
                throw new ResourceException("P_TaskPersistentTable", $"temporary-team object {row.Id} has an unknown team");
            _worldTeams.Add((row.TaskType, row.Id), teamId);
            _worldObjects.Add((row.TaskType, row.Id), row);
        }
    }

    public PTmpCharacterTable? Member(uint id) => _members.GetValueOrDefault(id);
    public PTaskPersistentTable? WorldObject(ulong source, ulong extension) => extension <= uint.MaxValue
        ? _worldObjects.GetValueOrDefault(((uint)extension, source)) : null;
    public uint CharacterId(PTmpCharacterTable member, EnmGender gender)
    {
        if (member.CharacterId != _femaleMainCharacter && member.CharacterId != _maleMainCharacter)
            return member.CharacterId;
        var current = gender == EnmGender.Male ? _maleMainCharacter : _femaleMainCharacter;
        var family = gender == EnmGender.Male ? _femaleMainCharacter : _maleMainCharacter;
        return (GenderAdaptiveType)member.GenderAdaptiveType switch {
            GenderAdaptiveType.GenderSame => current,
            GenderAdaptiveType.GenderRevert => family,
            _ => member.CharacterId
        };
    }
    /// <summary>Quest type of the steps that change the team of a map.</summary>
    public uint? MapTaskType(ulong mapId) => _maps.Map(mapId) is { } map
        && _mapTeams.TryGetValue(map.MapTeamId, out var config) ? config.TaskType : null;

    public PTmpTeamTable? GetBySrc(uint id) => _teams.GetValueOrDefault(id);

    public PTmpTeamTable? Resolve(EnmTmpTeamType type, ulong source, ulong extension)
    {
        if (type == EnmTmpTeamType.World && extension <= uint.MaxValue
            && _worldTeams.TryGetValue(((uint)extension, source), out var worldTeam))
            return _teams[worldTeam];
        if (type == EnmTmpTeamType.World && source <= uint.MaxValue)
            return _teams.GetValueOrDefault((uint)source) is { } team && team.TaskType == extension
                && Enum.IsDefined((EGameTaskType)extension) ? team : null;
        if (type != EnmTmpTeamType.Map || _maps.Map(source) is not { } map
            || !_mapTeams.TryGetValue(map.MapTeamId, out var config))
            return null;
        var id = config.InitTmpTeam;
        if (extension != 0)
        {
            var mapping = config.StepTmpTeam.Select(entry => entry.Split('='))
                .FirstOrDefault(parts => parts.Length == 2 && ulong.TryParse(parts[0], out var step) && step == extension);
            if (mapping is null || !uint.TryParse(mapping[1], out id))
                return null;
        }
        return _teams.GetValueOrDefault(id);
    }

    public PTmpTrainingGroupTable Training(uint template, uint worldLevel)
    {
        var group = _members[template].TrainingGroupId;
        if (!_training.TryGetValue(group, out var rows))
            throw new ResourceException("P_TmpTrainingGroupTable.json", $"missing training group {group}");
        return rows.LastOrDefault(row => row.WorldLevel <= Math.Max(worldLevel, 1))
            ?? throw new ResourceException("P_TmpTrainingGroupTable.json", $"training group {group} has no row for world level {worldLevel}");
    }

    public IReadOnlyList<PTmpCharacterTable> MembersOf(PTmpTeamTable team) =>
        team.TmpCharacters.Select(id => _members[id]).ToArray();
}
