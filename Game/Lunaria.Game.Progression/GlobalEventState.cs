using Lunaria.Game.Resources;

namespace Lunaria.Game.Progression;

public sealed record GlobalEventCounter(GlobalEventSub SubType, IReadOnlyList<string> Args, ulong Value);
public sealed record GlobalEventSave(IReadOnlyList<GlobalEventCounter> Counters, IReadOnlyList<uint> ReadFeatures);
