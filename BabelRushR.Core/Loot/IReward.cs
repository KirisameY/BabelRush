using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;

namespace BabelRushR.Core.Loot;

public interface IReward;

public sealed record CardChoiceReward(ImmutableArray<ICardType> Choices, int PickCount = 1) : IReward;
