using System.ComponentModel;

using BabelRushR.Core.Common;
using BabelRushR.Core.Numeric;

using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Features;

public interface ICardFeature : INotifyPropertyChanged
{
    [Immutable] RegKey TypeID { get; }
}

public interface IValuedCardFeature : ICardFeature
{
    IModifierEditableNumeric<int, CommonNumericModifyOrder> Value { get; }
}
