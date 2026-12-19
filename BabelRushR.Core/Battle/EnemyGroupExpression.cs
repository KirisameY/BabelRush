using System.Collections.Immutable;

using BabelRushR.Core.Entity;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Battle;

public sealed record EnemyGroupExpression(
    ImmutableList<EnemyGroupExpression.Entry>? Enemies = null,
    double TriggerOffset = 0,
    double TriggerRangeOffset = 0
) : ISceneObjectExpression
{
    public ImmutableList<Entry> Enemies { get; } = Enemies ?? [];

    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray]
    public ImmutableList<RegKey> LootTables { get; init; } = [];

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
            EnemyEncounterTriggerObject.DefaultRange + TriggerRangeOffset,
            [.. LootTables]);
        placements.Add(new SceneObjectPlacement(trigger, EnemyEncounterTriggerObject.DefaultOffset + TriggerOffset));
        return placements;
    }

    public readonly record struct Entry(IEntityExpression Entity, double Offset);
}