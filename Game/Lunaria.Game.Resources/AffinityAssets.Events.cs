using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class AffinityAssets
{
    private Dictionary<AffinityEventType, PAffinityEvent> _events = [];
    private HashSet<(uint Character, AffinityEventType Event)> _memoirEvents = [];
    private Dictionary<(uint Character, AffinityEventType Event), HashSet<uint>> _memoirParameters = [];
    private Dictionary<(uint Character, uint Action), uint> _couplePhotos = [];
    private HashSet<uint> _followActions = [];

    private void LoadEvents(GameData data)
    {
        _events = data.PAffinityEvent.Values.ToDictionary(row => row.Event);
        _followActions = data.CAffinityAnimation.Values.Where(row => row is {
            AnimType: AffinityAnimationType.Couple, InteractionType: RomanticDateInteractionType.Follow
        }).Select(row => row.Id).ToHashSet();
        _memoirEvents = data.CAffinityEvent.Values.Select(row => (row.CharacterId, row.Event)).ToHashSet();

        _memoirParameters = data.CAffinityEvent.Values.Where(row => row.Titles.Contains('='))
            .ToDictionary(row => (row.CharacterId, row.Event), row => row.Titles.Split('#')
                .Select(value => uint.Parse(value.Split('=')[0], System.Globalization.CultureInfo.InvariantCulture)).ToHashSet());

        _couplePhotos = data.PAffinityInteractionReward.Values.Where(row => row.CoupleActionId != 0)
            .ToDictionary(row => (row.CharacterId, row.CoupleActionId), row => row.MemoirPhotoId);

        if (_events.Values.Any(row => !Enum.IsDefined(row.Event) || !Enum.IsDefined(row.Target) || !Enum.IsDefined(row.LimitType))
            || new[] { AffinityEventType.Chat, AffinityEventType.SetAsAssistant, AffinityEventType.CoupleAction }
                .Any(type => !_events.TryGetValue(type, out var row) || row.Target != AffinityEventTarget.SingleCharacter
                                                                     || row.LimitType != AffinityEventLimit.Daily || row.LimitValue == 0)
            || !_events.ContainsKey(AffinityEventType.MeetDay) || !_events.ContainsKey(AffinityEventType.CompanionMilestone))
            throw new ResourceException("P_AffinityEvent.json", "invalid visitor event definitions");
    }

    public PAffinityEvent Event(AffinityEventType type) => _events[type];

    public bool AnimationUnlocked(uint character, uint level, uint action) => action != 0 && _levels.Values
        .Any(row => row.CharacterId == character && row.Level <= level && row.UnlockAnimation.Contains(action));

    public uint CouplePhoto(uint character, uint action) => _couplePhotos.GetValueOrDefault((character, action));
    public bool IsFollowAction(uint action) => _followActions.Contains(action);

    public bool CanRecord(uint character, AffinityEventType type, uint parameter) => Event(type) is { IsRecord: > 0 } row
                                                                                     && _memoirEvents.Contains((character, type)) &&
                                                                                     (row.RecordArgs.Count == 0 ||
                                                                                      row.RecordArgs.Contains(parameter))
                                                                                     && (!_memoirParameters.TryGetValue((character, type),
                                                                                             out var parameters) ||
                                                                                         parameters.Contains(parameter));
}
