using BabelRushR.Core.Entity;
using BabelRushR.Core.Scenery.Objects;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     场景物件到 VM 的类型分发表。
/// </summary>
[DispatchContainer]
public static class SceneObjectViewModels
{
    public static TypeDispatch<ISceneObject, SceneObjectViewModel> Dispatch { get; } =
        DispatchManager.Create<ISceneObject, SceneObjectViewModel>(dispatch =>
        {
            dispatch.Register<IEntity>(entity => new EntityViewModel(entity));
            dispatch.Register<ISceneObject>(source => new PlainSceneObjectViewModel(source));
        });
}
