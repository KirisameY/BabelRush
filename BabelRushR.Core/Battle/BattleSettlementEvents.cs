using System.Collections.Immutable;

using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;

namespace BabelRushR.Core.Battle;

public abstract record BattleSettlementEvent : GamePlayEvent;

public sealed record BattleSettlementStartedEvent(ImmutableArray<IReward> Rewards) : BattleSettlementEvent;

public sealed record BattleSettlementCompletedEvent : BattleSettlementEvent;
