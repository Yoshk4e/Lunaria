using Lunaria.Game.Player.Managers;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleProfileSettings
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendSettingListReq)]
    public Task<SCFriendSettingListRsp> List(NetContext ctx, CSFriendSettingListReq req) => Task.FromResult(new SCFriendSettingListRsp {
        SettingList = { ctx.Player.Profiles.Settings() }
    });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendSettingGetReq)]
    public Task<SCFriendSettingGetRsp> Get(NetContext ctx, CSFriendSettingGetReq req)
    {
        var type = (EnmFriendSettingType)req.SettingType;

        return Task.FromResult(ProfileManager.ValidSetting(type, 0) ?
            new SCFriendSettingGetRsp { SettingData = ctx.Player.Profiles.SettingData(type) } :
            new SCFriendSettingGetRsp { Result = (int)EnmTextCode.EnmTextFriendSettingTypeInvalid });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendUpdateSettingReq)]
    public Task<SCFriendUpdateSettingRsp> Set(NetContext ctx, CSFriendUpdateSettingReq req)
    {
        var type = (EnmFriendSettingType)req.SettingType;
        var code = ctx.Player.Profiles.SetSetting(type, req.Value);

        return Task.FromResult(new SCFriendUpdateSettingRsp {
            Result = code,
            SettingData = ProfileManager.ValidSetting(type, 0) ? ctx.Player.Profiles.SettingData(type) : null
        });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendReportSocialRestrictReq)]
    public async Task<SCFriendReportSocialRestrictRsp> Restrictions(NetContext ctx, CSFriendReportSocialRestrictReq req)
    {
        var profiles = ctx.Player.Profiles;
        var ps = EnmFriendSettingType.FriendSettingPsCommunicationRestricted;
        var sdk = EnmFriendSettingType.FriendSettingSdkSocialRestricted;
        var oldPs = profiles.Setting(ps);
        var oldSdk = profiles.Setting(sdk);

        var valid = Enum.IsDefined((EnmSocialRestrictReport)req.PsCommunicationRestricted)
                    && Enum.IsDefined((EnmSocialRestrictReport)req.SdkSocialRestricted);

        if (valid)
        {
            ApplyReport(profiles, ps, (EnmSocialRestrictReport)req.PsCommunicationRestricted);
            ApplyReport(profiles, sdk, (EnmSocialRestrictReport)req.SdkSocialRestricted);

            if (oldPs != profiles.Setting(ps) || oldSdk != profiles.Setting(sdk))
                await ctx.NotifyAsync(new SCFriendSettingChangedNtf { SettingList = { profiles.Settings() } }).ConfigureAwait(false);
        }

        return new SCFriendReportSocialRestrictRsp {
            Result = valid ? 0 : (int)EnmTextCode.EnmTextFriendSettingTypeInvalid,
            PsCommunicationRestricted = profiles.Setting(ps), SdkSocialRestricted = profiles.Setting(sdk)
        };
    }

    private static void ApplyReport(ProfileManager profiles, EnmFriendSettingType setting, EnmSocialRestrictReport report)
    {
        if (report != EnmSocialRestrictReport.SocialRestrictReportUnchanged)
            profiles.SetSetting(setting, report == EnmSocialRestrictReport.SocialRestrictReportOn ? 1 : 0);
    }
}
