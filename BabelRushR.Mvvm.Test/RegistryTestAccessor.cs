using System.Reflection;

using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Level;

using KirisameY.Registration.Data;
using KirisameY.Registration.Registry;

namespace BabelRushR.Mvvm.Test;

[CollectionDefinition("Registry", DisableParallelization = true)]
public sealed class RegistryCollection;

internal static class RegistryTestAccessor
{
    public static IDisposable IsolateStartRegistries(
        IEnumerable<GameStartInfo> startInfos,
        IEnumerable<IEntityType> entityTypes)
    {
        var isolateStarts = IsolateEntries(GameStartInfos.Registry);
        var isolateEntities = IsolateEntries(EntityType.Registry);
        var isolateLevels = IsolateEntries(LevelDefinition.Registry);
        var isolateCards = IsolateEntries(CardType.Registry);

        foreach (var info in startInfos)
            SetEntry(GameStartInfos.Registry, info.ID, info);
        foreach (var entityType in entityTypes)
            SetEntry(EntityType.Registry, entityType.ID, entityType);

        var freezeStarts = FreezeTemporarily(GameStartInfos.Registry);
        var freezeEntities = FreezeTemporarily(EntityType.Registry);
        var freezeLevels = FreezeTemporarily(LevelDefinition.Registry);
        var freezeCards = FreezeTemporarily(CardType.Registry);

        return new CompositeDisposable(
            freezeCards, freezeLevels, freezeEntities, freezeStarts,
            isolateCards, isolateLevels, isolateEntities, isolateStarts);
    }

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

    private sealed class CompositeDisposable(params IDisposable[] items) : IDisposable
    {
        public void Dispose()
        {
            foreach (var item in items)
                item.Dispose();
        }
    }
}
