using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using JetBrains.Annotations;

using KirisameY.BindingBridge;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.BattleSettlement;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class BattleSettlementOverlayUI : Control
{
    #region Scene & Lifetime

    private BattleSettlementOverlayUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/BattleSettlement/BattleSettlementOverlayUI.tscn");
    public static BattleSettlementOverlayUI New() => Scene.Instantiate<BattleSettlementOverlayUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private Control OverviewPanel => field ??= GetNode<Control>("Center/OverviewPanel");
    private VBoxContainer RewardList => field ??= GetNode<VBoxContainer>("Center/OverviewPanel/Margin/Content/RewardScroll/RewardList");
    private Button SkipAllButton => field ??= GetNode<Button>("Center/OverviewPanel/Margin/Content/SkipAllButton");
    private Control SubScreenHost => field ??= GetNode<Control>("Center/SubScreenHost");

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public BattleSettlementViewModel? ViewModel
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

    private BattleRewardViewModel? ActiveReward
    {
        get;
        [UsedImplicitly] set
        {
            if (ReferenceEquals(field, value)) return;
            field = value;
            MountSubScreen(value);
        }
    }

    private void Rebind()
    {
        Unbind();
        if (ViewModel is not { } viewModel) return;

        _binds.AddRange(
            Binder.BindCollection(viewModel.Rewards, RewardList, BattleRewardViews.EntryDispatch.Create),
            Binder.BindEvent(SkipAllButton, nameof(Button.Pressed), viewModel, vm => (Action)vm.SkipAll),
            Binder.BindPropertyOneWay(viewModel, vm => vm.ActiveReward, this, ui => ui.ActiveReward)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
        ActiveReward = null;
    }

    private Control? _activeSubView;

    private void MountSubScreen(BattleRewardViewModel? reward)
    {
        if (_activeSubView is { } oldView)
        {
            _activeSubView = null;
            if (oldView.GetParent() == SubScreenHost) SubScreenHost.RemoveChild(oldView);
            oldView.QueueFree();
        }

        if (reward is null)
        {
            OverviewPanel.Visible = true;
            SubScreenHost.Visible = false;
            return;
        }

        OverviewPanel.Visible = false;
        SubScreenHost.Visible = true;

        var nextView = BattleRewardViews.DetailDispatch.Create(reward);
        _activeSubView = nextView;
        SubScreenHost.AddChild(nextView);
    }

    #endregion
}
