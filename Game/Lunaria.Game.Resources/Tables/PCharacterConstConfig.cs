namespace Lunaria.Game.Resources.Tables;

[GameTable("P_CharacterConstConfig.json", Root = "P_CharacterConstConfig")]
public sealed record PCharacterConstConfig : TableRow
{
    public uint Id { get; init; }
    public string Key { get; init; } = "";
    public uint Value { get; init; }
}
