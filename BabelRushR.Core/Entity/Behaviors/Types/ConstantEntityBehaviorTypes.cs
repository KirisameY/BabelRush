using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;

namespace BabelRushR.Core.Entity.Behaviors.Types;

public static class ConstantEntityBehaviorTypes
{
    public static IRegistrant<IEntityBehaviorType> Registrant => new InnerRegistrant();


    private static List<IEntityBehaviorType> EntityBehaviorTypes => field ??= [];

    // ReSharper disable UnusedMember.Local
    private static IEntityBehaviorType New(string id, Action<IEntity, double> onUpdate)
    {
        var type = new DelegateEntityBehaviorType(RegKey.From("core", id), onUpdate);
        EntityBehaviorTypes.Add(type);
        return type;
    }

    private static IEntityBehaviorType New(string id, Func<IEntityBehavior> factory)
    {
        var type = new DelegateEntityBehaviorType(RegKey.From("core", id), factory);
        EntityBehaviorTypes.Add(type);
        return type;
    }
    // ReSharper restore UnusedMember.Local

    private class InnerRegistrant : IRegistrant<IEntityBehaviorType>
    {
        public void AcceptTarget(IRegisterTarget<IEntityBehaviorType> target) =>
            EntityBehaviorTypes.ForEach(type => target.AddItem(type.ID, type));
    }
}
