namespace Lunaria.Tests.Support;

public sealed partial class TestAssets
{
    public const uint DropBundle = 700;
    public const uint MailTemplate = 2;
    public const uint BagFullMailTemplate = 1;
    public const uint UnlimitedGroup = 1;
    public const uint TimedBuff = 990001;
    public const uint DailyGroup = 50;
    public const uint NeverGroup = 51;
    public const uint DailyRefresh = 9001;
    public const uint WeeklyRefresh = 9003;
    public const uint NeverRefresh = 9004;
    public const uint Shop = 1;
    public const uint SatietyShop = 2;
    public const uint Good = 5001;
    public const uint LimitedGood = 5002;
    public const uint MotiveId = 12051001;
    public const uint GachaPool = 1;
    public const uint Collection = 700;
    public const uint IndestructibleCollection = 701;
    public const uint CollectionSpawnGroup = 9002;
    public const uint RootTask = 100;
    public const uint ChainedTask = 200;
    public const ulong FirstStep = 1001;
    public const ulong SecondStep = 1002;
    public const ulong ServerAction = 100101;
    public const ulong ClientAction = 100102;

    public const uint MotiveCapAtBreakZero = 2;

    public const uint MotiveCapAtBreakOne = 3;

    private static void WriteSystemTables(DirectoryInfo tables)
    {
        // The current tables no longer use OwnHouse or WantedEvent. Keep both handlers covered.
        Write(tables, "P_TasksList_QuestMain.json", """
            {"P_TasksList_QuestMain":{"990101":{"id":990101,"taskType":1,"activeState":1,"steps":[9901010]}}}
            """);
        Write(tables, "P_TaskSteps_QuestMain.json", """
            {"P_TaskSteps_QuestMain":{"9901010":{"id":9901010,"taskType":1,"originTaskId":990101,"actions":[99010100]}}}
            """);
        Write(tables, "P_TaskActions_QuestMain.json", """
            {"P_TaskActions_QuestMain":{"99010100":{"id":99010100,"taskType":1,"originStep":9901010,
                "necessary":true,"serverTargetType":14,"serverParam1":"1"}}}
            """);
        Write(tables, "P_TasksList_Wanted.json", """
            {"P_TasksList_Wanted":{"990102":{"id":990102,"taskType":3,"activeState":1,"steps":[9901020]}}}
            """);
        Write(tables, "P_TaskSteps_Wanted.json", """
            {"P_TaskSteps_Wanted":{"9901020":{"id":9901020,"taskType":3,"originTaskId":990102,"actions":[99010200]}}}
            """);
        Write(tables, "P_TaskActions_Wanted.json", """
            {"P_TaskActions_Wanted":{"99010200":{"id":99010200,"taskType":3,"originStep":9901020,
                "necessary":true,"serverTargetType":21,"serverParam1":"8"}}}
            """);

        // Use a timed buff here because bundled food buffs count battles.
        Write(tables, "P_OutsideBuffTable.json",
            json: """
                  {"P_OutsideBuffTable": {
                    "990004": {"Id": 990004, "DurationTime": -1, "DurationBattle": 1,
                               "TargetType": 1, "EffectType": 3, "TemporaryLiquid": [4, 8000]},
                    "990001": {"Id": 990001, "DurationTime": 60, "DurationBattle": -1,
                               "RefreshOnReuse": false, "TempAttribute1": [1, 10, 0]}}}
                  """);

        Write(tables, "P_FixedDropTable.json",
            json: """
                  {"P_FixedDropTable": {
                    "1": {"Id": 1, "DropId": 700, "ItemId": 900, "ItemCount": 3},
                    "2": {"Id": 2, "DropId": 700, "ItemId": 1, "ItemCount": 50}}}
                  """);

        Write(tables, "S_DropTable.json",
            json: """
                  {"S_DropTable": {
                    "990001": {"Id": 990001, "DropId": 700, "GroupId": 1, "ItemId": 900, "ItemCount": 3, "Odds": 10000},
                    "990002": {"Id": 990002, "DropId": 700, "GroupId": 1, "ItemId": 1, "ItemCount": 50, "Odds": 10000}}}
                  """);

        Write(tables, "P_LimitGroupTable.json",
            json: """
                  {"P_LimitGroupTable": {
                    "1": {"Id": 1, "RewardLimit": 0},
                    "50": {"Id": 50, "RewardLimit": 2, "RewardLimitRefreshConfigId": 9001},
                    "51": {"Id": 51, "RewardLimit": 3, "RewardLimitRefreshConfigId": 9004},
                    "52": {"Id": 52, "RewardLimit": 5, "RewardLimitRefreshConfigId": 4001}}}
                  """);

        Write(tables, "P_RefreshConfigTable.json",
            json: """
                  {"P_RefreshConfigTable": {
                    "9001": {"Id": 9001, "RefreshType": 3},
                    "9002": {"Id": 9002, "RefreshType": 2, "Param01": 3600, "Param02": 0},
                    "9003": {"Id": 9003, "RefreshType": 4},
                    "9004": {"Id": 9004, "RefreshType": 1}}}
                  """);

        Write(tables, "P_CollectionTable.json",
            json: """
                  {"P_CollectionTable": {
                    "700": {"Id": 700, "CollectionType": 1, "Uuid": 5001, "DropId": [700],
                            "CollectionDropId": 9002, "RefreshConfigId": 9001, "RewardLimitId": 50,
                            "AutoDestroy": true, "Angle": 45.0, "Radius": 200.0},
                    "701": {"Id": 701, "CollectionType": 1, "Uuid": 5002, "DropId": [700],
                            "CollectionDropId": 9002, "RefreshConfigId": 9001, "RewardLimitId": 1,
                            "AutoDestroy": false, "Angle": 45.0, "Radius": 0.0},
                    "702": {"Id": 702, "CollectionType": 1, "Uuid": 5003, "DropId": [700],
                            "RefreshConfigId": 4001, "RewardLimitId": 1, "AutoDestroy": false},
                    "710": {"Id": 710, "DropId": [4294967295], "RewardLimitId": 50, "AutoDestroy": true},
                    "711": {"Id": 711, "DropId": [700], "CollectionDropId": 9999, "RewardLimitId": 50, "AutoDestroy": true},
                    "712": {"Id": 712, "DropId": [700], "CollectionDropId": 9003, "RewardLimitId": 50, "AutoDestroy": true},
                    "713": {"Id": 713, "DropId": [700], "CollectionDropId": 9004, "RewardLimitId": 50, "AutoDestroy": true}}}
                  """);

        Write(tables, "P_CollectionDropTable.json",
            json: """
                  {"P_CollectionDropTable": {
                    "1": {"Id": 1, "CollectionDropId": 9002, "GroupId": 1, "CollectionId": 700, "Weight": 70},
                    "2": {"Id": 2, "CollectionDropId": 9002, "GroupId": 1, "CollectionId": 701, "Weight": 30},
                    "3": {"Id": 3, "CollectionDropId": 9003, "GroupId": 1, "CollectionId": 4294967295, "Weight": 100},
                    "4": {"Id": 4, "CollectionDropId": 9004, "GroupId": 1, "CollectionId": 710, "Weight": 100}}}
                  """);

        Write(tables, "P_WorldCollectObjTable.json",
            json: """
                  {"P_WorldCollectObjTable": {
                    "7000": {"Id": 7000, "BlockId": 100, "TemplateId": 700},
                    "7100": {"Id": 7100, "BlockId": 100, "TemplateId": 710},
                    "7110": {"Id": 7110, "BlockId": 100, "TemplateId": 711},
                    "7120": {"Id": 7120, "BlockId": 100, "TemplateId": 712},
                    "7130": {"Id": 7130, "BlockId": 100, "TemplateId": 713}}}
                  """);
    }
}
