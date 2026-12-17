using BabelRushR.Core.Common;

using Microsoft.Extensions.Logging;

using ZLogger;

namespace BabelRushR.Mvvm.Infrastructure;

/// <summary>
///     按来源对象的运行时类型做分发的表：注册的是「可作为来源的类型」，查找时取最具体的注册项。
/// </summary>
/// <remarks>
///     注册项之间的顺序是 <see cref="Type.IsAssignableFrom"/> 的偏序：A 比 B 具体当且仅当 B 可从 A 赋值。
///     冻结前只允许注册、冻结后才允许查询；冻结后解析结果按运行时类型缓存，不会再失效。<br/>
///     同一个对象同时满足两个不可比的注册时无法判定谁更具体，取排序靠后的一个并记一条警告。
/// </remarks>
public sealed class TypeDispatch<TSource, TResult> : IDispatch
    where TSource : class
    where TResult : class
{
    // ReSharper disable once StaticMemberInGenericType
    private static readonly ILogger Logger = Logging.Logger(typeof(TypeDispatch<,>));

    private readonly Dictionary<Type, Func<TSource, TResult?>> _entries = [];
    private readonly Dictionary<Type, Func<TSource, TResult?>?> _cache = [];
    private Type[]? _order;

    public bool IsFrozen => _order is not null;

    /// <summary>冻结后的查找顺序，由宽到专。</summary>
    public IReadOnlyList<Type> Order => _order ?? [];

    public void Register<T>(Func<T, TResult?> factory) where T : TSource
    {
        if (IsFrozen) throw new InvalidOperationException("Dispatch table is already frozen.");
        if (!_entries.TryAdd(typeof(T), source => factory((T)source)))
            throw new InvalidOperationException($"Type '{typeof(T)}' is already registered.");
    }

    public void Freeze()
    {
        if (IsFrozen) throw new InvalidOperationException("Dispatch table is already frozen.");
        _order = BuildOrder([.. _entries.Keys]);
    }

    public TResult Create(TSource source)
    {
        if (!TryCreate(source, out var result) || result is null)
            throw new InvalidOperationException($"No dispatch entry could produce a result for '{source.GetType()}'.");
        return result;
    }

    public bool TryCreate(TSource source, out TResult? result)
    {
        if (_order is null) throw new InvalidOperationException("Dispatch table is not frozen.");

        var runtimeType = source.GetType();
        if (!_cache.TryGetValue(runtimeType, out var factory))
            _cache[runtimeType] = factory = Resolve(runtimeType);

        result = factory?.Invoke(source);
        return factory is not null;
    }

    private Func<TSource, TResult?>? Resolve(Type runtimeType)
    {
        var best = -1;
        for (var i = _order!.Length - 1; i >= 0; i--)
        {
            if (!_order[i].IsAssignableFrom(runtimeType)) continue;
            if (best < 0)
            {
                best = i;
                continue;
            }
            // 反向扫描到这里，当前项只可能更宽或与 best 不可比；更宽是正常情况。
            if (_order[i].IsAssignableFrom(_order[best])) continue;

            Logger.ZLogWarning(
                $"Ambiguous dispatch for '{runtimeType:@RuntimeType}': '{_order[best]:@First}' and '{_order[i]:@Second}' both match; using the first"
            );
        }
        return best < 0 ? null : _entries[_order[best]];
    }

    private static Type[] BuildOrder(Type[] types)
    {
        // 先按稳定键排序，保证不可比节点之间的相对顺序跨进程一致。
        types =
        [
            .. types
              .OrderBy(type => type.Assembly.GetName().Name ?? string.Empty, StringComparer.Ordinal)
              .ThenBy(type => type.FullName ?? type.Name, StringComparer.Ordinal)
        ];

        var successors = types.Select(_ => new List<int>()).ToArray();
        var inDegrees = new int[types.Length];

        for (var a = 0; a < types.Length; a++)
        {
            for (var b = 0; b < types.Length; b++)
            {
                if (a == b || !types[b].IsAssignableFrom(types[a])) continue; // a 比 b 专 → b 必须在 a 前
                successors[b].Add(a);
                inDegrees[a]++;
            }
        }

        var ordered = new List<Type>(types.Length);
        var ready = new SortedSet<int>();
        for (var i = 0; i < types.Length; i++)
        {
            if (inDegrees[i] == 0) ready.Add(i);
        }

        while (ready.Count > 0)
        {
            var i = ready.Min;
            ready.Remove(i);
            ordered.Add(types[i]);
            foreach (var next in successors[i])
            {
                if (--inDegrees[next] == 0) ready.Add(next);
            }
        }

        if (ordered.Count != types.Length) throw new InvalidOperationException("Dispatch order has a cycle.");
        return [.. ordered];
    }
}