using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class MemoryAssets
{
    private FrozenSet<uint> _bookItems = FrozenSet<uint>.Empty;
    private FrozenSet<uint> _submissionItems = FrozenSet<uint>.Empty;
    private HashSet<CompendiumKind> _compendiumKinds = [];
    private Dictionary<uint, IReadOnlyList<uint>> _acquisitionEntries = [];
    private Dictionary<CompendiumKind, IReadOnlyList<uint>> _entriesByKind = [];
    private Dictionary<CompendiumKind, IReadOnlyList<PCompendiumAwardTable>> _awardsByKind = [];
    private Dictionary<uint, uint> _districtMaxLevels = [];

    private void IndexCatalogs()
    {
        _bookItems = _entries.Values.Where(row => row.ContentType == CompendiumKind.Book)
            .SelectMany(row => row.ContentParam).ToFrozenSet();
        _compendiumKinds = _types.Values.Select(row => row.CompendiumType).ToHashSet();

        _acquisitionEntries = _entries.Values.Where(row => row.ContentType is CompendiumKind.Book or CompendiumKind.Equipment)
            .SelectMany(row => row.ContentParam.Distinct().Select(content => (Content: content, Entry: row.Id)))
            .GroupBy(pair => pair.Content).ToDictionary(group => group.Key,
                group => (IReadOnlyList<uint>)Array.AsReadOnly(group.Select(pair => pair.Entry).ToArray()));

        _entriesByKind = _entries.Values.GroupBy(Kind).ToDictionary(group => group.Key,
            group => (IReadOnlyList<uint>)Array.AsReadOnly(group.Select(row => row.Id).ToArray()));
        _awardsByKind = _awards.Values.GroupBy(row => row.CompendiumId).ToDictionary(group => group.Key,
            group => (IReadOnlyList<PCompendiumAwardTable>)Array.AsReadOnly(group.OrderBy(row => row.Id).ToArray()));
        _districtMaxLevels = _levels.Keys.GroupBy(key => key.District)
            .ToDictionary(group => group.Key, group => group.Max(key => key.Level));
    }

    public IReadOnlySet<uint> BookItems => _bookItems;
    public bool IsSubmissionItem(uint item) => _submissionItems.Contains(item);
    public bool CanAcquireContent(uint content) => _acquisitionEntries.ContainsKey(content);
    public IReadOnlyList<uint> EntriesForAcquiredContent(uint content) => _acquisitionEntries.GetValueOrDefault(content) ?? [];
    public IReadOnlyList<uint> EntriesOfKind(CompendiumKind kind) => _entriesByKind.GetValueOrDefault(kind) ?? [];
}
