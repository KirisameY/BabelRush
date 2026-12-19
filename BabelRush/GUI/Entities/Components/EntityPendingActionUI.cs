using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using JetBrains.Annotations;

using KirisameY.BindingBridge;
using KirisameY.GenericUtils;

namespace BabelRushR.Game.GUI.Entities.Components;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class EntityPendingActionUI : Node2D
{
    #region Scene & Lifetime

    private EntityPendingActionUI() { }

    public override void _EnterTree() => Rebind();
    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes & Properties

    private ProgressBar ProgressBar => field ??= GetNode<ProgressBar>("ProgressBar");
    private Label CountdownLabel => field ??= GetNode<Label>("CountdownLabel");
    private Label ActionLabel => field ??= GetNode<Label>("ActionLabel");

    private double Remaining
    {
        get;
        [UsedImplicitly] set
        {
            field = value;
            CountdownLabel.Text = $"{value:0.0}s";
        }
    } = double.NaN;

    private Optional<int> ActionValue
    {
        get;
        [UsedImplicitly] set
        {
            field = value;
            UpdateActionLabel();
        }
    }

    private void UpdateActionLabel()
    {
        if (ViewModel is not { } vm) return;
        var key = vm.Action.TypeID.Key;
        ActionLabel.Text = ActionValue.HasValue ? $"{key} {ActionValue.Value}" : key;
    }

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public EntityPendingActionViewModel? ViewModel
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
            Visible = false;
            return;
        }

        Visible = true;
        UpdateActionLabel();

        _binds.AddRange(
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.Progress, this, ui => ui.ProgressBar.Value
            ),
            DataBinding.Binder.BindPropertyOneWay(
                viewModel, vm => vm.Remaining, this, ui => ui.Remaining
            ),
            DataBinding.Binder.BindPropertyOneWay(
                viewModel.Action, a => a.Value, this, ui => ui.ActionValue
            )
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
        Visible = false;
    }

    #endregion
}
