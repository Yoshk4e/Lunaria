using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class NewspaperAssets
{
    private readonly Dictionary<uint, PNewspaperMessage> _messages;
    private readonly Dictionary<uint, CNewspaperMessage> _display;
    private readonly Dictionary<uint, CNewspaperPublishFeedback> _feedback;
    public long StartTime { get; }
    public uint SlotCount { get; }
    public uint RefreshDays { get; }
    public IReadOnlyList<ItemGrant> Reward { get; }

    internal NewspaperAssets(GameData data)
    {
        _messages = data.PNewspaperMessage.Values.ToDictionary(row => row.Id);
        _display = data.CNewspaperMessage.Values.ToDictionary(row => row.Id);
        _feedback = data.CNewspaperPublishFeedback.Values.ToDictionary(row => row.Id);
        var constants = data.PNewspaperConst.Values.ToDictionary(row => row.Key, row => row.Value);
        RefreshDays = uint.Parse(constants[NewspaperConstant.RefreshDuration], CultureInfo.InvariantCulture);
        SlotCount = uint.Parse(constants[NewspaperConstant.SlotCount], CultureInfo.InvariantCulture);

        StartTime = DateTimeOffset.ParseExact(constants[NewspaperConstant.StartDate], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal).ToUnixTimeSeconds();
        Reward = data.SystemDrops.RequireFixedRewards(uint.Parse(constants[NewspaperConstant.RewardId], CultureInfo.InvariantCulture));

        if (RefreshDays == 0 || StartTime < 0 || StartTime > uint.MaxValue || SlotCount != (uint)EnmSizeLimit.NewspaperSlotCount
            || _messages.Count > (int)EnmSizeLimit.MaxNewspaperMessageNum
            || _messages.Values.Any(row =>
                row.TaskFinish.Count % 2 != 0 || row.TaskStepFinish.Count % 3 != 0 || !_display.ContainsKey(row.Id)))
            throw new ResourceException("Newspaper catalogs", "Invalid period, slot count, messages or task conditions");
    }

    public IReadOnlyCollection<PNewspaperMessage> Messages => _messages.Values;
    public bool HasMessage(uint id) => _messages.ContainsKey(id);

    public uint Period(DateTimeOffset now) => now.ToUnixTimeSeconds() < StartTime ?
        0 :
        checked((uint)((now.ToUnixTimeSeconds() - StartTime) / (long)TimeSpan.FromDays(RefreshDays).TotalSeconds + 1));

    public bool ValidFeedback(IReadOnlyList<uint> messages, IReadOnlyList<uint> feedback)
    {
        var tags = messages.SelectMany(id => _display[id].Tags).ToHashSet();

        return feedback.Count == SlotCount && feedback.Distinct().Count() == feedback.Count
                                           && feedback.All(id =>
                                               _feedback.TryGetValue(id, out var row) && row.Weight > 0 &&
                                               (row.Tag == 0 || tags.Contains(row.Tag)));
    }
}
