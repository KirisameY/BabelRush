using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;

using Godot;

using KirisameY.BindingBridge;

namespace BabelRushR.Game.GUI.Menu;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class MainMenuUI : Control
{
    #region Scene & Lifetime

    private MainMenuUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Menu/MainMenuUI.tscn");
    public static MainMenuUI New() => Scene.Instantiate<MainMenuUI>();

    public event Action? StartGameRequested;
    public event Action? QuitRequested;

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private Button StartGameButton => field ??= GetNode<Button>("Center/Panel/StartGameButton");
    private Button QuitButton => field ??= GetNode<Button>("Center/Panel/QuitButton");

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    private void Rebind()
    {
        Unbind();
        _binds.AddRange(
            DataBinding.Binder.BindEvent(StartGameButton, nameof(Button.Pressed), this, ui => (Action)ui.OnStartGamePressed),
            DataBinding.Binder.BindEvent(QuitButton, nameof(Button.Pressed), this, ui => (Action)ui.OnQuitPressed)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    private void OnStartGamePressed() => StartGameRequested?.Invoke();

    private void OnQuitPressed() => QuitRequested?.Invoke();

    #endregion
}
