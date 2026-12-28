using Msg;

namespace Lunaria.Game.Wanted;

public sealed record WantedDropSelection(uint Entry, IReadOnlyList<uint> Indexes);

public sealed partial class WantedManager
{
    public SCWantedChooseDropQueryRsp SelectedDrops(uint entry)
    {
        if (entry != 0 && assets.Wanted.Entry(entry) is null) return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        return new() { ChooseDrops = { Progress.ChooseDrops.Where(row => entry == 0 || row.Entry == entry).Select(ToSelection) } };
    }

    public SCWantedChooseDropSetRsp SelectDrops(uint entry, IReadOnlyList<uint> indexes)
    {
        if (assets.Wanted.Entry(entry) is null || indexes.Count != 0 && !assets.WantedSelections.Valid(entry, indexes))
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var remaining = Progress.ChooseDrops.Where(row => row.Entry != entry).ToArray();

        if (indexes.Count != 0 && remaining.Length >= (int)EnmSizeLimit.MaxWantedChooseDropLen)
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        Progress = Progress with {
            ChooseDrops = indexes.Count == 0 ?
                remaining :
                remaining.Append(new(entry, indexes.Order().ToArray())).OrderBy(row => row.Entry).ToArray()
        };
        return new() { ChooseDrop = new() { EntryId = entry, Indexes = { indexes.Order() } } };
    }

    /// <summary>The items the player selected for the Stay Bonus of <paramref name="entry"/>.</summary>
    public IReadOnlyList<uint> SelectedItems(uint entry) =>
        assets.WantedSelections.Entry(entry) is { } definition
        && Progress.ChooseDrops.FirstOrDefault(row => row.Entry == entry) is { } selection ?
            selection.Indexes.Select(index => definition.Items[(int)index]).ToArray() :
            [];

    private static CmdWantedChooseDrop ToSelection(WantedDropSelection row) => new() { EntryId = row.Entry, Indexes = { row.Indexes } };
}
