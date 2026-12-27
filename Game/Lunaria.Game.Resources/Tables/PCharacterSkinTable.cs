namespace Lunaria.Game.Resources.Tables;

[GameTable("P_CharacterSkinTable.json", Root = "P_CharacterSkinTable")]
public sealed record PCharacterSkinTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint UnlockItemId { get; init; }
    public List<uint> UnlockGainItems { get; init; } = [];
}
