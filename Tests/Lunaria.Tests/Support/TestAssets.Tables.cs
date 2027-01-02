namespace Lunaria.Tests.Support;

public sealed partial class TestAssets
{
    public const uint LiquidItem = 904;

    private static void WriteTables(DirectoryInfo tables)
    {
        Write(tables, "P_ItemTable.json",
            json: """
                  {"P_ItemTable": {
                    "1": {"Id": 1, "ShowType": 1, "UseType": 9, "Param": [1], "AutoUse": true, "Rare": 3, "HoldLimit": 99999999},
                    "900": {"Id": 900, "ShowType": 2, "UseType": 8, "Param": [900], "Rare": 1, "HoldLimit": 10},
                    "901": {"Id": 901, "ShowType": 2, "UseType": 8, "Param": [901], "Rare": 2, "HoldLimit": 5},
                    "902": {"Id": 902, "ShowType": 2, "UseType": 8, "Param": [902], "Rare": 2, "HoldLimit": 3},
                    "903": {"Id": 903, "ShowType": 2, "UseType": 8, "Param": [903], "Rare": 2, "HoldLimit": 4},
                    "904": {"Id": 904, "ShowType": 9, "UseType": 1, "Param": [990004], "HoldLimit": 99}}}
                  """);

        // The starter character uses element 4. Bundled liquid buffs have no consumable.
        Write(tables, "P_ItemEffectTable.json",
            json: """
                  {"P_ItemEffectTable": {"990004": {"Id": 990004, "TypeId": 103, "BuffList": [990004]}}}
                  """);

        Write(tables, "P_MapDataTable.json",
            json: """
                  {"P_MapDataTable": {
                    "100": {"Id": 100, "DefaultPos": "1,2,3", "BManipulateRole": 1},
                    "200": {"Id": 200, "DefaultPos": "4,5,6", "BManipulateRole": 1},
                    "300": {"Id": 300, "DefaultPos": "7,8,9", "BClientOnly": 1, "BManipulateRole": 1},
                    "400": {"Id": 400, "DefaultPos": "10,11,12", "BManipulateRole": 0}}}
                  """);

        Write(tables, "P_FunctionalNPCTable.json",
            json: """
                  {"P_FunctionalNPCTable": {
                    "8": {"Id": 8, "MapId": 100, "Type": 101, "TemplateId": 8, "Position": "1,2,3", "Rotation": "0,0,0"},
                    "9": {"Id": 9, "MapId": 100, "Type": 101, "TemplateId": 9, "Position": "4,5,6", "Rotation": "0,0,0"},
                    "10": {"Id": 10, "MapId": 100, "Type": 101, "TemplateId": 10, "Position": "7,8,9", "Rotation": "0,0,0"},
                    "11": {"Id": 11, "MapId": 200, "Type": 101, "TemplateId": 10, "Position": "13,14,15", "Rotation": "0,0,0"},
                    "500": {"Id": 500, "MapId": 100, "Type": 106, "TemplateId": 500, "Position": "10,11,12", "Rotation": "0,0,0"}}}
                  """);

        Write(tables, "P_SavePointTemplateTable.json",
            json: """
                  {"P_SavePointTemplateTable": {
                    "8": {"Id": 8, "BDefault": true, "LocationOffset": "0,0,0"},
                    "9": {"Id": 9, "BDefault": true, "LocationOffset": "0,0,0"},
                    "10": {"Id": 10, "BDefault": false, "LocationOffset": "0,0,0"}}}
                  """);

        Write(tables, "P_TeleportPointTemplateTable.json",
            json: """
                  {"P_TeleportPointTemplateTable": {
                    "500": {"Id": 500, "InteractingEntityId": 500, "ActivateRange": 400}}}
                  """);

        Write(tables, "P_GraphicGuideTable.json", mergeOverBundled: false,
            json: """
                  {"P_GraphicGuideTable": {
                    "20001": {"Id": 20001, "DropId": 1}, "20002": {"Id": 20002, "DropId": 1}}}
                  """);

        Write(tables, "S_PlayerIniTable.json", mergeOverBundled: false,
            json: """
                  {"S_PlayerIniTable": {
                    "1": {"Id": 1, "CharacterId": [1001], "TeamInfo": [1001],
                          "ItemId": "1#100|900#2|999#1", "Satiety": 110, "SavePoint": 0,
                          "DefaultMap": 100, "Tod": "9:00", "Weather": 1}}}
                  """);
        Write(tables, "P_GemTable.json", json: """
            {"P_GemTable": {
              "21501011": {"id":21501011, "elementLimitType":[1], "elementLimitNum":[1]},
              "21501010": {"id":21501010, "elementLimitType":[1], "elementLimitNum":[2]},
              "21501009": {"id":21501009, "elementLimitType":[1], "elementLimitNum":[3]}
            }}
            """);
    }
}
