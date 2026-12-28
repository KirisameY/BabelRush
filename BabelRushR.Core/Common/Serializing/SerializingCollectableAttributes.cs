using JetBrains.Annotations;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Common.Serializing;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public class TomlPolymorphicTypeAttribute : Attribute
{
    public string? TypeDiscriminatorPropertyName { get; init; }
    public Type? DefaultDerivedType { get; init; }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class TomlPolymorphicTypeAttribute<TDefault> : TomlPolymorphicTypeAttribute
{
    public TomlPolymorphicTypeAttribute() => DefaultDerivedType = typeof(TDefault);
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public class TomlDerivedTypeAttribute(Type baseType, string nameSpace, string key) : Attribute
{
    public Type BaseType => baseType;
    public RegKey Discriminator { get; } = RegKey.From(nameSpace, key);
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
[MeansImplicitUse]
public sealed class TomlDerivedTypeAttribute<TBase>(string nameSpace, string key)
    : TomlDerivedTypeAttribute(typeof(TBase), nameSpace, key);

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class TomlConverterForAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class TomlTypeInfoAttribute(Type type) : Attribute
{
    public Type Type => type;
}

public class TomlTypeInfoAttribute<T>() : TomlTypeInfoAttribute(typeof(T));