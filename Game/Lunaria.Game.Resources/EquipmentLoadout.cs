namespace Lunaria.Game.Resources;

public sealed record EquipmentEnchant(uint Id, uint Level);
public sealed record EquipmentLoadout(uint EquipmentId, IReadOnlyList<uint> Refinements, IReadOnlyList<EquipmentEnchant> Enchants);
public sealed record EquipmentCost(IReadOnlyList<ItemGrant> Items, int Currency, long Money);
