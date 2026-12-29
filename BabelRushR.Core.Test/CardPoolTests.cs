using System.Collections.Immutable;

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
    public void DelayedRecordCardType_Deserializes_Tags_As_ImmutableHashSet()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        // 有意为之，不再有single了
        // var single = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>("""
        //     id = "a"
        //     cost = 1
        //     tags = "attack"
        //     """, options));
        // Assert.IsType<ImmutableHashSet<RegKey>>(single.Tags);
        // Assert.Equal([RegKey.From("pack", "attack")], single.Tags);

        var multi = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>("""
            id = "b"
            cost = 2
            tags = ["attack", "other:fire", "attack"]
            """, options));
        Assert.Equal(
            new HashSet<RegKey> { RegKey.From("pack", "attack"), RegKey.From("other", "fire") },
            multi.Tags);

        var omitted = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>("""
            id = "c"
            cost = 0
            """, options));
        Assert.Empty(omitted.Tags);
    }

    [Fact]
    public void BakedCardPool_Create_Filters_Invalid_Aggregates_Duplicates_And_Computes_PrefixSums()
    {
        var a = new RecordCardType(Key("bp_a"), 1, []);
        var b = new RecordCardType(Key("bp_b"), 1, []);
        var zero = new RecordCardType(Key("bp_zero"), 1, []);

        var baked = BakedCardPool.Create([
            (a, 2.0),
            (zero, 0.0),
            (b, 3.0),
            (a, 1.5),
            (zero, -1.0),
            (zero, double.NaN),
        ]);

        Assert.Equal(2, baked.Entries.Length);
        Assert.Same(a, baked.Entries[0].Card);
        Assert.Equal(3.5, baked.Entries[0].Weight, 10);
        Assert.Equal(3.5, baked.Entries[0].CumulativeWeight, 10);
        Assert.Same(b, baked.Entries[1].Card);
        Assert.Equal(3.0, baked.Entries[1].Weight, 10);
        Assert.Equal(6.5, baked.Entries[1].CumulativeWeight, 10);
        Assert.Equal(6.5, baked.TotalWeight, 10);
        Assert.Null(BakedCardPool.Empty.RollOne(new XorShiftStarGenerator(1)));
    }

    [Fact]
    public void ExplicitCardPool_Rolls_Weighted_Unique_And_Repeated()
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
        var baked = pool.GetBaked();

        var rolled = baked.Roll(new XorShiftStarGenerator(42), 5, unique: true);
        Assert.Equal(2, rolled.Count);
        Assert.Equal(new HashSet<RegKey> { a, b }, rolled.Select(c => c.ID).ToHashSet());

        var repeated = baked.Roll(new XorShiftStarGenerator(42), 10, unique: false);
        Assert.Equal(10, repeated.Count);
        Assert.All(repeated, c => Assert.NotEqual(zero, c.ID));
    }

    [Fact]
    public void BakedCardPool_RollUnique_Uses_Sparse_Bit_Deterministically_And_Respects_Weights()
    {
        var items = new List<(ICardType Card, double Weight)>(50);
        for (var i = 0; i < 50; i++)
        {
            // 前 5 张高权重，验证不放回加权抽样结果显著偏向高权重项。
            var weight = i < 5 ? 100.0 : 1.0;
            items.Add((new RecordCardType(Key($"bit_{i:D2}"), 1, []), weight));
        }

        var baked = BakedCardPool.Create(items);

        var run1 = baked.Roll(new XorShiftStarGenerator(2026), 20, unique: true).Select(c => c.ID).ToList();
        var run2 = baked.Roll(new XorShiftStarGenerator(2026), 20, unique: true).Select(c => c.ID).ToList();

        Assert.Equal(20, run1.Count);
        Assert.Equal(20, run1.Distinct().Count());
        Assert.Equal(run1, run2);

        // 连续多次调用同一 BakedCardPool 不应泄漏复用的 scratch 状态。
        var highWeightKeys = items.Take(5).Select(x => x.Card.ID).ToHashSet();
        var highHits = 0;
        var rng = new XorShiftStarGenerator(7);
        for (var trial = 0; trial < 200; trial++)
        {
            var draw = baked.Roll(rng, 5, unique: true);
            Assert.Equal(5, draw.Count);
            Assert.Equal(5, draw.Select(c => c.ID).Distinct().Count());
            highHits += draw.Count(c => highWeightKeys.Contains(c.ID));
        }

        Assert.True(highHits > 800, $"Expected strong bias toward high-weight items, got {highHits}/1000.");

        var exactAll = baked.Roll(new XorShiftStarGenerator(99), 50, unique: true);
        Assert.Equal(50, exactAll.Count);
        Assert.Equal(50, exactAll.Select(c => c.ID).Distinct().Count());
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

        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, [], Tags: [attack]));
        RegistryTestAccessor.SetEntry(CardType.Registry, c2, new RecordCardType(c2, 1, [], Tags: [attack, skill]));
        RegistryTestAccessor.SetEntry(CardType.Registry, c3, new RecordCardType(c3, 1, [], Tags: [attack, banned]));
        RegistryTestAccessor.SetEntry(CardType.Registry, c4, new RecordCardType(c4, 1, [], Tags: [skill]));
        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);

        var pool = new FilterCardPool(Key("filter_pool")) { IncludeTags = [attack], ExcludeTags = [banned] };
        var baked = pool.GetBaked();

        var run1 = baked.Roll(new XorShiftStarGenerator(12345), 3, unique: true).Select(c => c.ID).ToList();
        var run2 = baked.Roll(new XorShiftStarGenerator(12345), 3, unique: true).Select(c => c.ID).ToList();

        Assert.Equal(run1, run2);
        Assert.Equal(new HashSet<RegKey> { c1, c2 }, run1.ToHashSet());
    }

    [Fact]
    public void MergedCardPool_Scales_SubPools_Aggregates_Overlaps_And_Throws_On_Cycles()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);

        var a = Key("m_a");
        var b = Key("m_b");
        var c = Key("m_c");
        RegistryTestAccessor.SetEntry(CardType.Registry, a, new RecordCardType(a, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, b, new RecordCardType(b, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, c, new RecordCardType(c, 1, []));

        var subAKey = Key("sub_a");
        var subBKey = Key("sub_b");
        var mergedKey = Key("merged_root");
        var cycleAKey = Key("cycle_a");
        var cycleBKey = Key("cycle_b");

        // subA 总权重 10（a:5, b:5），在 merged 中权重 2 -> a:1, b:1
        // subB 总权重 1（b:1, c:3 -> 4），在 merged 中权重 4 -> b:1, c:3
        // 合并后总权重应为 6（a:1, b:2, c:3）。
        var merged = new MergedCardPool(mergedKey, [new(subAKey, 2.0), new(subBKey, 4.0)]);
        var cycleA = new MergedCardPool(cycleAKey, [new(cycleBKey, 1.0)]);
        var cycleB = new MergedCardPool(cycleBKey, [new(cycleAKey, 1.0)]);

        RegistryTestAccessor.SetEntry(CardPool.Registry, subAKey, new ExplicitCardPool(subAKey, [new(a, 5.0), new(b, 5.0)]));
        RegistryTestAccessor.SetEntry(CardPool.Registry, subBKey, new ExplicitCardPool(subBKey, [new(b, 1.0), new(c, 3.0)]));
        RegistryTestAccessor.SetEntry(CardPool.Registry, mergedKey, merged);
        RegistryTestAccessor.SetEntry(CardPool.Registry, cycleAKey, cycleA);
        RegistryTestAccessor.SetEntry(CardPool.Registry, cycleBKey, cycleB);

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);

        var baked = merged.GetBaked();
        Assert.Equal(6.0, baked.TotalWeight, 10);
        Assert.Equal(3, baked.Entries.Length);
        Assert.Equal(1.0, baked.Entries.Single(e => e.Card.ID == a).Weight, 10);
        Assert.Equal(2.0, baked.Entries.Single(e => e.Card.ID == b).Weight, 10);
        Assert.Equal(3.0, baked.Entries.Single(e => e.Card.ID == c).Weight, 10);

        Assert.Throws<InvalidOperationException>(() => cycleA.GetBaked());
        // 抛异常后守卫必须复位，再次调用应同样抛异常而非死锁或误判。
        Assert.Throws<InvalidOperationException>(() => cycleA.GetBaked());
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
                                                        "$type" = "core:explicit"
                                                        id = "starter"

                                                        [[card_pool.cards]]
                                                        card = "strike"
                                                        weight = 2.0

                                                        [[card_pool.cards]]
                                                        card = "defense"

                                                        [[card_pool]]
                                                        "$type" = "core:filter"
                                                        id = "attacks"
                                                        include_tags = "attack"
                                                        exclude_tags = ["cursed", "special"]

                                                        [[card_pool]]
                                                        "$type" = "core:merged"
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
        Assert.Equal(new HashSet<RegKey> { RegKey.From("pool-pack-e2e", "attack") }, attacks.IncludeTags);
        Assert.Equal(
            new HashSet<RegKey> { RegKey.From("pool-pack-e2e", "cursed"), RegKey.From("pool-pack-e2e", "special") },
            attacks.ExcludeTags);

        var mixed = Assert.IsType<MergedCardPool>(CardPool.Registry[RegKey.From("pool-pack-e2e", "mixed")]);
        Assert.Equal(2, mixed.Pools.Count);
        Assert.Equal(1.0, mixed.Pools[1].Weight);

        Assert.Same(PlaceHolderCardPool.Instance, CardPool.Fallback);
        Assert.Same(BakedCardPool.Empty, PlaceHolderCardPool.Instance.GetBaked());
    }

    [Fact]
    public void CardPool_GetBaked_Caches_Per_Instance_And_Rebakes_After_With_Copy()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);

        var tagA = Key("cache_tag_a");
        var tagB = Key("cache_tag_b");
        var cardA = Key("cache_card_a");
        var cardB = Key("cache_card_b");
        RegistryTestAccessor.SetEntry(CardType.Registry, cardA, new RecordCardType(cardA, 1, [], Tags: [tagA]));
        RegistryTestAccessor.SetEntry(CardType.Registry, cardB, new RecordCardType(cardB, 1, [], Tags: [tagB]));

        var explicitPool = new ExplicitCardPool(Key("cache_explicit"), [new(cardA)]);
        var filterPool = new FilterCardPool(Key("cache_filter")) { IncludeTags = [tagA] };
        var subAKey = Key("cache_sub_a");
        var subBKey = Key("cache_sub_b");
        RegistryTestAccessor.SetEntry(CardPool.Registry, subAKey, new ExplicitCardPool(subAKey, [new(cardA)]));
        RegistryTestAccessor.SetEntry(CardPool.Registry, subBKey, new ExplicitCardPool(subBKey, [new(cardB)]));
        var mergedPool = new MergedCardPool(Key("cache_merged"), [new(subAKey)]);

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);

        var exp1 = explicitPool.GetBaked();
        Assert.Same(exp1, explicitPool.GetBaked());
        var expCopy = explicitPool with { Cards = [new(cardB)] };
        var expCopyBaked = expCopy.GetBaked();
        Assert.NotSame(exp1, expCopyBaked);
        Assert.Equal(cardB, Assert.Single(expCopyBaked.Entries).Card.ID);

        var flt1 = filterPool.GetBaked();
        Assert.Same(flt1, filterPool.GetBaked());
        var fltCopy = filterPool with { IncludeTags = [tagB] };
        var fltCopyBaked = fltCopy.GetBaked();
        Assert.NotSame(flt1, fltCopyBaked);
        Assert.Equal(cardB, Assert.Single(fltCopyBaked.Entries).Card.ID);

        var mrg1 = mergedPool.GetBaked();
        Assert.Same(mrg1, mergedPool.GetBaked());
        var mrgCopy = mergedPool with { Pools = [new(subBKey)] };
        var mrgCopyBaked = mrgCopy.GetBaked();
        Assert.NotSame(mrg1, mrgCopyBaked);
        Assert.Equal(cardB, Assert.Single(mrgCopyBaked.Entries).Card.ID);
    }
}
