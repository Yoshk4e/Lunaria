using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked]
    private ActivityList? _lastActivityList;
    [Untracked]
    private readonly Dictionary<uint, long> _signInPopDays = [];
    [Untracked]
    private uint _queriedSignInActivity;

    private ActivityContext ActivityContext() => new(Progress.TeamLevel,
        id => Tasks.IsFinished(TaskAssets.QuestMain, id), id => GlobalEvents.FeatureMet(id, CurrentGlobalProgress), UtcNow);

    private bool ActivityCompleted(uint id) => SignIn.IsComplete(id) || TaskActivities.IsComplete(id) || BlindBoxes.IsComplete(id);

    private void ClearActivitySession()
    {
        _lastActivityList = null;
        _signInPopDays.Clear();
        _queriedSignInActivity = 0;
        _signGiftsQueried = false;
    }

    public SCActivityListRes ActivityData()
    {
        using var operationTime = BeginOperation();
        RefreshSignInAttendance();
        RefreshTaskActivities();
        var list = Activities.Query(ActivityContext(), ActivityCompleted);
        _lastActivityList = list.Clone();
        return new SCActivityListRes { Result = 0, ActivityList = list };
    }

    public SCActivityUnlockRes UnlockActivity(uint id)
    {
        using var operationTime = BeginOperation();
        var response = Activities.Unlock(id, ActivityContext());

        if (response.Result == 0)
        {
            RefreshSignInAttendance();
            RefreshActivitySnapshot();
        }
        return response;
    }

    private void RefreshActivitySnapshot()
    {
        if (_lastActivityList is null) return;

        var list = Activities.Query(ActivityContext(), ActivityCompleted);
        if (!list.Equals(_lastActivityList)) _changes.Add(new SCActivityListNtf { ActivityList = list });
        _lastActivityList = list.Clone();
    }

    internal void RefreshSignInAttendance()
    {
        if (!HasActiveRole) return;

        var previous = SignIn.AttendanceDays;
        var context = ActivityContext();
        var changed = SignIn.Attend(id => Activities.IsOpen(id, context), UtcNow);
        if (previous != SignIn.AttendanceDays) Gameplay.Publish(new AttendanceChanged());
        RefreshSignGifts();

        if (changed.Contains(_queriedSignInActivity) && _signInPopDays.ContainsKey(_queriedSignInActivity) &&
            TrySignInPop(_queriedSignInActivity))
            _changes.Add(new SCSignInActivityPop { ActivityData = SignIn.Data(_queriedSignInActivity) });
    }

    private int SignInAccessCode(uint id)
    {
        if (!assets.SignIn.Contains(id)) return (int)EnmTextCode.EnmTextSigninActivityIdInvalid;

        return Activities.AccessCode(id, ActivityContext()) switch {
            (int)EnmTextCode.EnmTextActivityNotOpenTime => (int)EnmTextCode.EnmTextSigninActivityNotOpentime,
            (int)EnmTextCode.EnmTextActivityNotUnlockable => (int)EnmTextCode.EnmTextSigninActivityNotUnlocked,
            var code => code
        };
    }

    public (int Result, SignInActivityData? Data) QuerySignIn(uint id)
    {
        using var operationTime = BeginOperation();
        var code = SignInAccessCode(id);
        if (code != 0) return (code, null);

        RefreshSignInAttendance();
        _queriedSignInActivity = id;
        return (0, SignIn.Data(id));
    }

    public bool TrySignInPop(uint id)
    {
        var day = GameDay.Start(UtcNow).ToUnixTimeSeconds();
        if (!SignIn.HasClaimableDay(id) || _signInPopDays.TryGetValue(id, out var previous) && previous >= day) return false;

        _signInPopDays[id] = day;
        return true;
    }
}
