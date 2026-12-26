using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

namespace BabelRushR.Core.Data;

public sealed class CodeRegistrationContext
{
    private bool _active = true;

    internal CodeRegistrationContext() { }

    internal bool IsActive => _active;

    internal void Deactivate() => _active = false;

    internal void EnsureActive()
    {
        if (!_active) throw new InvalidOperationException("Code registration context is no longer active.");
    }

    public IRegisterTarget<T> Target<T>(IEnumerableRegistry<T> registry)
    {
        EnsureActive();
        var registrant = DataRegistrationManager.GetCodeRegistrant(registry);
        return new ScopedRegisterTarget<T>(this, registrant.Target);
    }

    public void Register<T>(IEnumerableRegistry<T> registry, IRegistrant<T> registrant) =>
        registrant.AcceptTarget(Target(registry));

    public bool Add<T>(IEnumerableRegistry<T> registry, RegKey key, T item) =>
        Target(registry).AddItem(key, item);

    public void AddOrOverwrite<T>(IEnumerableRegistry<T> registry, RegKey key, T item) =>
        Target(registry).AddOrOverwriteItem(key, item);

    private sealed class ScopedRegisterTarget<T>(CodeRegistrationContext context, IRegisterTarget<T> inner) : IRegisterTarget<T>
    {
        public bool IsAvailableToRegister => context.IsActive && inner.IsAvailableToRegister;

        public bool AddItem(RegKey key, T item)
        {
            context.EnsureActive();
            return inner.AddItem(key, item);
        }

        public void AddOrOverwriteItem(RegKey key, T item)
        {
            context.EnsureActive();
            inner.AddOrOverwriteItem(key, item);
        }
    }
}

internal sealed class CodeRegistrant<T> : IRegistrant<T>
{
    private IRegisterTarget<T>? _target;

    public IRegisterTarget<T> Target =>
        _target ?? throw new InvalidOperationException($"Code registrant for '{typeof(T).Name}' has no target.");

    public void AcceptTarget(IRegisterTarget<T> target)
    {
        if (_target is not null) throw new InvalidOperationException("Code registrant already has a target.");
        _target = target;
    }
}
