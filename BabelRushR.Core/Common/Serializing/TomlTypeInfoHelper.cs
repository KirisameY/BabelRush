using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

using Tomlyn;
using Tomlyn.Serialization;

namespace BabelRushR.Core.Common.Serializing;

/// <summary>
/// 封装对 Tomlyn 内部 <c>TomlSerializer.ResolveTypeInfo</c> 的受控访问与按 options 缓存，
/// 以便自定义 <see cref="TomlTypeInfo{T}"/> 直接复用原生多态解析并保留原始文件位置信息。
/// </summary>
internal static class TomlTypeInfoHelper
{
    private static readonly Func<TomlSerializerOptions, Type, TomlTypeInfo> ResolveTypeInfoDelegate =
        CreateResolveDelegate();

    private static readonly ConditionalWeakTable<TomlSerializerOptions, ConcurrentDictionary<Type, TomlTypeInfo>> _typeInfoCache = [];
    private static readonly ConditionalWeakTable<TomlSerializerOptions, ConcurrentDictionary<Type, TomlTypeInfo>> _fallbackCache = [];

    public static TomlTypeInfo ResolveTypeInfo(TomlSerializerOptions options, Type type)
    {
        var cache = _typeInfoCache.GetOrCreateValue(options);
        return cache.GetOrAdd(type, t => ResolveTypeInfoDelegate(options, t));
    }

    public static TomlTypeInfo ResolveFallbackTypeInfo(TomlSerializerOptions options, Type excludedType)
    {
        var cache = _fallbackCache.GetOrCreateValue(options);
        return cache.GetOrAdd(excludedType, t =>
        {
            var fallbackOptions = options with
            {
                TypeInfoResolver = options.TypeInfoResolver is { } inner
                    ? new ExcludingTypeInfoResolver(inner, t)
                    : null,
            };
            return ResolveTypeInfoDelegate(fallbackOptions, t);
        });
    }

    private static Func<TomlSerializerOptions, Type, TomlTypeInfo> CreateResolveDelegate()
    {
        var method = typeof(TomlSerializer).GetMethod(
            "ResolveTypeInfo",
            BindingFlags.Static | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(TomlSerializerOptions), typeof(Type)],
            modifiers: null);

        if (method is null)
            throw new InvalidOperationException(
                "Tomlyn internal method 'TomlSerializer.ResolveTypeInfo(TomlSerializerOptions, Type)' was not found. "
              + "Please update TomlTypeInfoHelper for the current Tomlyn version.");

        return method.CreateDelegate<Func<TomlSerializerOptions, Type, TomlTypeInfo>>();
    }

    private sealed class ExcludingTypeInfoResolver(ITomlTypeInfoResolver inner, Type excluded) : ITomlTypeInfoResolver
    {
        public TomlTypeInfo? GetTypeInfo(Type type, TomlSerializerOptions options) =>
            type == excluded ? null : inner.GetTypeInfo(type, options);
    }
}
