using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

using Tomlyn;
using Tomlyn.Serialization;

namespace BabelRushR.Core.Common.Serializing;

internal interface IExplicitExcludingTypeInfoResolver
{
    ITomlTypeInfoResolver ExcludeExplicit(Type excludedType);
}

/// <summary>
/// 封装对 Tomlyn 内部 <c>TomlSerializer.ResolveTypeInfo</c> 与 <c>TomlReader</c> 缓冲方法的受控访问，
/// 以便自定义 <see cref="TomlTypeInfo{T}"/> 直接复用原生多态/回放解析并保留原始文件位置信息。
/// </summary>
internal static class TomlTypeInfoHelper
{
    private static readonly Func<TomlSerializerOptions, Type, TomlTypeInfo> ResolveTypeInfoDelegate =
        CreateResolveDelegate();

    private static readonly Func<TomlReader, object> CaptureCurrentValueToBufferDelegate =
        CreateCaptureBufferDelegate();

    private static readonly Func<object, string?, TomlReader> CreateReaderFromBufferDelegate =
        CreateReaderFromBufferDelegateFactory();

    private static readonly ConditionalWeakTable<TomlSerializerOptions, ConcurrentDictionary<Type, TomlTypeInfo>> _typeInfoCache = [];
    private static readonly ConditionalWeakTable<TomlSerializerOptions, ConcurrentDictionary<Type, TomlTypeInfo>> _fallbackCache = [];
    private static readonly ConditionalWeakTable<TomlSerializerOptions, ConcurrentDictionary<Type, TomlTypeInfo>> _underlyingCache = [];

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
            var fallbackResolver = options.TypeInfoResolver switch
            {
                IExplicitExcludingTypeInfoResolver composite => composite.ExcludeExplicit(t),
                { } inner                                      => new ExcludingTypeInfoResolver(inner, t),
                null                                           => null,
            };
            var fallbackOptions = options with { TypeInfoResolver = fallbackResolver };
            return ResolveTypeInfoDelegate(fallbackOptions, t);
        });
    }

    public static TomlTypeInfo ResolveUnderlyingTypeInfo(TomlSerializerOptions options, Type excludedType)
    {
        var cache = _underlyingCache.GetOrCreateValue(options);
        return cache.GetOrAdd(excludedType, t =>
        {
            var underlyingOptions = options with
            {
                TypeInfoResolver = options.TypeInfoResolver is { } inner
                    ? new ExcludingTypeInfoResolver(inner, t)
                    : null,
            };
            return ResolveTypeInfoDelegate(underlyingOptions, t);
        });
    }

    public static object CaptureCurrentValueToBuffer(TomlReader reader) =>
        CaptureCurrentValueToBufferDelegate(reader);

    public static TomlReader CreateReaderFromBuffer(object buffer, string? filteredPropertyName) =>
        CreateReaderFromBufferDelegate(buffer, filteredPropertyName);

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

    private static Func<TomlReader, object> CreateCaptureBufferDelegate()
    {
        var method = typeof(TomlReader).GetMethod(
            "CaptureCurrentValueToBuffer",
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);

        if (method is null)
            throw new InvalidOperationException(
                "Tomlyn internal method 'TomlReader.CaptureCurrentValueToBuffer()' was not found. "
              + "Please update TomlTypeInfoHelper for the current Tomlyn version.");

        var readerParam = Expression.Parameter(typeof(TomlReader), "reader");
        var call = Expression.Call(readerParam, method);
        return Expression.Lambda<Func<TomlReader, object>>(Expression.Convert(call, typeof(object)), readerParam).Compile();
    }

    private static Func<object, string?, TomlReader> CreateReaderFromBufferDelegateFactory()
    {
        var bufferType = typeof(TomlReader).Assembly.GetType("Tomlyn.Serialization.TomlReaderBuffer");
        var method = bufferType is null
            ? null
            : typeof(TomlReader).GetMethod(
                "Create",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: [bufferType, typeof(string)],
                modifiers: null);

        if (bufferType is null || method is null)
            throw new InvalidOperationException(
                "Tomlyn internal method 'TomlReader.Create(TomlReaderBuffer, string)' was not found. "
              + "Please update TomlTypeInfoHelper for the current Tomlyn version.");

        var bufferParam = Expression.Parameter(typeof(object), "buffer");
        var filterParam = Expression.Parameter(typeof(string), "filteredPropertyName");
        var call = Expression.Call(method, Expression.Convert(bufferParam, bufferType), filterParam);
        return Expression.Lambda<Func<object, string?, TomlReader>>(call, bufferParam, filterParam).Compile();
    }

    private sealed class ExcludingTypeInfoResolver(ITomlTypeInfoResolver inner, Type excluded) : ITomlTypeInfoResolver
    {
        public TomlTypeInfo? GetTypeInfo(Type type, TomlSerializerOptions options) =>
            type == excluded ? null : inner.GetTypeInfo(type, options);
    }
}
