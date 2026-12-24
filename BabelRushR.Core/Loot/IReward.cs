using System.Collections.Immutable;

using BabelRushR.Core.Card;

namespace BabelRushR.Core.Loot;

public interface IReward;

public sealed record CardChoiceReward(ImmutableArray<ICard> Choices, int PickCount = 1) : IReward;
