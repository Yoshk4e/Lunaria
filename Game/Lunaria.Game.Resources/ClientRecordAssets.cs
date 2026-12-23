using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class ClientRecordAssets
{
    private readonly HashSet<uint> _gameplay;
    private readonly Dictionary<uint, PTextMaskTable> _masks;

    internal ClientRecordAssets(GameData data)
    {
        _gameplay = data.CGameplayEntryTable.Values.Select(row => row.Id).ToHashSet();
        _masks = data.PTextMaskTable.Values.ToDictionary(row => row.Id);

        if (_masks.Values.Any(row => row.UnlockConditionTableKey.Count > 1))
            throw new ResourceException("P_TextMaskTable.json", "Client supports one unlock condition per mask");
    }

    public bool HasGameplay(uint id) => _gameplay.Contains(id);
    public PTextMaskTable? Mask(uint id) => _masks.GetValueOrDefault(id);

    public IEnumerable<uint> MaskGroup(uint id) => _masks[id].MaskGroupId == 0 ?
        [id] :
        _masks.Values.Where(row => row.MaskGroupId == _masks[id].MaskGroupId).Select(row => row.Id);
}
