using System.Collections.Immutable;

using BabelRushR.Core.Entity;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Battle;

public sealed record EnemyGroupExpression(
    ImmutableList<EnemyGroupExpression.Entry>? Enemies = null,
    double TriggerOffset = 0,
    double TriggerRangeOffset = 0
) : ISceneObjectExpression
{
    public ImmutableList<Entry> Enemies { get; } = Enemies ?? [];

    public IEnumerable<SceneObjectPlacement> CreateObjects()
    {
        List<IEntity> spawned = [];
        List<SceneObjectPlacement> placements = [];

        foreach (var entry in Enemies)
        {
            foreach (var placement in entry.Entity.CreateEntities())
            {
                spawned.Add(placement.Entity);
                placements.Add(new SceneObjectPlacement(placement.Entity, entry.Offset + placement.Offset));
            }
        }

        if (spawned.Count == 0) return [];

        var trigger = new EnemyEncounterTriggerObject(
            [.. spawned],
            EnemyEncounterTriggerObject.DefaultRange + TriggerRangeOffset);
        placements.Add(new SceneObjectPlacement(trigger, EnemyEncounterTriggerObject.DefaultOffset + TriggerOffset));
        return placements;
    }

    public readonly record struct Entry(IEntityExpression Entity, double Offset);
}
