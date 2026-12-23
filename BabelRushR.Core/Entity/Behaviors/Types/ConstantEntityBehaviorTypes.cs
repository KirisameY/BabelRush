using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;

namespace BabelRushR.Core.Entity.Behaviors.Types;

public static class ConstantEntityBehaviorTypes
{
    public static IRegistrant<IEntityBehaviorType> Registrant => new InnerRegistrant();


    // ReSharper disable UnusedMember.Global
    public static readonly IEntityBehaviorType PlayerAdvance = New("player_advance", static (entity, delta) =>
    {
        if (!entity.IsAlive || !double.IsFinite(delta) || delta <= 0) return;
        if (entity.Scene?.GamePlay is not { } gamePlay) return;
        if (!ReferenceEquals(gamePlay.PlayerState.PCEntity, entity)) return;

        var movement = gamePlay.PlayerState.Movement;
        if (movement.IsBlocked) return;

        var speed = movement.Speed.Value;
        if (!double.IsFinite(speed) || speed <= 0) return;

        entity.Position += speed * delta;
    });
    // ReSharper restore UnusedMember.Global


    private static List<IEntityBehaviorType> EntityBehaviorTypes => field ??= [];

    private static IEntityBehaviorType New(string id, Action<IEntity, double> onUpdate)
    {
        var type = new DelegateEntityBehaviorType(RegKey.From("core", id), onUpdate);
        EntityBehaviorTypes.Add(type);
        return type;
    }

    // ReSharper disable once UnusedMember.Local
    private static IEntityBehaviorType New(string id, Func<IEntityBehavior> factory)
    {
        var type = new DelegateEntityBehaviorType(RegKey.From("core", id), factory);
        EntityBehaviorTypes.Add(type);
        return type;
    }

    private class InnerRegistrant : IRegistrant<IEntityBehaviorType>
    {
        public void AcceptTarget(IRegisterTarget<IEntityBehaviorType> target) =>
            EntityBehaviorTypes.ForEach(type => target.AddItem(type.ID, type));
    }
}
