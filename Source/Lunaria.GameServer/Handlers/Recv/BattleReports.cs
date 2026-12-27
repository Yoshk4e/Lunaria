using Google.Protobuf;
using Lunaria.Game.Player.Persistence;
using Lunaria.GameServer.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleBattleReports(BattleLogRepository reports, ILogger<HandleBattleReports> logger)
{
    [Flags]
    private enum SnapshotIssue
    {
        None = 0,
        MissingActorId = 1,
        DuplicateActorId = 2,
        DuplicateAttribute = 4,
        UnrecognizedCharacter = 8
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBattleVerifySwitchQueryReq)]
    public Task<SCBattleVerifySwitchQueryRsp> Switch(NetContext ctx, CSBattleVerifySwitchQueryReq req) =>
        Task.FromResult(new SCBattleVerifySwitchQueryRsp { ReportEnabled = true });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBattleLogReport)]
    public async Task<SCBattleLogReport> Receive(NetContext ctx, CSBattleLogReport req)
    {
        var code = Validate(ctx, req);

        if (code != 0)
            logger.LogWarning(
                "Battle report rejected: uid {BattleUid} segment {SegmentId} code {Code}, frames {StartFrame}-{EndFrame}, state frame {StateFrame}, event frames {FirstEventFrame}-{LastEventFrame}, snapshot issues {SnapshotIssues}, unrecognized characters {Characters}",
                req.BattleUid, req.SegmentId, code, req.StartFrame, req.EndFrame, req.State?.FrameId,
                req.Events.FirstOrDefault()?.FrameId, req.Events.LastOrDefault()?.FrameId,
                req.State is {} snapshot ? SnapshotIssues(ctx, req.BattleUid, snapshot) : SnapshotIssue.None,
                req.State?.Characters.Where(actor => !ctx.Player.IsBattleReportParticipant(req.BattleUid, actor.InstId)).Select(actor => actor.InstId));

        if (code == 0)
        {
            try
            {
                code = await reports.AppendAsync(ctx.Player.Roles.Active()!.Id, req);
                // A resent segment returns the duplicate code, so its events count once.
                if (code == 0) ctx.Player.RecordBattleReport(req);
            }
            catch (Exception error) when (error is DbUpdateException or System.Data.Common.DbException)
            {
                logger.LogError(error, "Cannot persist battle {BattleUid} segment {SegmentId}", req.BattleUid, req.SegmentId);
                code = (int)EnmTextCode.EnmTextBattleVerifyDbWriteFailed;
            }
        }
        return new() { Ret = code, BattleUid = req.BattleUid, SegmentId = req.SegmentId };
    }

    private static int Validate(NetContext ctx, CSBattleLogReport report)
    {
        if (!ctx.Player.AcceptsBattleReports(report.BattleUid))
            return (int)(ctx.Player.CurrentBattle is null ? EnmTextCode.EnmTextBattleVerifyNotRunning
                : EnmTextCode.EnmTextBattleVerifyBattleUidMismatch);
        if (report.SegmentId == 0) return (int)EnmTextCode.EnmTextBattleVerifySegmentIdInvalid;

        var limits = ctx.Assets.Policy.BattleReports;

        if (report.Events.Count > limits.MaxEvents || report.CalculateSize() > limits.MaxReportBytes)
            return (int)EnmTextCode.EnmTextBattleVerifyEventsOversize;

        if (report.Events.Any(value => value.CalculateSize() > limits.MaxEventBytes))
            return (int)EnmTextCode.EnmTextBattleVerifyEventPayloadOversize;

        if (report.State is {} snapshot)
        {
            var actors = snapshot.Characters.Concat(snapshot.Monsters).ToArray();
            if (actors.Length > limits.MaxActors) return (int)EnmTextCode.EnmTextBattleVerifyStateActorOversize;

            if (actors.Any(actor => actor.AttribData.Count > limits.MaxAttributesPerActor))
                return (int)EnmTextCode.EnmTextBattleVerifyStateAttribOversize;

            if (SnapshotIssues(ctx, report.BattleUid, snapshot) != SnapshotIssue.None)
                return (int)EnmTextCode.EnmTextInvalidArgs;
        }

        if (report.StartFrame > report.EndFrame || report.Events.Any(value =>
                                                    value.FrameId < report.StartFrame || value.FrameId > report.EndFrame)
                                                // Frame zero marks a snapshot the client did not stamp.
                                                || report.State is { FrameId: not 0 } state &&
                                                (state.FrameId < report.StartFrame || state.FrameId > report.EndFrame))
            return (int)EnmTextCode.EnmTextBattleVerifyFrameRangeInvalid;

        if (report.Events.Any(value => value.EventDataCase == PBBattleEvent.EventDataOneofCase.None && value.AttributeMutations.Count == 0))
            return (int)EnmTextCode.EnmTextBattleVerifyEventTypeInvalid;

        if (report.Events.Count(value => value.BattleEnd is not null) > 1
            || report.Events.Select((value, index) => (value, index))
                .Any(pair => pair.value.BattleEnd is not null && pair.index != report.Events.Count - 1))
            return (int)EnmTextCode.EnmTextBattleVerifyEventTypeInvalid;

        for (var index = 1; index < report.Events.Count; index++)
        {
            var previous = report.Events[index - 1];
            var current = report.Events[index];

            if (current.FrameId < previous.FrameId || current.FrameId == previous.FrameId && current.SeqInFrame <= previous.SeqInFrame)
                return (int)EnmTextCode.EnmTextBattleVerifyFrameRangeInvalid;
        }
        return 0;
    }

    private static SnapshotIssue SnapshotIssues(NetContext ctx, ulong uid, PBBattleState snapshot)
    {
        var actors = snapshot.Characters.Concat(snapshot.Monsters).ToArray();
        var issues = SnapshotIssue.None;
        if (actors.Any(actor => actor.InstId == 0)) issues |= SnapshotIssue.MissingActorId;
        // Monster entries carry their placement ID, which every spawn of that placement shares.
        if (snapshot.Characters.Select(actor => actor.InstId).Distinct().Count() != snapshot.Characters.Count)
            issues |= SnapshotIssue.DuplicateActorId;
        if (actors.Any(actor => actor.AttribData.Select(attribute => attribute.AttribType).Distinct().Count() != actor.AttribData.Count))
            issues |= SnapshotIssue.DuplicateAttribute;
        if (snapshot.Characters.Any(actor => !ctx.Player.IsBattleReportParticipant(uid, actor.InstId)))
            issues |= SnapshotIssue.UnrecognizedCharacter;
        return issues;
    }
}
