using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.Scenery.Objects;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     场景物件的视图代理基类：所有场景物件共有的属性变化在这里统一接出来。
/// </summary>
/// <remarks>
///     具体 VM 由 <see cref="SceneObjectViewModels"/> 按来源类型创建；派生类覆写 <see cref="React"/> 接自己的属性。
/// </remarks>
public abstract class SceneObjectViewModel : ViewModelBase
{
    private static readonly PropertyChangeReactor<SceneObjectViewModel> Reactions = new(
        new Dictionary<string, (ImmutableArray<Action<SceneObjectViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(ISceneObject.Position)] = ([], [nameof(Position)]),
        }.ToFrozenDictionary()
    );

    protected SceneObjectViewModel(ISceneObject source)
    {
        SourceObject = source;
        Track(source.Subscribe((_, args) => React(args.PropertyName)));
    }

    public ISceneObject SourceObject { get; }

    public double Position => SourceObject.Position;

    protected virtual void React(string? propertyName) => Reactions.Forward(propertyName, this, OnPropertyChanged);
}
