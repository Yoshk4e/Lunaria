using Lunaria.Game.Resources;

namespace Lunaria.Game.Equipment;

public sealed record EquipmentState
{
    public required ulong Uid { get; init; }
    public required uint Tid { get; init; }
    public ulong OwnerUid { get; init; }
    public bool Locked { get; init; }
    public IReadOnlyList<uint> Refinements { get; init; } = [];
    public IReadOnlyList<EquipmentEnchant> Enchants { get; init; } = [];
    public uint Candidate { get; init; }
    public uint TotalEnchantCount { get; init; }
}
