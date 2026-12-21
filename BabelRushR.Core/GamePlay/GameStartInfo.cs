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

public sealed record GameStartInfo(
    RegKey ID,
    RegKey PlayerEntity,
    RegKey InitialLevel,
    ImmutableList<GameStartInfo.CardEntry>? StartingDeck = null
)
{
    public ImmutableList<CardEntry> StartingDeck { get; init; } = StartingDeck ?? [];

    public IEntity CreatePlayerEntity() => EntityType.Registry[PlayerEntity].CreateEntity();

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

    public ILevelDefinition GetInitialLevel() => LevelDefinition.Registry[InitialLevel];

    // 使用 class record 而非 record struct，让 Tomlyn 省略 count 时走默认参数 Count = 1。
    public sealed record CardEntry(RegKey Card, int Count = 1);
}