using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.EntityAction;

public readonly record struct EntityActionEntry(RegKey Type, int Value = 0)
{
    public IEntityAction CreateAction() => EntityActionType.Registry[Type].CreateAction(Value);

    public EntityPendingAction CreatePendingAction(double duration) => EntityPendingAction.Create(this, duration);
}
