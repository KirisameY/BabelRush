using BabelRushR.Core.Card.Features;
using BabelRushR.Core.Card.Features.Types;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Numeric.CommonModifiers;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

public class CardFeatureViewModelTests
{
    [Fact]
    public void Plain_Feature_Exposes_TypeID_And_Empty_Optional_Values()
    {
        var typeId = RegKey.From("test", "exhaust");
        var feature = new CommonCardFeature(typeId);
        using var viewModel = new CardFeatureViewModel(feature);

        Assert.Equal(typeId, viewModel.TypeID);
        Assert.False(viewModel.BaseValue.HasValue);
        Assert.False(viewModel.Value.HasValue);
    }

    [Fact]
    public void Valued_Feature_Forwards_Value_Updates_Clamp_And_Stops_After_Dispose()
    {
        var typeId = RegKey.From("test", "retain");
        var feature = new ValuedCommonCardFeature(typeId, 3);
        var viewModel = new CardFeatureViewModel(feature);

        Assert.Equal(typeId, viewModel.TypeID);
        Assert.True(viewModel.BaseValue.HasValue);
        Assert.True(viewModel.Value.HasValue);
        Assert.Equal(3, viewModel.BaseValue.Value);
        Assert.Equal(3, viewModel.Value.Value);

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        var modifier = new MutableCommonBaseAdditionModifier(4);
        feature.Value.AddModifier(modifier);

        Assert.Equal(3, viewModel.BaseValue.Value);
        Assert.Equal(7, viewModel.Value.Value);
        Assert.Contains(nameof(CardFeatureViewModel.BaseValue), changed);
        Assert.Contains(nameof(CardFeatureViewModel.Value), changed);

        modifier.Value = -10;
        Assert.Equal(0, viewModel.Value.Value);

        changed.Clear();
        viewModel.Dispose();
        modifier.Value = 5;
        Assert.Empty(changed);
    }

    [Fact]
    public void CardViewModel_Features_Maps_Lazily_And_Disposes_Child_ViewModels()
    {
        var plainId = RegKey.From("test", "exhaust");
        var valuedId = RegKey.From("test", "charges");
        var card = new RecordCardType(
            RegKey.From("test", "featured_card"),
            1,
            Features:
            [
                new RecordTypedCardFeatureExpression(new TestPlainFeatureType(plainId)),
                new RecordTypedCardFeatureExpression(new TestValuedFeatureType(valuedId), 2)
            ]).CreateCard();

        var viewModel = new CardViewModel(card);
        var features = viewModel.Features;
        Assert.Same(features, viewModel.Features);
        Assert.Equal(2, features.Count);

        Assert.Equal(plainId, features[0].TypeID);
        Assert.False(features[0].Value.HasValue);

        var valuedVm = features[1];
        Assert.Equal(valuedId, valuedVm.TypeID);
        Assert.Equal(2, valuedVm.Value.Value);

        var childChanged = new List<string?>();
        valuedVm.PropertyChanged += (_, args) => childChanged.Add(args.PropertyName);

        viewModel.Dispose();

        var valuedSource = Assert.IsAssignableFrom<IValuedCardFeature>(card.Features[1]);
        valuedSource.Value.AddModifier(new MutableCommonBaseAdditionModifier(3));
        Assert.Empty(childChanged);
    }

    private sealed class TestPlainFeatureType(RegKey id) : ICardFeatureType
    {
        public RegKey ID => id;
        public ICardFeature CreateFeature(int value) => new CommonCardFeature(id);
    }

    private sealed class TestValuedFeatureType(RegKey id) : ICardFeatureType
    {
        public RegKey ID => id;
        public ICardFeature CreateFeature(int value) => new ValuedCommonCardFeature(id, value);
    }
}
