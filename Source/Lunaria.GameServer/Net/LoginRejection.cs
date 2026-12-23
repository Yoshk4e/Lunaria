using Google.Protobuf;
using Google.Protobuf.Reflection;
using Msg;

namespace Lunaria.GameServer.Net;

internal static class LoginRejection
{
    private const int Code = (int)EnmTextCode.EnmTextNotAccLogin;

    public static Func<NetContext, object, ValueTask> Compile(Type? replyType)
    {
        if (replyType is null) return (_, _) => ValueTask.CompletedTask;

        if (!typeof(IMessage).IsAssignableFrom(replyType) || replyType.GetConstructor(Type.EmptyTypes) is null)
            throw new InvalidOperationException($"Login rejection type {replyType.Name} must be a protobuf message");

        var descriptor = ((IMessage)Activator.CreateInstance(replyType)!).Descriptor;
        var result = descriptor.FindFieldByName("result") ?? descriptor.FindFieldByName("ret");

        if (result is not null && (result.IsRepeated || result.FieldType is not (FieldType.Int32 or FieldType.UInt32)))
            throw new InvalidOperationException($"Login rejection status on {replyType.Name} must be int32 or uint32");

        return (ctx, request) => {
            var reply = Payload(ctx, (IMessage)request) ?? descriptor.Parser.ParseFrom(ByteString.Empty);

            if (reply.Descriptor != descriptor)
                throw new InvalidOperationException($"Login rejection for {request.GetType().Name} has the wrong response type");

            if (result is not null)
                result.Accessor.SetValue(reply, result.FieldType == FieldType.UInt32 ? (object)(uint)Code : Code);
            return ctx.SendRejectionAsync(reply);
        };
    }

