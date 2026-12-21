using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Mvvm.ViewModels;

using Godot;

using JetBrains.Annotations;

using KirisameY.BindingBridge;
using KirisameY.Registration.Data;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.Menu.Components;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CharacterOptionButtonUI : Button
{
    #region Scene & Lifetime

    private CharacterOptionButtonUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Menu/Components/CharacterOptionButtonUI.tscn");
    public static CharacterOptionButtonUI New() => Scene.Instantiate<CharacterOptionButtonUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Properties

    private RegKey DisplayKey
    {
        get;
        [UsedImplicitly] set
        {
            if (field == value) return;
            field = value;
            Text  = TranslationServer.Translate($"{value.NameSpace}:game_start.{value.Key}.name");
        }
    } = RegKey.Default;

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public GameStartOptionViewModel? ViewModel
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
            Binder.BindPropertyOneWay(viewModel, vm => vm.DisplayKey, this, ui => ui.DisplayKey),
            Binder.BindPropertyOneWay(viewModel, vm => vm.IsSelected, this, ui => ui.ButtonPressed),
            Binder.BindEvent(this, nameof(Pressed), viewModel, vm => (Action)vm.Select)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion
}
