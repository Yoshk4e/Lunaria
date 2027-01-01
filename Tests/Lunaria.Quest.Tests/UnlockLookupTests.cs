using System.Globalization;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class UnlockLookupTests(QuestGameplayFixture fixture)
{
    private const GlobalEventSub TaskEvent = GlobalEventSub.Task;
    private const GlobalEventSub OtherEvent = GlobalEventSub.AddItemType;
    private const uint FeatureSystem = 42;
    private const uint FirstFeature = 10;
    private const uint SecondFeature = 20;

    private static Dictionary<string, T> Empty<T>() => new();

    private static UnlockAssets Catalog(params EventRequirement[] rules) => new(
        Empty<PUnlockConditionTable>(), Empty<PUnlockFeatureTable>(), Empty<CSystemIDTable>(), [], [], rules);

    [Fact]
    public void ArgumentsMatchWholeNormalizedValues()
    {
        var repeated = new EventRequirement(TaskEvent, 1, [" 1.00 ", "1e0", "2"]);
        var exact = new EventRequirement(TaskEvent, 2, ["1"]);
        var assets = Catalog(repeated, new(TaskEvent, 3, ["1,2"]), exact, new(TaskEvent, 4, ["1.5"]), new(OtherEvent, 5, ["1"]));

        Assert.Equal([repeated, exact], assets.ArgEvents(TaskEvent, 1));
        Assert.Equal([repeated], assets.ArgEvents(TaskEvent, 2));
        Assert.Empty(assets.ArgEvents(TaskEvent, 15));
    }

    [Theory]
    [InlineData("18446744073709551615.0", ulong.MaxValue)]
    [InlineData("1e3", 1000UL)]
    [InlineData("-0.0", 0UL)]
    public void ArgumentsKeepUnsignedNumericRange(string argument, ulong value)
    {
        var rule = new EventRequirement(TaskEvent, 1, [argument]);

        Assert.Same(rule, Assert.Single(Catalog(rule).ArgEvents(TaskEvent, value)));
    }

    [Fact]
    public void CountRulesOnlyUseEmptyOrSingleZeroArgs()
    {
        var empty = new EventRequirement(TaskEvent, 1, []);
        var zero = new EventRequirement(TaskEvent, 2, [" 0e1 "]);
        var repeated = new EventRequirement(TaskEvent, 3, ["0", "-0.0"]);
        var assets = Catalog(empty, zero, repeated, new(TaskEvent, 4, ["0,0"]), new(OtherEvent, 5, []));

        Assert.Equal([empty, zero], assets.CountEvents(TaskEvent));
        Assert.Equal([zero, repeated], assets.ArgEvents(TaskEvent, 0));
    }

    [Fact]
    public void TypeIndexKeepsOrderAndFirstRule()
    {
        var first = new EventRequirement(TaskEvent, 3, ["1"]);
        var last = new EventRequirement(TaskEvent, 4, ["2"]);
        var assets = Catalog(first, new(OtherEvent, 1, []), new(TaskEvent, 99, ["1.0"]), last);

        Assert.Equal([first, last], assets.EventsOfSubType(TaskEvent));
        Assert.True(assets.HasCounter(TaskEvent, ["1e0"]));
        Assert.Same(first, Assert.Single(assets.ArgEvents(TaskEvent, 1)));
    }

    [Fact]
    public void EventRowsKeepPrecedenceOverOtherSources()
    {
        var assets = new UnlockAssets(
            Empty<PUnlockConditionTable>(),
            new Dictionary<string, PUnlockFeatureTable> {
                ["feature"] = new() { Id = FirstFeature, SubType1 = TaskEvent, NeedCount1 = 8, Args1 = ["1.0"] }
            },
            Empty<CSystemIDTable>(),
            [new GlobalEventFinishRow { Id = 1, SubType = TaskEvent, NeedCount = 7, Args = ["01"] }],
            [], [new(TaskEvent, 9, ["1e0"])]);

        Assert.Equal(7UL, Assert.Single(assets.EventsOfSubType(TaskEvent)).Count);
        Assert.Equal(7UL, Assert.Single(assets.ArgEvents(TaskEvent, 1)).Count);
    }

    [Fact]
    public void SystemChecksReadCurrentFeatureProgress()
    {
        var assets = new UnlockAssets(
            Empty<PUnlockConditionTable>(),
            new Dictionary<string, PUnlockFeatureTable> {
                ["first"] = new() { Id = FirstFeature, ClientSystemType = FeatureSystem },
                ["second"] = new() { Id = SecondFeature, ClientSystemType = FeatureSystem }
            },
            new Dictionary<string, CSystemIDTable> {
                ["default"] = new() { SystemFunctionType = FeatureSystem, DefaultUnlock = 1 }
            }, [], [], []);
        var finished = new HashSet<uint>();

        Assert.False(assets.IsUnlocked(FeatureSystem, finished.Contains));
        finished.Add(FirstFeature);
        Assert.False(assets.IsUnlocked(FeatureSystem, finished.Contains));
        finished.Add(SecondFeature);
        Assert.True(assets.IsUnlocked(FeatureSystem, finished.Contains));
        finished.Remove(FirstFeature);
        Assert.False(assets.IsUnlocked(FeatureSystem, finished.Contains));
    }

    [Fact]
    public void SystemsWithoutFeaturesKeepTheirDefaults()
    {
        const uint openSystem = 1, closedSystem = 2;
        var assets = new UnlockAssets(
            Empty<PUnlockConditionTable>(), Empty<PUnlockFeatureTable>(),
            new Dictionary<string, CSystemIDTable> {
                ["open"] = new() { SystemFunctionType = openSystem, DefaultUnlock = 1 },
                ["closed"] = new() { SystemFunctionType = closedSystem, DefaultUnlock = 0 },
                ["later duplicate"] = new() { SystemFunctionType = closedSystem, DefaultUnlock = 1 }
            }, [], [], []);

        Assert.True(assets.IsUnlocked(openSystem, _ => throw new InvalidOperationException()));
        Assert.False(assets.IsUnlocked(closedSystem, _ => true));
        Assert.False(assets.IsUnlocked(uint.MaxValue, _ => true));
    }

    [Fact]
    public void RuleListsAreCachedAndReadOnly()
    {
        var assets = Catalog(new(TaskEvent, 1, ["1"]), new(TaskEvent, 2, []));
        var typed = assets.EventsOfSubType(TaskEvent);
        var argument = assets.ArgEvents(TaskEvent, 1);
        var count = assets.CountEvents(TaskEvent);

        Assert.Same(typed, assets.EventsOfSubType(TaskEvent));
        Assert.Same(argument, assets.ArgEvents(TaskEvent, 1));
        Assert.Same(count, assets.CountEvents(TaskEvent));
        Assert.Throws<NotSupportedException>(() => ((IList<EventRequirement>)typed).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EventRequirement>)argument).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EventRequirement>)count).Clear());
    }

    [Fact]
    public void MissingRuleGroupsRemainEmpty()
    {
        var assets = Catalog(new EventRequirement(TaskEvent, 1, ["1"]));

        Assert.Empty(assets.EventsOfSubType(OtherEvent));
        Assert.Empty(assets.ArgEvents(OtherEvent, 1));
        Assert.Empty(assets.ArgEvents(TaskEvent, ulong.MaxValue));
        Assert.Empty(assets.CountEvents(OtherEvent));
    }

    [Fact]
    public void BundledRulesKeepTheirMatchingSemantics()
    {
        var assets = fixture.Data.Unlocks;
        foreach (var type in Enum.GetValues<GlobalEventSub>())
        {
            var rules = assets.EventsOfSubType(type);
            var counts = rules.Where(rule => rule.Args.Count == 0 || rule.Args.Count == 1 && UnlockAssets.Normalize(rule.Args[0]) == "0");
            Assert.Equal(counts, assets.CountEvents(type));
            var arguments = rules.SelectMany(rule => rule.Args).Select(UnlockAssets.Normalize)
                .Where(value => ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                .Select(value => ulong.Parse(value, CultureInfo.InvariantCulture)).Append(ulong.MaxValue).Distinct();
            foreach (var argument in arguments)
            {
                var expected = rules.Where(rule => rule.Args.Select(UnlockAssets.Normalize)
                    .Contains(argument.ToString(CultureInfo.InvariantCulture)));
                Assert.Equal(expected, assets.ArgEvents(type, argument));
            }
        }
    }
}
