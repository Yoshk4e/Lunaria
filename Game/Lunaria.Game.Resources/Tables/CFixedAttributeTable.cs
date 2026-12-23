namespace Lunaria.Game.Resources.Tables;

[GameTable("C_FixedAttributeTable.json", Root = "C_FixedAttributeTable")]
public record CFixedAttributeTable : TableRow
{
    public uint Id { get; init; }
    public uint TeamId { get; init; }
    public uint PermanentLiquidMax { get; init; }
    public int MoveSpeedRatio { get; init; }
    public int ShieldEffectScale { get; init; }
    public int ArmorId { get; init; }
    public int DefBloodElementSilver { get; init; }
    public int DefBloodElementBlackIron { get; init; }
    public int DefBloodElementFire { get; init; }
    public int DefBloodElementIce { get; init; }
    public int DefBloodElementThunder { get; init; }
    public int DefBloodElementGravity { get; init; }
    public int DefBloodElementRadiation { get; init; }
    public int HitHeight { get; init; }
    public int HitHeightMax { get; init; }
    public int HitHeightMid { get; init; }
    public int HitHeightMin { get; init; }
    public int AggressiveRadiusPlayer { get; init; }
    public int AggressiveRadiusNear { get; init; }
    public int NearSectorExcludeRadius { get; init; }
    public int NearSectorAngle { get; init; }
    public int NearSectorMaxNum { get; init; }
    public int AggressiveRadiusFar { get; init; }
    public int FarSectorExcludeRadius { get; init; }
    public int FarSectorAngle { get; init; }
    public int FarSectorMaxNum { get; init; }
    public int SectorCenterLength { get; init; }
    public int SectorTangentAngle { get; init; }
    public int SectorExcludeRadius { get; init; }
    public int SectorCenterLengthShooter { get; init; }
    public int SectorCenterLengthRanger { get; init; }
    public int SectorTangentAngleShooter { get; init; }
    public int SectorExcludeRadiusShooter { get; init; }
    public int SectorExcludeRadiusRanger { get; init; }
    public int NearOnScreenDegrees { get; init; }
    public int FarOnScreenDegrees { get; init; }
    public int DefExecuteId { get; init; }
    public int UpperlimitOfLiquidStreamNumber { get; init; }
    public int ChargeAbsorptionRateOfDroplet { get; init; }
    public int DefHeaviness { get; init; }
    public int HitEffectLevel { get; init; }
    public int MonsterSize { get; init; }
    public int LiquidAbsorbRate { get; init; }
    public int DefDamSubRateParry { get; init; }
    public int DefDamSubRateBlock { get; init; }
    public int DefTenacity { get; init; }
    public int TurnAroundSpeedRatio { get; init; }
    public int AtkStunAddRate { get; init; }
    public int MeleeCrescentMonsterMaxNum { get; init; }
    public int MeleeCrescentRadiusScale { get; init; }
    public int ShooterCrescentMonsterMaxNum { get; init; }
    public int ShooterCrescentRadiusScale { get; init; }
    public int RangerCrescentMonsterMaxNum { get; init; }
    public int RangerCrescentRadiusScale { get; init; }
    public int MeleeCrescentSectorAngle { get; init; }
    public int MeleeCrescentOuterRadius { get; init; }
    public int ShooterCrescentSectorAngle { get; init; }
    public int ShooterCrescentOuterRadius { get; init; }
    public int RangerCrescentSectorAngle { get; init; }
    public int RangerCrescentOuterRadius { get; init; }
    public int NonBreakCoefficient { get; init; }
    public int AtkNonBreakDamage { get; init; }
}
