using Lunaria.Common.Tracking;
using Lunaria.Common;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager(GameData assets, GuidManager ids, Random? random = null) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Wanted");

    private readonly TrackedSortedDictionary<uint, uint> __tracked_finishes = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, uint> _finishes { get; }
    private readonly Random _random = random ?? new();
    [Untracked] private readonly Dictionary<uint, string?> _missingEntryData = [];

    /// <summary>Set by <see cref="Over"/> so the client's follow-up CS_WANTED_LEAVE still succeeds.</summary>
    [Untracked]
    private bool _settledRun;

    [Untracked]
    public Func<uint, bool> IsConditionMet { get; set; } = id => id == 0;

    private RunState? __tracked_run = default!;
    [Tracked]
    private partial RunState? _run { get; set; }

    private bool __tracked_suspended;
    [Tracked]
    private partial bool _suspended { get; set; }

    public IReadOnlyDictionary<uint, uint> Finishes => _finishes;

    public bool IsRunning => _run is not null;

    /// <summary>The run was left with "End for now" and waits outside its map for Continue or the settlement.</summary>
    public bool Suspended => _run is not null && _suspended;

    public void Suspend(bool suspended) => _suspended = suspended && _run is not null;

    public uint CurrentEntryId => _run?.EntryId ?? 0;

    public uint CurrentStep => _run?.Step ?? 0;

    public uint CurrentEventId => _run?.Current.EventId ?? 0;
    public bool MatchesRun(uint wantedId) => _run is { } run && run.EntryId == wantedId;

    /// <summary>Client 1.0.1 leaves the entry out of the requests that only make sense inside the run.</summary>
    public bool AddressesRun(uint wantedId) => _run is not null && (wantedId == 0 || MatchesRun(wantedId));

    /// <summary>The hotel map default lies outside every room, so a run enters at the room of its current event.</summary>
    public TaskSpawnPoint? Arrival(ulong mapId) =>
        _run is { } run && assets.Wanted.Poster(assets.Wanted.Entry(run.EntryId)!.WantedPosterId)!.MapId == mapId
            ? assets.Wanted.RoomEntrance(mapId, run.Current.EventId) : null;

    public uint ReviveCount => _run?.ReviveCount ?? 0;

    public IReadOnlyList<WantedAdventure> Adventures => _run?.Adventures ?? [];

    public void Load(IEnumerable<(uint EntryId, uint Count)> finishes, WantedRunSnapshot? run = null, IEnumerable<uint>? obtainedGems = null)
    {
        ObtainedGems.Clear();
        ObtainedGems.UnionWith(obtainedGems ?? []);
        _gemResults.Clear();
        _offeredAward = 0;
        _finishes.Clear();

        foreach (var (entryId, count) in finishes)
        {
            if (assets.Wanted.Entry(entryId) is not null)
                _finishes[entryId] = count;
        }
        _run = null;
        _suspended = false;
        _settledRun = false;

        if (run is not null)
            AdoptRun(run);
        _suspended = run?.Suspended == true && _run is not null;
        AcceptLoadedState();
    }

    public WantedRunSnapshot? CaptureRun() =>
        _run is not { } run ?
            null :
            new WantedRunSnapshot(
                run.EntryId,
                run.RouteId,
                run.MaxStep,
                run.Step,
                new WantedStepSnapshot(
                    run.Current.Status, run.Current.ProcessId, run.Current.EventId,
                    run.Current.EventDone, run.Current.Awards) { Recovered = run.Current.Recovered },
                run.History.ToList(),
                run.Blesses.ToList(),
                run.Bionics.ToList(),
                run.Relics.ToList(),
                run.CoinsTotal,
                run.ReviveCount,
                run.ResetPoint,
                run.Adventures.ToList(),
                run.Shops.Values.ToArray(), run.Uid, run.NextEvents.ToArray(), run.RedeemedSteps.Order().ToArray(), _suspended,
                run.Gems, run.UnlimitedNum, run.CoinsCurrent, run.Effects, run.Rewards) {
                ClearedAdventureBattlefield = run.ClearedAdventureBattlefield
            };

    private void AdoptRun(WantedRunSnapshot snapshot)
    {
        if (assets.Wanted.Entry(snapshot.EntryId) is not { } entry || assets.Wanted.MaxStep(snapshot.RouteId) == 0)
            throw new InvalidDataException($"Unknown saved Wanted entry or route for {snapshot.EntryId}.");

        var maxStep = assets.Wanted.MaxStep(snapshot.RouteId);
        var step = snapshot.Step;
        var process = assets.Wanted.StepsOf(snapshot.RouteId, step).FirstOrDefault(p => p.Id == snapshot.Current.ProcessId);
        var currentEvent = assets.Wanted.Event(snapshot.Current.EventId);

        if (snapshot.Uid == 0 || step == 0 || step > maxStep || process is null || currentEvent is null
            || !process.Pool.Any(pool => assets.WantedEventPools.Contains(pool, currentEvent.Id)))
            throw new InvalidDataException($"Invalid saved Wanted step for {snapshot.EntryId}.");

        var current = new WantedStepState(step, snapshot.Current.Status, snapshot.Current.ProcessId, snapshot.Current.EventId,
            snapshot.Current.EventDone, snapshot.Current.Awards) { Recovered = snapshot.Current.Recovered };

        var blesses = snapshot.Blesses.Where(id => assets.Wanted.Bless(id) is not null).ToList();
        var relics = snapshot.Relics.Where(id => assets.Wanted.Relic(id) is not null).ToList();

        var bionics = snapshot.Bionics
            .Where(bionics => assets.Wanted.Creature(bionics.EntryId) is not null)
            .Take((int)assets.Wanted.CreatureMaxCount)
            .ToList();

        _run = new RunState(
            snapshot.EntryId,
            snapshot.RouteId,
            maxStep,
            step,
            current,
            snapshot.History.ToList(),
            blesses,
            bionics,
            relics,
            snapshot.CoinsTotal,
            snapshot.ReviveCount,
            snapshot.ResetPoint,
            snapshot.Adventures.ToList());
        _run.Uid = snapshot.Uid;
        _run.Gems = snapshot.Gems ?? new WantedGemRun();
        _run.Effects = snapshot.Effects ?? new();
        _run.Rewards = snapshot.Rewards ?? new();
        _run.UnlimitedNum = snapshot.UnlimitedNum;
        _run.CoinsCurrent = snapshot.CoinsCurrent;
        _run.ClearedAdventureBattlefield = snapshot.ClearedAdventureBattlefield;

        if (snapshot.CoinsCurrent > snapshot.CoinsTotal || snapshot.CoinsCurrent > assets.Items.HoldLimit(CurrencyId))
            throw new InvalidDataException($"Invalid saved Wanted currency for {snapshot.EntryId}.");

        RestoreShops(_run, snapshot.Shops);

        if (_run.Gems.Inventory.Any(pair => assets.WantedGems.Get(pair.Key) is not { } gem
                                            || pair.Value == 0 || pair.Value > gem.GemLevelMax))
            throw new InvalidDataException($"Invalid saved Wanted Catalysts for {snapshot.EntryId}.");

        _run.NextEvents.AddRange(snapshot.NextEvents);
        ids.Adopt(snapshot.Uid);
        foreach (var bionic in _run.Bionics) ids.Adopt(bionic.UniqId);
        foreach (var award in _run.Current.Awards) ids.Adopt(award.Uid);
        _run.RedeemedSteps.UnionWith(snapshot.RedeemedSteps ?? []);
    }

    public bool IsEventComplete(uint eventId) => _run is { } run
                                                 && (run.Current.EventId == eventId ?
                                                     run.Current.EventDone :
                                                     run.History.Contains(eventId));

    public SCWantedOutsideData ToOutsideData(uint groupId)
    {
        // The client forgets the selected rewards when its screen reloads and reads them again here.
        var reply = new SCWantedOutsideData {
            ChooseDrops = { Progress.ChooseDrops.Select(ToSelection) },
            Switches = { DescribeSwitches() }
        };

        foreach (var posterId in assets.Wanted.AllPosters)
        {
            if (groupId != 0 && assets.Wanted.Poster(posterId)!.Group != groupId) continue;

            reply.WantedTypes.Add(DescribePoster(posterId));
        }

        return reply;
    }

    /// <summary>
    /// The Case Simulation screen keeps the run it was opened with and offers Continue or End for it until this notice
    /// replaces it. Send it whenever a run closes while that screen can be open.
    /// </summary>
    public SCWantedOutsideDataNtf? OutsideUpdate(uint entryId) => assets.Wanted.Entry(entryId) is not { } entry ?
        null :
        new SCWantedOutsideDataNtf {
            Data = DescribePoster(entry.WantedPosterId),
            ChooseDrops = {
                Progress.ChooseDrops.Where(row => assets.Wanted.Entry(row.Entry)?.WantedPosterId == entry.WantedPosterId).Select(ToSelection)
            }
        };

    private CmdWantedTypeData DescribePoster(uint posterId)
    {
        var typeData = new CmdWantedTypeData { TypeId = posterId };

        if (_run is { } run && assets.Wanted.Entry(run.EntryId)!.WantedPosterId == posterId)
        {
            typeData.CurrentId = run.EntryId;
            typeData.CurrentStep = run.Step;
        }

        foreach (var entry in assets.Wanted.EntriesOf(posterId))
        {
            typeData.WantedList.Add(new CmdOneWantedBrief {
                Id = entry.Id,
                FinishCount = _finishes.GetValueOrDefault(entry.Id)
            });
        }
        return typeData;
    }

    public int CheckEnter(uint entryId)
    {
        if (assets.Wanted.Entry(entryId) is not { } entry)
        {
            Log.Flag("wanted enter refused, entry {EntryId} does not exist", entryId);
            return (int)EnmTextCode.EnmTextWantedNotInWanted;
        }

        if (_run is not null)
        {
            Log.Flag("wanted enter refused, a run on entry {EntryId} is already active", _run.EntryId);
            return (int)EnmTextCode.EnmTextWantedIsInWanted;
        }

        if (MissingEntryData(entryId) is { } missing)
        {
            Log.Flag("wanted entry {EntryId} unavailable: {MissingData}", entryId, missing);
            return (int)EnmTextCode.EnmTextWrongParam;
        }

        if (!MeetsEntryConditions(entry))
            return (int)EnmTextCode.EnmTextWantedNpcNotUnlock;

        if (!HasClearedPreviousDifficulty(entry))
        {
            Log.Flag("wanted enter refused, entry {EntryId} difficulty {Difficulty} needs the lower difficulty cleared first",
                entryId, entry.Difficulty);
            return (int)EnmTextCode.EnmTextWantedAdventureNotExists;
        }

        return 0;
    }

    public bool IsEntryUnlocked(uint id) => assets.Wanted.Entry(id) is { } entry
        && MeetsEntryConditions(entry) && HasClearedPreviousDifficulty(entry)
        && MissingEntryData(id) is null;

    private string? MissingEntryData(uint id)
    {
        if (!_missingEntryData.TryGetValue(id, out var missing))
            _missingEntryData[id] = missing = assets.Wanted.MissingRunData(id, assets.WantedEventPools);
        return missing;
    }

    private bool MeetsEntryConditions(PWantedPosterEntryTable entry) =>
        IsConditionMet(entry.UnlockCondition) && IsConditionMet(assets.Wanted.Poster(entry.WantedPosterId)!.UnlockCondition);

    private bool HasClearedPreviousDifficulty(PWantedPosterEntryTable entry) => entry.Difficulty <= 1
        || PreviousDifficultyEntry(entry) is { } previous && _finishes.GetValueOrDefault(previous.Id) > 0;

    public void Enter(uint entryId, IReadOnlyList<uint> characters)
    {
        _gemResults.Clear();
        _offeredAward = 0;
        var entry = assets.Wanted.Entry(entryId)!;
        var route = _finishes.GetValueOrDefault(entryId) == 0 ? entry.FristRouteId : entry.NormalRouteId;
        var maxStep = assets.Wanted.MaxStep(route);

        _settledRun = false;
        _suspended = false;

        _run = new RunState(
            entryId, route, maxStep, step: 1, BuildStep(entry, route, step: 1), [],
            [], [], [], coinsTotal: 0, reviveCount: 0, resetPoint: null, []);
        _run.Uid = ids.Next();
        _run.Gems = new WantedGemRun { Characters = characters.ToArray() };
        _run.Effects = new WantedEffectRun { Nodes = MembershipNodes(entry.WantedPosterId).ToArray() };
        TriggerEffects(WantedEffectTrigger.Acquire, _run.Effects.Nodes.SelectMany(id => assets.WantedProgress.Node(id)!.NodeEffects));
        Log.State("wanted run started on entry {EntryId} route {RouteId} with {MaxStep} steps", entryId, route, maxStep);
    }

    public SCWantedInsideData? ToInsideData()
    {
        if (_run is not { } run)
            return null;

        var reply = new SCWantedInsideData {
            Result = 0,
            StepData = ToStepData(run.Current),
            ResetPoint = run.ResetPoint?.Id ?? 0,
            WantedId = run.EntryId,
            MaxStep = run.MaxStep,
            RouterId = run.RouteId,
            ReviveCount = run.ReviveCount,
            GemAutoEquipOff = run.Gems.AutoEquipOff
        };

        reply.EventHistory.AddRange(run.History);
        reply.UniqId = run.Uid;
        reply.NpcList.AddRange(Npcs());
        return reply;
    }

    public SCWantedStepNtf? ToStepNotification() =>
        _run is { } run ? new SCWantedStepNtf { StepData = ToStepData(run.Current) } : null;

    public (bool Completed, SCWantedStepNtf? Notification, IReadOnlyList<ItemGrant> StepDrop) OnBattleEnded(
        bool success,
        CSLeaveBattle? report = null
    )
    {
        if (_run is not { } run || !success || run.Current.EventDone)
            return (false, null, []);

        var @event = assets.Wanted.Event(run.Current.EventId);

        if (@event is null)
            return (false, null, []);

        if (@event.WantedEventType == (uint)WantedEventType.Adventure)
        {
            if (report is not null && MatchesBattle(report.BattleFieldId))
                run.ClearedAdventureBattlefield = report.BattleFieldId;
            return (false, null, []);
        }

        if (!IsBattleType(@event.WantedEventType))
            return (false, null, []);

        if (report is null)
            return CompleteEvent(run);

        if (BattleNpc(report.BattleFieldId) is not { } npc)
            return (false, null, []);

        var defeatedEnemies = (uint)(report.BattleEndInfo?.Monsters.Count ?? 0);
        var tiers = assets.WantedBattleAwards.EarnedTiers(npc, report.HurtCount, defeatedEnemies);

        if (tiers is not null)
            Log.Stage("wanted battle {BattlefieldId} reached {TierCount} tiers with {HurtCount} hits taken and {DefeatedEnemies} kills",
                report.BattleFieldId, tiers.Count, report.HurtCount, defeatedEnemies);

        return CompleteEvent(run, defeatedEnemies, tiers);
    }

    public (int Result, bool Completed, SCWantedStepNtf? Notification, IReadOnlyList<ItemGrant> StepDrop) OnAdventureResolved(
        uint adventureId,
        uint contentId,
        uint dialogId
    )
    {
        if (_run is not { } run)
        {
            Log.Stage("wanted adventure {AdventureId} update refused, no active run", adventureId);
            return ((int)EnmTextCode.EnmTextWantedNotInWanted, false, null, []);
        }

        if (run.Current.EventDone)
        {
            Log.Stage("wanted adventure {AdventureId} update refused, event {EventId} already completed", adventureId, run.Current.EventId);
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);
        }

        var @event = assets.Wanted.Event(run.Current.EventId);

        if (@event is null || @event.WantedEventType != (uint)WantedEventType.Adventure)
        {
            Log.Stage("wanted adventure {AdventureId} update refused, current event {EventId} is not an adventure", adventureId,
                run.Current.EventId);
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);
        }

        if (assets.Wanted.Adventure(adventureId) is not { } adventure
            || !assets.Wanted.TryAdvanceAdventure(adventureId, contentId, dialogId, out var next))
        {
            Log.Stage("wanted adventure update refused for adventure {AdventureId} content {ContentId} dialog {DialogId}, no valid transition",
                adventureId, contentId, dialogId);
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);
        }

        if (!HasNpc(WantedNpcType.Adventure, adventureId))
        {
            Log.Stage("wanted adventure {AdventureId} is not offered by the current event {EventId}", adventureId, run.Current.EventId);
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);
        }

        var option = assets.Wanted.AdventureContent(contentId)?.Type == WantedAdventureContentType.Choice
            ? assets.Wanted.AdventureOption(dialogId)
            : null;
        var previous = run.Adventures.LastOrDefault(a => a.AdventureId == adventureId);
        if (previous?.ContentId == contentId && previous.DialogId == dialogId)
        {
            if (option is { FailNextContentId: > 0 }) return (0, false, null, []);

            Log.Stage("wanted adventure {AdventureId} replay refused for content {ContentId} dialog {DialogId}", adventureId, contentId,
                dialogId);
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);
        }

        var expected = ExpectedAdventureContent(adventure, previous);
        if (contentId != expected)
        {
            Log.Stage("wanted adventure {AdventureId} content {ContentId} refused, expected content {ExpectedContentId}", adventureId,
                contentId, expected);
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);
        }

        if (option is not null && assets.Wanted.AdventureBattlefield(dialogId) is > 0 and var field
            && run.ClearedAdventureBattlefield != field)
            return ((int)EnmTextCode.EnmTextWrongParam, false, null, []);

        var optionResult = WantedAdventureOptionResult.Success;
        if (option is { FailNextContentId: > 0 } && _random.Next(100) < assets.Policy.Wanted.AdventureFailureChancePercent)
        {
            optionResult = WantedAdventureOptionResult.Failure;
            next = option.FailNextContentId;
        }

        if (optionResult == WantedAdventureOptionResult.Success && option is not null)
        {
            var awards = option.OptionEffect.Where(assets.Policy.Wanted.AdventureEffectAwards.ContainsKey)
                .Select(effect => assets.Policy.Wanted.AdventureEffectAwards[effect]).ToArray();
            if (awards.Length > 0)
                run.Rewards = run.Rewards with { AdventureAwards = run.Rewards.AdventureAwards.Concat(awards).ToArray() };
        }

        run.ClearedAdventureBattlefield = 0;
        run.Adventures.RemoveAll(a => a.AdventureId == adventureId);
        run.Adventures.Add(new WantedAdventure(adventureId, contentId, dialogId, (int)optionResult));

        Log.Stage("wanted adventure {AdventureId} accepted content {ContentId} dialog {DialogId}, next content {NextContentId}", adventureId,
            contentId, dialogId, next);
        if (next != 0) return (0, false, null, []);

        var (completed, notification, grants) = CompleteEvent(run);
        return (0, completed, notification, grants);
    }

    public (int Result, bool Finished, SCWantedStepNtf? Notification) ChooseAward(
        uint wantedId,
        uint stepAwardId,
        ulong stepAwardUid,
        uint award,
        ulong replacedBionicsUniqId
    )
    {
        if (_run is not { } run || !AddressesRun(wantedId))
            return ((int)EnmTextCode.EnmTextWantedNotInWanted, false, null);

        // Client 1.0.1 names the award group only: take the pending group with that ID that offers the option.
        var offered = run.Current.Awards.FirstOrDefault(a => a.AwardId == stepAwardId
                                                             && (stepAwardUid == 0 ? !a.Chosen && a.Options.Contains(award) : a.Uid == stepAwardUid));

        if (!run.Current.EventDone || offered is null || offered.Chosen || !offered.Options.Contains(award))
        {
            Log.Stage("wanted award selection refused for entry {EntryId} step {Step}, award group {StepAwardId}, option {AwardId}",
                run.EntryId, run.Step, stepAwardId, award);
            return ((int)EnmTextCode.EnmTextWantedStepWrongAward, false, null);
        }

        var code = offered.Type == (uint)EWantedAwardType.AddGemSelect ?
            ApplyGemChoice(run, offered, award) :
            ApplyAward(run, offered.Type, award, replacedBionicsUniqId);

        if (code != 0)
            return (code, false, null);

        var awards = run.Current.Awards.Select(a => a.Uid == offered.Uid ? a with { Chosen = true } : a).ToList();
        var finished = awards.All(a => a.Chosen);

        run.Current = run.Current with {
            Awards = awards,
            Status = EnmWantedStepStatus.EnmWssFinished
        };
        FlushEffectAwards();
        finished = run.Current.Awards.All(award => award.Chosen);

        Log.Stage("wanted award group {StepAwardId} option {AwardId} applied to entry {EntryId}, all choices finished {Finished}", stepAwardId,
            award, run.EntryId, finished);

        // The step is announced once every choice is made. Until then the next choice is offered on its own (TakeAwardOffer).
        return (0, finished, finished ? ToStepNotification() : null);
    }

    public int ReviveCharacters(uint count)
    {
        if (_run is not { } run || Suspended)
            return (int)EnmTextCode.EnmTextWantedNotInWanted;

        if (assets.Wanted.ReviveCost(run.ReviveCount, count) is not { } cost)
            return (int)EnmTextCode.EnmTextWantedReviveAllFailed;

        var result = SpendCoins(cost);
        if (result != 0) return result;

        run.ReviveCount += count;
        Log.State("wanted revive {Count} committed on entry {EntryId}", run.ReviveCount, run.EntryId);

        return 0;
    }

    /// <summary>A room restores the team once.</summary>
    public int UseRecovery()
    {
        if (_run is not { } run || Suspended)
            return (int)EnmTextCode.EnmTextWantedNotInWanted;

        if (assets.Wanted.Event(run.Current.EventId)?.StepStartAdd.Any(IsRecovery) != true)
            return (int)EnmTextCode.EnmTextWantedRecoverNotExists;

        if (run.Current.Recovered)
            return (int)EnmTextCode.EnmTextWantedRecoverFinished;

        run.Current = run.Current with { Recovered = true };
        return 0;
    }

    private bool IsRecovery(uint npcId) => assets.Wanted.Npc(npcId)?.NpcType == (uint)WantedNpcType.RecoverHp;

    /// <summary>The current event's active battle NPCs, or its adventure options, determine the allowed battlefields.</summary>
    public bool MatchesBattle(uint battlefieldId)
    {
        if (_run is not { } run || run.Current.EventDone || battlefieldId == 0 || assets.Wanted.Event(run.Current.EventId) is not { } row)
            return false;

        if (row.WantedEventType == (uint)WantedEventType.Adventure)
            return ActiveNpcs().Any(npc => npc.NpcType == (uint)WantedNpcType.Adventure && OffersBattle(run, npc.Params, battlefieldId));

        return IsBattleType(row.WantedEventType) && BattleNpc(battlefieldId) is not null;
    }

    private IEnumerable<PWantedPosterNPC> ActiveNpcs() => Npcs().Select(npc => assets.Wanted.Npc(npc.Id)).OfType<PWantedPosterNPC>();

    private PWantedPosterNPC? BattleNpc(uint battlefieldId) => battlefieldId == 0 ? null
        : ActiveNpcs().FirstOrDefault(npc => IsBattleNpc(npc) && npc.Params == battlefieldId);

    private static bool IsBattleNpc(PWantedPosterNPC npc) => npc.NpcType is (uint)WantedNpcType.NormalBattle
        or (uint)WantedNpcType.EndlessBattle
        or (uint)WantedNpcType.ZombieBattle
        or (uint)WantedNpcType.UninjuredBattle;

    /// <summary>The client fights the battle of an option first and only sends the option once it is won.</summary>
    private bool OffersBattle(RunState run, uint adventureId, uint battlefieldId)
    {
        if (assets.Wanted.Adventure(adventureId) is not { } adventure) return false;

        var previous = run.Adventures.LastOrDefault(a => a.AdventureId == adventureId);
        var contentId = ExpectedAdventureContent(adventure, previous);
        return assets.Wanted.AdventureContent(contentId) is { Type: WantedAdventureContentType.Choice } content
            && content.DialogId.Any(optionId => assets.Wanted.AdventureBattlefield(optionId) == battlefieldId);
    }

    private uint ExpectedAdventureContent(PWPAdventureTable adventure, WantedAdventure? previous)
    {
        if (previous is null) return adventure.ContentHeadId;
        return assets.Wanted.TryAdvanceAdventure(adventure.Id, previous.ContentId, previous.DialogId, out var next, previous.OptionResult)
            ? next
            : 0;
    }

    public void SetResetPoint(uint id, (int X, int Y, int Z) position)
    {
        if (_run is null)
            return;

        _run.ResetPoint = (id, position.X, position.Y, position.Z);
    }

    public CmdWantedResource ToResource()
    {
        var resource = new CmdWantedResource();

        if (_run is not { } run)
            return resource;

        resource.BlessIds.AddRange(run.Blesses);
        resource.CoinsCurrent = run.CoinsCurrent;
        resource.CoinsTotal = run.CoinsTotal;
        resource.RelicsIds.AddRange(run.Relics);
        resource.Gems.AddRange(Gems);
        resource.EffectIds.AddRange(ActiveEffectIds);

        resource.Bionics.AddRange(run.Bionics.Select(bionics => new CmdBionics {
            BionicsId = bionics.EntryId,
            UniqId = bionics.UniqId
        }));

        var bonds = new SortedDictionary<uint, uint>();

        foreach (var blessId in run.Blesses)
        {
            var bless = assets.Wanted.Bless(blessId);

            if (bless is null)
                continue;

            foreach (var requirement in bless.Bond)
            {
                var parts = requirement.Split(separator: '=', count: 2);

                if (parts.Length == 2
                    && uint.TryParse(parts[0], out var bondId)
                    && uint.TryParse(parts[1], out var points))
                    bonds[bondId] = bonds.GetValueOrDefault(bondId) + points;
            }
        }

        foreach (var (bondId, point) in bonds)
        {
            resource.Bonds.Add(new CmdBond { Id = bondId, Point = point });
        }

        return resource;
    }

    /// <summary>Wanted creature levels depend on the entry, and use P_WPCreatureFightAttrTable.</summary>
    public IReadOnlyList<PBCharacterAttribData> BionicsAttribData(IReadOnlyList<ulong> requested)
    {
        if (_run is not { } run)
            return [];

        return run.Bionics
            .Where(bionics => requested.Count == 0 || requested.Contains(bionics.UniqId))
            .Select(bionics => {
                var data = new PBCharacterAttribData { InstId = bionics.UniqId };

                if (assets.Wanted.Creature(bionics.EntryId) is { } creature)
                {
                    // The client reads wire values times 0.0001 (OutsideAttributeData attr_common_ratio): flat stats
                    // are sent times 10000, permyriad rates as they are.
                    foreach (var group in assets.WantedCreatures.Attributes(creature.SilverCreatureId, creature.Quality, run.EntryId)
                                 .GroupBy(attribute => attribute.AttrId))
                    {
                        var unit = assets.Inside.IsPermyriad(group.Key) ? 1 : 10_000;
                        data.AttribData.Add(AttributeTotals.Sum(group, unit).ToProto(group.Key));
                    }
                }
                return data;
            })
            .ToList();
    }

    public int GiveUpBionics(ulong uniqId)
    {
        if (_run is not { } run)
            return (int)EnmTextCode.EnmTextWantedNotInWanted;

        var bionics = run.Bionics.FirstOrDefault(b => b.UniqId == uniqId);

        if (bionics is null)
            return (int)EnmTextCode.EnmTextWantedBionicsReplaceIdNotExist;

        run.Bionics.Remove(bionics);

        return 0;
    }

    public (int Result, SCWantedOver Settlement, IReadOnlyList<ItemGrant> Grants) Over()
    {
        if (_run is not { } run)
            return ((int)EnmTextCode.EnmTextWantedNotInWanted, new SCWantedOver(), []);

        var victory = MainRouteCleared(run);
        var first = victory && _finishes.GetValueOrDefault(run.EntryId) == 0;

        var grants = first ? assets.Wanted.FirstClearRewards(run.EntryId) : [];

        if (victory)
        {
            _finishes[run.EntryId] = _finishes.GetValueOrDefault(run.EntryId) + 1;
        }

        var settlement = new SCWantedOver {
            Result = 0,
            WantedId = run.EntryId,
            FinishStep = FinishedStep(run),
            Victory = victory,
            FinishCount = _finishes.GetValueOrDefault(run.EntryId),
            Resource = ToResource(),
            MaxStep = run.MaxStep,
            BattlePassId = run.Rewards.PassId,
            BattlePassAddScore = run.Rewards.Experience,
            TalentPoint = run.Rewards.TalentPoints,
            RouterId = run.RouteId,
            UnlimitedNum = run.Current.EventDone ? run.UnlimitedNum : 0
        };
        settlement.AwardFirst.AddRange(first ? GrantsToCmdItems(grants) : []);

        _run = null;
        _suspended = false;
        _settledRun = true;

        Log.State("wanted run on entry {EntryId} settled at step {Step} of {MaxStep}, victory {Victory}, finish count {FinishCount}",
            run.EntryId, run.Step, run.MaxStep, victory, _finishes.GetValueOrDefault(run.EntryId));

        return (0, settlement, grants);
    }

    public int Leave()
    {
        if (_run is null)
        {
            // CS_WANTED_LEAVE follows CS_WANTED_OVER after the run is gone.
            // Return success so the client can leave the wanted map.
            return _settledRun ? 0 : (int)EnmTextCode.EnmTextWantedNotInWanted;
        }

        Log.State("wanted run on entry {EntryId} abandoned at step {Step} of {MaxStep}", _run.EntryId, _run.Step, _run.MaxStep);
        _run = null;
        _suspended = false;
        _settledRun = false;

        return 0;
    }

    private static IEnumerable<CmdItem> GrantsToCmdItems(IReadOnlyList<ItemGrant> grants) =>
        grants.Select(grant => new CmdItem { ItemId = grant.ItemId, ItemNum = grant.Count });

    private CmdWantedStep ToStepData(WantedStepState step)
    {
        var data = new CmdWantedStep {
            Step = step.Step,
            Status = step.Status,
            EventId = step.EventId,
            UnlimitedNum = _run?.UnlimitedNum ?? 0
        };

        data.AwardList.AddRange(step.Awards.Where(a => !a.Chosen).Select(ToAwardData));
        return data;
    }

    private CmdWantedStepAward ToAwardData(WantedStepAward award)
    {
        var data = new CmdWantedStepAward {
            Id = award.AwardId,
            Uid = award.Uid,
            Type = award.Type,
            Finish = award.Chosen,
            RefreshMax = RefreshMax(award.Type),
            // Refreshes left: the client hides the button at 0.
            RefreshNum = RefreshMax(award.Type) - Math.Min(award.RefreshNum, RefreshMax(award.Type)),
            RefreshCurrency = assets.Policy.Wanted.AwardRefreshCost
        };

        if (award.Type == (uint)EWantedAwardType.AddGemSelect)
            foreach (var gem in award.Gems)
            {
                data.AwardId.Add(gem.Id);
                data.AwardId.Add(gem.Boosted ? 1UL : 0UL);
                data.AwardId.Add(gem.FinalLevel);
            }
        else
            data.AwardId.AddRange(award.Options.Select(option => (ulong)option));

        return data;
    }
}
