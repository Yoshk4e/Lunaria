using System.Collections.Immutable;
using Google.Protobuf;
using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Dungeons;

public sealed record HordeSettlementReceipt(ulong DungeonId, bool Victory, bool Replay, uint KillCount, ImmutableArray<byte> Reply);

public sealed partial class DungeonManager
{
    private HordeSettlementReceipt? __trackedLastHordeSettlement;
    [Tracked]
    public partial HordeSettlementReceipt? LastHordeSettlement { get; private set; }

    public SCDungeonsFinish? RetryHordeSettlement(CSDungeonsFinish request)
    {
        if (_current is not null || request.Leave || LastHordeSettlement is not { } receipt
            || receipt.DungeonId != request.DungeonsId || receipt.Victory != request.Victory || receipt.Replay != request.Replay
            || receipt.KillCount != (request.HordeData?.KillCount ?? 0))
            return null;

        return SCDungeonsFinish.Parser.ParseFrom(receipt.Reply.AsSpan());
    }

    public void SaveHordeSettlement(CSDungeonsFinish request, SCDungeonsFinish reply) =>
        LastHordeSettlement = new(request.DungeonsId, request.Victory, request.Replay, reply.HordeData.KillCount,
            reply.ToByteArray().ToImmutableArray());
}
