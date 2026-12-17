using Google.Protobuf;
using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Motives;

public sealed partial class MotiveManager
{
    [Untracked]
    private readonly Dictionary<ulong, CmdMotiveData> _changed = [];
    [Untracked]
    private readonly HashSet<ulong> _removed = [];

    private void MarkChanged(MotiveState state, bool removed = false)
    {
        if (removed)
        {
            _changed.Remove(state.UniqId);
            _removed.Add(state.UniqId);
            _skins.Remove(state.UniqId);
        } else
        {
            _removed.Remove(state.UniqId);
            _changed[state.UniqId] = ToCmdMotiveData(state);
        }
    }

    public IReadOnlyList<IMessage> DrainChanges(EnmItemReason reason)
    {
        var messages = new List<IMessage>();
        foreach (var batch in _removed.Chunk(BatchSize))
            messages.Add(new SCMotiveRemoveNtf { Reason = reason, MotiveUniqIds = { batch } });
        foreach (var batch in _changed.Values.Chunk(BatchSize))
            messages.Add(new SCMotiveAddNtf { Reason = reason, MotiveElems = { batch } });
        ClearPendingChanges();
        return messages;
    }

    public void ClearPendingChanges()
    {
        _changed.Clear();
        _removed.Clear();
    }
}
