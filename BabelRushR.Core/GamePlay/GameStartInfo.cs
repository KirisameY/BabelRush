using System.Collections.Immutable;

using BabelRushR.Core.Card;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common;
using BabelRushR.Core.Data;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.Level;

using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.GamePlay;

[DataRegisterInitialize]
public sealed record GameStartInfo(
    RegKey ID,
    RegKey PlayerEntity,
    RegKey InitialLevel,
    ImmutableList<GameStartInfo.CardEntry>? StartingDeck = null
)
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(GameStartInfo));

    public static GameStartInfo Fallback { get; } = new(
        RegKey.From("core", "404"),
        PlaceHolderEntityType.Instance.ID,
        PlaceHolderLevelDefinition.Instance.ID
    );

    public static IEnumerableRegistry<GameStartInfo> Registry { get; } =
        new RegistryBuilder<GameStartInfo>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, nameof(GameStartInfo)))
           .AddRegistrant(RegistryCreateUtils.ListDataRegistrant<GameStartInfo>("/game_start", "game_start", s => s.ID))
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .Build();

    public ImmutableList<CardEntry> StartingDeck { get; init; } = StartingDeck ?? [];

    public IEntity CreatePlayerEntity() =>
        ReferenceEquals(this, Fallback)
            ? PlaceHolderEntityType.Instance.CreateEntity()
            : EntityType.Registry[PlayerEntity].CreateEntity();

    public IEnumerable<ICard> CreateStartingCards()
    {
        foreach (var entry in StartingDeck)
        {
            if (entry.Count <= 0) continue;
            var cardType = CardType.Registry[entry.Card];
            for (var i = 0; i < entry.Count; i++)
                yield return cardType.CreateCard();
        }
    }

    public ILevelDefinition GetInitialLevel() =>
        ReferenceEquals(this, Fallback)
            ? PlaceHolderLevelDefinition.Instance
            : LevelDefinition.Registry[InitialLevel];

    // 使用 class record 而非 record struct，让 Tomlyn 省略 count 时走默认参数 Count = 1。
    public sealed record CardEntry(RegKey Card, int Count = 1);
}
