namespace Lunaria.Game.Resources;

public enum WantedEffectType : uint
{
    ModAttr = 1,
    AddRandomBlessing = 2,
    AddBattleEffect = 3,
    AddCoinBaseCurrent = 4,
    AddCoinBaseRelic = 5,
    AddBondRandPool = 6,
    AddBondRandNow = 7,
    AddBondAllPool = 8,
    AddBondHighest = 9,
    AddBondLowest = 10,
    AddAward = 11,
    AddBondWeight = 12,
    AddOutsideBuff = 13,
    AddCoin = 14,
    AddGemTypeWeight = 15,
    AddCoinPerEnemy = 16
}

public enum WantedAttribute : uint
{
    ShopBuyPriceRate = 1,
    CoinRate = 2,
    CurrentCoinFinishEvent = 3,
    GemBonusRateAdd = 4,
    GemBonusMinLevelAdd = 5,
    GemBonusCountAdd = 6,
    RefreshBlessCount = 7,
    RefreshRelicCount = 8,
    RefreshGemCount = 9,
    RefreshShopCount = 10,
    GemLevelOverwriteCount = 11,
    GemLevelOverwrite = 12
}

public enum WantedEffectTrigger : uint
{
    Acquire = 0,
    BattleStart = 1,
    BattleWin = 2,
    Spend = 4
}
