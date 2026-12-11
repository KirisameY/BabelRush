using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     场景的视图代理：把 <see cref="IScene.Objects"/> 包装成 <see cref="SceneObjectViewModel"/> 的可通知集合。
/// </summary>
/// <remarks>
///     集合翻译交给 <see cref="CollectionWrapper.Collection"/>；本 VM 只负责选择包装类型并暴露源场景。
///     <see cref="Objects"/> 底层是字典值视图，<b>顺序无关</b>，视图不应依赖遍历顺序。<br/>
///     <paramref name="dispatch"/> 供测试接入自己的分发表；生产用 <see cref="SceneObjectViewModels"/> 的默认表。
/// </remarks>
public sealed class SceneViewModel(
    IScene scene, TypeDispatch<ISceneObject, SceneObjectViewModel>? dispatch = null) : ViewModelBase
{
    private readonly TypeDispatch<ISceneObject, SceneObjectViewModel> _dispatch =
        dispatch ?? SceneObjectViewModels.Default;

    public IScene SourceScene => scene;

    /// <summary>
    ///     场景中的全部物件。
    /// </summary>
    /// <remarks>
    ///     <b>顺序无关</b>：底层是字典的值视图，视图不应依赖遍历顺序。
    /// </remarks>
    public IReadOnlyNotifiableCollection<SceneObjectViewModel> Objects => field ??= CollectionWrapper.Collection(
        scene.Objects, _dispatch.Create, Track
    );
}
