using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Test;

public class PlayerTriggerObjectTests
{
    private static CommonGamePlay NewGamePlay(TestEntity pc) =>
        CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), pc);

    [Theory]
    [InlineData(-0.1)]
    [InlineData(-5.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Negative_Or_NonFinite_Range_Throws(double range)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RecordingTriggerObject(range));
    }

    [Fact]
    public void Zero_Range_Is_Accepted_And_Triggers_At_Exact_Position()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 4 };
        var gamePlay = NewGamePlay(pc);
        var trigger = new RecordingTriggerObject(0) { Position = 4 };
        gamePlay.Scene.AddObject(trigger);

        gamePlay.Update(0.016);

        Assert.Same(pc, Assert.Single(trigger.TriggeredPCs));
    }

    [Fact]
    public void Triggers_When_Player_Is_Within_Or_At_Range_Boundary()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 0 };
        var gamePlay = NewGamePlay(pc);
        var trigger = new RecordingTriggerObject(3) { Position = 10 };
        gamePlay.Scene.AddObject(trigger);

        gamePlay.Update(0.016);
        Assert.Empty(trigger.TriggeredPCs);

        pc.Position = 6.99;
        gamePlay.Update(0.016);
        Assert.Empty(trigger.TriggeredPCs);

        // 邊界距離剛好等於 Range 也應觸發，左側與右側皆然。
        pc.Position = 7;
        gamePlay.Update(0.016);
        pc.Position = 13;
        gamePlay.Update(0.016);

        Assert.Equal(2, trigger.TriggeredPCs.Count);
    }

    [Fact]
    public void Trigger_Added_To_Unattached_Scene_Attaches_PC_When_Scene_Replaces_GamePlay_Scene()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 5 };
        var gamePlay = NewGamePlay(pc);
        var oldScene = gamePlay.Scene;
        var nextScene = new CommonScene();
        var trigger = new RecordingTriggerObject(2) { Position = 6 };
        nextScene.AddObject(trigger);

        gamePlay.Scene = nextScene;
        oldScene.RemoveObject(pc);
        nextScene.AddObject(pc);
        gamePlay.Update(0.016);

        Assert.Same(pc, Assert.Single(trigger.TriggeredPCs));
    }

    [Fact]
    public void Trigger_Removed_Before_Scene_Attachment_Is_Not_Bound_Later()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 5 };
        var gamePlay = NewGamePlay(pc);
        var oldScene = gamePlay.Scene;
        var nextScene = new CommonScene();
        var trigger = new RecordingTriggerObject(10) { Position = 5 };
        nextScene.AddObject(trigger);
        nextScene.RemoveObject(trigger);

        gamePlay.Scene = nextScene;
        oldScene.RemoveObject(pc);
        nextScene.AddObject(pc);
        trigger.Update(0.016);

        Assert.Empty(trigger.TriggeredPCs);
    }

    [Fact]
    public void Trigger_Already_In_Scene_Before_Attached_Logic_Registration_Binds_PC()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 2 };
        var scene = new CommonScene();
        var trigger = new RecordingTriggerObject(2) { Position = 3 };
        scene.AddObject(trigger);
        scene.AddObject(pc);

        var gamePlay = TestGamePlay.Assemble(scene: scene, playerState: new CommonPlayerState(pc));
        gamePlay.InitializeEventHandlers();
        gamePlay.Update(0.016);

        Assert.Same(pc, Assert.Single(trigger.TriggeredPCs));
    }

    [Fact]
    public void Does_Not_Trigger_When_ShouldBeRemoved_Is_True_Or_PC_Is_In_Another_Scene()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 5 };
        var gamePlay = NewGamePlay(pc);
        var trigger = new RecordingTriggerObject(5) { Position = 5, MarkedForRemoval = true };
        gamePlay.Scene.AddObject(trigger);

        trigger.Update(0.016);
        Assert.Empty(trigger.TriggeredPCs);

        var activeTrigger = new RecordingTriggerObject(5) { Position = 5 };
        gamePlay.Scene.AddObject(activeTrigger);
        gamePlay.Scene.RemoveObject(pc);
        activeTrigger.Update(0.016);

        Assert.Empty(activeTrigger.TriggeredPCs);
    }

    private sealed class RecordingTriggerObject(double range) : PlayerTriggerObject(range)
    {
        public List<IEntity> TriggeredPCs { get; } = [];

        public bool MarkedForRemoval { get; set; }

        public override bool ShouldBeRemoved => MarkedForRemoval;

        protected override void Triggered(IEntity pc) => TriggeredPCs.Add(pc);
    }
}
