using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Test;

public class SceneTests
{
    /// <summary>
    ///     造一个已经挂到 <see cref="CommonGamePlay"/> 上的场景。
    ///     场景自身不再持有事件总线，事件一律经由宿主发布。
    /// </summary>
    private static (CommonScene Scene, IGamePlay GamePlay) NewAttachedScene()
    {
        var scene = new CommonScene();
        var gamePlay = TestGamePlay.Assemble(scene: scene);
        return (scene, gamePlay);
    }

    [Fact]
    public void AddEntity_Adds_And_Publishes_Immediately()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var added = new List<IEntity>();
        gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(e => added.Add((IEntity)e.Object));

        var entity = new TestEntity(maxHP: 5);

        Assert.True(scene.AddObject(entity));

        Assert.Contains(entity, scene.Objects);
        Assert.Equal(new IEntity[] { entity }, added);
    }

    [Fact]
    public void AddEntity_Rejects_A_Duplicate_Without_Publishing_Again()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var added = new List<IEntity>();
        gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(e => added.Add((IEntity)e.Object));

        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);

        Assert.False(scene.AddObject(entity));
        Assert.Single(scene.Objects);
        Assert.Single(added);
    }

    [Fact]
    public void Added_Event_Is_Published_Only_After_The_Entity_Is_In_The_Scene()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var presentWhenNotified = false;
        gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(e => presentWhenNotified = scene.Objects.Contains(e.Object));

        scene.AddObject(new TestEntity(maxHP: 5));

        Assert.True(presentWhenNotified);
    }

    [Fact]
    public void RemoveEntity_Publishes_And_Returns_False_When_Entity_Is_Absent()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var removed = new List<IEntity>();
        gamePlay.EventBus.Subscribe<SceneObjectRemovedFromSceneEvent>(e => removed.Add((IEntity)e.Object));

        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);

        Assert.True(scene.RemoveObject(entity));
        Assert.Equal(new IEntity[] { entity }, removed);

        Assert.False(scene.RemoveObject(entity));
        Assert.Single(removed);
    }

    [Fact]
    public void Dead_Entity_Is_Swept_At_End_Of_Frame()
    {
        var (scene, _) = NewAttachedScene();
        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);

        entity.Health.HP = 0;
        scene.Update(0.016);

        Assert.DoesNotContain(entity, scene.Objects);
        Assert.Equal(0, entity.UpdateCount);
    }

    [Fact]
    public void A_Scene_Without_A_GamePlay_Publishes_Nothing()
    {
        // 场景不再自持总线：没有宿主时增删只是静默生效，不该抛异常。
        var scene = new CommonScene();
        var entity = new TestEntity(maxHP: 5);

        Assert.Null(scene.GamePlay);
        Assert.True(scene.AddObject(entity));
        Assert.True(scene.RemoveObject(entity));
    }

    [Fact]
    public void A_Scene_Without_A_GamePlay_Still_Sweeps_Dead_Entities()
    {
        // 清扫只依赖实体自身状态，与有没有事件总线无关。
        var scene = new CommonScene();
        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);

        entity.Health.HP = 0;
        scene.Update(0.016);

        Assert.DoesNotContain(entity, scene.Objects);
    }

    [Fact]
    public void SceneObjectEvent_Receives_Events_Through_Base_Class_Dispatch()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var sceneObjectEvents = new List<SceneObjectEvent>();
        gamePlay.EventBus.Subscribe<SceneObjectEvent>(sceneObjectEvents.Add);

        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);
        scene.RemoveObject(entity);

        Assert.Collection(sceneObjectEvents,
            e => Assert.IsType<SceneObjectAddedToSceneEvent>(e),
            e => Assert.IsType<SceneObjectRemovedFromSceneEvent>(e));
    }

    [Fact]
    public void SceneObject_Events_Also_Reach_GamePlayEvent_Subscribers()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var events = new List<GamePlayEvent>();
        gamePlay.EventBus.Subscribe<GamePlayEvent>(events.Add);

        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);
        scene.RemoveObject(entity);

        // 场景对象事件挂在 GamePlayEvent 这个统一基类下，按基类订阅即可拿到全部游戏事件。
        Assert.Collection(events,
            e => Assert.IsType<SceneObjectAddedToSceneEvent>(e),
            e => Assert.IsType<SceneObjectRemovedFromSceneEvent>(e));
    }

    [Fact]
    public void Dying_Publishes_Died_And_Sweeping_Publishes_Removed()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var entityEvents = new List<EntityEvent>();
        var removed = new List<IEntity>();
        var died = new List<IEntity>();
        gamePlay.EventBus.Subscribe<EntityEvent>(entityEvents.Add);
        gamePlay.EventBus.Subscribe<SceneObjectRemovedFromSceneEvent>(e => removed.Add((IEntity)e.Object));
        gamePlay.EventBus.Subscribe<EntityDiedEvent>(e => died.Add(e.Entity));

        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);
        entityEvents.Clear(); // 丢弃加入事件

        entity.Health.HP = 0;
        scene.Update(0.016);

        Assert.Equal(new IEntity[] { entity }, removed);
        Assert.Equal(new IEntity[] { entity }, died);
        Assert.Null(entity.Scene);

        // Died 在 HP 归零时立即发布，经 EntityEvent 基类分发。
        Assert.IsType<EntityDiedEvent>(Assert.Single(entityEvents));
    }

    [Fact]
    public void Entity_Killed_During_Update_Is_Swept_In_The_Same_Frame()
    {
        var (scene, _) = NewAttachedScene();
        var victim = new TestEntity(maxHP: 5);
        var killer = new TestEntity(maxHP: 5) { DoUpdateCallback = _ => victim.Health.HP = 0 };
        scene.AddObject(victim);
        scene.AddObject(killer);

        scene.Update(0.016);

        Assert.DoesNotContain(victim, scene.Objects);
        Assert.Contains(killer, scene.Objects);
    }

    [Fact]
    public void Died_Event_Is_Published_Before_The_Entity_Is_Swept()
    {
        var (scene, gamePlay) = NewAttachedScene();
        var presentWhenNotified = false;
        gamePlay.EventBus.Subscribe<EntityDiedEvent>(e => presentWhenNotified = scene.Objects.Contains(e.Entity));

        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);

        entity.Health.HP = 0;

        Assert.True(presentWhenNotified);
        Assert.Contains(entity, scene.Objects);

        scene.Update(0.016);

        Assert.DoesNotContain(entity, scene.Objects);
    }

    [Fact]
    public void Entity_Added_During_Update_Is_Not_Updated_Until_Next_Frame()
    {
        var (scene, _) = NewAttachedScene();
        var latecomer = new TestEntity(maxHP: 5);
        var adder = new TestEntity(maxHP: 5) { DoUpdateCallback = _ => scene.AddObject(latecomer) };
        scene.AddObject(adder);

        scene.Update(0.016);

        Assert.Contains(latecomer, scene.Objects);
        Assert.Equal(0, latecomer.UpdateCount);
    }

    [Fact]
    public void Entity_Removed_By_Another_Entity_Does_Not_Break_Iteration()
    {
        var (scene, _) = NewAttachedScene();
        var victim = new TestEntity(maxHP: 5);
        var remover = new TestEntity(maxHP: 5) { DoUpdateCallback = _ => scene.RemoveObject(victim) };
        scene.AddObject(victim);
        scene.AddObject(remover);

        scene.Update(0.016);

        Assert.DoesNotContain(victim, scene.Objects);
        Assert.Equal(1, remover.UpdateCount);
    }
}
