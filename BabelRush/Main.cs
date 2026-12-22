using System;
using System.Collections.Generic;

using BabelRushR.Core.App;
using BabelRushR.Core.App.States;
using BabelRushR.Game.Binding;
using BabelRushR.Game.GUI;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using JetBrains.Annotations;

using KirisameY.BindingBridge;

namespace BabelRushR.Game;

public partial class Main : Node
{
    #region Lifetime

    public override void _Ready()
    {
        _app          = new CommonApp(new MainMenuAppState());
        _appViewModel = new AppViewModel(_app);
        _binds.AddRange(
            DataBinding.Binder.BindPropertyOneWay(
                _appViewModel, vm => vm.CurrentScreen, this, ui => ui.CurrentScreen
            ),
            DataBinding.Binder.BindEvent(
                _appViewModel, nameof(AppViewModel.QuitRequested), this, ui => (Action)ui.QuitGame
            )
        );
    }

    public override void _Process(double delta) => _appViewModel?.Update(delta);

    public override void _ExitTree()
    {
        // 严格按解除绑定 → 卸载视图触发节点 Unbind → AppViewModel Dispose → CommonApp Dispose 顺序回收。
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();

        CurrentScreen = null;

        _appViewModel?.Dispose();
        _appViewModel = null;

        _app?.Dispose();
        _app = null;
    }

    #endregion


    #region Host & Screens

    private readonly List<IBindHandle> _binds = [];
    private CommonApp? _app;
    private AppViewModel? _appViewModel;
    private Node? _currentView;

    private IScreenViewModel? CurrentScreen
    {
        get;
        [UsedImplicitly] set
        {
            if (ReferenceEquals(field, value)) return;
            field = value;
            MountScreen(value);
        }
    }

    private void QuitGame() => GetTree().Quit();

    private void MountScreen(IScreenViewModel? screen)
    {
        if (_currentView is { } oldView)
        {
            _currentView = null;
            RemoveChild(oldView);
            oldView.QueueFree();
        }

        if (screen is null) return;

        var nextView = ScreenViews.Dispatch.Create(screen);
        _currentView = nextView;
        AddChild(nextView);
    }

    #endregion
}