    // The client expects these request IDs and nested messages even when login is rejected.
    // Other replies use the status code alone, or empty data when there is no status field.
    // this is probably definitly not the best idea.... feel free to criticize :3
    private static IMessage? Payload(NetContext ctx, IMessage request) => request switch {
        CSAchievementQuery => new SCAchievementQuery { Data = new AchievementData() },
        CSAchievementClaimReward => new SCAchievementClaimReward(),
        CSGetPoolInfo => new SCGetPoolInfo(),
        CSDoGacha => new SCDoGachaResult(),
        CSGachaRebateClaimReq => new SCGachaRebateClaimRsp(),
        CSGachaSelfSelectClaimReq => new SCGachaSelfSelectClaimRsp(),
        CSBattlePassAward req => new SCBattlePassAward { Id = req.Id },
        CSBattlePassData req => new SCBattlePassData {
            Datas = { req.BattlePassId.Select(id => new CmdOneBattelPassData { Id = id }) }
        },
        CSCaseCluePut => new SCCaseCluePut(),
        CSCaseEvidenceDecrypted req => new SCCaseEvidenceDecrypted { EvidenceId = req.EvidenceId },
        CSCasePublishReq req => new SCCasePublishRsp { CaseId = req.CaseId },
        CSCaseBackReq req => new SCCaseBackRsp { BackType = req.BackType },
        CSCaseClueUnPutReq req => new SCCaseClueUnPutRsp { ClueId = req.ClueId },
        CSCaseClueDeduceReq => new SCCaseClueDeduceRsp(),
        CSCaseMarkVideoPlayedReq req => new SCCaseMarkVideoPlayedRsp { CaseId = req.CaseId, VideoPlayid = req.VideoPlayid },
        CSCaseClaimRewardReq req => new SCCaseClaimRewardRsp { CaseId = req.CaseId },
        CSCharacterLevelBreak req => new SCCharacterLevelBreak {
            CurrentData = ctx.Player.Characters.Get(req.InstId) is {} before ? ctx.Player.Characters.ToCharacterData(before) : null
        },
        CSCharacterLevelUp req => new SCCharacterLevelUp {
            CurrentData = ctx.Player.Characters.Get(req.InstId) is {} before ? ctx.Player.Characters.ToCharacterData(before) : null
        },
        CSCharacterTmpTeamQuery req => new SCCharacterTmpTeamQuery { TeamType = req.TeamType },
        CSCharacterUpdateTmpTeam req => new SCCharacterUpdateTmpTeam { TeamType = req.TeamType },
        CSSetTmpTeamReq req => new SCSetTmpTeamRsp { TeamType = req.TeamType, TeamSrc = req.TeamSrc?.Clone() },
        CSTmpTeamUpdateGemReq req => new SCTmpTeamUpdateGemRsp { TeamType = req.TeamType },
        CSTmpCharacterListReq => new SCTmpCharacterListRsp(),
        CSConstellationActiveReq => new SCConstellationActiveRsp(),
        CSProgressEventTrigger req => new SCProgressEventTrigger { Event = req.Event, Args = { req.Args } },
        CSRookieGuideStepStartReq req => new SCRookieGuideStepStartRes {
            GuideInfo = new RookieGuideInfo { GuideId = req.GuideId, StepId = req.StepId }
        },
        CSRookieGuideStepCompleteReq req => new SCRookieGuideStepCompleteRes {
            GuideInfo = new RookieGuideInfo { GuideId = req.GuideId, StepId = req.StepId }
        },
        CSRookieGuideEventModifyReq req => new SCRookieGuideEventModifyRes {
            EventCompleteInfo = new RookieGuideEventCompleteInfo { GuideId = req.GuideId, IndexCompleted = { req.IndexCompleted } }
        },
        CSEquipmentData req => new SCEquipmentData { PageCur = req.Page },
        CSEquipmentWear req => new SCEquipmentWear { Uid = req.Uid, OwnerUid = req.OwnerUid },
        CSEquipmentUnWear req => new SCEquipmentUnWear { Uid = req.Uid, OwnerUid = req.OwnerUid },
        CSEquipmentLock req => new SCEquipmentLock { Uid = req.Uid, LockState = req.LockState },
        CSEquipmentRefineReq req => new SCEquipmentRefineRsp { Uid = req.Uid },
        CSEquipmentEnchantReq req => new SCEquipmentEnchantRsp { Uid = req.Uid },
        CSEquipmentEnchantConfirmReq req => new SCEquipmentEnchantConfirmRsp {
            Uid = req.Uid, Enchant = new CmdOneEquipmentEnchant { EnchantIndex = req.EnchantIndex }
        },
        CSChargeGoodsOrder req => new SCChargeGoodsOrder { GoodsId = req.GoodsId },
        CSCollectionOperate req => new SCCollectionOperate { CollectionItem = new OneCollectionData { UniqId = req.UniqId } },
        CSDailyMissionActivePointClaim => new SCDailyMissionActivePointClaim(),
        CSDailyMissionQuery => new SCDailyMissionQuery {
            Data = new DailyMissionData { MissionListData = new DailyMissionListData(), RewardData = new DailyMissionRewardData() }
        },
        CSDailyMissionRewardClaim => new SCDailyMissionRewardClaim { RewardData = new DailyMissionRewardData() },
        CSDungeonsCurrentData req => new SCDungeonsCurrentData { Info = req.Info },
        CSDungeonsEnter req => new SCDungeonsEnter { DungeonsId = req.DungeonsId },
        CSDungeonsFullData => new SCDungeonsFullData {
            Data = new CSDungeonsData { CommonData = new CSDungeonsCommonData(), HordeData = new CSHordeData() }
        },
        CSEnterBattle req => new SCEnterBattle { BattleType = req.BattleType, BattleFieldId = req.BattleFieldId },
        CSStartBattle req => new SCStartBattle { BattleType = req.BattleType, BattleFieldId = req.BattleFieldId },
        CSPauseBattle req => new SCPauseBattle { BattleType = req.BattleType, BattleFieldId = req.BattleFieldId, Pause = req.Pause },
        CSLeaveBattle req => new SCLeaveBattle
            { BattleType = req.BattleType, BattleFieldId = req.BattleFieldId, BattleResult = req.BattleResult },
        CSFinEnterMap req => new SCFinEnterMap { RoleId = req.RoleId },
        CSInitRoleGenderAndName req => new SCInitRoleGenderAndName {
            Gender = req.Gender, GenderResult = Code,
            RoleName = req.RoleName, RoleNameResult = Code,
            SecondRoleName = req.SecondRoleName, SecondRoleNameResult = Code
        },
        CSItemUseCount req => new SCItemUseCount { ItemId = req.ItemId, Total = req.ItemNum },
        CSMailGetList req => new SCMailGetList { FromMailId = req.FromMailId, Count = req.Count },
        CSMailDel req => new SCMailDel { MailId = req.MailId },
        CSMailRead req => new SCMailRead { MailId = req.MailId },
        CSMailRecvAttachments req => new SCMailRecvAttachments { MailId = req.MailId },
        CSMotiveBreak req => new SCMotiveBreak { MotiveUniqId = req.MotiveUniqId },
        CSMotiveLevelUp req => new SCMotiveLevelUp { MotiveUniqId = req.MotiveUniqId },
        CSMotiveRefineUp req => new SCMotiveRefineUp { MotiveUniqId = req.MotiveUniqId },
        CSMotiveEquip req => new SCMotiveEquip { MotiveUniqId = req.MotiveUniqId, InstId = req.InstId },
        CSMotiveUnequip req => new SCMotiveUnequip { MotiveUniqId = req.MotiveUniqId, InstId = req.InstId },
        CSMotiveLock req => new SCMotiveLock { MotiveUniqId = req.MotiveUniqId, LockState = req.LockState },
        CSMotiveQuery req => new SCMotiveQuery { PageCur = req.Page },
        CSMotiveChangeSkinReq req => new SCMotiveChangeSkinRsp { MotiveUniqId = req.MotiveUniqId, SkinId = req.SkinId },
        CSReqClaimReward req => new SCResClaimReward { SubRegionId = req.SubRegionId },
        CSRoleLogout req => new SCRoleLogout { RoleId = req.RoleId },
        CSSavePointUnlock req => new SCSavePointUnlock { SavepointId = req.SavepointId },
        CSSavePointSync req => new SCSavePointSync { SavepointId = req.SavepointId },
        CSReqUnlockTeleport req => new SCResUnlockTeleport { TeleportId = req.TeleportId },
        CSShopBuy req => new SCShopBuy { ShopId = req.ShopId },
        CSShopGoods req => new SCShopGoods { ShopId = req.ShopId },
        CSSignInActivityData req => new SCSignInActivityData { ActivityData = new SignInActivityData { ActivityId = req.ActivityId } },
        CSSignInActivityReward req => new SCSignInActivityReward { ActivityId = req.ActivityId },
        CSActivityListReq => new SCActivityListRes { ActivityList = new ActivityList() },
        CSActivityUnlockReq req => new SCActivityUnlockRes { ActivityId = req.ActivityId },
        CSReqSilverCreatureInBattle req => new SCResSilverCreatureInBattleResult { UniqId = req.UniqId },
        CSReqSilverCreatureLeaveBattle => new SCResSilverCreatureLeaveBattleResult(),
        CSSilverCreatureReq => new SCSilverCreatureRsp(),
        CSSilverCreatureRewardReq => new SCSilverCreatureRewardRsp(),
        CSTalentLevelUp req => new SCTalentLevelUp {
            InstId = req.InstId,
            NodeInfo = new TalentNodeInfo { NodeId = req.NodeId, Level = 0, ExtraLevel = 0 }
        },
        CSTaskActionUpdate req => new SCTaskActionUpdate { ActionId = req.ActionId, TaskType = req.TaskType, MaxProgress = 1 },
        CSWantedResetPoint req => new SCWantedResetPoint { Id = req.Id },
        _ => null
    };
}
