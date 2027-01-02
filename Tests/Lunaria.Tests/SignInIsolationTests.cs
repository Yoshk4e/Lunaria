using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class SignInIsolationTests(BundledGameplayFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);
    private SignInManager Create() => new(fixture.Data.SignIn);

    [Fact]
    public void MovedWindow_ReopensAnEndedActivityWithTheSameLength()
    {
        var manager = Create();
        var window = new ActivityWindow(Now.AddDays(-11), Now.AddDays(-1));
        manager.Attend(id => id == 1001 && window.Contains(Now), Now);
        Assert.False(manager.HasClaimableDay(1001));
        window = new ActivityWindow(Now, Now.AddDays(10));
        manager.Attend(id => id == 1001 && window.Contains(Now), Now);
        Assert.True(manager.HasClaimableDay(1001));
    }

    [Fact]
    public void Activities_DoNotShareAttendanceClaimsOrDailyClock()
    {
        var manager = Create();
        manager.Attend(id => id == 1001, Now);
        Assert.NotEqual(0, manager.Claim(1019).Response.Result);
        Assert.Equal(0, manager.Claim(1001).Response.Result);
        manager.Attend(id => id == 1019, Now);
        Assert.False(manager.Data(1019).SigninDatas[0].HasClaimed);
        Assert.Equal(0, manager.Claim(1019).Response.Result);
        manager.Attend(id => id == 1001, Now.AddDays(1));
        Assert.False(manager.Data(1019).SigninDatas[1].IsSignedIn);
        manager.Attend(id => id == 1019, Now.AddDays(1));
        Assert.True(manager.Data(1019).SigninDatas[1].IsSignedIn);
        Assert.Equal(2u, manager.AttendanceDays);
    }

    [Fact]
    public void Reload_ReplacesAllCalendarsAndKeepsTheirOwnClock()
    {
        var source = Create();
        source.Attend(id => id == 1001, Now);
        Assert.Equal(0, source.Claim(1001).Response.Result);
        source.Attend(id => id == 1019, Now.AddDays(1));
        var restored = Create();
        restored.Attend(_ => true, Now.AddDays(8));
        restored.Load(source.Save);
        Assert.True(restored.Data(1001).SigninDatas[0].HasClaimed);
        Assert.False(restored.Data(1019).SigninDatas[0].HasClaimed);
        restored.Attend(_ => true, Now.AddDays(1));
        Assert.False(restored.Data(1019).SigninDatas[1].IsSignedIn);
        Assert.True(restored.Data(1001).SigninDatas[1].IsSignedIn);
        restored.Attend(_ => true, Now.AddDays(2));
        Assert.True(restored.Data(1019).SigninDatas[1].IsSignedIn);
        restored.Load(null);
        Assert.Empty(restored.Save.Calendars);
    }

    [Fact]
    public void SavedClaims_BelongToOriginalCalendarRegardlessOfFirstQuery()
    {
        var manager = Create();
        manager.Load(new([new(1001, 1, 1, 0)], 1, 0));
        Assert.False(manager.Data(1019).SigninDatas[0].IsSignedIn);
        Assert.True(manager.Data(1001).SigninDatas[0].HasClaimed);
        Assert.NotEqual(0, manager.Claim(1001).Response.Result);
    }

    [Fact]
    public void Load_DropsUnknownDaysAndActivitiesAndUnsignedClaims()
    {
        var manager = Create();
        manager.Load(new([new(1001, 999, 1, 0), new(999, 1, 1, 0)], 1, 0));
        var state = Assert.Single(manager.Save.Calendars);
        Assert.Equal(1001u, state.ActivityId);
        Assert.Equal((uint)fixture.Data.SignIn.Days(1001).Count, state.SignedDays);
        manager.Load(new([new(1001, 1, 999, 0)], 1, 0));
        Assert.Equal(1u, Assert.Single(manager.Save.Calendars).ClaimedThrough);
        Assert.NotEqual(0, manager.Claim(1019).Response.Result);
        Assert.NotEqual(0, manager.Claim(999).Response.Result);
    }
}
