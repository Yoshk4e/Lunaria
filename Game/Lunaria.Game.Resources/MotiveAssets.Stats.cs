namespace Lunaria.Game.Resources;

public sealed partial class MotiveAssets
{
    private const int BasisPoints = 10_000;

    public IEnumerable<AttributeModifier> Modifiers(uint id, uint level, uint stage, uint refinement)
    {
        var row = Row(id);
        if (!_levels.TryGetValue((level, stage), out var scale))
            throw new ResourceException("P_MotiveLevelTemplateTable.json", $"missing level {level}, break {stage}");
        if (!_refinements.TryGetValue((row.RefineTemplateId, refinement), out var subScale))
            throw new ResourceException("P_MotiveRefineTemplateTable.json", $"missing template {row.RefineTemplateId}, refinement {refinement}");
        yield return _inside.Modifier("MAXHP", (decimal)row.Maxhp * scale.ScaleMaxhp / BasisPoints);
        yield return _inside.Modifier("ATK", (decimal)row.Atk * scale.ScaleAtk / BasisPoints);
        for (var index = 0; index < row.SubAttributeType.Count; index++)
            yield return _inside.Modifier(row.SubAttributeType[index], (decimal)row.SubAttributeValue[index] * subScale / BasisPoints);
    }
}
