using BabelRushR.Core.Entity;
using BabelRushR.Core.Scenery.Objects;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     场景物件到 VM 的类型分发表。
/// </summary>
public static class SceneObjectViewModels
{
    internal static TypeDispatch<ISceneObject, SceneObjectViewModel> Default { get; } = new();

    public static bool IsFrozen => Default.IsFrozen;

    public static void Register<T>(Func<T, SceneObjectViewModel> factory) where T : ISceneObject
        => Default.Register(factory);

    public static void Freeze() => Default.Freeze();

    public static SceneObjectViewModel Create(ISceneObject source) => Default.Create(source);

    /// <summary>
    ///     注册内建的原型并冻结分发表；必须在第一次查询之前调用。
    /// </summary>
    public static void Initialize()
    {
        if (Default.IsFrozen) return;

        Register<IEntity>(entity => new EntityViewModel(entity));
        Register<ISceneObject>(source => new PlainSceneObjectViewModel(source));
        Freeze();
    }
}
