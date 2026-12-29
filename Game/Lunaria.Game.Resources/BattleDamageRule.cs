using System.Globalization;

namespace Lunaria.Game.Resources;

public sealed record BattleDamageRule(EventRequirement Event, IReadOnlyList<ulong> Characters, ulong? BattleThreshold)
{
    // PBAttackHitEvent.DamageValue is expressed in ten-thousandths of a damage point.
    public const ulong UnitsPerPoint = 10_000;

    internal static BattleDamageRule Read(EventRequirement rule)
    {
        if (rule.SubType == GlobalEventSub.CharacterDamageTotal && rule.Args is [var cumulativeCharacters])
            return new(rule, UnlockAssets.NumericArgs([cumulativeCharacters]), null);

        if (rule.SubType == GlobalEventSub.BattleDamageReach && rule.Args is [var battleCharacters, var threshold]
            && ulong.TryParse(UnlockAssets.Normalize(threshold), NumberStyles.None, CultureInfo.InvariantCulture, out var damage)
            && damage > 0 && damage <= ulong.MaxValue / UnitsPerPoint)
            return new(rule, UnlockAssets.NumericArgs([battleCharacters]), damage);

        throw new ResourceException("P_AchievementTable.json", $"invalid {rule.SubType} rule arguments: {string.Join(", ", rule.Args)}");
    }

    public bool MatchesCharacter(int character) => Characters.Contains(0UL) || character > 0 && Characters.Contains((ulong)character);
}
