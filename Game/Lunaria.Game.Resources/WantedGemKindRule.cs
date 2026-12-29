using System.Globalization;

namespace Lunaria.Game.Resources;

public sealed record WantedGemKindRule(EventRequirement Event, uint KindCount)
{
    internal static WantedGemKindRule Read(EventRequirement rule)
    {
        if (rule.Args is [var count, var filter] && UnlockAssets.Normalize(filter) == "0"
            && uint.TryParse(UnlockAssets.Normalize(count), NumberStyles.None, CultureInfo.InvariantCulture, out var kinds) && kinds > 0)
            return new(rule, kinds);

        throw new ResourceException("P_AchievementTable.json", $"invalid {rule.SubType} rule arguments: {string.Join(", ", rule.Args)}");
    }
}
