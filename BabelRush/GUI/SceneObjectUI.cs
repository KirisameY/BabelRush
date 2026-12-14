using BabelRushR.Mvvm.ViewModels;

using Godot;

namespace BabelRushR.Game.GUI;

/// <summary>
///     场景物件节点原型的基类：与 <see cref="SceneObjectViewModel"/> 一一对应。
/// </summary>
public abstract partial class SceneObjectUI : Node2D
{
    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    protected abstract void Rebind();

    protected abstract void Unbind();
}
