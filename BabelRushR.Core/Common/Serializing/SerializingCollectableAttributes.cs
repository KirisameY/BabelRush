using KirisameY.Registration.Data;

namespace BabelRushR.Core.Common.Serializing;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class TomlPolymorphicTypeAttribute : Attribute
{
    public string? TypeDiscriminatorPropertyName { get; init; }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public class TomlDerivedTypeAttribute : Attribute
{
    public TomlDerivedTypeAttribute(Type baseType)
    {
        BaseType = baseType;
    }

    public TomlDerivedTypeAttribute(Type baseType, string nameSpace, string key)
    {
        BaseType = baseType;
        Discriminator = RegKey.From(nameSpace, key);
    }

    public Type BaseType { get; }
    public RegKey? Discriminator { get; }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class TomlDerivedTypeAttribute<TBase> : TomlDerivedTypeAttribute
{
    public TomlDerivedTypeAttribute() : base(typeof(TBase)) { }

    public TomlDerivedTypeAttribute(string nameSpace, string key) : base(typeof(TBase), nameSpace, key) { }
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class TomlConverterForAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class TomlTypeInfoAttribute(Type type) : Attribute
{
    public Type Type => type;
}

public class TomlTypeInfoAttribute<T>() : TomlTypeInfoAttribute(typeof(T));
