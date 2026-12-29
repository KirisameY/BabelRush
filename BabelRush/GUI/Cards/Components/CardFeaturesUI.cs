using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;
using KirisameY.NotifiableCollections.Collections;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.Cards.Components;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CardFeaturesUI : VBoxContainer
{
    #region Lifetime

    private CardFeaturesUI() { }

    public override void _EnterTree() => Rebind();
    public override void _ExitTree() => Unbind();

    public override void _Ready()
    {
        if (FindChild("_preview") is { } preview)
        {
            RemoveChild(preview);
            preview.QueueFree();
        }
    }

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public IReadOnlyNotifiableList<CardFeatureViewModel>? ViewModel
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
            Binder.BindCollection(viewModel, this, CreateFeatureUI)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    private static CardFeatureUI CreateFeatureUI(CardFeatureViewModel feature)
    {
        var ui = CardFeatureUI.New();
        ui.ViewModel = feature;
        return ui;
    }

    #endregion
}
