using System.Collections.Immutable;

using BabelRushR.Core.Entity;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Battle;

public sealed class EnemyEncounterTriggerObject(
    ImmutableArray<IEntity> enemies,
    double range = EnemyEncounterTriggerObject.DefaultRange
) : PlayerTriggerObject(range)
{
    public const double DefaultRange = 5.0;
    public const double DefaultOffset = 0.0;

    private bool _shouldBeRemoved;

    public ImmutableArray<IEntity> Enemies { get; } = enemies.IsDefault ? [] : enemies;

    public override bool ShouldBeRemoved => _shouldBeRemoved;

    protected override void Triggered(IEntity pc)
    {
        if (_shouldBeRemoved) return;
        _shouldBeRemoved = true;

        if (Scene?.GamePlay is not { } gamePlay) return;
        gamePlay.Battle.TryJoinBattle(Enemies.Where(e => e.IsAlive && e.Scene == Scene), BattleSide.Enemy);
    }
}
