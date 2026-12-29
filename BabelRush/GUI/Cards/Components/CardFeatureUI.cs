using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Mvvm.ViewModels;

using Godot;

using JetBrains.Annotations;

using KirisameY.BindingBridge;
using KirisameY.GenericUtils;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.Cards.Components;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CardFeatureUI : Control
{
    #region Scene & Lifetime

    private CardFeatureUI() { }
    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Cards/Components/CardFeatureUI.tscn");
    public static CardFeatureUI New() => Scene.Instantiate<CardFeatureUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes & Properties

    private Label ValueLabel => field ??= GetNode<Label>("Label");

    private Optional<int> Value
    {
        get;
        [UsedImplicitly] set
        {
            if (field == value) return;
            field              = value;
            ValueLabel.Visible = value.HasValue;
            if (value.HasValue) ValueLabel.Text = value.Value.ToString();
        }
    }

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public CardFeatureViewModel? ViewModel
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
            Binder.BindPropertyOneWay(viewModel, vm => vm.Value, this, ui => ui.Value)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion
}
