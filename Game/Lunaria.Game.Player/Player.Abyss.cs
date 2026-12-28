using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool InAbyss => Abyss.Active is { } run && assets.Abyss.Layer(run.Abyss, run.Layer)?.MapId == Map.MapId;
    private uint AbyssLayerId => Abyss.Active is { } run ? assets.Abyss.Layer(run.Abyss, run.Layer)!.Id : 0;
    private uint AbyssRoomSource => Abyss.Active is { } run ? assets.Abyss.Room(run.Abyss, run.Layer, run.Room)!.Id : 0;

    private int AbyssAccess(uint id) => assets.Abyss.Get(id) is not { } row ? (int)EnmTextCode.EnmTextAbyssNotExist
        : !assets.Abyss.Window(id).Contains(UtcNow) || !IsGlobalConditionMet(row.Condition) ? (int)EnmTextCode.EnmTextAbyssNotUnlocked : 0;

    public SCResAbyssInfo AbyssData()
    {
        using var operation = BeginOperation();
        return Abyss.Query(UtcNow);
    }

    public SCResAbyssEnter EnterAbyss(CSReqAbyssEnter request)
    {
        using var operation = BeginOperation();

        if (Battles.Current is not null || InWantedRun || Dungeons.Current is not null)
            return new() { Result = (int)EnmTextCode.EnmTextBattleStateNotMatch };

        var code = AbyssAccess(request.AbyssId);
        if (code == 0) code = Abyss.CheckEnter(request.AbyssId, request.Layer, request.Room);
        if (code != 0) return new() { Result = code };

        var teams = assets.Abyss.Layer(request.AbyssId, request.Layer)!.RoomId.Select(id => Selection(EnmTmpTeamType.Abyss, id, 0)).ToArray();
        var members = teams.SelectMany(team => team?.Members ?? []).Select(member => member.InstId).ToArray();

        if (teams.Any(team => team is null || team.Members.Count == 0) || members.Distinct().Count() != members.Length)
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        if (request.Room == 1)
        {
            if (ActiveTemporaryTeam is { Type: EnmTmpTeamType.Abyss }) ActiveTemporaryTeam = null;

            foreach (var team in teams)
            {
                var room = assets.Abyss.RoomById((uint)team!.Source)!;

                _temporarySelections[(team.Type, team.Source, team.SourceExt)] = team with {
                    Members = team.Members.Select(member => member with { TemporaryLiquid = room.SwitchSkill }).ToArray()
                };
            }
        }
        Abyss.Enter(request.AbyssId, request.Layer, request.Room, Guid.Next());
        return new();
    }

    public SCResAbyssEnterAlready EnterAbyssAlready()
    {
        using var operation = BeginOperation();
        if (!InAbyss || Abyss.Active is not { } run) return new() { Result = (int)EnmTextCode.EnmTextAbyssNotStart };

        ReconcileTemporaryTeam();
        return new() { AbyssId = run.Abyss, Layer = run.Layer, Room = run.Room };
    }

    public SCDungeonsEnterAlready CurrentDungeonData()
    {
        using var operation = BeginOperation();
        ReconcileTemporaryTeam();

        return InAbyss && Abyss.Active is { } run ?
            new() {
                CurSystem = EnmDungeonsSystemType.EstAbyss,
                AbyssInfo = new AbyssCurrentData {
                    AbyssId = run.Abyss, Layer = run.Layer, Room = run.Room,
                    PlayId = run.PlayId, FinishTime = { run.Completed.Select(room => checked((long)room.Milliseconds)) }
                }
            } :
            new() {
                CurSystem = Dungeons.Current is null ? EnmDungeonsSystemType.EstInvalid : EnmDungeonsSystemType.EstDungeons,
                DungeonsInfo = Dungeons.ToCurrentData()
            };
    }

    public SCResAbyssProgressUpdate UpdateAbyssProgress(CSReqAbyssProgressUpdate request)
    {
        using var operation = BeginOperation();
        if (!InAbyss || Battles.Current is not null) return new() { Result = (int)EnmTextCode.EnmTextAbyssNotStart };

        var result = Abyss.Progress(request, Guid.Next());
        if (result.Result == 0) ReconcileTemporaryTeam();
        return result;
    }

    public SCResAbyssFinish FinishAbyss(CSReqAbyssFinish request)
    {
        using var operation = BeginOperation();
        if (Battles.Current is not null) return new() { Result = (int)EnmTextCode.EnmTextBattleStateNotMatch };

        var result = Abyss.Finish(request);
        if (result.Result != 0) return result;

        ReconcileTemporaryTeam();

        if (request.IsWin)
        {
            var layerId = assets.Abyss.Layer(result.AbyssId, result.Layer)!.Id;
            var rules = assets.Unlocks.ArgEvents(GlobalEventSub.AbyssLayerPassCount, result.AbyssId)
                .Where(rule => rule.Args.Count == 1 || rule.Args.Count == 2
                    && uint.TryParse(UnlockAssets.Normalize(rule.Args[0]), out var abyss) && abyss == result.AbyssId
                    && uint.TryParse(UnlockAssets.Normalize(rule.Args[1]), out var layer) && layer == layerId);
            RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.AbyssLayerPassCount).Concat(rules), 1);
        }
        RefreshGlobalUnlocks();
        return result;
    }

    public SCResAbyssStarAward ClaimAbyssRewards(uint id)
    {
        using var operation = BeginOperation();
        var code = AbyssAccess(id);
        if (code != 0) return new() { Result = code, AbyssId = id };

        var rewards = Abyss.Claimable(id);
        if (rewards.Count == 0) return new() { Result = (int)EnmTextCode.EnmTextAbyssStarAwardAll, AbyssId = id };

        Abyss.Claim(id, rewards);
        var items = rewards.SelectMany(assets.Abyss.Reward).ToArray();
        var delivery = GrantRewards(items, EnmItemReason.EnmItemChangeAbyssStarReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        return new() { AbyssId = id, StarCount = Abyss.Claimed(id), AwardList = { RewardItems(items) } };
    }
}
