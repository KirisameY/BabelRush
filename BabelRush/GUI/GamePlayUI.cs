using System;
using System.Collections.Generic;
using System.Globalization;

using BabelRushR.Game.Binding;
using BabelRushR.Game.GUI.Hand;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

namespace BabelRushR.Game.GUI;

public partial class GamePlayUI : Node
{
    #region Scene & Lifetime

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/GamePlayUI.tscn");
    public static GamePlayUI New() => Scene.Instantiate<GamePlayUI>();

    public event Action? ReturnToMenuRequested;

    public override void _Ready()
    {
        var translated = TranslationServer.Translate("core:ui.gameplay.return_to_menu");
        ReturnToMenuButton.Text     =  translated == "core:ui.gameplay.return_to_menu" ? "Main Menu" : translated;
        ReturnToMenuButton.Visible  =  ShowReturnToMenu;
        ReturnToMenuButton.Pressed  += () => ReturnToMenuRequested?.Invoke();
    }

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    public override void _Process(double delta) => ViewModel?.Update(delta);

    #endregion


    #region Nodes & Properties

    private SceneUI SceneUI => field ??= GetNode<SceneUI>("Scene");

    private HandCardsUI HandCardsUI => field ??= GetNode<HandCardsUI>("HUD/HandCardsUI");

    private Label TimeLabel => field ??= GetNode<Label>("HUD/TimeLabel");

    private Label DeltaTimeLabel => field ??= GetNode<Label>("HUD/DeltaTimeLabel");

    private Button ReturnToMenuButton => field ??= GetNode<Button>("HUD/ReturnToMenuButton");

    public bool ShowReturnToMenu
    {
        get;
        set
        {
            field = value;
            if (IsInsideTree())
                ReturnToMenuButton.Visible = value;
        }
    }

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public GamePlayViewModel? ViewModel
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (IsInsideTree()) Rebind();
            else Unbind();
        }
    }

    private void Rebind()
    {
        Unbind();
        if (ViewModel is not { } viewModel) return;

        _binds.AddRange(
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.Time, this, ui => ui.TimeLabel.Text, t => t.ToString("F2", CultureInfo.InvariantCulture)
            ),
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.DeltaTime, this, ui => ui.DeltaTimeLabel.Text, t => t.ToString("F3", CultureInfo.InvariantCulture)
            ),
            // Scene 被换掉时由这条自己推过去；SceneUI 会在它自己的 ViewModel setter 里重接集合绑定。
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.Scene, this, ui => ui.SceneUI.ViewModel!
            ),
            // 玩家状态整局不变，但手牌集合会持续增删；HandCardsUI 自己再对 Cards 做集合绑定。
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.CardDeck, this, ui => ui.HandCardsUI.ViewModel!
            )
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion
}
