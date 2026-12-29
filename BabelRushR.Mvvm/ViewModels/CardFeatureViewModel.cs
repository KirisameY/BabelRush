using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.Card.Features;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.GenericUtils;
using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

public class CardFeatureViewModel(ICardFeature feature) : ViewModelBase<CardFeatureViewModel>(feature, Reactions)
{
    private static readonly PropertyChangeReactor<CardFeatureViewModel> Reactions = new(
        new Dictionary<string, (ImmutableArray<Action<CardFeatureViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(IValuedCardFeature.Value)] = ([], [nameof(BaseValue), nameof(Value)]),
        }.ToFrozenDictionary()
    );

    public RegKey TypeID => feature.TypeID;
    public Optional<int> BaseValue => feature is IValuedCardFeature valued ? Optional.From(valued.Value.BaseValue) : Optional.Empty<int>();
    public Optional<int> Value => feature is IValuedCardFeature valued ? Optional.From(valued.Value.Value) : Optional.Empty<int>();
}
