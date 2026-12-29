using Lunaria.Common.Tracking;
using Lunaria.Common;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private sealed partial class RunState(
        uint entryId,
        uint routeId,
        uint maxStep,
        uint step,
        WantedStepState current,
        List<uint> history,
        List<uint> blesses,
        List<WantedBionics> bionics,
        List<uint> relics,
        uint coinsTotal,
        uint reviveCount,
        (uint Id, int X, int Y, int Z)? resetPoint,
        List<WantedAdventure> adventures
    ) : TrackedObject
    {
        private WantedRunRewards __trackedRewards = new();
        [Tracked]
        public partial WantedRunRewards Rewards { get; set; }
        private WantedEffectRun __trackedEffects = new();
        [Tracked]
        public partial WantedEffectRun Effects { get; set; }
        private WantedGemRun __trackedGems = new();
        [Tracked]
        public partial WantedGemRun Gems { get; set; }
        private uint __trackedUnlimitedNum;
        [Tracked]
        public partial uint UnlimitedNum { get; set; }
        public uint EntryId { get; } = entryId;
        public uint RouteId { get; } = routeId;
        public uint MaxStep { get; } = maxStep;
        private uint __trackedStep = step;
        [Tracked]
        public partial uint Step { get; set; }
        private uint __trackedClearedAdventureBattlefield;
        [Tracked]
        public partial uint ClearedAdventureBattlefield { get; set; }
        private WantedStepState __trackedCurrent = current;
        [Tracked]
        public partial WantedStepState Current { get; set; }
        private ulong __trackedUid;
        [Tracked]
        public partial ulong Uid { get; set; }
        private readonly TrackedList<uint> __trackedNextEvents = [];
        [Tracked]
        public partial TrackedList<uint> NextEvents { get; }
        private readonly TrackedList<uint> __trackedHistory = new(history);
        [Tracked]
        public partial TrackedList<uint> History { get; }
        private readonly TrackedList<uint> __trackedBlesses = new(blesses);
        [Tracked]
        public partial TrackedList<uint> Blesses { get; }
        private readonly TrackedList<WantedBionics> __trackedBionics = new(bionics);
        [Tracked]
        public partial TrackedList<WantedBionics> Bionics { get; }
        private readonly TrackedSet<uint> __trackedRedeemedSteps = [];
        [Tracked]
        public partial TrackedSet<uint> RedeemedSteps { get; }
        private readonly TrackedList<uint> __trackedRelics = new(relics);
        [Tracked]
        public partial TrackedList<uint> Relics { get; }
        private uint __trackedCoinsTotal = coinsTotal;
        [Tracked]
        public partial uint CoinsTotal { get; set; }
        private uint __trackedCoinsCurrent;
        [Tracked]
        public partial uint CoinsCurrent { get; set; }
        private uint __trackedReviveCount = reviveCount;
        [Tracked]
        public partial uint ReviveCount { get; set; }
        private (uint Id, int X, int Y, int Z)? __trackedResetPoint = resetPoint;
        [Tracked]
        public partial (uint Id, int X, int Y, int Z)? ResetPoint { get; set; }
        private readonly TrackedList<WantedAdventure> __trackedAdventures = new(adventures);
        [Tracked]
        public partial TrackedList<WantedAdventure> Adventures { get; }
        private readonly TrackedSortedDictionary<uint, WantedShopState> __trackedShops = [];
        [Tracked]
        public partial TrackedSortedDictionary<uint, WantedShopState> Shops { get; }
    }
}
