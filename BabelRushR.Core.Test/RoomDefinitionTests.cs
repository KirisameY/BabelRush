using BabelRushR.Core.Battle;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Level;

using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class RoomDefinitionTests
{
    public RoomDefinitionTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    [Fact]
    public void Placeholder_Definition_Is_Shared_And_Empty()
    {
        var definition = PlaceHolderRoomDefinition.Instance;

        Assert.Same(definition, PlaceHolderRoomDefinition.Instance);
        Assert.Equal(RegKey.From("core", "404"), definition.ID);
        Assert.Equal(0, definition.Length);
        Assert.Empty(definition.CreateContents());
    }

    [Fact]
    public void Registry_Fallback_Is_The_Placeholder_Definition()
    {
        Assert.Same(PlaceHolderRoomDefinition.Instance, RoomDefinition.Fallback);
    }

    [Fact]
    public void RecordRoomDefinition_Deserializes_Polymorphic_EnemyGroup_And_Entity_Expressions()
    {
        const string toml = """
                            id = "ambush"
                            length = 40.0

                            [[contents]]
                            offset = 10.0

                            [contents.object]
                            type = "core:enemy_group"
                            trigger_offset = 2.0
                            trigger_range_offset = -1.5

                            [[contents.object.enemies]]
                            offset = 5.0

                            [contents.object.enemies.entity]
                            type = "core:id"
                            id = "slime"

                            [[contents.object.enemies]]
                            offset = 8.0

                            [contents.object.enemies.entity]
                            type = "core:id"
                            id = "other:goblin"

                            [[contents]]
                            offset = 30.0

                            [contents.object]
                            type = "core:entity.id"
                            id = "chest"
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack");
        var room = TomlSerializer.Deserialize<IRoomDefinition>(toml, options);

        var recordRoom = Assert.IsType<RecordRoomDefinition>(room);
        Assert.Equal(RegKey.From("pack", "ambush"), recordRoom.ID);
        Assert.Equal(40.0, recordRoom.Length);
        Assert.Equal(2, recordRoom.Contents.Count);

        var group = Assert.IsType<EnemyGroupExpression>(recordRoom.Contents[0].Object);
        Assert.Equal(10.0, recordRoom.Contents[0].Offset);
        Assert.Equal(2.0, group.TriggerOffset);
        Assert.Equal(-1.5, group.TriggerRangeOffset);
        Assert.Equal(2, group.Enemies.Count);

        var slimeExpr = Assert.IsType<DelayedRecordTypedEntityExpression>(group.Enemies[0].Entity);
        Assert.Equal(RegKey.From("pack", "slime"), slimeExpr.Id);
        Assert.Equal(5.0, group.Enemies[0].Offset);

        var goblinExpr = Assert.IsType<DelayedRecordTypedEntityExpression>(group.Enemies[1].Entity);
        Assert.Equal(RegKey.From("other", "goblin"), goblinExpr.Id);
        Assert.Equal(8.0, group.Enemies[1].Offset);

        var soloExpr = Assert.IsType<DelayedRecordTypedEntityExpression>(recordRoom.Contents[1].Object);
        Assert.Equal(RegKey.From("pack", "chest"), soloExpr.Id);
        Assert.Equal(30.0, recordRoom.Contents[1].Offset);
    }

    [Fact]
    public void RecordRoomDefinition_And_EnemyGroupExpression_Allow_Omitting_Optional_Fields()
    {
        const string toml = """
                            id = "quiet"
                            length = 12.0
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack");
        var emptyRoom = Assert.IsType<RecordRoomDefinition>(TomlSerializer.Deserialize<IRoomDefinition>(toml, options));
        Assert.Empty(emptyRoom.Contents);
        Assert.Empty(emptyRoom.CreateContents());

        const string defaultGroupToml = """
                                        id = "default_group"
                                        length = 25.0

                                        [[contents]]
                                        offset = 4.0

                                        [contents.object]
                                        type = "core:enemy_group"

                                        [[contents.object.enemies]]
                                        offset = 3.0

                                        [contents.object.enemies.entity]
                                        type = "core:id"
                                        id = "slime"
                                        """;

        var roomWithDefaults = Assert.IsType<RecordRoomDefinition>(
            TomlSerializer.Deserialize<IRoomDefinition>(defaultGroupToml, options));
        var group = Assert.IsType<EnemyGroupExpression>(Assert.Single(roomWithDefaults.Contents).Object);
        Assert.Equal(0.0, group.TriggerOffset);
        Assert.Equal(0.0, group.TriggerRangeOffset);
        var entry = Assert.Single(group.Enemies);
        Assert.Equal(3.0, entry.Offset);
        Assert.Equal(RegKey.From("pack", "slime"), Assert.IsType<DelayedRecordTypedEntityExpression>(entry.Entity).Id);

        // 也確認未填可選欄位的 EnemyGroupExpression 實例化時採用預設偏移與範圍。
        var runtimeGroup = new EnemyGroupExpression([new(new StubEntityExpression(), 3.0)]);
        var runtimeRoom = new RecordRoomDefinition(
            RegKey.From("pack", "runtime_group"),
            25.0,
            [new RecordRoomDefinition.Content(runtimeGroup, 4.0)]);
        var spawned = runtimeRoom.CreateContents().ToList();
        Assert.Equal(2, spawned.Count);
        Assert.Equal(7.0, spawned[0].Offset);
        var trigger = Assert.IsType<EnemyEncounterTriggerObject>(spawned[1].Content);
        Assert.Equal(EnemyEncounterTriggerObject.DefaultRange, trigger.Range);
        Assert.Equal(4.0 + EnemyEncounterTriggerObject.DefaultOffset, spawned[1].Offset);
    }

    private sealed class StubEntityExpression : IEntityExpression
    {
        public IEnumerable<EntityPlacement> CreateEntities() => [new(new TestEntity(maxHP: 5), 0)];
    }
}
