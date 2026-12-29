using BabelRushR.Core.Common;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Numeric.CommonModifiers;

using KirisameY.GenericUtils;
using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Features;

public class CommonCardFeature(RegKey typeId) : ObservableObject, ICardFeature
{
    public RegKey TypeID => typeId;
}

public class ValuedCommonCardFeature(RegKey typeId, int value) : ObservableObject, IValuedCardFeature
{
    public RegKey TypeID => typeId;

    public IModifierEditableNumeric<int, CommonNumericModifyOrder> Value => field ??=
        INumeric.CreateReadonly(value, TypeA.Of<CommonNumericModifyOrder>())
                .WithModifier(new CommonLimitModifier(min: 0))
                .WithUpdateHandler(PropertyChangedHandler());
}
