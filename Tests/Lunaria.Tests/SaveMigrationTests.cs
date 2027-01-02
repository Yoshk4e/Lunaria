using System.Text.Json;
using Lunaria.Game.Player.Persistence.Saves;
using Xunit;

namespace Lunaria.Tests;

public sealed class SaveMigrationTests
{
    [Theory]
    [InlineData("role-save-v0.json")]
    [InlineData("role-save-v0-calendars.json")]
    public void UnversionedFixtures_AreRejectedBeforeLosingAttendance(string file)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", file));
        Assert.Throws<InvalidDataException>(() => RoleSaveMigrations.Read(json));
    }

    [Fact]
    public void PreviousVersion_PreservesAttendanceAndPendingRewards_Idempotently()
    {
        var document = new RoleSaveDocument {
            SchemaVersion = 32,
            SignIn = new([new(1001, 3, 1, 20000)], 42, 20000),
            PendingRewardMail = [[new(21206001, 2)]]
        };
        var saved = RoleSaveMigrations.Read(JsonSerializer.Serialize(document, SaveJson.Options));
        Assert.Equal(RoleSaveMigrations.CurrentVersion, saved.SchemaVersion);
        Assert.Equal(42u, saved.SignIn!.AttendanceDays);
        Assert.Equal(20000, saved.SignIn.LastAttendanceDay);
        Assert.Equal(Assert.Single(document.SignIn.Calendars), Assert.Single(saved.SignIn.Calendars));
        Assert.Equal(2u, Assert.Single(Assert.Single(saved.PendingRewardMail)).Count);
        var migrated = JsonSerializer.Serialize(saved, SaveJson.Options);
        Assert.Equal(migrated, JsonSerializer.Serialize(RoleSaveMigrations.Read(migrated), SaveJson.Options));
    }

    [Fact]
    public void FutureVersion_IsRejectedBeforeParsingChangedFieldShapes()
    {
        Assert.Throws<InvalidDataException>(() => RoleSaveMigrations.Read(
            "{\"schema_version\":999,\"wallet\":\"new format\"}"));
    }
}
