using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record InteractionState(InteractionKind Kind, ulong Instance, uint State);

public sealed record InteractionSave
{
    public IReadOnlyList<InteractionState> Entries { get; init; } = [];
}

public sealed partial class InteractionManager(InteractionAssets assets) : TrackedObject
{
    private InteractionSave __tracked_state = new();
    [Tracked] private partial InteractionSave _state { get; set; }
    public InteractionSave Save => _state;
    public SCInteractStateAllDataRSP Query() => new() { InteractStates = { _state.Entries.Select(ToProto) } };

    public int Update(InteractionState entry)
    {
        if (!assets.Valid(entry.Kind, entry.Instance, entry.State)) return (int)EnmTextCode.EnmTextInvalidArgs;

        var others = _state.Entries.Where(row => row.Kind != entry.Kind || row.Instance != entry.Instance).ToArray();
        if (others.Length >= (int)EnmSizeLimit.MaxInteractStateNum) return (int)EnmTextCode.EnmTextMiniInteractStateInsertFailed;

        _state = _state with { Entries = others.Append(entry).OrderBy(row => row.Kind).ThenBy(row => row.Instance).ToArray() };
        return 0;
    }

    public int Delete(InteractionKind kind, ulong instance)
    {
        var entries = _state.Entries.Where(row => row.Kind != kind || row.Instance != instance).ToArray();
        if (entries.Length == _state.Entries.Count) return (int)EnmTextCode.EnmTextMiniInteractStateNotFound;

        _state = _state with { Entries = entries };
        return 0;
    }

    public void Load(InteractionSave state)
    {
        if (state.Entries.Count > (int)EnmSizeLimit.MaxInteractStateNum
            || state.Entries.Select(row => (row.Kind, row.Instance)).Distinct().Count() != state.Entries.Count
            || state.Entries.Any(row => !assets.Valid(row.Kind, row.Instance, row.State)))
            throw new InvalidDataException("Invalid saved world interaction state");

        _state = state;
        AcceptLoadedState();
    }

    private static InteractStateData ToProto(InteractionState row) =>
        new() { Type = (uint)row.Kind, InstId = row.Instance, State = row.State };
}
