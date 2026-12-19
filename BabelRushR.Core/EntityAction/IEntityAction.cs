using System.ComponentModel;

using BabelRushR.Core.Common;
using BabelRushR.Core.Numeric;

using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.EntityAction;

public interface IEntityAction : INotifyPropertyChanged
{
    [Immutable] RegKey TypeID { get; }

    void Act(EntityActionContext ctx);
}

public interface IValuedEntityAction : IEntityAction
{
    IModifierEditableNumeric<int, CommonNumericModifyOrder> Value { get; }
}