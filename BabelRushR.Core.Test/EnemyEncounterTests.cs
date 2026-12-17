using System.Collections.Immutable;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Level;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class EnemyEncounterTests
{
    private static CommonGamePlay NewGamePlay(TestEntity pc, ILevel? level = null) =>
        CommonGamePlay.Create(
            (ulong)Random.Shared.NextInt64(),
            pc,
            level: level is null ? null : new TestLevelDefinition(level));

    [Fact]
    public void Trigger_Brings_All_Group_Enemies_Into_Battle_Together_And_Removes_Itself()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 0 };
        var gamePlay = NewGamePlay(pc);
        var enemyA = new TestEntity(maxHP: 5) { Position = 10 };
        var enemyB = new TestEntity(maxHP: 6) { Position = 12 };
        var trigger = new EnemyEncounterTriggerObject([enemyA, enemyB], range: 3) { Position = 9 };

        gamePlay.Scene.AddObject(enemyA);
        gamePlay.Scene.AddObject(enemyB);
        gamePlay.Scene.AddObject(trigger);

        IEntity[]? enemiesAtBattleStart = null;
        var startedCount = 0;
        gamePlay.EventBus.Subscribe<BattleStartedEvent>(_ =>
        {
            startedCount++;
            enemiesAtBattleStart = [.. gamePlay.Battle.Enemies];
        });

        pc.Position = 6;
        gamePlay.Update(0.016);

        Assert.True(gamePlay.Battle.IsInBattle);
        Assert.Equal(1, startedCount);
        Assert.Equal(new IEntity[] { enemyA, enemyB }, enemiesAtBattleStart);
        Assert.Equal(new IEntity[] { enemyA, enemyB }, gamePlay.Battle.Enemies);
        Assert.True(trigger.ShouldBeRemoved);
        Assert.DoesNotContain(trigger, gamePlay.Scene.Objects);

        // 後續即使有其他敵人退場，已消耗的觸發器不應再重複觸發。
        gamePlay.Battle.TryLeaveBattle(enemyA);
        gamePlay.Battle.TryLeaveBattle(enemyB);
        gamePlay.Update(0.016);
        Assert.False(gamePlay.Battle.IsInBattle);
    }

    [Fact]
    public void Trigger_Skips_Enemies_Already_Dead_Or_Removed_From_Scene()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 10 };
        var gamePlay = NewGamePlay(pc);
        var deadSameFrame = new TestEntity(maxHP: 5) { Position = 10 };
        var offScene = new TestEntity(maxHP: 5) { Position = 10 };
        var alive = new TestEntity(maxHP: 5) { Position = 11 };
        var trigger = new EnemyEncounterTriggerObject([deadSameFrame, offScene, alive], range: 2) { Position = 10 };

        gamePlay.Scene.AddObject(deadSameFrame);
        gamePlay.Scene.AddObject(alive);
        gamePlay.Scene.AddObject(trigger);

        deadSameFrame.Health.HP = 0;
        gamePlay.Update(0.016);

        Assert.True(gamePlay.Battle.IsInBattle);
        Assert.Equal(new IEntity[] { alive }, gamePlay.Battle.Enemies);
        Assert.DoesNotContain(trigger, gamePlay.Scene.Objects);
    }

    [Fact]
    public void Trigger_With_No_Eligible_Enemies_Marks_Removed_Without_Starting_Battle()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 10 };
        var gamePlay = NewGamePlay(pc);
        var dead = new TestEntity(maxHP: 5) { Position = 10 };
        var offScene = new TestEntity(maxHP: 5) { Position = 10 };
        var trigger = new EnemyEncounterTriggerObject([dead, offScene], range: 2) { Position = 10 };

        gamePlay.Scene.AddObject(dead);
        gamePlay.Scene.AddObject(trigger);
        dead.Health.HP = 0;

        var startedCount = 0;
        gamePlay.EventBus.Subscribe<BattleStartedEvent>(_ => startedCount++);

        gamePlay.Update(0.016);

        Assert.False(gamePlay.Battle.IsInBattle);
        Assert.Equal(0, startedCount);
        Assert.True(trigger.ShouldBeRemoved);
        Assert.DoesNotContain(trigger, gamePlay.Scene.Objects);
    }

    [Fact]
    public void EnemyGroupExpression_Composes_Offsets_And_Spawns_Independent_Instances()
    {
        var expression = new EnemyGroupExpression(
            [
                new EnemyGroupExpression.Entry(new MultiEntityTestExpression(new TestEntity(maxHP: 4), 1.5, new TestEntity(maxHP: 5), 3.0), 10),
                new EnemyGroupExpression.Entry(new SingleEntityTestExpression(() => new TestEntity(maxHP: 6)), 20),
            ],
            TriggerOffset: 2.5,
            TriggerRangeOffset: 1.5);

        var firstRun = expression.CreateObjects().ToList();
        var secondRun = expression.CreateObjects().ToList();

        Assert.Equal(4, firstRun.Count);
        Assert.Equal(11.5, firstRun[0].Offset);
        Assert.Equal(13.0, firstRun[1].Offset);
        Assert.Equal(20.0, firstRun[2].Offset);

        var trigger = Assert.IsType<EnemyEncounterTriggerObject>(firstRun[3].Object);
        Assert.Equal(EnemyEncounterTriggerObject.DefaultOffset + 2.5, firstRun[3].Offset);
        Assert.Equal(EnemyEncounterTriggerObject.DefaultRange + 1.5, trigger.Range);
        Assert.Equal([firstRun[0].Object, firstRun[1].Object, firstRun[2].Object], trigger.Enemies.Cast<ISceneObject>());

        // 兩次實例化互不共享實體與觸發器。
        Assert.NotSame(firstRun[2].Object, secondRun[2].Object);
        Assert.NotSame(firstRun[3].Object, secondRun[3].Object);
    }

    [Fact]
    public void Empty_EnemyGroupExpression_Creates_No_Objects()
    {
        var expression = new EnemyGroupExpression();

        Assert.Empty(expression.CreateObjects());
    }

    [Fact]
    public void Room_With_EnemyGroupExpression_Places_Objects_And_Starts_Encounter_When_Entered()
    {
        var room = new RecordRoomDefinition(
            RegKey.From("test", "encounter_room"),
            30,
            [
                new RecordRoomDefinition.Content(
                    new EnemyGroupExpression(
                        [
                            new EnemyGroupExpression.Entry(new SingleEntityTestExpression(() => new TestEntity(maxHP: 7)), 12),
                            new EnemyGroupExpression.Entry(new SingleEntityTestExpression(() => new TestEntity(maxHP: 8)), 16),
                        ],
                        TriggerOffset: 10,
                        TriggerRangeOffset: -2),
                    Offset: 5),
            ]);

        var map = new LevelMapBuilder(room, new MapPosition(0.5, 0.5)).Build();
        var pc = new TestEntity(maxHP: 10) { Position = 0 };
        var gamePlay = NewGamePlay(pc, new CommonLevel(map));

        var enemies = gamePlay.Scene.Objects.OfType<TestEntity>().Where(e => e != pc).ToList();
        var trigger = Assert.Single(gamePlay.Scene.Objects.OfType<EnemyEncounterTriggerObject>());
        Assert.Equal(2, enemies.Count);
        Assert.Equal(17, enemies[0].Position);
        Assert.Equal(21, enemies[1].Position);
        Assert.Equal(15 + EnemyEncounterTriggerObject.DefaultOffset, trigger.Position);
        Assert.Equal(EnemyEncounterTriggerObject.DefaultRange - 2, trigger.Range);

        // 走到觸發邊界前不開戰；踏入範圍後整組進戰。
        pc.Position = trigger.Position - trigger.Range - 0.5;
        gamePlay.Update(0.016);
        Assert.False(gamePlay.Battle.IsInBattle);

        pc.Position = trigger.Position - trigger.Range;
        gamePlay.Update(0.016);
        Assert.True(gamePlay.Battle.IsInBattle);
        Assert.Equal(enemies, gamePlay.Battle.Enemies);
        Assert.DoesNotContain(trigger, gamePlay.Scene.Objects);
    }

    private sealed class SingleEntityTestExpression(Func<IEntity> factory) : IEntityExpression
    {
        public IEnumerable<EntityPlacement> CreateEntities() => [new(factory(), 0)];
    }

    private sealed class MultiEntityTestExpression(IEntity first, double firstOffset, IEntity second, double secondOffset) : IEntityExpression
    {
        public IEnumerable<EntityPlacement> CreateEntities() =>
        [
            new(first, firstOffset),
            new(second, secondOffset),
        ];
    }
}
