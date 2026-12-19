using BabelRushR.Core.Common;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Numeric.CommonModifiers;

using KirisameY.GenericUtils;
using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.EntityAction;

public class DelegateEntityAction(RegKey typeId, Action<DelegateEntityAction, EntityActionContext> action) : ObservableObject, IEntityAction
{
    public RegKey TypeID => typeId;

    public void Act(EntityActionContext ctx) => action.Invoke(this, ctx);
}

public class ValuedDelegateEntityAction(RegKey typeId, Action<ValuedDelegateEntityAction, EntityActionContext, int> action, int value) : ObservableObject, IValuedEntityAction
{
    public RegKey TypeID => typeId;

    public IModifierEditableNumeric<int, CommonNumericModifyOrder> Value => field ??=
        INumeric.CreateReadonly(value, TypeA.Of<CommonNumericModifyOrder>())
                .WithModifier(new CommonLimitModifier(min: 0))
                .WithUpdateHandler(PropertyChangedHandler());

    public void Act(EntityActionContext ctx) => action.Invoke(this, ctx, Value.Value);
}