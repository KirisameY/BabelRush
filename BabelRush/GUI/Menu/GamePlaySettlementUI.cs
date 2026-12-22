using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

namespace BabelRushR.Game.GUI.Menu;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class GamePlaySettlementUI : Control
{
    #region Scene & Lifetime

    private GamePlaySettlementUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Menu/GamePlaySettlementUI.tscn");
    public static GamePlaySettlementUI New() => Scene.Instantiate<GamePlaySettlementUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private Label OutcomeLabel => field ??= GetNode<Label>("Center/Panel/Margin/Content/OutcomeLabel");
    private Label CharacterLabel => field ??= GetNode<Label>("Center/Panel/Margin/Content/Summary/CharacterLabel");
    private Label SeedLabel => field ??= GetNode<Label>("Center/Panel/Margin/Content/Summary/SeedLabel");
    private Label ElapsedTimeLabel => field ??= GetNode<Label>("Center/Panel/Margin/Content/Summary/ElapsedTimeLabel");
    private Button RestartButton => field ??= GetNode<Button>("Center/Panel/Margin/Content/Buttons/RestartButton");
    private Button RestartSameSeedButton => field ??= GetNode<Button>("Center/Panel/Margin/Content/Buttons/RestartSameSeedButton");
    private Button ReturnToMenuButton => field ??= GetNode<Button>("Center/Panel/Margin/Content/Buttons/ReturnToMenuButton");

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public GamePlaySettlementViewModel? ViewModel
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

        var key = viewModel.StartInfoID;
        var characterName = TranslationServer.Translate($"{key.NameSpace}:game_start.{key.Key}.name");
        OutcomeLabel.Text = TranslationServer.Translate(
            viewModel.IsVictory ? "core:ui.settlement.victory" : "core:ui.settlement.defeat");
        CharacterLabel.Text = string.Format(TranslationServer.Translate("core:ui.settlement.character"), characterName);
        SeedLabel.Text = string.Format(
            CultureInfo.InvariantCulture,
            TranslationServer.Translate("core:ui.settlement.seed"),
            viewModel.Seed);
        ElapsedTimeLabel.Text = string.Format(
            CultureInfo.InvariantCulture,
            TranslationServer.Translate("core:ui.settlement.elapsed_time"),
            viewModel.ElapsedTime.ToString("F1", CultureInfo.InvariantCulture));

        _binds.AddRange(
            DataBinding.Binder.BindEvent(RestartButton, nameof(Button.Pressed), viewModel, vm => (Action)vm.Restart),
            DataBinding.Binder.BindEvent(RestartSameSeedButton, nameof(Button.Pressed), viewModel, vm => (Action)vm.RestartSameSeed),
            DataBinding.Binder.BindEvent(ReturnToMenuButton, nameof(Button.Pressed), viewModel, vm => (Action)vm.ReturnToMenu)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion
}
