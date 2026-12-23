using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Characters.Teams;

public sealed record TrialCharacterContext(
    PTmpCharacterTable Character,
    PTmpTrainingGroupTable Training,
    uint OwnedConstellation,
    IReadOnlyList<AttributeModifier> TeamModifiers
);

public sealed class TempTeamManager(GameData assets)
{
    public PBCharacterAttribData AttribDataOf(TrialCharacterContext context, ulong instId, int? hp = null, int? liquid = null)
    {
        var values = Attributes(context);
        var hpId = assets.Inside.Attr.Hp;
        var liquidId = assets.Inside.Attr.PermanentLiquid;
        var maximumHp = Maximum(values, assets.Inside.Attr.Maxhp);
        var maximumLiquid = Maximum(values, assets.Inside.Attr.PermanentLiquidMax);

        values[hpId] = AttributeTotals.FromBase(assets.Inside.Scale(hpId,
            Math.Clamp(hp ?? Ratio(maximumHp, context.Training.HpRate), 0, maximumHp)));
        values[liquidId] = AttributeTotals.FromBase(assets.Inside.Scale(liquidId, Math.Clamp(liquid ?? 0, 0, maximumLiquid)));

        return new PBCharacterAttribData {
            InstId = instId,
            AttribData = { values.Select(value => value.Value.ToProto(value.Key)) }
        };
    }

    public int MaxHp(TrialCharacterContext context) => Maximum(Attributes(context), assets.Inside.Attr.Maxhp);
    public int MaxLiquid(TrialCharacterContext context) => Maximum(Attributes(context), assets.Inside.Attr.PermanentLiquidMax);

    public IReadOnlyList<PBAttribDetailDataElem> AttributeDetails(TrialCharacterContext context, ulong instId, int hp, int liquid)
    {
        var profile = assets.Characters.AttributeProfile(context.Character.CharacterId, context.Training.Level);

        var modifiers = assets.TrialLoadouts.SourcedModifiers(context.Character.CharacterId, context.Training, context.OwnedConstellation)
            .Concat(context.TeamModifiers.Select(row => new SourcedAttributeModifier(OutsideAttributeSource.Buff, row)));

        return assets.Attribs.Details(profile, assets.Characters.WithoutBreakGrowth(profile), AttribDataOf(context, instId, hp, liquid),
            modifiers);
    }

    private Dictionary<int, AttributeTotals> Attributes(TrialCharacterContext context)
    {
        var profile = assets.Characters.AttributeProfile(context.Character.CharacterId, context.Training.Level);
        var values = assets.Attribs.ForCharacter(profile).ToDictionary(pair => pair.Key, pair => pair.Value);

        var bonuses = assets.TrialLoadouts.Modifiers(context.Character.CharacterId, context.Training, context.OwnedConstellation)
            .Concat(context.TeamModifiers).GroupBy(modifier => modifier.AttrId);

        foreach (var group in bonuses)
            values[group.Key] = values.GetValueOrDefault(group.Key) + AttributeTotals.Sum(group, assets.Inside.Scale(group.Key, 1));
        return values;
    }

    private int Maximum(IReadOnlyDictionary<int, AttributeTotals> values, int id) =>
        Math.Max(0, values.GetValueOrDefault(id).Value / assets.Inside.Scale(id, 1));

    public static int Ratio(int maximum, uint ratio) =>
        (int)((long)maximum * Math.Min(ratio, (uint)TeamLiquid.MaxBasisPoints) / TeamLiquid.MaxBasisPoints);
}
