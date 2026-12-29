using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record LockPickingSave
{
    public bool Initialized { get; init; }
    public uint Experience { get; init; }
    public uint SupplementalPointsGranted { get; init; }
    public uint Pins { get; init; }
    public uint Durability { get; init; }
    public uint MaxDurability { get; init; }
    public long RecoverTick { get; init; }
    public uint Successes { get; init; }
    public IReadOnlyList<uint> CompletedLocks { get; init; } = [];
}

public sealed partial class LockPickingManager(LockPickingAssets assets) : TrackedObject
{
    private LockPickingSave __tracked_state = new();
    [Tracked] private partial LockPickingSave _state { get; set; }
    public LockPickingSave Save => _state;

    public bool Settle(uint bonus, DateTimeOffset now)
    {
        var maximum = checked(assets.InitialPin.MaxDurability + bonus);
        var time = now.ToUnixTimeSeconds();

        if (!_state.Initialized)
        {
            _state = _state with {
                Initialized = true,
                Pins = assets.InitialPin.MaxCount,
                Durability = maximum,
                MaxDurability = maximum,
                RecoverTick = time
            };
            return true;
        }
        var before = _state;

        if (maximum != _state.MaxDurability)
            _state = _state with {
                MaxDurability = maximum,
                Durability = _state.Pins == 0 ?
                    0 :
                    checked((uint)Math.Clamp((long)_state.Durability + maximum - _state.MaxDurability, 1, maximum))
            };
        if (time <= _state.RecoverTick) return _state != before;

        var units = Units;
        var capacity = (ulong)maximum * assets.InitialPin.MaxCount;

        if (units == capacity) _state = _state with { RecoverTick = time };
        else
        {
            var ticks = (ulong)(time - _state.RecoverTick) / assets.InitialPin.RecoverInterval;

            if (ticks > 0)
            {
                var total = Math.Min(capacity, units + ticks);
                PutUnits(total);

                _state = _state with {
                    RecoverTick = total == capacity ? time : checked(_state.RecoverTick + (long)ticks * assets.InitialPin.RecoverInterval)
                };
            }
        }
        return _state.Pins != before.Pins || _state.Durability != before.Durability || maximum != before.MaxDurability;
    }

    private ulong Units => _state.Pins == 0 ? 0 : (ulong)(_state.Pins - 1) * _state.MaxDurability + _state.Durability;

    private void PutUnits(ulong units) => _state = _state with {
        Pins = units == 0 ? 0 : checked((uint)((units - 1) / _state.MaxDurability + 1)),
        Durability = units == 0 ? 0 : checked((uint)((units - 1) % _state.MaxDurability + 1))
    };

    public int Consume(uint amount)
    {
        if (_state.Pins == 0) return (int)EnmTextCode.EnmTextLockPickingNoPins;
        if (amount > _state.Durability) return (int)EnmTextCode.EnmTextLockPickingNoDurability;

        PutUnits(Units - amount);
        return 0;
    }

    public uint AddExperience(uint amount)
    {
        var before = assets.Level(_state.Experience).Id;
        var experience = (uint)Math.Min(assets.Levels[^1].ExpRequired, (ulong)_state.Experience + amount);
        _state = _state with { Experience = experience };
        var after = assets.Level(experience).Id;
        return checked((uint)assets.Levels.Where(row => row.Id > before && row.Id <= after).Sum(row => (long)row.TalentPointReward));
    }

    public bool IsCompleted(uint instance) => _state.CompletedLocks.Contains(instance);

    public uint TakeSupplementalPoints()
    {
        var earned = assets.SupplementalPoints(_state.Experience);
        var granted = _state.SupplementalPointsGranted;
        if (earned <= granted) return 0;

        _state = _state with { SupplementalPointsGranted = earned };
        return earned - granted;
    }

    public void Successful(uint instance = 0) => _state = _state with {
        Successes = (uint)Math.Min(uint.MaxValue, (ulong)_state.Successes + 1),
        CompletedLocks = instance == 0 || IsCompleted(instance) ? _state.CompletedLocks
            : _state.CompletedLocks.Append(instance).Order().ToArray()
    };

    public LockPickingInfo Info()
    {
        var level = assets.Level(_state.Experience);
        // RecoverInterval restores one durability point. The client timestamp is for the next increase in pin count.
        var ticks = _state.Pins == 0 ? 1 : (long)_state.MaxDurability - _state.Durability + 1;

        return new() {
            Level = level.Id, Exp = _state.Experience - level.ExpRequired,
            PinInfo = new() {
                Quality = (uint)assets.InitialPin.Quality, Count = _state.Pins, Durability = _state.Durability,
                MaxCount = assets.InitialPin.MaxCount, MaxDurability = _state.MaxDurability,
                PinRecoverTime = _state.Pins == assets.InitialPin.MaxCount ?
                    0 :
                    checked(_state.RecoverTick + ticks * assets.InitialPin.RecoverInterval)
            }
        };
    }

    public void Load(LockPickingSave state)
    {
        if (state.CompletedLocks.Distinct().Count() != state.CompletedLocks.Count
            || state.CompletedLocks.Any(id => assets.Instance(id) is null))
            throw new InvalidDataException("Invalid saved completed locks");
        if (state.Experience > assets.Levels[^1].ExpRequired || state.RecoverTick < 0
                                                             || state.Initialized && (state.MaxDurability < assets.InitialPin.MaxDurability ||
                                                                                      state.Pins > assets.InitialPin.MaxCount
                                                                                      || (state.Pins == 0 ?
                                                                                          state.Durability != 0 :
                                                                                          state.Durability == 0 ||
                                                                                          state.Durability > state.MaxDurability))
                                                             || !state.Initialized && (state.Pins != 0 || state.Durability != 0 ||
                                                                                       state.MaxDurability != 0 || state.RecoverTick != 0))
            throw new InvalidDataException("Invalid saved lockpicking state");

        _state = state;
        AcceptLoadedState();
    }
}
