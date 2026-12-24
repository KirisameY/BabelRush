using System;
using System.Collections.Generic;
using System.Globalization;

using BabelRushR.Game.Binding;
using BabelRushR.Game.GUI.Hand;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using JetBrains.Annotations;

using KirisameY.BindingBridge;

namespace BabelRushR.Game.GUI;

public partial class GamePlayUI : Node
{
    #region Scene & Lifetime

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/GamePlayUI.tscn");
    public static GamePlayUI New() => Scene.Instantiate<GamePlayUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private SceneUI SceneUI => field ??= GetNode<SceneUI>("Scene");
    private SceneCamera Camera => field ??= GetNode<SceneCamera>("Camera");
    private HandCardsUI HandCardsUI => field ??= GetNode<HandCardsUI>("HUD/HandCardsUI");
    private Label TimeLabel => field ??= GetNode<Label>("HUD/TimeLabel");
    private Label DeltaTimeLabel => field ??= GetNode<Label>("HUD/DeltaTimeLabel");
    private Button AbandonButton => field ??= GetNode<Button>("HUD/AbandonButton");
    private Control OverlayHost => field ??= GetNode<Control>("Overlay/OverlayHost");

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];
    private Control? _currentOverlayView;

    private IGamePlayOverlayViewModel? CurrentOverlay
    {
        get;
        [UsedImplicitly] set
        {
            if (ReferenceEquals(field, value)) return;
            field = value;
            MountOverlay(value);
        }
    }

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

        if (ViewModel is not { } viewModel)
        {
            AbandonButton.Visible = false;
            CurrentOverlay        = null;
            return;
        }

        AbandonButton.Visible = true;
        Camera.ResetSnap();
        _binds.AddRange(
            DataBinding.Binder.BindEvent(
                AbandonButton, nameof(Button.Pressed), viewModel, vm => (Action)vm.Abandon
            ),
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
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.PlayerPosition, Camera, camera => camera.TargetX
            ),
            // 玩家状态整局不变，但手牌集合会持续增删；HandCardsUI 自己再对 Cards 做集合绑定。
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.CardDeck, this, ui => ui.HandCardsUI.ViewModel!
            ),
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.CurrentOverlay, this, ui => ui.CurrentOverlay
            )
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
        CurrentOverlay = null;
        GetNodeOrNull<SceneCamera>("Camera")?.ResetSnap();
    }

    private void MountOverlay(IGamePlayOverlayViewModel? overlay)
    {
        if (_currentOverlayView is { } oldView)
        {
            _currentOverlayView = null;
            if (oldView.GetParent() == OverlayHost) OverlayHost.RemoveChild(oldView);
            oldView.QueueFree();
        }

        if (overlay is null) return;

        var nextView = GamePlayOverlayViews.Dispatch.Create(overlay);
        _currentOverlayView = nextView;
        OverlayHost.AddChild(nextView);
    }

    #endregion
}
