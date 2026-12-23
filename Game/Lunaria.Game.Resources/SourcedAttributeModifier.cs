namespace Lunaria.Game.Resources;

// DataEnumTypeConfig.OutsideAttributeSource.
public enum OutsideAttributeSource
{
    Init = 1,
    Level,
    Motive,
    Talent,
    Equipment,
    Buff,
    Break,
    Constellation
}

public readonly record struct SourcedAttributeModifier(OutsideAttributeSource Source, AttributeModifier Modifier);
public readonly record struct SourcedAttributeTotals(OutsideAttributeSource Source, AttributeTotals Totals);
