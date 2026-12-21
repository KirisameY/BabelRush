using System;
using System.Collections.Generic;

using BabelRushR.Core.GamePlay;
using BabelRushR.Game.Binding;
using BabelRushR.Game.GUI;
using BabelRushR.Game.GUI.Menu;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

namespace BabelRushR.Game;

public partial class Main : Node
{
    private readonly List<IBindHandle> _viewBinds = [];
    private Node? _currentView;
    private GameStartSelectionViewModel? _selectionViewModel;
    private GamePlayViewModel? _gamePlayViewModel;
    private CommonGamePlay? _gamePlay;

    public override void _Ready() => ShowMainMenu();

    public override void _ExitTree() => ClearActiveState();

    private void ShowMainMenu()
    {
        ClearActiveState();

        var menu = MainMenuUI.New();
        _viewBinds.AddRange(
            DataBinding.Binder.BindEvent(menu, nameof(MainMenuUI.StartGameRequested), this, self => (Action)self.ShowCharacterSelect),
            DataBinding.Binder.BindEvent(menu, nameof(MainMenuUI.QuitRequested), this, self => (Action)self.QuitGame)
        );
        MountView(menu);
    }

    private void ShowCharacterSelect()
    {
        ClearActiveState();

        _selectionViewModel = new GameStartSelectionViewModel(GameStartInfos.Registry.Values);
        var select = CharacterSelectUI.New();
        select.ViewModel = _selectionViewModel;
        _viewBinds.AddRange(
            DataBinding.Binder.BindEvent(select, nameof(CharacterSelectUI.BackRequested), this, self => (Action)self.ShowMainMenu),
            DataBinding.Binder.BindEvent(select, nameof(CharacterSelectUI.StartRunRequested), this, self => (Action<GameStartInfo, ulong>)self.StartRun)
        );
        MountView(select);
    }

    private void StartRun(GameStartInfo startInfo, ulong seed)
    {
        ClearActiveState();

        _gamePlay          = CommonGamePlay.Create(seed, startInfo);
        _gamePlayViewModel = new GamePlayViewModel(_gamePlay);

        var ui = GamePlayUI.New();
        ui.ShowReturnToMenu = true;
        ui.ViewModel        = _gamePlayViewModel;
        _viewBinds.Add(
            DataBinding.Binder.BindEvent(ui, nameof(GamePlayUI.ReturnToMenuRequested), this, self => (Action)self.ShowMainMenu)
        );
        MountView(ui);
    }

    private void QuitGame() => GetTree().Quit();

    private void MountView(Node view)
    {
        _currentView = view;
        AddChild(view);
    }

    private void ClearActiveState()
    {
        // 严格按解除事件绑定 → UI 解绑移除 → VM Dispose → GamePlay Dispose 的顺序回收。
        _viewBinds.ForEach(b => b.Dispose());
        _viewBinds.Clear();

        if (_currentView is { } view)
        {
            _currentView = null;
            if (view is GamePlayUI gamePlayUI) gamePlayUI.ViewModel = null;
            else if (view is CharacterSelectUI selectUI) selectUI.ViewModel = null;
            RemoveChild(view);
            view.QueueFree();
        }

        _selectionViewModel?.Dispose();
        _selectionViewModel = null;

        _gamePlayViewModel?.Dispose();
        _gamePlayViewModel = null;

        _gamePlay?.Dispose();
        _gamePlay = null;
    }
}
