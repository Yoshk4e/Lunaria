using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class AffinityAssets
{
    private sealed class AffinityProgression
    {
        private readonly ulong[] _totalExp;
        private readonly Dictionary<uint, uint> _locations;
        private readonly Dictionary<uint, uint> _dates;
        private readonly Dictionary<uint, uint> _animations;
        private readonly Dictionary<uint, uint> _intel;
        private readonly Dictionary<uint, uint> _voices;

        public IReadOnlyList<PAffinityLevel> Levels { get; }

        public AffinityProgression(IEnumerable<PAffinityLevel> levels)
        {
            Levels = Array.AsReadOnly(levels.OrderBy(row => row.Level).ToArray());
            _totalExp = new ulong[Levels.Count + 1];
            for (var index = 0; index < Levels.Count; index++)
                _totalExp[index + 1] = checked(_totalExp[index] + Levels[index].Exp);

            _locations = UnlockLevels(row => row.UnlockLocationId);
            _dates = UnlockLevels(row => row.UnlockAppointment);
            _animations = UnlockLevels(row => row.UnlockAnimation);
            _intel = UnlockLevels(row => row.UnlockIntel);
            _voices = UnlockLevels(row => row.UnlockVoices);
        }

        private Dictionary<uint, uint> UnlockLevels(Func<PAffinityLevel, IEnumerable<uint>> select) => Levels
            .SelectMany(row => select(row).Select(id => new { Id = id, row.Level }))
            .GroupBy(unlock => unlock.Id)
            .ToDictionary(group => group.Key, group => group.Min(unlock => unlock.Level));

        public ulong TotalExp(uint level) => _totalExp[level == 0 ? 0 : (int)Math.Min(level - 1, (uint)Levels.Count)];

        public bool LocationUnlocked(uint level, uint location) =>
            _locations.TryGetValue(location, out var required) && level >= required;

        public bool DateUnlocked(uint level, uint date) =>
            _dates.TryGetValue(date, out var required) && level >= required;

        public bool AnimationUnlocked(uint level, uint action) =>
            _animations.TryGetValue(action, out var required) && level >= required;

        public IReadOnlyList<uint> Readable(uint level, AffinityReadKind kind) =>
            (kind == AffinityReadKind.Intel ? _intel : _voices)
            .Where(unlock => unlock.Value <= level).Select(unlock => unlock.Key).Order().ToArray();
    }
}
