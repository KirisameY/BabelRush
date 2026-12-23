using System.Collections.Immutable;

using BabelRushR.Core.Entity;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Battle;

public sealed class EnemyEncounterTriggerObject(
    ImmutableArray<IEntity> enemies,
    double range = EnemyEncounterTriggerObject.DefaultRange,
    ImmutableArray<RegKey> lootTableIds = default
) : PlayerTriggerObject(range)
{
    public const double DefaultRange = 48.0;
    public const double DefaultOffset = -480.0;

    private bool _shouldBeRemoved;

    public ImmutableArray<IEntity> Enemies { get; } = enemies.IsDefault ? [] : enemies;

    public ImmutableArray<RegKey> LootTableIds { get; } = lootTableIds.IsDefault ? [] : lootTableIds;

    public override bool ShouldBeRemoved => _shouldBeRemoved;

    protected override void Triggered(IEntity pc)
    {
        if (_shouldBeRemoved) return;
        _shouldBeRemoved = true;

        if (Scene?.GamePlay is not { } gamePlay) return;
        if (gamePlay.Battle.TryJoinBattle(Enemies.Where(e => e.IsAlive && e.Scene == Scene), BattleSide.Enemy)
            && LootTableIds.Length > 0)
        {
            gamePlay.Battle.AddLootTables(LootTableIds.Select(static id => LootTable.Registry[id]));
        }
    }
}
