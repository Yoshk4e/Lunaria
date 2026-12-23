namespace Lunaria.Game.Player.Managers;

public sealed partial class AffinityManager
{
    public IReadOnlyList<AffinityCharacterState> AssignAssistant(ulong uid, uint position)
    {
        if (position != 0 && !assets.IsAssistantPosition(position))
            throw new ArgumentOutOfRangeException(nameof(position));

        var changed = new List<AffinityCharacterState>();

        if (position != 0)
        {
            foreach (var occupant in _state.Characters.Where(row => row.Uid != uid && row.AssistantPos == position))
                changed.Add(occupant with { AssistantPos = 0 });
        }
        changed.Add(Get(uid) with { AssistantPos = position });
        var next = _state;
        foreach (var character in changed) next = Replace(next, character);
        _state = next;
        return changed;
    }
}
