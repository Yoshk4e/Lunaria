using System.Globalization;
using Msg;

namespace Lunaria.Game.Resources;

public sealed record WantedSelection(uint Entry, uint Count, IReadOnlyList<uint> Items);

public sealed class WantedSelectionAssets
{
    private readonly Dictionary<uint, WantedSelection> _entries = [];

    internal WantedSelectionAssets(GameData data)
    {
        foreach (var entry in data.PWantedPosterEntryTable.Values.Where(row => row.ChooseDropId != 0))
        {
            if (!data.PDropTableSystem.TryGetValue(entry.ChooseDropId.ToString(CultureInfo.InvariantCulture), out var drop))
                throw new ResourceException("Wanted selections", $"Missing choice preview {entry.ChooseDropId}");

            var items = drop.RewardShow.Select(value => uint.Parse(value.Split('=')[0], CultureInfo.InvariantCulture)).ToArray();

            if (entry.ChooseCnt == 0 || entry.ChooseCnt > items.Length || items.Length > (int)EnmSizeLimit.MaxWantedChooseDropIndexLen
                || items.Any(id => !data.Items.Exists(id)))
                throw new ResourceException("Wanted selections", $"Invalid choice preview of entry {entry.Id}");

            _entries.Add(entry.Id, new(entry.Id, entry.ChooseCnt, items));
        }
    }

    public WantedSelection? Entry(uint id) => _entries.GetValueOrDefault(id);

    public bool Valid(uint entry, IReadOnlyList<uint> indexes) => Entry(entry) is {} definition
                                                                  && indexes.Count == definition.Count &&
                                                                  indexes.Distinct().Count() == indexes.Count &&
                                                                  indexes.All(index => index < definition.Items.Count);
}
