using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     没有专门呈现原型的场景物件使用这个代理；视图通常不为它建节点。
/// </summary>
public sealed class PlainSceneObjectViewModel(ISceneObject source) : SceneObjectViewModel(source);
