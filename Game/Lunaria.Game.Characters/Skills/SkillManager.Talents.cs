using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Msg;

namespace Lunaria.Game.Characters;

public sealed partial class SkillManager : TrackedObject
{
    public TalentState TalentsOf(ulong instId) => _talents.TryGetValue(instId, out var state) ? state : new TalentState();

    public int CheckTalentLevelUp(ulong instId, uint nodeId, CharacterManager characters)
    {
        if (characters.Get(instId) is not { } character)
            return (int)EnmTextCode.EnmTextCharacterNotExist;
        if (assets.Talents.Node(character.CharacterId, nodeId) is not { } node)
            return (int)EnmTextCode.EnmTextTalentNodeInvalid;

        var state = TalentsOf(instId);
        var current = state.Node(nodeId);
        var level = current.Level;
        if (level >= assets.Talents.MaxLevel(character.CharacterId, nodeId)
            || assets.Talents.IsAttributeNode(character.CharacterId, nodeId) && current.ExtraLevel > 0)
            return (int)EnmTextCode.EnmTextTalentMaxLevel;
        if (node.ParentIdList.Any(parent => state.Node(parent).Level == 0))
            return (int)EnmTextCode.EnmTextTalentParentLocked;
        if (character.Level < node.UnlockLevel)
            return (int)EnmTextCode.EnmTextCharacterLevelLimit;
        if (assets.Talents.Upgrade(character.CharacterId, nodeId, level + 1) is not { } upgrade)
            return (int)EnmTextCode.EnmTextTalentContentInvalid;
        if (character.BreakLevel < upgrade.BreakLevel)
            return (int)EnmTextCode.EnmTextTalentBreakLevelLimit;
        return 0;
    }

    public int ApplyTalentLevelUp(ulong instId, uint nodeId, CharacterManager characters)
    {
        var code = CheckTalentLevelUp(instId, nodeId, characters);
        if (code != 0)
            return code;

        var state = TalentsOf(instId);
        var node = state.Node(nodeId);
        _talents[instId] = state.WithNode(node with { Level = node.Level + 1 });
        Log.Stage("talent node {NodeId} raised to level {Level} for character {InstId}", nodeId, node.Level + 1, instId);
        return 0;
    }
}
