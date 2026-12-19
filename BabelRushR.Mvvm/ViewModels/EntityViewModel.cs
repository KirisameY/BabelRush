using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.Entity;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     单个实体的视图代理：把 <see cref="IEntity"/> 面向逻辑的数据形态翻译成视图直接可用的形态。
/// </summary>
/// <remarks>
///     与 Core 一一对应，实例由 <see cref="SceneViewModel"/> 独占创建与释放，
///     以保证同一个实体在整棵 VM 树里只有一份代理。
/// </remarks>
public sealed class EntityViewModel(IEntity entity) : SceneObjectViewModel(entity)
{
    /// <summary>
    ///     Core 属性名 → 该变化引发的更新与需要一并通知的属性名。
    /// </summary>
    /// <remarks>
    ///     Core 只发它自己那层属性的变化，派生量（比例之类）与计算属性都要在这里接出来。
    ///     本 VM 的值都是现取的，无需就地更新，所以更新列表一律为空。
    /// </remarks>
    private static readonly PropertyChangeReactor<EntityViewModel> Reactions = new(
        new Dictionary<string, (ImmutableArray<Action<EntityViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(IEntity.IsAlive)]       = ([], [nameof(IsAlive)]),
            [nameof(IEntity.PendingAction)] = ([UpdatePendingAction], [nameof(PendingAction), nameof(HasPendingAction)]),
        }.ToFrozenDictionary()
    );

    private readonly IEntity _entity = entity;
    private EntityPendingActionViewModel? _pendingAction;

    public IEntity SourceEntity => _entity;

    public HealthBarViewModel HealthBar => field ??= Track(new HealthBarViewModel(_entity.Health));

    public EntityPendingActionViewModel? PendingAction
    {
        get
        {
            if (_entity.PendingAction is not { } current)
            {
                if (_pendingAction is not null) ReplacePendingAction(null);
                return null;
            }
            if (!ReferenceEquals(_pendingAction?.Source, current))
                ReplacePendingAction(new EntityPendingActionViewModel(current));
            return _pendingAction;
        }
    }

    public bool HasPendingAction => PendingAction is not null;

    public bool IsAlive => _entity.IsAlive;

    protected override void React(string? propertyName)
    {
        base.React(propertyName);
        Reactions.Forward(propertyName, this, OnPropertyChanged);
    }

    private static void UpdatePendingAction(EntityViewModel instance)
    {
        var current = instance._entity.PendingAction;
        if (ReferenceEquals(instance._pendingAction?.Source, current)) return;
        instance.ReplacePendingAction(current is null ? null : new EntityPendingActionViewModel(current));
    }

    private void ReplacePendingAction(EntityPendingActionViewModel? next)
    {
        var old = _pendingAction;
        _pendingAction = next is null ? null : Track(next);
        if (old is null) return;
        Untrack(old);
        old.Dispose();
    }
}
