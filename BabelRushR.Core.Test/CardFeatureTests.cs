using BabelRushR.Core.Card;
using BabelRushR.Core.Card.Features;
using BabelRushR.Core.Card.Features.Types;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Numeric.CommonModifiers;

using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class CardFeatureTests
{
    public CardFeatureTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    [Fact]
    public void CommonCardFeature_And_ValuedCommonCardFeature_Expose_TypeID_Value_Clamp_And_Notify()
    {
        var plainId = RegKey.From("test", "exhaust");
        var plain = new CommonCardFeature(plainId);
        Assert.Equal(plainId, plain.TypeID);

        var valuedId = RegKey.From("test", "retain");
        var valued = new ValuedCommonCardFeature(valuedId, 2);
        Assert.Equal(valuedId, valued.TypeID);
        Assert.Equal(2, valued.Value.BaseValue);
        Assert.Equal(2, valued.Value.Value);

        var changedProperties = new List<string?>();
        valued.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        var mod = new MutableCommonBaseAdditionModifier(3);
        valued.Value.AddModifier(mod);
        Assert.Equal(2, valued.Value.BaseValue);
        Assert.Equal(5, valued.Value.Value);
        Assert.Contains(nameof(IValuedCardFeature.Value), changedProperties);

        mod.Value = -10;
        Assert.Equal(0, valued.Value.Value);
    }

    [Fact]
    public void CardFeatureType_Registry_Falls_Back_To_Placeholder_And_Resolves_Registered_Entries()
    {
        using var _features = RegistryTestAccessor.IsolateEntries(CardFeatureType.Registry);

        var customId = RegKey.From("pack", "counter");
        var customType = new TestValuedFeatureType(customId);
        RegistryTestAccessor.SetEntry(CardFeatureType.Registry, customId, customType);

        using var _freeze = RegistryTestAccessor.FreezeTemporarily(CardFeatureType.Registry);

        Assert.Same(PlaceHolderCardFeatureType.Instance, CardFeatureType.Fallback);
        var missing = CardFeatureType.Registry[RegKey.From("pack", "missing")];
        Assert.Same(PlaceHolderCardFeatureType.Instance, missing);
        Assert.Equal(RegKey.From("core", "404"), missing.ID);
        var missingFeature = Assert.IsType<CommonCardFeature>(missing.CreateFeature(9));
        Assert.Equal(RegKey.From("core", "404"), missingFeature.TypeID);

        var resolved = CardFeatureType.Registry[customId];
        Assert.Same(customType, resolved);
        var valued = Assert.IsAssignableFrom<IValuedCardFeature>(resolved.CreateFeature(4));
        Assert.Equal(customId, valued.TypeID);
        Assert.Equal(4, valued.Value.Value);
    }

    [Fact]
    public void Deserializes_Core_Id_And_Custom_Derived_Feature_Expressions_And_Preserves_Line_Number()
    {
        var coreOptions = SerializingOptions.WithDefaultNamespace("core");
        var packOptions = SerializingOptions.WithDefaultNamespace("pack");

        var explicitCoreId = TomlSerializer.Deserialize<ICardFeatureExpression>("""
            type = "core:id"
            id = "pack:retain"
            value = 3
            """, packOptions);
        var explicitShortId = TomlSerializer.Deserialize<ICardFeatureExpression>("""
            type = "id"
            id = "exhaust"
            """, coreOptions);
        var custom = TomlSerializer.Deserialize<ICardFeatureExpression>("""
            type = "test_custom_feature"
            amount = 7
            """, packOptions);

        Assert.Equal(new DelayedRecordTypedCardFeatureExpression(RegKey.From("pack", "retain"), 3), explicitCoreId);
        Assert.Equal(new DelayedRecordTypedCardFeatureExpression(RegKey.From("core", "exhaust")), explicitShortId);
        Assert.Equal(new CustomTestFeatureExpression(7), custom);

        const string unknownTypeToml = """
                                       label = "a"
                                       [feature]
                                       type = "does_not_exist"
                                       """;
        var ex = Assert.Throws<TomlException>(() =>
            TomlSerializer.Deserialize<FeatureWrapper>(unknownTypeToml, packOptions));
        Assert.Equal(3, ex.Line);
    }

    [Fact]
    public void Serialize_Round_Trip_And_Delayed_Lazy_Lookup_Cache()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");
        ICardFeatureExpression expr = new DelayedRecordTypedCardFeatureExpression(RegKey.From("pack", "charges"), 6);

        var toml = TomlSerializer.Serialize(expr, options);
        var parsed = Assert.IsType<DelayedRecordTypedCardFeatureExpression>(
            TomlSerializer.Deserialize<ICardFeatureExpression>(toml, options));
        Assert.Equal(expr, parsed);

        using var _features = RegistryTestAccessor.IsolateEntries(CardFeatureType.Registry);
        var cachedId = RegKey.From("pack", "cached_feature");
        var firstType = new TestValuedFeatureType(cachedId);
        var secondType = new TestPlainFeatureType(RegKey.From("pack", "replaced_feature"));
        RegistryTestAccessor.SetEntry(CardFeatureType.Registry, cachedId, firstType);

        var delayed = new DelayedRecordTypedCardFeatureExpression(cachedId, 5);
        using (RegistryTestAccessor.FreezeTemporarily(CardFeatureType.Registry))
        {
            var first = Assert.IsAssignableFrom<IValuedCardFeature>(delayed.CreateFeature());
            Assert.Equal(cachedId, first.TypeID);
            Assert.Equal(5, first.Value.Value);
        }

        // 替换注册表条目后再次创建，应仍复用首次懒初始化缓存的 FeatureType。
        RegistryTestAccessor.SetEntry(CardFeatureType.Registry, cachedId, secondType);
        using (RegistryTestAccessor.FreezeTemporarily(CardFeatureType.Registry))
        {
            var cached = Assert.IsAssignableFrom<IValuedCardFeature>(delayed.CreateFeature());
            Assert.Equal(cachedId, cached.TypeID);
            Assert.Equal(5, cached.Value.Value);
        }
    }

    [Fact]
    public void RecordCardType_DelayedRecordCardType_And_PlaceHolderCard_Instantiate_Independent_Features()
    {
        var emptyCard = new RecordCardType(RegKey.From("pack", "empty"), 1).CreateCard();
        Assert.Empty(emptyCard.Actions);
        Assert.Empty(emptyCard.Features);

        var placeholder = new PlaceHolderCard();
        Assert.Empty(placeholder.Features);

        using var _features = RegistryTestAccessor.IsolateEntries(CardFeatureType.Registry);
        var plainId = RegKey.From("pack", "exhaust");
        var valuedId = RegKey.From("pack", "charges");
        RegistryTestAccessor.SetEntry(CardFeatureType.Registry, plainId, new TestPlainFeatureType(plainId));
        RegistryTestAccessor.SetEntry(CardFeatureType.Registry, valuedId, new TestValuedFeatureType(valuedId));

        const string toml = """
                            id = "featured"
                            cost = 1
                            features = [
                                { type = "core:id", id = "exhaust" },
                                { type = "core:id", id = "charges", value = 4 },
                                { type = "test_custom_feature", amount = 9 }
                            ]
                            """;

        var cardType = Assert.IsType<DelayedRecordCardType>(
            TomlSerializer.Deserialize<ICardType>(toml, SerializingOptions.WithDefaultNamespace("pack")));

        using var _freeze = RegistryTestAccessor.FreezeTemporarily(CardFeatureType.Registry);
        var card1 = cardType.CreateCard();
        var card2 = cardType.CreateCard();

        Assert.Empty(card1.Actions);
        Assert.Equal(3, card1.Features.Count);
        Assert.Equal(plainId, card1.Features[0].TypeID);
        Assert.IsNotAssignableFrom<IValuedCardFeature>(card1.Features[0]);

        var charges1 = Assert.IsAssignableFrom<IValuedCardFeature>(card1.Features[1]);
        var charges2 = Assert.IsAssignableFrom<IValuedCardFeature>(card2.Features[1]);
        Assert.Equal(valuedId, charges1.TypeID);
        Assert.Equal(4, charges1.Value.Value);

        charges1.Value.AddModifier(new MutableCommonBaseAdditionModifier(2));
        Assert.Equal(6, charges1.Value.Value);
        Assert.Equal(4, charges2.Value.Value);

        var custom = Assert.IsAssignableFrom<IValuedCardFeature>(card1.Features[2]);
        Assert.Equal(CustomTestFeatureExpression.FeatureTypeId, custom.TypeID);
        Assert.Equal(9, custom.Value.Value);
    }

    private sealed record FeatureWrapper(ICardFeatureExpression Feature, string Label = "");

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

[TomlDerivedType<ICardFeatureExpression>("pack", "test_custom_feature")]
public sealed record CustomTestFeatureExpression(int Amount) : ICardFeatureExpression
{
    public static readonly RegKey FeatureTypeId = RegKey.From("pack", "test_custom_feature");

    public ICardFeature CreateFeature() => new ValuedCommonCardFeature(FeatureTypeId, Amount);
}
