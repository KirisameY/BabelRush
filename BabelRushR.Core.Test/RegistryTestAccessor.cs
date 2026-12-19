using System.Reflection;

using KirisameY.Registration.Data;
using KirisameY.Registration.Registry;

namespace BabelRushR.Core.Test;

internal static class RegistryTestAccessor
{
    public static IDisposable FreezeTemporarily<T>(IEnumerableRegistry<T> registry)
    {
        var innerProperty = GetInnerRegisterProperty<T>(registry);
        if (innerProperty?.GetValue(registry) is not MutableRegistry<T> mutable)
        {
            return new ActionDisposable(() => { });
        }

        var regDict = GetRegDict(mutable);
        var fallback = GetFallback(mutable);
        var frozen = (IEnumerableRegistry<T>)Activator.CreateInstance(
            typeof(FrozenRegistry<T>),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            [new Dictionary<RegKey, T>(regDict), fallback],
            null
        )!;

        innerProperty.SetValue(registry, frozen);
        return new ActionDisposable(() => innerProperty.SetValue(registry, mutable));
    }

    public static void SetEntry<T>(IEnumerableRegistry<T> registry, RegKey key, T value)
    {
        var innerProperty = GetInnerRegisterProperty<T>(registry);
        if (innerProperty?.GetValue(registry) is not MutableRegistry<T> mutable)
            throw new InvalidOperationException($"Registry for {typeof(T).Name} is already frozen.");

        GetRegDict(mutable)[key] = value;
    }

    public static IDisposable IsolateEntries<T>(IEnumerableRegistry<T> registry)
    {
        var innerProperty = GetInnerRegisterProperty<T>(registry);
        if (innerProperty?.GetValue(registry) is not MutableRegistry<T> mutable)
        {
            return new ActionDisposable(() => { });
        }

        var regDict = GetRegDict(mutable);
        var snapshot = new Dictionary<RegKey, T>(regDict);
        return new ActionDisposable(() =>
        {
            regDict.Clear();
            foreach (var (key, value) in snapshot)
            {
                regDict[key] = value;
            }
        });
    }

    private static PropertyInfo? GetInnerRegisterProperty<T>(IEnumerableRegistry<T> registry)
    {
        var proxyType = typeof(MutableRegistry<>).Assembly.GetType("KirisameY.Registration.Registering.PreFrozenRegisterProxy`1")!
                                               .MakeGenericType(typeof(T));
        if (!proxyType.IsInstanceOfType(registry)) return null;

        return proxyType.GetProperty("InnerRegister", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingMemberException(proxyType.FullName, "InnerRegister");
    }

    private static Dictionary<RegKey, T> GetRegDict<T>(MutableRegistry<T> mutable)
    {
        var field = typeof(MutableRegistry<T>).GetField("_regDict", BindingFlags.Instance | BindingFlags.NonPublic)
                 ?? throw new MissingFieldException(typeof(MutableRegistry<T>).FullName, "_regDict");
        return (Dictionary<RegKey, T>)field.GetValue(mutable)!;
    }

    private static Func<RegKey, T> GetFallback<T>(MutableRegistry<T> mutable)
    {
        var field = typeof(MutableRegistry<T>).GetField("<fallback>P", BindingFlags.Instance | BindingFlags.NonPublic)
                 ?? throw new MissingFieldException(typeof(MutableRegistry<T>).FullName, "<fallback>P");
        return (Func<RegKey, T>)field.GetValue(mutable)!;
    }

    private sealed class ActionDisposable(Action onDispose) : IDisposable
    {
        private Action? _onDispose = onDispose;

        public void Dispose() => Interlocked.Exchange(ref _onDispose, null)?.Invoke();
    }
}
