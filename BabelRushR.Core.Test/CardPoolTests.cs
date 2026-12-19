using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Randomizer.RandomGenerators;
using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class CardPoolTests
{
    public CardPoolTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    private static RegKey Key(string name) => RegKey.From("test", name);

    [Fact]
    public void DelayedRecordCardType_Deserializes_Tags_As_Single_Array_Or_Omitted()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var single = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>("""
            id = "a"
            cost = 1
            tags = "attack"
            """, options));
        Assert.Equal([RegKey.From("pack", "attack")], ((ICardType)single).Tags);

        var multi = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>("""
            id = "b"
            cost = 2
            tags = ["attack", "other:fire"]
            """, options));
        Assert.Equal(
            new HashSet<RegKey> { RegKey.From("pack", "attack"), RegKey.From("other", "fire") },
            ((ICardType)multi).Tags);

        var omitted = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>("""
            id = "c"
            cost = 0
            """, options));
        Assert.Empty(((ICardType)omitted).Tags);
    }

    [Fact]
    public void ExplicitCardPool_Rolls_Weighted_Unique_And_Skips_NonPositive_Weights()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);

        var a = Key("pool_a");
        var b = Key("pool_b");
        var zero = Key("pool_zero");
        RegistryTestAccessor.SetEntry(CardType.Registry, a, new RecordCardType(a, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, b, new RecordCardType(b, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, zero, new RecordCardType(zero, 1, []));
        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);

        var pool = new ExplicitCardPool(
            Key("explicit_pool"),
            [
                new(a, 2.0),
                new(b, 1.0),
                new(zero, 0.0),
            ]);

        var rolled = pool.Roll(new XorShiftStarGenerator(42), 5, unique: true);

        Assert.Equal(2, rolled.Count);
        Assert.Equal(new HashSet<RegKey> { a, b }, rolled.Select(c => c.ID).ToHashSet());

        var repeated = pool.Roll(new XorShiftStarGenerator(42), 10, unique: false);
        Assert.Equal(10, repeated.Count);
        Assert.All(repeated, c => Assert.NotEqual(zero, c.ID));
    }

    [Fact]
    public void FilterCardPool_Filters_By_Include_And_Exclude_Tags_Deterministically()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);

        var attack = Key("tag_attack");
        var skill = Key("tag_skill");
        var banned = Key("tag_banned");

        var c1 = Key("f_c1");
        var c2 = Key("f_c2");
        var c3 = Key("f_c3");
        var c4 = Key("f_c4");

        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, [], [attack]));
        RegistryTestAccessor.SetEntry(CardType.Registry, c2, new RecordCardType(c2, 1, [], [attack, skill]));
        RegistryTestAccessor.SetEntry(CardType.Registry, c3, new RecordCardType(c3, 1, [], [attack, banned]));
        RegistryTestAccessor.SetEntry(CardType.Registry, c4, new RecordCardType(c4, 1, [], [skill]));
        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);

        var pool = new FilterCardPool(Key("filter_pool")) { IncludeTags = [attack], ExcludeTags = [banned] };

        var run1 = pool.Roll(new XorShiftStarGenerator(12345), 3, unique: true).Select(c => c.ID).ToList();
        var run2 = pool.Roll(new XorShiftStarGenerator(12345), 3, unique: true).Select(c => c.ID).ToList();

        Assert.Equal(run1, run2);
        Assert.Equal(new HashSet<RegKey> { c1, c2 }, run1.ToHashSet());
    }

    [Fact]
    public void MergedCardPool_Rolls_Across_SubPools_And_Guards_Cycles()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);

        var a = Key("m_a");
        var b = Key("m_b");
        RegistryTestAccessor.SetEntry(CardType.Registry, a, new RecordCardType(a, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, b, new RecordCardType(b, 1, []));

        var subAKey = Key("sub_a");
        var subBKey = Key("sub_b");
        var mergedKey = Key("merged_root");
        var cycleAKey = Key("cycle_a");
        var cycleBKey = Key("cycle_b");

        var merged = new MergedCardPool(mergedKey, [new(subAKey, 3.0), new(subBKey, 1.0)]);
        var cycleA = new MergedCardPool(cycleAKey, [new(cycleBKey, 1.0)]);
        var cycleB = new MergedCardPool(cycleBKey, [new(cycleAKey, 1.0)]);

        RegistryTestAccessor.SetEntry(CardPool.Registry, subAKey, new ExplicitCardPool(subAKey, [new(a)]));
        RegistryTestAccessor.SetEntry(CardPool.Registry, subBKey, new ExplicitCardPool(subBKey, [new(b)]));
        RegistryTestAccessor.SetEntry(CardPool.Registry, mergedKey, merged);
        RegistryTestAccessor.SetEntry(CardPool.Registry, cycleAKey, cycleA);
        RegistryTestAccessor.SetEntry(CardPool.Registry, cycleBKey, cycleB);

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);

        var rolled = merged.Roll(new XorShiftStarGenerator(99), 5, unique: true);
        Assert.Equal(2, rolled.Count);
        Assert.Equal(new HashSet<RegKey> { a, b }, rolled.Select(c => c.ID).ToHashSet());

        Assert.Empty(cycleA.Roll(new XorShiftStarGenerator(99), 3, unique: true));
    }

    [Fact]
    public void Pack_Loader_Registers_CardPools_And_Placeholder_Fallback_Returns_Empty()
    {
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(
            new PackSpec("pool-pack-e2e")
               .WithFile("/data/card_pools/pools.toml", """
                                                        [[card_pool]]
                                                        "$type" = "explicit"
                                                        id = "starter"

                                                        [[card_pool.cards]]
                                                        card = "strike"
                                                        weight = 2.0

                                                        [[card_pool.cards]]
                                                        card = "defense"

                                                        [[card_pool]]
                                                        "$type" = "filter"
                                                        id = "attacks"
                                                        include_tags = "attack"
                                                        exclude_tags = ["cursed", "special"]

                                                        [[card_pool]]
                                                        "$type" = "merged"
                                                        id = "mixed"

                                                        [[card_pool.pools]]
                                                        pool = "starter"
                                                        weight = 1.0

                                                        [[card_pool.pools]]
                                                        pool = "attacks"
                                                        """));

        env.Load();

        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);

        var starter = Assert.IsType<ExplicitCardPool>(CardPool.Registry[RegKey.From("pool-pack-e2e", "starter")]);
        Assert.Equal(2.0, starter.Cards[0].Weight);
        Assert.Equal(1.0, starter.Cards[1].Weight);

        var attacks = Assert.IsType<FilterCardPool>(CardPool.Registry[RegKey.From("pool-pack-e2e", "attacks")]);
        Assert.Equal([RegKey.From("pool-pack-e2e", "attack")], attacks.IncludeTags);
        Assert.Equal([RegKey.From("pool-pack-e2e", "cursed"), RegKey.From("pool-pack-e2e", "special")], attacks.ExcludeTags);

        var mixed = Assert.IsType<MergedCardPool>(CardPool.Registry[RegKey.From("pool-pack-e2e", "mixed")]);
        Assert.Equal(2, mixed.Pools.Count);
        Assert.Equal(1.0, mixed.Pools[1].Weight);

        Assert.Same(PlaceHolderCardPool.Instance, CardPool.Fallback);
        Assert.Empty(PlaceHolderCardPool.Instance.Roll(new XorShiftStarGenerator(1), 3));
    }
}
