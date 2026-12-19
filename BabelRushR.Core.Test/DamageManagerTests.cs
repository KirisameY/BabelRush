using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Damage;
using BabelRushR.Core.GamePlay;

namespace BabelRushR.Core.Test;

public class DamageManagerTests
{
    [Fact]
    public void Lethal_Damage_Publishes_DamageAfter_Before_EntityDied()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var target = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(target);

        var order = new List<string>();
        gamePlay.EventBus.Subscribe<EntityDamageAfterEvent>(e =>
        {
            if (e.Entity == target) order.Add("damage_after");
        });
        gamePlay.EventBus.Subscribe<EntityDiedEvent>(e =>
        {
            if (e.Entity == target) order.Add("died");
        });

        gamePlay.DamageManager.TryApplyTo(new EntityDamage(TestDamageSource.Instance, 10), target);

        Assert.Equal(["damage_after", "died"], order);
        Assert.False(target.IsAlive);
    }

    [Fact]
    public void Healing_Inside_DamageAfter_Prevents_Death()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var target = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(target);

        var died = false;
        gamePlay.EventBus.Subscribe<EntityDamageAfterEvent>(e =>
        {
            if (e.Entity == target) target.Health.HP = 1;
        });
        gamePlay.EventBus.Subscribe<EntityDiedEvent>(e =>
        {
            if (e.Entity == target) died = true;
        });

        gamePlay.DamageManager.TryApplyTo(new EntityDamage(TestDamageSource.Instance, 10), target);

        Assert.False(died);
        Assert.True(target.IsAlive);
        Assert.Equal(1, target.Health.HP);
    }

    private sealed record TestDamageSource : DamageSource
    {
        public static TestDamageSource Instance { get; } = new();
    }
}
