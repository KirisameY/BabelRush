using BabelRushR.Core.GamePlay;
using BabelRushR.Game.GUI;
using BabelRushR.Game.GUI.Menu;
using BabelRushR.Mvvm.ViewModels;

using Godot;

namespace BabelRushR.Game;

public partial class Main : Node
{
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
        menu.StartGameRequested += ShowCharacterSelect;
        menu.QuitRequested      += () => GetTree().Quit();
        MountView(menu);
    }

    private void ShowCharacterSelect()
    {
        ClearActiveState();

        _selectionViewModel = new GameStartSelectionViewModel(GameStartInfos.Registry.Values);
        var select = CharacterSelectUI.New();
        select.ViewModel         =  _selectionViewModel;
        select.BackRequested     += ShowMainMenu;
        select.StartRunRequested += StartRun;
        MountView(select);
    }

    private void StartRun(GameStartInfo startInfo, ulong seed)
    {
        ClearActiveState();

        _gamePlay          = CommonGamePlay.Create(seed, startInfo);
        _gamePlayViewModel = new GamePlayViewModel(_gamePlay);

        var ui = GamePlayUI.New();
        ui.ShowReturnToMenu      =  true;
        ui.ViewModel             =  _gamePlayViewModel;
        ui.ReturnToMenuRequested += ShowMainMenu;
        MountView(ui);
    }

    private void MountView(Node view)
    {
        _currentView = view;
        AddChild(view);
    }

    private void ClearActiveState()
    {
        // 严格按 UI 解绑移除 → VM Dispose → GamePlay Dispose 的顺序回收。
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
