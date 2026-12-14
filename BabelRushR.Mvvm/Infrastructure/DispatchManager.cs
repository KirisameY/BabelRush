using System.Reflection;
using System.Runtime.CompilerServices;

using BabelRushR.Core.Common;

namespace BabelRushR.Mvvm.Infrastructure;

/// <summary>
///     所有分发表的注册与生命周期管理：表由这里创建，<see cref="Initialize"/> 发现并初始化容器后统一冻结。
/// </summary>
public static class DispatchManager
{
    private enum State
    {
        Created,
        Initializing,
        Initialized
    }

    private static readonly List<IDispatch> Dispatches = [];
    private static State _state;

    public static bool IsInitialized => _state is State.Initialized;

    public static TypeDispatch<TSource, TResult> Create<TSource, TResult>(
        Action<TypeDispatch<TSource, TResult>>? configure = null)
        where TSource : class
        where TResult : class
    {
        if (_state is State.Initialized)
            throw new InvalidOperationException("Dispatch manager is already initialized.");

        var dispatch = new TypeDispatch<TSource, TResult>();
        configure?.Invoke(dispatch);
        Dispatches.Add(dispatch);
        return dispatch;
    }

    /// <summary>
    ///     触发所有 <see cref="DispatchContainerAttribute"/> 容器的静态初始化，然后冻结全部已创建的分发表。
    /// </summary>
    public static void Initialize()
    {
        if (_state is not State.Created)
            throw new InvalidOperationException("Dispatch manager is already initialized.");

        _state = State.Initializing;
        foreach (var type in AttributedTypeScanner.FindTypesWithAttribute<DispatchContainerAttribute>())
        {
            ValidateContainer(type);
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        }

        Dispatches.ForEach(dispatch => dispatch.Freeze());
        _state = State.Initialized;
    }

    private static void ValidateContainer(Type type)
    {
        if (!type.IsAbstract || !type.IsSealed || type.IsGenericType)
            throw new InvalidOperationException($"Dispatch container '{type.FullName}' must be a non-generic static class.");

        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var hasDispatch = type.GetFields(flags).Any(field => typeof(IDispatch).IsAssignableFrom(field.FieldType))
                       || type.GetProperties(flags).Any(property => typeof(IDispatch).IsAssignableFrom(property.PropertyType));
        if (!hasDispatch)
            throw new InvalidOperationException($"Dispatch container '{type.FullName}' must declare a static dispatch.");
    }
}
