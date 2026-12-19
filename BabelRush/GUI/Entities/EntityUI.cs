using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;
using BabelRushR.Game.GUI.Entities.Components;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

namespace BabelRushR.Game.GUI.Entities;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class EntityUI : SceneObjectUI
{
    #region Scene & Lifetime

    private EntityUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Entities/EntityUI.tscn");
    public static EntityUI New() => Scene.Instantiate<EntityUI>();

    #endregion


    #region Nodes & Properties

    private HealthBar HealthBar => field ??= GetNode<HealthBar>("HealthBar");
    private EntityPendingActionUI PendingActionUI => field ??= GetNode<EntityPendingActionUI>("EntityPendingActionUI");

    public double PositionX
    {
        get => Position.X;
        set => Position = Position with { X = (float)value };
    }

    #endregion

    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public EntityViewModel? ViewModel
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

    protected override void Rebind()
    {
        Unbind();
        if (ViewModel is not { } viewModel) return;

        // MaxHP 必须先于 HP：Range 会把 Value 钳进 [MinValue, MaxValue]，而改动 MaxValue 不会重新推一次 Value，
        // 反过来的话血量超过初始上限时进度条会停错位置。
        _binds.AddRange(
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.HealthBar, this, ui => ui.HealthBar.ViewModel
            ),
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.PendingAction, this, ui => ui.PendingActionUI.ViewModel
            ),
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.Position, this, ui => ui.PositionX
            )
        );
    }

    protected override void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion
}
