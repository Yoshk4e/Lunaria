using Lunaria.Game.Player.Persistence;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public bool HasActiveRole => Account.IsBound && Roles.HasActive;

    public Player CreateRoleSession()
    {
        var next = new Player(SessionId, Assets, Time, RandomSources);

        if (Account.Id is {} accountId)
        {
            next.Account.Bind(accountId, Account.AccountKey, Account.Userid, Account.BoundAt);
            next.Account.SetOrigin(Account.ChannelName, Account.Udid, Account.Origin);

            next.Roles.Load(Roles.All.Select(role => new RoleRow(role.Id, accountId, role.Slot,
                role.Name, role.SecondName, role.Gender, role.Initialized, role.NameCode,
                role.NextRenameTime, role.NextSecondRenameTime, role.LastLoginAt)));
        }
        return next;
    }

    public void InitializeRoleState(DateTimeOffset now, bool hasSave = false)
    {
        using var operationTime = BeginOperation(now);

        if (Roles.Active() is { Initialized: true } role)
        {
            Profiles.Initialize((Msg.EnmGender)role.Gender);
            Profiles.SetPlatform(Account.Origin);
        }
        ClearActivitySession();
        _companionFollow = null;
        ExpireInventory(now);

        foreach (var motive in Motives.All.ToArray())
            if (motive.EquipedTarget != 0 && Characters.Get(motive.EquipedTarget)?.MotiveUniqId != motive.UniqId)
                Motives.ForceClearEquip(motive.UniqId);

        foreach (var character in Characters.All.ToArray())
            if (character.MotiveUniqId != 0 && Motives.Get(character.MotiveUniqId)?.EquipedTarget != character.InstId)
                Characters.ForceClearMotiveSlot(character.InstId);

        Guid.Adopt(new[] {
            Guid.LastMinted, Balatro.Run?.RunUid ?? 0, Balatro.Run?.BlindUid ?? 0,
            Motives.All.Select(m => m.UniqId).DefaultIfEmpty().Max(),
            Mails.Entries.Select(m => (ulong)m.MailId).DefaultIfEmpty().Max()
        }.Max());
        TasksBootstrapped = false;
        Tasks.ForgetLoadedTasks();
        if (hasSave)
            foreach (var point in Tasks.ResumeFromSavePoints())
                Map.RestoreSavePointPosition(point.MapId, (point.X, point.Y, point.Z));
        Tasks.EnsureStarted();
        if (hasSave) ResumeCaseEndings();
        Vehicles.Initialize(Guid);
        InstallQuestGates();

        // An empty saved bag or wallet may already have been spent.
        if (!hasSave) GrantStarterState();
        else
        {
            var gender = (Msg.EnmGender)(Roles.Active()?.Gender ?? 0);
            Characters.GrantStarter(Guid, gender);
            Teams.GrantStarter(Characters, gender);
            Skills.GrantStarter(Characters);
        }
        Mails.SweepExpired(now.ToUnixTimeSeconds());
        CollectExpiredBattleChests(now, notifyRemoval: false);
        ReissueExpiredBigMonthCardRewards(now);
        SettleLevelMilestones();
        Progress.Regenerate(now);
        RetryStoredCreatures();
        RetryStoredMotives(now);
        Roles.RecordLogin(now);
        CompleteRoleLogin();
    }
}
