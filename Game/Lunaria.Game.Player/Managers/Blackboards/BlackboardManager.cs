using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BlackboardValue(uint Row, ulong Character, float Value);
public sealed record BlackboardGroupState(uint Group, ulong Context, IReadOnlyList<BlackboardValue> Values);

public sealed record BlackboardSave
{
    public IReadOnlyList<BlackboardGroupState> Groups { get; init; } = [];
}

public sealed record BlackboardContext(uint Group, ulong Run, IReadOnlyList<ulong> Characters, Func<PAffixBlackboard, ulong, float> Derived);

public sealed partial class BlackboardManager(BlackboardAssets assets) : TrackedObject
{
    private BlackboardSave __tracked_state = new();
    [Tracked] private partial BlackboardSave _state { get; set; }
    public BlackboardSave Save => _state;

    public SCBlackboardQueryRsp Query(BlackboardContext context)
    {
        if (!assets.Exists(context.Group)) return new() { Result = (int)EnmTextCode.EnmTextWrongParam, GroupId = context.Group };

        return new() {
            GroupId = context.Group, Chars = {
                context.Characters.Select(character => new BlackboardChar {
                    CharUid = character, Entries = {
                        assets.Group(context.Group).Select(row => new BlackboardEntry {
                            Key = ByteString.CopyFromUtf8(row.Key), Value = Value(context, row, character)
                        })
                    }
                })
            }
        };
    }

    private float Value(BlackboardContext context, PAffixBlackboard row, ulong character) => row.Type switch {
        BlackboardType.ClientReadAndWrite => _state.Groups.FirstOrDefault(group => group.Group == row.GroupId && group.Context == context.Run)?
            .Values.FirstOrDefault(value => value.Row == row.Id && value.Character == character)?.Value ?? row.InitValue,
        BlackboardType.ClientOnlyRead => row.InitValue,
        _ => context.Derived(row, character)
    };

    public int CheckUpdate(BlackboardContext context, IEnumerable<BlackboardChar> characters)
    {
        var updates = characters.ToArray();

        if (!assets.Exists(context.Group) || updates.Length > (int)EnmSizeLimit.MaxBlackboardCharsPerGroup
                                          || updates.Select(row => row.CharUid).Distinct().Count() != updates.Length)
            return (int)EnmTextCode.EnmTextWrongParam;

        var definitions = assets.Group(context.Group).ToDictionary(row => ByteString.CopyFromUtf8(row.Key));

        foreach (var character in updates)
        {
            if (!context.Characters.Contains(character.CharUid)) return (int)EnmTextCode.EnmTextCharacterNotExist;

            if (character.Entries.Count > (int)EnmSizeLimit.MaxBlackboardKeysPerGroup
                || character.Entries.Select(row => row.Key).Distinct().Count() != character.Entries.Count)
                return (int)EnmTextCode.EnmTextWrongParam;

            foreach (var entry in character.Entries)
                if (!float.IsFinite(entry.Value) || !definitions.TryGetValue(entry.Key, out var row)
                                                 || row.Type != BlackboardType.ClientReadAndWrite &&
                                                 entry.Value != Value(context, row, character.CharUid))
                    return (int)EnmTextCode.EnmTextWrongParam;
        }
        return 0;
    }

    public void Apply(BlackboardContext context, IEnumerable<BlackboardChar> characters)
    {
        var values = _state.Groups.FirstOrDefault(group => group.Group == context.Group && group.Context == context.Run)?.Values
            .Where(value => context.Characters.Contains(value.Character)).ToList() ?? [];
        var definitions = assets.Group(context.Group).ToDictionary(row => ByteString.CopyFromUtf8(row.Key));

        foreach (var character in characters)
        foreach (var entry in character.Entries)
        {
            var row = definitions[entry.Key];
            if (row.Type != BlackboardType.ClientReadAndWrite) continue;

            values.RemoveAll(value => value.Character == character.CharUid && value.Row == row.Id);
            if (entry.Value != row.InitValue) values.Add(new(row.Id, character.CharUid, entry.Value));
        }

        _state = _state with {
            Groups = _state.Groups.Where(group => group.Group != context.Group)
                .Append(new(context.Group, context.Run, values.OrderBy(value => value.Character).ThenBy(value => value.Row).ToArray()))
                .OrderBy(group => group.Group).ToArray()
        };
    }

    public void Load(BlackboardSave state)
    {
        if (state.Groups.Select(row => row.Group).Distinct().Count() != state.Groups.Count || state.Groups.Any(group =>
                !assets.Exists(group.Group)
                || group.Values.Select(value => (value.Row, value.Character)).Distinct().Count() != group.Values.Count
                || group.Values.Select(value => value.Character).Distinct().Count() > (int)EnmSizeLimit.MaxBlackboardCharsPerGroup
                || group.Values.Any(value => value.Character == 0 || !float.IsFinite(value.Value) || assets.Row(value.Row) is not {} row
                                             || row.GroupId != group.Group || row.Type != BlackboardType.ClientReadAndWrite)))
            throw new InvalidDataException("Invalid saved blackboard values");

        _state = state;
        AcceptLoadedState();
    }
}
