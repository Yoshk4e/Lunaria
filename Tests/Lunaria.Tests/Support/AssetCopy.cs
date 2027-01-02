using System.Text.Json.Nodes;
using Lunaria.Game.Resources;

namespace Lunaria.Tests.Support;

internal sealed class AssetCopy : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("lunaria-tests-").FullName;

    public AssetCopy(string source)
    {
        Directory.CreateDirectory(Path.Combine(Root, "tables"));
        foreach (var folder in new[] { "", "tables" })
        foreach (var file in Directory.EnumerateFiles(Path.Combine(source, folder), "*.json"))
            File.Copy(file, Path.Combine(Root, folder, Path.GetFileName(file)));
    }

    public void EditTable(string name, Action<JsonObject> edit)
    {
        var path = Path.Combine(Root, "tables", name + ".json");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        edit(json[name]!.AsObject());
        File.WriteAllText(path, json.ToJsonString());
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    // The current catalog has no direct, stamina-priced stages or daily-limited stages.
    // Keep those contracts and the legacy Abyss/horde overlap testable in isolation.
    public static GameData LoadLegacyScenarios(string source)
    {
        using var copy = new AssetCopy(source);
        copy.EditTable("P_DungeonsTypeTable", types => {
            types.Add("90", new JsonObject {
                ["id"] = 90, ["type"] = (uint)DungeonKind.Resource, ["limitType"] = (uint)DungeonLimit.None,
                ["vitalityCost"] = 30, ["rewardMethod"] = (uint)DungeonRewardMethod.Direct,
                ["dungeonTeamType"] = (uint)DungeonTeamType.WorldDungeon,
                ["characterHpRatio"] = 10000, ["characterPermanentLiquidRatio"] = 0
            });
        });
        copy.EditTable("P_RepeatableDungeonsTable", stages => {
            JsonObject Stage(uint id, uint type) => new() {
                ["id"] = id, ["dungeonTypeId"] = type, ["dungeonGroupId"] = 20001,
                ["mapId"] = 201001001001ul, ["battleId"] = new JsonArray(203002001)
            };
            stages.Add("201001", Stage(201001, 90));
            stages.Add("202001", Stage(202001, 2));
            var abyss = Stage(203001, 3);
            abyss["firstPassRewardDrop"] = 333201;
            stages.Add("203001", abyss);
        });
        copy.EditTable("C_RepeatableDungeonsBattleTable", battles => {
            battles.Add("11120201", new JsonObject { ["id"] = 11120201, ["battleFieldId"] = 100100705 });
        });
        // Current gems have no elemental restrictions and Dayfair has no creature counters.
        copy.EditTable("P_GemTable", gems => {
            for (var count = 1; count <= 3; count++)
            {
                var id = 21501012 - count;
                gems.Add(id.ToString(), new JsonObject {
                    ["id"] = id, ["elementLimitType"] = new JsonArray(1), ["elementLimitNum"] = new JsonArray(count)
                });
            }
        });
        copy.EditTable("P_RegionSequenceTable_Dayfair", rows => rows.Add("1142079601", new JsonObject {
            ["id"] = 1142079601, ["countMode"] = 1, ["type"] = 6,
            ["paramId"] = new JsonArray(81001, 81002, 81003), ["paramNum"] = 4
        }));
        copy.EditTable("P_RegionProgressTable_Dayfair", rows =>
            rows["100001004002"]!["sequenceId"]!.AsArray().Add(1142079601));
        copy.EditTable("P_RegionRewardDataTable", rows => rows.Add("12305", new JsonObject {
            ["id"] = 12305, ["prograssValue"] = 100, ["prograssName"] = 100, ["dropId"] = 710012,
            ["rewardlD"] = new JsonArray(1), ["rewardNum"] = new JsonArray(20000)
        }));
        copy.EditTable("P_RegionRewardTable", rows =>
            rows["100001004002"]!["reward"]!.AsArray().Add(12305));
        // The house objective is no longer present in the published main quest graph.
        copy.EditTable("P_TaskActions_QuestMain", rows => {
            var target = rows["999890100"]!;
            target["serverTargetType"] = 14;
            target["serverParam1"] = "1";
            rows["4100400700"]!.AsObject().Remove("serverParam2");
            rows["8030101000"]!["serverParam1"] = "1002202#1002203";
        });
        copy.EditTable("P_RegionProgressTable_Dayfair", rows =>
            rows["100001004001"]!["sequenceId"]!.AsArray().Add(1142089701));
        var data = new GameData(copy.Root);
        data.StartAsync(default).GetAwaiter().GetResult();
        return data;
    }
}
