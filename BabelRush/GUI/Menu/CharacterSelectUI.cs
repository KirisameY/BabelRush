using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.GamePlay;
using BabelRushR.Game.Binding;
using BabelRushR.Game.GUI.Menu.Components;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.Menu;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CharacterSelectUI : Control
{
    #region Scene & Lifetime

    private CharacterSelectUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Menu/CharacterSelectUI.tscn");
    public static CharacterSelectUI New() => Scene.Instantiate<CharacterSelectUI>();

    public event Action? BackRequested;
    public event Action<GameStartInfo, ulong>? StartRunRequested;

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private VBoxContainer OptionList => field ??= GetNode<VBoxContainer>("Margin/Layout/Body/OptionScroll/OptionList");
    private CharacterDetailUI DetailUI => field ??= GetNode<CharacterDetailUI>("Margin/Layout/Body/DetailPanel");
    private Button BackButton => field ??= GetNode<Button>("Margin/Layout/BottomBar/BackButton");
    private LineEdit SeedInput => field ??= GetNode<LineEdit>("Margin/Layout/BottomBar/SeedInput");
    private Button StartButton => field ??= GetNode<Button>("Margin/Layout/BottomBar/StartButton");

    private ButtonGroup? _optionButtonGroup;

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    public GameStartSelectionViewModel? ViewModel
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

        _binds.AddRange(
            Binder.BindEvent(BackButton, nameof(Button.Pressed), this, ui => (Action)ui.OnBackPressed),
            Binder.BindEvent(StartButton, nameof(Button.Pressed), this, ui => (Action)ui.OnStartPressed)
        );

        if (ViewModel is not { } viewModel)
        {
            DetailUI.ViewModel   = null;
            StartButton.Disabled = true;
            return;
        }

        _optionButtonGroup = new ButtonGroup();
        SeedInput.Text     = viewModel.SeedText;

        _binds.AddRange(
            Binder.BindCollection(viewModel.Options, OptionList, CreateOptionButton),
            Binder.BindPropertyOneWay(viewModel, vm => vm.SelectedOption, this, ui => ui.DetailUI.ViewModel),
            Binder.BindPropertyOneWay(viewModel, vm => vm.CanStart, this, ui => ui.StartButton.Disabled, canStart => !canStart),
            Binder.BindEvent(
                SeedInput,
                nameof(LineEdit.TextChanged),
                viewModel,
                vm => (Action<string>)vm.SetSeedText,
                handler => new LineEdit.TextChangedEventHandler(handler)
            )
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
        _optionButtonGroup = null;
    }

    private CharacterOptionButtonUI CreateOptionButton(GameStartOptionViewModel option)
    {
        var button = CharacterOptionButtonUI.New();
        button.ButtonGroup = _optionButtonGroup;
        button.ViewModel   = option;
        return button;
    }

    private void OnBackPressed() => BackRequested?.Invoke();

    private void OnStartPressed()
    {
        if (ViewModel is not { } viewModel) return;
        if (viewModel.TryResolveStartRequest(out var startInfo, out var seed))
            StartRunRequested?.Invoke(startInfo, seed);
    }

    #endregion
}
