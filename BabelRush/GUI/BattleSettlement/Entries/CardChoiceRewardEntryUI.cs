using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.BattleSettlement.Entries;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CardChoiceRewardEntryUI : Button
{
    #region Scene & Lifetime

    private CardChoiceRewardEntryUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/BattleSettlement/Entries/CardChoiceRewardEntryUI.tscn");
    public static CardChoiceRewardEntryUI New() => Scene.Instantiate<CardChoiceRewardEntryUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public CardChoiceRewardViewModel? ViewModel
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

        Text = viewModel.PickCount <= 1
            ? TranslationServer.Translate("core:ui.battle_settlement.card_choice_entry_single")
            : string.Format(
                CultureInfo.InvariantCulture,
                TranslationServer.Translate("core:ui.battle_settlement.card_choice_entry_multi"),
                viewModel.PickCount);

        _binds.Add(Binder.BindEvent(this, nameof(Pressed), viewModel, vm => (Action)vm.Open));
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion
}
