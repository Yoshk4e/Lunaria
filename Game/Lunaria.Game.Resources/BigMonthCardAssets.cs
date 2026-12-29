using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record BigMonthCardPeriod(PBigMonthCardPeriodTable Row, DateTimeOffset Start, DateTimeOffset End, DateTimeOffset BuyEnd);
public sealed record BigMonthCardLevel(uint Level, uint NeedExp, IReadOnlyList<ItemGrant> Free, IReadOnlyList<ItemGrant> Paid);

public sealed class BigMonthCardAssets
{
    private const uint RowPeriodDivisor = 10000;
    private readonly Dictionary<uint, BigMonthCardPeriod> _periods;
    private readonly Dictionary<uint, BigMonthCardLevel[]> _levels;
    private readonly Dictionary<uint, BigMonthCardEventRow[]> _events;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _primeRewards;
    private readonly Dictionary<uint, uint> _voucherSubIds = [];
    public uint BuyLevelItem { get; }
    public uint BuyLevelCost { get; }
    public uint WeeklyExperienceLimit { get; }
    public uint PrimeLevels { get; }
    public uint ExpiryMailTemplate { get; }
    public IReadOnlyCollection<BigMonthCardPeriod> Periods => _periods.Values;
    public IEnumerable<EventRequirement> Requirements => _events.Values.SelectMany(rows => rows)
        .Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));

    internal BigMonthCardAssets(GameData data)
    {
        var constants = data.PBigMonthCardConstConfig.Values.ToDictionary(row => row.Key, row => row.Value);
        BuyLevelItem = uint.Parse(constants[BigMonthCardConstant.BuyLevelItemID], CultureInfo.InvariantCulture);
        BuyLevelCost = uint.Parse(constants[BigMonthCardConstant.BuyLevelItemCount], CultureInfo.InvariantCulture);
        WeeklyExperienceLimit = uint.Parse(constants[BigMonthCardConstant.WeeklyEventExpLimit], CultureInfo.InvariantCulture);
        PrimeLevels = uint.Parse(constants[BigMonthCardConstant.BugHighGradeLevelAdd], CultureInfo.InvariantCulture);
        ExpiryMailTemplate = uint.Parse(constants[BigMonthCardConstant.ResendRewardEmail], CultureInfo.InvariantCulture);

        if (!data.PTemplateMailTable.Values.Any(row => row.Id == ExpiryMailTemplate))
            throw new ResourceException("Big month card", $"Missing expiry mail template {ExpiryMailTemplate}");

        _periods = data.PBigMonthCardPeriodTable.Values.ToDictionary(row => row.Id, row => new BigMonthCardPeriod(row,
            Boundary(row.StartTime, row.TimeType), Boundary(row.EndTime, row.TimeType), Boundary(row.BuyEndTime, row.TimeType)));

        _primeRewards = _periods.Values.ToDictionary(row => row.Row.Id,
            row => Rewards(data, row.Row.HighChargeAwardList, row.Row.HighChargeAwardCount));

        var chargeGoods = data.PChargeTable.Values.ToDictionary(row => row.Id);
        foreach (var item in data.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.ConvertBattlePass))
        {
            if (item.Param is not [var chargeId, var subId]
                || !chargeGoods.TryGetValue(chargeId, out var charge)
                || charge.ChargeType != ChargeType.BigMonthCard || charge.SubId != subId
                || !_periods.Values.Any(period => period.Row.LowChargeId == subId || period.Row.HighChargeId == subId))
                throw new ResourceException("P_ItemTable.json", $"Invalid Big Month Card voucher {item.Id}");

            _voucherSubIds.Add(item.Id, subId);
        }

        var levels = data.PBigMonthCardLevelTable1.Values.Cast<BigMonthCardLevelRow>()
            .Concat(data.PBigMonthCardLevelTable2.Values).Concat(data.PBigMonthCardLevelTable3.Values);

        _levels = levels.GroupBy(row => row.Id / RowPeriodDivisor).ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id)
            .Select(row => new BigMonthCardLevel(row.Id % RowPeriodDivisor, row.NeedExp,
                Rewards(data, row.FreeAwardList, row.FreeAwardCount), Rewards(data, row.ChargeAwardList, row.ChargeAwardCount))).ToArray());

        _events = data.PBigMonthCardEventTable1.Values.Cast<BigMonthCardEventRow>().Concat(data.PBigMonthCardEventTable2.Values)
            .Concat(data.PBigMonthCardEventTable3.Values).GroupBy(row => row.Id / RowPeriodDivisor)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).ToArray());

        foreach (var period in _periods.Values)
        {
            if (period.Start >= period.End || period.BuyEnd > period.End || !_levels.TryGetValue(period.Row.Id, out var rows)
                || rows.Where((row, index) => row.Level != index + 1 || row.NeedExp == 0).Any()
                || !_events.TryGetValue(period.Row.Id, out var events) ||
                events.Any(row => !Enum.IsDefined(row.EventPeriod) || row.NeedCount == 0))
                throw new ResourceException("Big month card", $"Invalid native period {period.Row.Id}");
        }
    }

    public BigMonthCardPeriod? Active(DateTimeOffset now) => _periods.Values.SingleOrDefault(row => now >= row.Start && now < row.End);
    public bool HasPeriod(uint id) => _periods.ContainsKey(id);
    public IReadOnlyList<BigMonthCardLevel> Levels(uint period) => _levels[period];
    public IReadOnlyList<BigMonthCardEventRow> Events(uint period) => _events[period];
    public IReadOnlyList<ItemGrant> PrimeRewards(uint period) => _primeRewards[period];
    public uint VoucherSubId(uint item) => _voucherSubIds.GetValueOrDefault(item);

    public static DateTimeOffset Boundary(string text, uint type = 0) => new(
        DateTime.ParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        type == 1 ? TimeSpan.FromHours(8) : TimeSpan.Zero);

    internal static IReadOnlyList<ItemGrant> Rewards(GameData data, IReadOnlyList<uint> ids, IReadOnlyList<uint> counts)
    {
        if (ids.Count != counts.Count) throw new InvalidDataException("Mismatched battle-pass reward arrays");

        return ids.Select((id, index) => new ItemGrant(data.Items.Exists(id) ?
            id :
            data.Items.CurrencyItemFor(checked((int)id))
            ?? throw new InvalidDataException($"Unknown battle-pass reward {id}"), counts[index])).ToArray();
    }
}
