using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class MonthlyPurchaseRewardAssets
{
    public DateTimeOffset Start { get; }
    public DateTimeOffset End { get; }
    public IReadOnlyList<ItemGrant> Rewards { get; }

    internal MonthlyPurchaseRewardAssets(GameData data)
    {
        var config = data.PPurchaseRewardConfig.Values.ToDictionary(row => row.Kye, row => row.Value);
        Start = BigMonthCardAssets.Boundary(config[PurchaseRewardKey.StartTime].Single());
        End = BigMonthCardAssets.Boundary(config[PurchaseRewardKey.EndTime].Single());
        var values = config[PurchaseRewardKey.Items].Select(value => uint.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        if (Start >= End || values.Length % 2 != 0) throw new ResourceException("Monthly purchase reward", "Invalid native configuration");

        Rewards = BigMonthCardAssets.Rewards(data, values.Where((_, index) => index % 2 == 0).ToArray(),
            values.Where((_, index) => index % 2 != 0).ToArray());
    }

    public bool IsOpen(DateTimeOffset now) => now >= Start && now <= End;
}
