using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;

using KirisameY.Registration.Data;

using Tomlyn;
using Tomlyn.Serialization;

namespace BabelRushR.Core.Common.Serializing;

public static class SerializingOptions
{
    public const string DefaultTypeDiscriminatorPropertyName = "$type";

    public static TomlSerializerOptions DefaultBeforeInitialize { get; } = TomlSerializerOptions.Default with
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        IndentSize = 4,
        Converters = [RegKeyConverter.Default],
    };


    private static bool _initialized = false;

    /// <summary>收集程序集内的多态、转换器和类型信息，构造最终的 <see cref="Default"/>。</summary>
    internal static void CollectOptions()
    {
        if (Interlocked.Exchange(ref _initialized, true)) throw new InvalidOperationException("Already initialized");

        var polymorphismFactories = CollectPolymorphismFactories();
        var converters = CollectConverters();
        var typeInfos = CollectTypeInfos();

        Default = TomlSerializerOptions.Default with
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            IndentSize = 4,
            Converters = [RegKeyConverter.Default, ..converters],
            TypeInfoResolver = new CompositeTypeInfoResolver(typeInfos, polymorphismFactories),
        };
    }

    public static TomlSerializerOptions Default
    {
        get => field ?? throw new InvalidOperationException(
            $"Serializing options is not initialized yet, consider use {nameof(DefaultBeforeInitialize)} instead."
        );
        private set;
    }

    private static readonly Dictionary<string, TomlSerializerOptions> _withDefaultNsCache = [];

    public static TomlSerializerOptions WithDefaultNamespace(string ns)
    {
        if (!_withDefaultNsCache.TryGetValue(ns, out var options))
        {
            _withDefaultNsCache[ns] = options = Default with
            {
                Converters = Default.Converters.ToImmutableList().Replace(RegKeyConverter.Default, new RegKeyConverter(ns))
            };
        }
        return options;
    }


    #region Collect

    private static FrozenDictionary<Type, Func<TomlSerializerOptions, TomlTypeInfo>> CollectPolymorphismFactories()
    {
        var configs = CollectPolymorphismConfigs();
        var factories = new Dictionary<Type, Func<TomlSerializerOptions, TomlTypeInfo>>(configs.Count);
        foreach (var (baseType, config) in configs)
        {
            factories[baseType] = CreatePolymorphicTypeInfoFactory(baseType, config);
        }
        return factories.ToFrozenDictionary();
    }

    private static FrozenDictionary<Type, PolymorphicBaseConfig> CollectPolymorphismConfigs()
    {
        var builders = new Dictionary<Type, PolymorphicBaseConfigBuilder>();

        foreach (var baseType in AttributedTypeScanner.FindTypesWithAttribute<TomlPolymorphicTypeAttribute>())
        {
            if (!baseType.IsClass && !baseType.IsInterface)
            {
                throw new InvalidOperationException(
                    $"TOML polymorphic base '{baseType.FullName}' must be a class or an interface.");
            }

            if (baseType.ContainsGenericParameters)
            {
                throw new InvalidOperationException(
                    $"TOML polymorphic base '{baseType.FullName}' must not be an open generic type.");
            }

            var attr = baseType.GetCustomAttribute<TomlPolymorphicTypeAttribute>(inherit: false)!;
            var discriminatorName = string.IsNullOrWhiteSpace(attr.TypeDiscriminatorPropertyName)
                ? DefaultTypeDiscriminatorPropertyName
                : attr.TypeDiscriminatorPropertyName;

            builders[baseType] = new PolymorphicBaseConfigBuilder(baseType, discriminatorName);
        }

        foreach (var derivedType in AttributedTypeScanner.FindTypesWithAttribute<TomlDerivedTypeAttribute>())
        {
            AttributedTypeScanner.ValidateConcreteClass(derivedType, "TOML derived type");

            foreach (var attribute in derivedType.GetCustomAttributes<TomlDerivedTypeAttribute>(inherit: false))
            {
                var baseType = attribute.BaseType;
                if (!builders.TryGetValue(baseType, out var builder))
                {
                    throw new InvalidOperationException(
                        $"TOML derived type '{derivedType.FullName}' declares base '{baseType.FullName}', "
                      + $"which is not marked with [{nameof(TomlPolymorphicTypeAttribute)}].");
                }

                if (baseType == derivedType)
                {
                    throw new InvalidOperationException(
                        $"TOML type '{derivedType.FullName}' cannot be registered as a derived type of itself.");
                }

                if (!baseType.IsAssignableFrom(derivedType))
                {
                    throw new InvalidOperationException(
                        $"TOML type '{derivedType.FullName}' is not assignable to its declared base '{baseType.FullName}'.");
                }

                if (attribute.Discriminator is { } key)
                {
                    ValidateDiscriminatorKey(derivedType, baseType, key);
                    builder.AddKeyed(key, derivedType);
                }
                else
                {
                    builder.SetDefault(derivedType);
                }
            }
        }

        var result = new Dictionary<Type, PolymorphicBaseConfig>(builders.Count);
        foreach (var (baseType, builder) in builders)
        {
            result[baseType] = builder.Build();
        }
        return result.ToFrozenDictionary();
    }

    private static void ValidateDiscriminatorKey(Type derivedType, Type baseType, RegKey key)
    {
        if (string.IsNullOrWhiteSpace(key.NameSpace) || string.IsNullOrWhiteSpace(key.Key)
         || key.NameSpace.Contains(':') || key.Key.Contains(':'))
        {
            throw new InvalidOperationException(
                $"TOML derived type '{derivedType.FullName}' has an invalid discriminator RegKey '{key}' for base '{baseType.FullName}'.");
        }
    }

    private static Func<TomlSerializerOptions, TomlTypeInfo> CreatePolymorphicTypeInfoFactory(
        Type baseType, PolymorphicBaseConfig config)
    {
        var method = typeof(SerializingOptions)
                    .GetMethod(nameof(CreatePolymorphicTypeInfoFactoryCore), BindingFlags.Static | BindingFlags.NonPublic)!
                    .MakeGenericMethod(baseType);
        return (Func<TomlSerializerOptions, TomlTypeInfo>)method.Invoke(null, [config])!;
    }

    private static Func<TomlSerializerOptions, TomlTypeInfo> CreatePolymorphicTypeInfoFactoryCore<TBase>(
        PolymorphicBaseConfig config)
        => options => new RegKeyPolymorphicTypeInfo<TBase>(options, config);

    private static List<TomlConverter> CollectConverters()
    {
        // 标特性用默认构造；实现接口用 Create()。
        var converterTypes = AttributedTypeScanner.OrderTypes(
            AttributedTypeScanner.FindTypesWithAttribute<TomlConverterForAttribute>()
                               .Concat(AttributedTypeScanner.FindTypesImplementingGeneric(typeof(ICollectableConverter<>)))
                               .Distinct()
        );

        var converters = new List<TomlConverter>();
        foreach (var converterType in converterTypes)
        {
            AttributedTypeScanner.ValidateRegistrationType(converterType, typeof(TomlConverter), "TOML converter");
            converters.Add(ImplementsSelfFactory(converterType, typeof(ICollectableConverter<>))
                ? CreateCollectableConverter(converterType)
                : CreateDefaultConverter(converterType));
        }
        return converters;
    }

    private static TomlConverter CreateCollectableConverter(Type converterType)
    {
        try
        {
            var method = typeof(SerializingOptions)
                        .GetMethod(nameof(CreateCollectableConverterCore), BindingFlags.Static | BindingFlags.NonPublic)!
                        .MakeGenericMethod(converterType);
            return method.Invoke(null, null) as TomlConverter
                ?? throw new InvalidOperationException(
                       $"TOML converter '{converterType.FullName}' returned null from ICollectableConverter<{converterType.Name}>.Create().");
        }
        catch (TargetInvocationException ex)
        {
            throw new InvalidOperationException(
                $"Failed to create TOML converter '{converterType.FullName}'.", ex.InnerException ?? ex);
        }
    }

    private static TSelf CreateCollectableConverterCore<TSelf>()
        where TSelf : TomlConverter, ICollectableConverter<TSelf> => TSelf.Create();

    private static TomlConverter CreateDefaultConverter(Type converterType)
    {
        if (converterType.GetConstructor(Type.EmptyTypes) is null)
        {
            throw new InvalidOperationException(
                $"TOML converter '{converterType.FullName}' must declare a public parameterless constructor "
              + $"or implement ICollectableConverter<{converterType.Name}>.");
        }

        try
        {
            return (TomlConverter)Activator.CreateInstance(converterType)!;
        }
        catch (Exception ex) when (ex is TargetInvocationException or MemberAccessException)
        {
            throw new InvalidOperationException(
                $"Failed to create TOML converter '{converterType.FullName}'.", ex.InnerException ?? ex);
        }
    }

    private static FrozenDictionary<Type, Func<TomlSerializerOptions, TomlTypeInfo>> CollectTypeInfos()
    {
        var factories = new Dictionary<Type, Func<TomlSerializerOptions, TomlTypeInfo>>();

        foreach (var typeInfoType in AttributedTypeScanner.FindTypesWithAttribute<TomlTypeInfoAttribute>())
        {
            AttributedTypeScanner.ValidateRegistrationType(typeInfoType, typeof(TomlTypeInfo), "TOML type info");

            if (!ImplementsSelfFactory(typeInfoType, typeof(ICollectableTypeInfo<>)))
            {
                throw new InvalidOperationException(
                    $"TOML type info '{typeInfoType.FullName}' must implement ICollectableTypeInfo<{typeInfoType.Name}>.");
            }

            foreach (var attribute in typeInfoType.GetCustomAttributes<TomlTypeInfoAttribute>(inherit: false))
            {
                var targetType = attribute.Type;
                if (targetType.ContainsGenericParameters)
                {
                    throw new InvalidOperationException(
                        $"TOML type info '{typeInfoType.FullName}' targets an open generic type '{targetType.FullName}'.");
                }

                if (factories.ContainsKey(targetType))
                {
                    throw new InvalidOperationException(
                        $"Multiple TOML type infos are registered for type '{targetType.FullName}'.");
                }

                factories[targetType] = CreateTypeInfoFactory(typeInfoType);
            }
        }

        return factories.ToFrozenDictionary();
    }

    private static Func<TomlSerializerOptions, TomlTypeInfo> CreateTypeInfoFactory(Type typeInfoType)
    {
        try
        {
            var method = typeof(SerializingOptions)
                        .GetMethod(nameof(CreateTypeInfoFactoryCore), BindingFlags.Static | BindingFlags.NonPublic)!
                        .MakeGenericMethod(typeInfoType);
            return method.Invoke(null, null) as Func<TomlSerializerOptions, TomlTypeInfo>
                ?? throw new InvalidOperationException($"Failed to create TOML type info factory for '{typeInfoType.FullName}'.");
        }
        catch (TargetInvocationException ex)
        {
            throw new InvalidOperationException(
                $"Failed to create TOML type info factory for '{typeInfoType.FullName}'.", ex.InnerException ?? ex);
        }
    }

    private static Func<TomlSerializerOptions, TomlTypeInfo> CreateTypeInfoFactoryCore<TSelf>()
        where TSelf : TomlTypeInfo, ICollectableTypeInfo<TSelf>
        => options => TSelf.Create(options);

    private static bool ImplementsSelfFactory(Type type, Type genericInterfaceDefinition)
    {
        return type.GetInterfaces().Any(implemented =>
        {
            if (!implemented.IsGenericType) return false;
            if (implemented.GetGenericTypeDefinition() != genericInterfaceDefinition) return false;
            var arguments = implemented.GetGenericArguments();
            return arguments.Length == 1 && arguments[0] == type;
        });
    }

    #endregion


    private sealed class PolymorphicBaseConfigBuilder(Type baseType, string discriminatorPropertyName)
    {
        private readonly Dictionary<RegKey, Type> _derivedTypeByKey = [];
        private readonly Dictionary<Type, RegKey> _keyByDerivedType = [];
        private Type? _defaultDerivedType;

        public void AddKeyed(RegKey key, Type derivedType)
        {
            if (_derivedTypeByKey.ContainsKey(key))
            {
                throw new InvalidOperationException(
                    $"Multiple TOML derived types are registered with discriminator '{key}' for base '{baseType.FullName}'.");
            }

            if (_keyByDerivedType.ContainsKey(derivedType))
            {
                throw new InvalidOperationException(
                    $"TOML derived type '{derivedType.FullName}' is registered more than once with a discriminator for base '{baseType.FullName}'.");
            }

            _derivedTypeByKey[key] = derivedType;
            _keyByDerivedType[derivedType] = key;
        }

        public void SetDefault(Type derivedType)
        {
            if (_defaultDerivedType is not null)
            {
                throw new InvalidOperationException(
                    $"Multiple default TOML derived types are registered for base '{baseType.FullName}'.");
            }

            _defaultDerivedType = derivedType;
        }

        public PolymorphicBaseConfig Build() => new(
            baseType,
            discriminatorPropertyName,
            _derivedTypeByKey.ToFrozenDictionary(),
            _keyByDerivedType.ToFrozenDictionary(),
            _defaultDerivedType);
    }

    private sealed class CompositeTypeInfoResolver(
        FrozenDictionary<Type, Func<TomlSerializerOptions, TomlTypeInfo>> explicitTypeInfos,
        FrozenDictionary<Type, Func<TomlSerializerOptions, TomlTypeInfo>> polymorphicTypeInfos,
        Type? excludedExplicitType = null) : ITomlTypeInfoResolver, IExplicitExcludingTypeInfoResolver
    {
        public TomlTypeInfo? GetTypeInfo(Type type, TomlSerializerOptions options)
        {
            if (type != excludedExplicitType && explicitTypeInfos.TryGetValue(type, out var explicitFactory))
                return explicitFactory(options);

            return polymorphicTypeInfos.TryGetValue(type, out var polymorphicFactory)
                ? polymorphicFactory(options)
                : null;
        }

        public ITomlTypeInfoResolver ExcludeExplicit(Type excludedType) =>
            new CompositeTypeInfoResolver(explicitTypeInfos, polymorphicTypeInfos, excludedType);
    }
}
