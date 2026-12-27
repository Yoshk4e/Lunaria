using Google.Protobuf;
using Lunaria.Game.Battle;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BattleIssued(long Key, uint Type, long PlayId, IReadOnlyList<int> Monsters, IReadOnlyList<uint> Attributes);

public sealed record BattleDataSave
{
    public IReadOnlyList<BattleIssued> Issued { get; init; } = [];
}

public sealed partial class BattleDataManager(BattleDataAssets assets, Func<ulong> roleId, uint worldId) : TrackedObject
{
    // Native Lua batches requests in groups of 20. The key cap is a server resource limit.
    private const int MaxQueryAttributes = 20;
    private const int MaxOutstandingKeys = 128;
    private BattleDataSave __tracked_state = new();
    [Tracked] private partial BattleDataSave _state { get; set; }
    public BattleDataSave Save => _state;

    public SCGetBattleDataRsp Get(CSGetBattleDataReq request, long? activeKey = null)
    {
        var play = request.PlayData;
        var response = new SCGetBattleDataRsp { BattleKey = request.BattleKey };

        if (request.BattleKey == 0 || play is null || !Enum.IsDefined((EBattleType)play.Type)
            || (EBattleType)play.Type == EBattleType.EnmBattleTypeInvalid || play.AttrIds.Any(id => id == 0))
        {
            response.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return response;
        }
        var old = _state.Issued.FirstOrDefault(row => row.Key == request.BattleKey);

        var reused = old is not null
                     && (old.Type != play.Type || old.PlayId != play.Id || !old.Monsters.SequenceEqual(play.Monsters));

        if (reused && request.BattleKey == activeKey)
        {
            response.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return response;
        }

        if (play.AttrIds.Count > MaxQueryAttributes || old is null && _state.Issued.Count >= MaxOutstandingKeys)
        {
            response.Result = (int)EnmTextCode.EnmTextBattleDataQueryTooMany;
            return response;
        }
        response.PlayData = new PBBattlePlayData { Type = play.Type, Id = play.Id, Monsters = { play.Monsters } };

        foreach (var id in play.AttrIds.Distinct())
            response.Data.Add(assets.Get(id) is {} data ?
                new PBBattleData { AttrId = id, Data = Encode(id, data) } :
                new PBBattleData { AttrId = id, Result = (int)EnmTextCode.EnmTextBattleDataNotExist });

        if (response.CalculateSize() > BattleDataAssets.MaxResponseBytes)
            return new() { BattleKey = request.BattleKey, Result = (int)EnmTextCode.EnmTextBattleDataQueryTooMany };

        var hit = response.Data.Where(row => row.Result == 0).Select(row => row.AttrId).ToArray();
        if (hit.Length == 0) return response;

        // Keys are client asset handles and restart at 1 with the client, so a key left by an earlier run is replaced.
        var next = new BattleIssued(request.BattleKey, play.Type, play.Id, play.Monsters.ToArray(),
            (reused ? [] : old?.Attributes ?? []).Union(hit).Order().ToArray());

        var state = _state with {
            Issued = _state.Issued.Where(row => row.Key != request.BattleKey).Append(next).OrderBy(row => row.Key).ToArray()
        };

        if (All(state).CalculateSize() > BattleDataAssets.MaxResponseBytes)
            return new() { BattleKey = request.BattleKey, Result = (int)EnmTextCode.EnmTextBattleDataQueryTooMany };

        _state = state;
        return response;
    }

    public bool Matches(long key, EBattleType type, ulong play) => key == 0 ||
                                                                   _state.Issued.Any(row =>
                                                                       row.Key == key && row.Type == (uint)type && row.PlayId >= 0 &&
                                                                       (ulong)row.PlayId == play);

    /// <summary>Whether the key names a field without monster data of its own. A battle fought in phases loads each phase
    /// under its own key, and the client never requests data for the key of the whole field.</summary>
    public bool IsPhasedField(long key, EBattleType type, ulong play) =>
        key != 0 && !Matches(key, type, play)
                 && _state.Issued.Any(row => row.Type == (uint)type && row.PlayId >= 0 && (ulong)row.PlayId == play);

    public bool EchoMatches(long key, IEnumerable<PBBattleAntiCheatData> echo)
    {
        var rows = echo.ToArray();
        if (key == 0) return rows.Length == 0;

        var issued = _state.Issued.FirstOrDefault(row => row.Key == key);

        return issued is not null && rows.Length == issued.Attributes.Count && rows.Select(row => row.Id).Distinct().Count() == rows.Length
               && rows.All(row =>
                   row.Id > 0 && issued.Attributes.Contains((uint)row.Id)
                   && assets.Get((uint)row.Id) is {} payload && Encode((uint)row.Id, payload).Equals(row.Hash));
    }

    private ByteString Encode(uint id, ByteString payload) =>
        ByteString.CopyFrom(BattleDataEncoder.Encode(payload.Span, roleId(), worldId, id));

    public SCAllBattleDataRsp All() => All(_state);

    private static SCAllBattleDataRsp All(BattleDataSave state) => new() {
        Entries = {
            state.Issued.Select(row => new PBBattleIssuedEntry {
                BattleKey = row.Key, AttributeIds = { row.Attributes.Select(id => (ulong)id) }
            })
        }
    };

    public SCClearBattleDataRsp Clear(CSClearBattleDataReq request, long? activeKey)
    {
        if (request.BattleKeys.Count > MaxOutstandingKeys) return new() { Result = (int)EnmTextCode.EnmTextBattleDataClearTooMany };

        _state = _state with {
            Issued = _state.Issued.Where(row => row.Key == activeKey || !request.ClearAll && !request.BattleKeys.Contains(row.Key)).ToArray()
        };
        return new() { RemainingCount = checked((uint)_state.Issued.Count) };
    }

    public void Load(BattleDataSave state)
    {
        if (state.Issued.Count > MaxOutstandingKeys || state.Issued.Select(row => row.Key).Distinct().Count() != state.Issued.Count
                                                    || state.Issued.Any(row =>
                                                        row.Key == 0 || !Enum.IsDefined((EBattleType)row.Type) || row.Attributes.Count == 0
                                                        || row.Attributes.Distinct().Count() != row.Attributes.Count ||
                                                        row.Attributes.Any(id => assets.Get(id) is null)))
            throw new InvalidDataException("Invalid saved battle-data issuance or missing payload files");

        _state = state;
        AcceptLoadedState();
    }
}
