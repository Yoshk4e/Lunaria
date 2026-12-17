using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    /// <summary>Attribute bonuses from character progression, equipped items, and active team buffs.</summary>
    private IEnumerable<AttributeModifier> BonusModifiers(ulong instId)
    {
        if (Characters.Get(instId) is not { } character)
            return [];

        var unlockedNodes = Skills.TalentsOf(instId).Nodes.Values
            .Where(node => node.Level > 0 || node.ExtraLevel > 0).Select(node => node.NodeId);
        var modifiers = assets.Talents.Modifiers(character.CharacterId, unlockedNodes).Concat(Equipment.Modifiers(instId));

        if (character.MotiveUniqId != 0 && Motives.Get(character.MotiveUniqId) is { } motive)
            modifiers = modifiers.Concat(assets.Motives.Modifiers(motive.MotiveId, motive.Level, motive.BreakLevel, motive.RefineLevel));

        return modifiers.Concat(assets.Constellations.Modifiers(character.CharacterId, Skills.ConstellationLevel(instId)))
            .Concat(BuffModifiers());
    }

    /// <summary>
    /// TempAttribute columns ([attribute, value, ratio]) of the active whole-team buffs. The client only hands the
    /// battle the buff icon ids (SP_PlayerBuffEffectInitData has BuffEffectIDs only), so the bonus reaches combat
    /// through the attributes the server sends.
    /// </summary>
    private IEnumerable<AttributeModifier> BuffModifiers() =>
        Buffs.Buffs.Keys
            .Select(assets.ItemEffects.Buff)
            .Where(buff => buff is { TargetType: 1 })
            .SelectMany(buff => new[] { buff!.TempAttribute1, buff.TempAttribute2 })
            .Where(column => column.Count >= 3)
            .Select(column => new AttributeModifier(column[0], column[1], 0, column[2]));

    public int LevelUpTalent(ulong instanceId, uint nodeId)
    {
        using var operationTime = BeginOperation();
        var code = Skills.CheckTalentLevelUp(instanceId, nodeId, Characters);

        if (code != 0)
            return code;

        var characterId = Characters.Get(instanceId)!.CharacterId;
        var level = Skills.TalentsOf(instanceId).Node(nodeId).Level;
        var upgrade = assets.Talents.Upgrade(characterId, nodeId, level + 1)!;
        code = Purchase(upgrade.Cost.Items, upgrade.Cost.Coin,
            () => Skills.ApplyTalentLevelUp(instanceId, nodeId, Characters));

        if (code != 0)
            return code;

        Gameplay.Publish(new VitalsChanged([instanceId]));
        return 0;
    }

    /// <summary>Equip, level and break change the Motive bonus, so the attributes are sent again.</summary>
    private void RefreshMotiveHolder(ulong motiveUniq)
    {
        if (Motives.Get(motiveUniq) is { EquipedTarget: not 0 } motive)
            Gameplay.Publish(new VitalsChanged([motive.EquipedTarget]));
    }
}
