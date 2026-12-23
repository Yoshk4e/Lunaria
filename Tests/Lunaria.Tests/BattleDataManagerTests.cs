using Google.Protobuf;
using Lunaria.Game.Battle;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Tests;

public sealed class BattleDataManagerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lunaria-battle-" + Guid.NewGuid());
    private readonly byte[] _payload = Convert.FromHexString("08011002");

    public BattleDataManagerTests()
    {
        Directory.CreateDirectory(_directory);
        foreach (var id in new[] { 1, 2, 4 })
            File.WriteAllBytes(Path.Combine(_directory, $"{id}.bin"), _payload);
    }

    [Fact]
    public void GetEncryptsEachRequestedRow()
    {
        var manager = new BattleDataManager(new(_directory), () => 1, 1);
        var response = manager.Get(Request(1, 2, 4, 99));

        Assert.Equal(0, response.Result);
        foreach (var row in response.Data.Where(row => row.AttrId != 99))
        {
            Assert.Equal(0, row.Result);
            Assert.Equal(BattleDataEncoder.Encode(_payload, 1, 1, row.AttrId), row.Data.ToByteArray());
        }
        Assert.Equal((int)EnmTextCode.EnmTextBattleDataNotExist, response.Data.Single(row => row.AttrId == 99).Result);
        Assert.Equal(new uint[] { 1, 2, 4 }, Assert.Single(manager.Save.Issued).Attributes);
    }

    [Fact]
    public void GetUsesCurrentRole()
    {
        ulong roleId = 1;
        var manager = new BattleDataManager(new(_directory), () => roleId, 1);
        var first = Assert.Single(manager.Get(Request(1)).Data).Data;
        roleId = 2;
        var second = Assert.Single(manager.Get(Request(1)).Data).Data;

        Assert.NotEqual(first, second);
        Assert.Equal(BattleDataEncoder.Encode(_payload, roleId, 1, 1), second.ToByteArray());
    }

    [Fact]
    public void EchoComparesServedCiphertext()
    {
        var manager = new BattleDataManager(new(_directory), () => 1, 1);
        var row = Assert.Single(manager.Get(Request(1)).Data);

        Assert.True(manager.EchoMatches(1, [new() { Id = 1, Hash = row.Data }]));
        Assert.False(manager.EchoMatches(1, [new() { Id = 1, Hash = ByteString.CopyFrom(_payload) }]));
    }

    [Fact]
    public void ResponseLimitIncludesEncryptionPadding()
    {
        File.WriteAllBytes(Path.Combine(_directory, "4.bin"), new byte[BattleDataAssets.MaxResponseBytes - 20]);
        var manager = new BattleDataManager(new(_directory), () => 1, 1);
        var response = manager.Get(Request(4));

        Assert.Equal((int)EnmTextCode.EnmTextBattleDataQueryTooMany, response.Result);
        Assert.Empty(manager.Save.Issued);
    }

    private static CSGetBattleDataReq Request(params uint[] attributes) => new() {
        BattleKey = 1,
        PlayData = new() {
            Type = (uint)Enum.GetValues<EBattleType>().First(type => type != EBattleType.EnmBattleTypeInvalid),
            Id = 1,
            AttrIds = { attributes }
        }
    };

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
