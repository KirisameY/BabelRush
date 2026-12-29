using BabelRushR.Core.Card.Features;
using BabelRushR.Core.Common;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Numeric.CommonModifiers;

using KirisameY.GenericUtils;
using KirisameY.NotifiableCollections.Collections;
using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Types;

public class RecordTypedCard(RecordCardType type) : ObservableObject, ICard
{
    public ICardType Type => type;

    public RegKey DisplayKey => field ??= type.ID;
    public IModifierEditableNumeric<int, CommonNumericModifyOrder> Cost => field ??=
        INumeric.CreateReadonly(type.Cost, TypeA.Of<CommonNumericModifyOrder>())
                .WithModifier(new CommonLimitModifier(min: 0))
                .WithUpdateHandler(PropertyChangedHandler());

    public IReadOnlyNotifiableList<IEntityAction> Actions => field ??= _actions.AsReadOnlyNotifiableList();
    private readonly INotifiableList<IEntityAction> _actions = type.Actions
                                                                   .Select(a => a.CreateAction())
                                                                   .ToNotifiableList();

    public IReadOnlyNotifiableList<ICardFeature> Features => field ??= _features.AsReadOnlyNotifiableList();
    private readonly INotifiableList<ICardFeature> _features = type.Features
                                                                   .Select(f => f.CreateFeature())
                                                                   .ToNotifiableList();
}