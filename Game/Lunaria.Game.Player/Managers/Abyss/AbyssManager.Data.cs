using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class AbyssManager
{
    public SCResAbyssInfo Query(DateTimeOffset now) => new() {
        AbyssData = new CmdAbyssData {
            CurAbyssId = Active?.Abyss ?? 0, CurLayer = Active?.Layer ?? 0, CurRoom = Active?.Room ?? 0,
            AbyssList = {
                assets.All.Select(abyss => new CmdOneAbyssData {
                    AbyssId = abyss.Id, StarTotal = Stars(abyss.Id), StarAwarded = Claimed(abyss.Id),
                    LayerList = {
                        assets.Layers(abyss.Id).Select(row => {
                            var state = Layer(abyss.Id, row.LayerIndex);

                            return new CmdOneLayerData {
                                Layer = row.LayerIndex, Star = state.Stars, IsPassed = state.Clears > 0,
                                RoomList = { state.Rooms.Select(room => new CmdRoomInfo { RoomId = room.Id, FinishTime = room.Milliseconds }) }
                            };
                        })
                    }
                })
            }
        },
        ActiveAbyssList = {
            assets.All.Where(row => assets.Window(row.Id).Contains(now)).Select(row => new CmdActiveAbyssInfo {
                AbyssId = row.Id, StartTime = checked((uint)(assets.Window(row.Id).Start?.ToUnixTimeSeconds() ?? 0)),
                EndTime = checked((uint)(assets.Window(row.Id).End?.AddSeconds(-1).ToUnixTimeSeconds() ?? 0))
            })
        }
    };

    public void Load(AbyssSave state)
    {
        if (state.Layers.Select(row => (row.Abyss, row.Layer)).Distinct().Count() != state.Layers.Count
            || state.Layers.Any(row => assets.Layer(row.Abyss, row.Layer) is not {} layer || row.Stars > layer.TargetTasks.Count
                                                                                          || row.Clears == 0 ||
                                                                                          !ValidRooms(row.Abyss, row.Layer, row.Rooms,
                                                                                              layer.RoomId.Count))
            || state.Claims.Select(row => row.Abyss).Distinct().Count() != state.Claims.Count
            || state.Claims.Any(row => !assets.Rewards.Any(reward => reward.AbyssId == row.Abyss && reward.Star == row.Stars)
                                       || row.Stars > state.Layers.Where(layer => layer.Abyss == row.Abyss).Sum(layer => (long)layer.Stars)))
            throw new InvalidDataException("Invalid saved Abyss history or reward claims");

        if (state.Active is {} run && (assets.Room(run.Abyss, run.Layer, run.Room) is null || run.PlayId == 0
                                                                                           || !ValidRooms(run.Abyss, run.Layer, run.Completed,
                                                                                               run.Completed.Count)
                                                                                           || run.Completed.Count >
                                                                                           assets.Layer(run.Abyss, run.Layer)!.RoomId.Count
                                                                                           || run.Room != Math.Min(run.Completed.Count + 1,
                                                                                               assets.Layer(run.Abyss, run.Layer)!.RoomId
                                                                                                   .Count)))
            throw new InvalidDataException("Invalid saved Abyss run");

        _state = state;
        AcceptLoadedState();
    }

    private bool ValidRooms(uint abyss, uint layer, IReadOnlyList<AbyssRoomClear> rooms, int expected) => rooms.Count == expected
        && rooms.Select(row => row.Index).SequenceEqual(Enumerable.Range(1, expected).Select(index => (uint)index))
        && rooms.All(row => row.Milliseconds > 0 && assets.Room(abyss, layer, row.Index)?.Id == row.Id)
        && rooms.Aggregate(0UL, (sum, row) => sum + row.Milliseconds) <= assets.Layer(abyss, layer)!.DungeonTime;
}
