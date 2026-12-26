using System.Collections.Immutable;

using BabelRushR.Core.Entity;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Battle;

public sealed class EnemyEncounterTriggerObject(
    ImmutableArray<IEntity> enemies,
    double range = EnemyEncounterTriggerObject.DefaultRange,
    ImmutableArray<ILootTable> lootTables = default
) : PlayerTriggerObject(range)
{
    public const double DefaultRange = 48.0;
    public const double DefaultOffset = -480.0;

    private bool _shouldBeRemoved;

    public ImmutableArray<IEntity> Enemies { get; } = enemies.IsDefault ? [] : enemies;

    public ImmutableArray<ILootTable> LootTables { get; } = lootTables.IsDefault ? [] : lootTables;

    public override bool ShouldBeRemoved => _shouldBeRemoved;

    protected override void Triggered(IEntity pc)
    {
        if (_shouldBeRemoved) return;
        _shouldBeRemoved = true;

        if (Scene?.GamePlay is not { } gamePlay) return;
        if (gamePlay.Battle.TryJoinBattle(Enemies.Where(e => e.IsAlive && e.Scene == Scene), BattleSide.Enemy)
            && LootTables.Length > 0)
        {
            gamePlay.Battle.AddLootTables(LootTables);
        }
    }
}
