using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record IntelRiskState(bool Initialized = false, uint Value = 0, long Tick = 0);

public sealed partial class IntelRiskManager(HouseDispatchAssets assets) : TrackedObject
{
    private IntelRiskState __tracked_state = new();
    [Tracked] private partial IntelRiskState _state { get; set; }
    public IntelRiskState State => _state;

    public bool Settle(DateTimeOffset now, uint bonus)
    {
        var time = now.ToUnixTimeSeconds();

        if (!_state.Initialized)
        {
            _state = new(true, assets.InitialRisk, time);
            return true;
        }
        if (time <= _state.Tick) return false;

        var cap = checked(assets.RiskCapacity + bonus);

        if (_state.Value >= cap)
        {
            _state = _state with { Tick = time };
            return false;
        }
        var ticks = (time - _state.Tick) / assets.RiskRecoverSeconds;
        if (ticks == 0) return false;

        var value = checked((uint)Math.Min(cap, _state.Value + ticks));
        _state = new(true, value, value == cap ? time : checked(_state.Tick + ticks * assets.RiskRecoverSeconds));
        return true;
    }

    public SCIntelRiskValueRsp Query(uint bonus) => new() {
        Result = 0, RiskValue = checked((int)_state.Value), RiskCapacity = checked((int)(assets.RiskCapacity + bonus)),
        FullRecoverTime = _state.Value >= assets.RiskCapacity + bonus ?
            0 :
            checked(_state.Tick + (assets.RiskCapacity + bonus - _state.Value) * assets.RiskRecoverSeconds)
    };

    public int CheckSpend(ulong count) => count > _state.Value ? (int)EnmTextCode.EnmTextIntelRiskNotEnough : 0;

    public int CheckAdd(ulong amount) => amount == 0 || amount > assets.RiskLimit - Math.Min(assets.RiskLimit, _state.Value) ?
        (int)EnmTextCode.EnmTextIntelRiskExceedLimit :
        0;

    public void Add(uint amount) => _state = _state with { Value = checked(_state.Value + amount) };
    public void Spend(uint count) => _state = _state with { Value = checked(_state.Value - count) };

    public void Load(IntelRiskState state)
    {
        if (state.Value > assets.RiskLimit || state.Tick < 0 || !state.Initialized && (state.Value != 0 || state.Tick != 0))
            throw new InvalidDataException("Invalid saved Intel risk value");

        _state = state;
        AcceptLoadedState();
    }
}
