using System.Collections.Concurrent;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Level;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class GameStartInfoTests
{
    private static readonly ConcurrentDictionary<ulong, List<string>> ObservedInitialEvents = [];
    private static long _nextSeed = 10_000;

    public GameStartInfoTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    private static ulong NextSeed() => (ulong)Interlocked.Increment(ref _nextSeed);

    [Fact]
    public void Placeholder_GameStartInfo_Is_Shared_And_Valid()
    {
        var info = PlaceHolderGameStartInfo.Instance;

        Assert.Same(info, PlaceHolderGameStartInfo.Instance);
        Assert.Equal(RegKey.From("core", "404"), info.ID);
        Assert.Same(PlaceHolderLevelDefinition.Instance, info.GetInitialLevel());
        Assert.Empty(info.CreateStartingCards());
        Assert.NotNull(info.CreatePlayerEntity());
        Assert.Same(info, GameStartInfo.Fallback);
    }

    [Fact]
    public void RecordGameStartInfo_Deserializes_From_Toml_With_Defaults_And_Namespace()
    {
        const string toml = """
                            id = "knight"
                            player_entity = "hero"
                            initial_level = "other:floor_1"

                            [[starting_deck]]
                            card = "strike"
                            count = 3

                            [[starting_deck]]
                            card = "other:defend"
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack");
        var info = Assert.IsType<RecordGameStartInfo>(TomlSerializer.Deserialize<IGameStartInfo>(toml, options));

        Assert.Equal(RegKey.From("pack", "knight"), info.ID);
        Assert.Equal(RegKey.From("pack", "hero"), info.PlayerEntity);
        Assert.Equal(RegKey.From("other", "floor_1"), info.InitialLevel);
        Assert.Collection(info.StartingDeck,
            e =>
            {
                Assert.Equal(RegKey.From("pack", "strike"), e.Card);
                Assert.Equal(3, e.Count);
            },
            e =>
            {
                Assert.Equal(RegKey.From("other", "defend"), e.Card);
                Assert.Equal(1, e.Count);
            });
    }

    [Fact]
    public void RecordGameStartInfo_Allows_Omitting_StartingDeck()
    {
        const string toml = """
                            id = "minimal"
                            player_entity = "hero"
                            initial_level = "floor_1"
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack");
        var info = Assert.IsType<RecordGameStartInfo>(TomlSerializer.Deserialize<IGameStartInfo>(toml, options));

        Assert.Empty(info.StartingDeck);
        Assert.Empty(info.CreateStartingCards());
    }

    [Fact]
    public void Pack_Loader_Registers_GameStartInfo_From_GameStart_Directory()
    {
        using var _ = RegistryTestAccessor.IsolateEntries(GameStartInfo.Registry);
        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(
            new PackSpec("start-pack-e2e")
               .WithFile("/data/game_start/starts.toml", """
                                                         [[game_start]]
                                                         id = "demo"
                                                         player_entity = "hero"
                                                         initial_level = "floor_1"

                                                         [[game_start.starting_deck]]
                                                         card = "strike"
                                                         count = 2
                                                         """));

        env.Load();

        using var _freeze = RegistryTestAccessor.FreezeTemporarily(GameStartInfo.Registry);
        var loaded = Assert.IsType<RecordGameStartInfo>(GameStartInfo.Registry[RegKey.From("start-pack-e2e", "demo")]);
        Assert.Equal(RegKey.From("start-pack-e2e", "hero"), loaded.PlayerEntity);
        Assert.Equal(RegKey.From("start-pack-e2e", "floor_1"), loaded.InitialLevel);
        Assert.Single(loaded.StartingDeck);
    }

    [Fact]
    public void Create_With_GameStartInfo_Preserves_Deck_Order_And_Registers_Logic_First()
    {
        using var _entity = RegistryTestAccessor.IsolateEntries(EntityType.Registry);
        using var _level = RegistryTestAccessor.IsolateEntries(LevelDefinition.Registry);
        using var _card = RegistryTestAccessor.IsolateEntries(CardType.Registry);

        var heroKey = RegKey.From("test", "start_hero");
        var levelKey = RegKey.From("test", "start_level");
        var cardAKey = RegKey.From("test", "card_a");
        var cardBKey = RegKey.From("test", "card_b");
        var cardCKey = RegKey.From("test", "card_c");

        RegistryTestAccessor.SetEntry(EntityType.Registry, heroKey, new RecordEntityType(heroKey, MaxHP: 25));
        RegistryTestAccessor.SetEntry(LevelDefinition.Registry, levelKey, new TestLevelDefinition(new CommonLevel()));
        RegistryTestAccessor.SetEntry(CardType.Registry, cardAKey, new RecordCardType(cardAKey, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, cardBKey, new RecordCardType(cardBKey, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, cardCKey, new RecordCardType(cardCKey, 1, []));

        using var _freezeEntity = RegistryTestAccessor.FreezeTemporarily(EntityType.Registry);
        using var _freezeLevel = RegistryTestAccessor.FreezeTemporarily(LevelDefinition.Registry);
        using var _freezeCard = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);

        var startInfo = new RecordGameStartInfo(
            RegKey.From("test", "run"),
            heroKey,
            levelKey,
            [
                new(cardAKey, 2),
                new(cardBKey, 2),
                new(cardCKey, 2),
            ]);

        var seed = NextSeed();
        ObservedInitialEvents[seed] = [];
        try
        {
            using var gamePlay = CommonGamePlay.Create(seed, startInfo);

            Assert.Equal(25, gamePlay.PlayerState.PCEntity.Health.MaxHP.Value);
            Assert.Same(gamePlay.PlayerState.PCEntity, Assert.Single(gamePlay.Scene.Objects));
            Assert.Same(gamePlay.PlayerState.PCEntity, Assert.Single(gamePlay.Battle.Allies));

            // 保持配置顺序、不洗牌：前 4 张进手牌，后 2 张留在抽牌堆。
            Assert.Equal(
                [cardAKey, cardAKey, cardBKey, cardBKey],
                gamePlay.PlayerState.CardDeck.HandPile.Select(c => c.DisplayKey));
            Assert.Equal(
                [cardCKey, cardCKey],
                gamePlay.PlayerState.CardDeck.DrawPile.Select(c => c.DisplayKey));

            var observed = ObservedInitialEvents[seed];
            Assert.Contains("scene_added", observed);
            Assert.Contains("battle_joined", observed);
            Assert.Equal(6, observed.Count(e => e == "card_added"));
        }
        finally
        {
            ObservedInitialEvents.TryRemove(seed, out _);
        }
    }

    [GamePlayAttachedLogic]
    private sealed class InitialEventObserver : IGamePlayAttachedLogic
    {
        public static IDisposable? Register(IGamePlay gamePlay)
        {
            if (!ObservedInitialEvents.TryGetValue(gamePlay.Randoms.Seed, out var log)) return null;

            gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(_ => log.Add("scene_added"));
            gamePlay.EventBus.Subscribe<BattleUnitJoinedEvent>(_ => log.Add("battle_joined"));
            gamePlay.EventBus.Subscribe<CardDeckAddedCardEvent>(_ => log.Add("card_added"));
            return null;
        }
    }
}
