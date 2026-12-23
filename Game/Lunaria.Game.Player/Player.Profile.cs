using Google.Protobuf;
using Lunaria.Game.Equipment;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Player.Text;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public bool HasProfile => Roles.Active() is { Initialized: true };

    private void PrepareProfile()
    {
        var role = Roles.Active() ?? throw new InvalidOperationException("No active profile role");
        Profiles.Initialize((EnmGender)role.Gender);
        Profiles.RecordMotives(Motives.All.Select(motive => motive.ItemId));
    }

    public SCProfileFullDataRsp FullProfile()
    {
        if (!HasProfile) return new SCProfileFullDataRsp { Result = (int)EnmTextCode.EnmTextProfileQueryNotFound };

        PrepareProfile();

        return new SCProfileFullDataRsp {
            ProfileData = ProfileData(), UnlockedHeadIconList = { Profiles.Unlocked(ProfileCosmetic.HeadIcon) },
            UnlockedHeadFrameList = { Profiles.Unlocked(ProfileCosmetic.HeadFrame) },
            UnlockedTitleList = { Profiles.Unlocked(ProfileCosmetic.Title) },
            UnlockedDecorationList = { Profiles.Unlocked(ProfileCosmetic.Decoration) }
        };
    }

    public ProfileData ProfileData()
    {
        PrepareProfile();
        var role = Roles.Active()!;
        var state = Profiles.State;

        var achieved = Achievements.Save.Achievements.Where(row => row.FinishTime != 0).Select(row => assets.Achievements.Get(row.Id)!)
            .ToArray();

        return new ProfileData {
            Uid = checked((ulong)role.Id), Name = ByteString.CopyFromUtf8(role.Name), NameCode = role.NameCode,
            Gender = (EnmGender)role.Gender, Level = checked((int)Progress.TeamLevel), HeadIconId = checked((int)state.HeadIcon),
            HeadFrameId = checked((int)state.HeadFrame), TitleId = checked((int)state.Title), DecorationId = checked((int)state.Decoration),
            Introduction = ByteString.CopyFromUtf8(state.Introduction), DisplayCharacterList = { ProfileCharacters() },
            ShowGameProgress = true, WorldLevel = checked((int)Progress.WorldLevel), CharacterUnlockCount = Characters.Count,
            MotiveUnlockCount = state.MotiveTypes.Count, IntelCenterLevel = checked((int)Houses.System.IntelLevel),
            RealtyLevel = checked((int)Houses.System.Level),
            AchievementLowCount = achieved.Count(row => row.Rare == (uint)ProfileAchievementTier.Low),
            AchievementMiddleCount = achieved.Count(row => row.Rare == (uint)ProfileAchievementTier.Middle),
            AchievementHighCount = achieved.Count(row => row.Rare == (uint)ProfileAchievementTier.High),
            ProfileVisibility = Profiles.Setting(EnmFriendSettingType.FriendSettingProfileVisibility),
            PlatformData = new ProfilePlatformData {
                PlatId = state.Platform.Platform, ChannelName = ByteString.CopyFromUtf8(state.Platform.ChannelName),
                ChannelUid = ByteString.CopyFromUtf8(state.Platform.ChannelUid),
                ChannelUsername = ByteString.CopyFromUtf8(state.Platform.ChannelUsername)
            }
        };
    }

    public IReadOnlyList<DisplayCharacterBriefData> ProfileCharacters() => Profiles.State.Characters.Select(id => {
        var character = Characters.Get(id) ?? throw new InvalidDataException($"Profile references missing character {id}");

        return new DisplayCharacterBriefData {
            InstId = id, CharacterId = character.CharacterId, Level = checked((int)character.Level),
            Constellation = checked((int)Skills.ConstellationLevel(id)), SkinId = Characters.ToCharacterData(character).SkinId
        };
    }).ToArray();

    public DisplayCharacterQueryResult ProfileCharacter(ulong id)
    {
        if (!Profiles.State.Characters.Contains(id) || Characters.Get(id) is not {} character)
            return new DisplayCharacterQueryResult { Result = (int)EnmTextCode.EnmTextProfileCharNotDisplayed };

        return new DisplayCharacterQueryResult {
            DisplayCharacterData = new DisplayCharacterData {
                CharacterData = Characters.ToCharacterData(character),
                TalentData = new TalentInfo { InstId = id, Nodes = { Skills.TalentsOf(id).Nodes.Values.Select(node => node.ToProto()) } },
                ConstellationData = Skills.ConstellationData(id, character.CharacterId),
                MotiveData = Motives.Get(character.MotiveUniqId) is {} motive ? Motives.ToCmdMotiveData(motive) : null,
                EquipDataList = { Equipment.All.Where(entry => entry.OwnerUid == id).Select(EquipmentManager.ToData) }
            }
        };
    }

    public int ProfileAccessCode(Player requester, bool isFriend)
    {
        if (!HasProfile || !requester.HasProfile) return (int)EnmTextCode.EnmTextProfileQueryNotFound;
        if (requester.Roles.Active()?.Id == Roles.Active()?.Id) return 0;

        var visibility = (EnmProfileVisibility)Profiles.Setting(EnmFriendSettingType.FriendSettingProfileVisibility);

        return visibility == EnmProfileVisibility.ProfileVisibilityAll ||
               isFriend && visibility == EnmProfileVisibility.ProfileVisibilityFriendsOnly ?
            0 :
            (int)EnmTextCode.EnmTextProfileNotVisible;
    }

    public int ChangeProfileCosmetic(ProfileCosmetic kind, int id)
    {
        if (!HasProfile) return (int)EnmTextCode.EnmTextProfileQueryNotFound;

        PrepareProfile();
        return Profiles.Equip(kind, id);
    }

    public int ChangeProfileIntroduction(ByteString bytes)
    {
        if (!HasProfile) return (int)EnmTextCode.EnmTextProfileQueryNotFound;

        PrepareProfile();

        var code = ProfileTextValidator.Validate(bytes.Span, assets.Profiles, assets.RoleNaming,
            Profiles.State.Platform.Platform == EnmPlatID.EnmPidPsn);
        if (code == 0) Profiles.SetIntroduction(TextValidator.AsUtf8(bytes.Span)!);
        return code;
    }

    public int ChangeProfileCharacters(IReadOnlyList<ulong> ids)
    {
        if (!HasProfile) return (int)EnmTextCode.EnmTextProfileQueryNotFound;

        PrepareProfile();
        return Profiles.ChangeCharacters(ids, id => Characters.Get(id) is not null);
    }
}

public enum ProfileAchievementTier : uint
{
    Low = 1,
    Middle = 2,
    High = 3
}
