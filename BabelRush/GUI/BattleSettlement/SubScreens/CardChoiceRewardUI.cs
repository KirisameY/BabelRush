using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.BattleSettlement.SubScreens;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CardChoiceRewardUI : PanelContainer
{
    #region Scene & Lifetime

    private CardChoiceRewardUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/BattleSettlement/SubScreens/CardChoiceRewardUI.tscn");
    public static CardChoiceRewardUI New() => Scene.Instantiate<CardChoiceRewardUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private Label PromptLabel => field ??= GetNode<Label>("Margin/Content/PromptLabel");
    private HBoxContainer CardList => field ??= GetNode<HBoxContainer>("Margin/Content/CardList");
    private Button SkipButton => field ??= GetNode<Button>("Margin/Content/SkipButton");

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

        PromptLabel.Text = viewModel.PickCount <= 1
            ? TranslationServer.Translate("core:ui.battle_settlement.card_choice_prompt_single")
            : string.Format(
                CultureInfo.InvariantCulture,
                TranslationServer.Translate("core:ui.battle_settlement.card_choice_prompt_multi"),
                viewModel.PickCount);

        _binds.AddRange(
            Binder.BindCollection(viewModel.Choices, CardList, CreateOptionUI),
            Binder.BindEvent(SkipButton, nameof(Button.Pressed), viewModel, vm => (Action)vm.Skip)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    private static CardChoiceOptionUI CreateOptionUI(CardChoiceOptionViewModel option)
    {
        var ui = CardChoiceOptionUI.New();
        ui.ViewModel = option;
        return ui;
    }

    #endregion
}
