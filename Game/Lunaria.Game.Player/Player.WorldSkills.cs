using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void GrantLockPickingExperience(uint amount)
    {
        LockPicking.Settle(WorldSkills.LockPinDurability, UtcNow);
        if (ApplyLockPickingPoints(LockPicking.AddExperience(amount)))
            _changes.Add(WorldSkills.Query());
        _changes.Add(new SCLockPickingUpdateNtf { Info = LockPicking.Info() });
    }

    private bool ApplyLockPickingPoints(uint nativePoints = 0)
    {
        var points = checked(nativePoints + LockPicking.TakeSupplementalPoints());
        if (points == 0) return false;

        WorldSkills.AddPoints(WorldSkillTreeKind.LockPicking, points);
        return true;
    }

    public SCWorldSkillTreeDataRsp WorldSkillData()
    {
        ApplyLockPickingPoints();
        return WorldSkills.Query();
    }

    public SCWorldSkillTreeUpgradeNodeRsp UpgradeWorldSkill(uint node, uint tree)
    {
        using var operation = BeginOperation();
        var kind = (WorldSkillTreeKind)tree;
        if (kind == WorldSkillTreeKind.LockPicking) ApplyLockPickingPoints();
        var code = WorldSkills.CheckUpgrade(node, kind, IsGlobalConditionMet);

        if (code == 0)
        {
            var level = assets.WorldSkills.Level(node, WorldSkills.Level(node) + 1)!;

            code = Purchase(assets.WorldSkills.Items(level), assets.WorldSkills.Coins(level), () => {
                WorldSkills.Upgrade(node);
                return 0;
            }, EnmItemReason.EnmItemChangeWorldSkillTreeUpgrade);
            if (code == (int)EnmTextCode.EnmTextItemNotEnough) code = (int)EnmTextCode.EnmTextWorldSkillTreeNoItems;
            if (code == 0 && kind == WorldSkillTreeKind.LockPicking) RefreshLockPicking();
            if (code == 0) RefreshGlobalUnlocks();
        }
        return new() { Result = code, TreeInfo = Enum.IsDefined(kind) ? WorldSkills.Tree(kind) : null };
    }

    internal void RefreshLockPicking()
    {
        if (LockPicking.Settle(WorldSkills.LockPinDurability, UtcNow)) _changes.Add(new SCLockPickingUpdateNtf { Info = LockPicking.Info() });
    }

    public SCLockPickingDataRsp LockPickingData()
    {
        using var operation = BeginOperation();
        LockPicking.Settle(WorldSkills.LockPinDurability, UtcNow);
        return new() { Info = LockPicking.Info() };
    }

    public SCLockPickingActionRsp LockPickingAction(CSLockPickingActionReq request)
    {
        using var operation = BeginOperation();
        LockPicking.Settle(WorldSkills.LockPinDurability, UtcNow);
        var definition = assets.LockPicking.Instance(request.LockInstanceId);
        var difficulty = request.LockInstanceId == 0 ? LockDifficulty.Free : definition?.Difficulty;
        var code = difficulty is null ? (int)EnmTextCode.EnmTextLockPickingInvalidDiff : 0;
        if (code == 0 && request.IsSuccess && LockPicking.IsCompleted(request.LockInstanceId))
            return new() { Result = 0, IsSuccess = true, Info = LockPicking.Info() };

        var consumes = definition?.IsConsumeLockPin == true && difficulty != LockDifficulty.Free;
        if (code == 0 && consumes) code = LockPicking.Consume(request.DurabilityConsume);

        if (code == 0 && request.IsSuccess && definition is not null)
        {
            LockPicking.Successful(request.LockInstanceId);
            // The client opens the door or chest when it stops being locked.
            if (UnlockCollections(assets.Collections.LockedObjects(CollectUnlockType.LockPicking, request.LockInstanceId)) is { } unlocked)
                _changes.Add(unlocked);
            var rewards = assets.LockPicking.Rewards(definition.Difficulty);
            if (consumes && rewards.Count == 0
                         && assets.Policy.LockPickingExperience.TryGetValue(definition.Difficulty, out var experience))
                GrantLockPickingExperience(experience);

            var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeLockPicking);
            foreach (var message in delivery.Presentation) _changes.Add(message);
            RefreshGlobalUnlocks();
        }
        // The client accepts a broken pin with Result = 0 and uses IsSuccess to decide whether the lock opened.
        return new() { Result = code, IsSuccess = code == 0 && request.IsSuccess, Info = LockPicking.Info() };
    }
}
