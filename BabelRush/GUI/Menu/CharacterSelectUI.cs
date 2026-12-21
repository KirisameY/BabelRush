using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.GamePlay;
using BabelRushR.Game.Assets;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;
using KirisameY.Registration.Data;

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

    private Label TitleLabel => field ??= GetNode<Label>("Margin/Layout/TitleLabel");
    private VBoxContainer OptionList => field ??= GetNode<VBoxContainer>("Margin/Layout/Body/OptionScroll/OptionList");
    private VBoxContainer DetailContent => field ??= GetNode<VBoxContainer>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent");
    private TextureRect Portrait => field ??= GetNode<TextureRect>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent/Header/Portrait");
    private Label NameLabel => field ??= GetNode<Label>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent/Header/Meta/NameLabel");
    private Label MaxHPLabel => field ??= GetNode<Label>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent/Header/Meta/MaxHPLabel");
    private Label DescriptionLabel => field ??= GetNode<Label>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent/DescriptionLabel");
    private Label DeckHeaderLabel => field ??= GetNode<Label>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent/DeckHeaderLabel");
    private VBoxContainer DeckList => field ??= GetNode<VBoxContainer>("Margin/Layout/Body/DetailPanel/DetailMargin/DetailContent/DeckScroll/DeckList");
    private Label EmptyLabel => field ??= GetNode<Label>("Margin/Layout/Body/DetailPanel/DetailMargin/EmptyLabel");
    private Button BackButton => field ??= GetNode<Button>("Margin/Layout/BottomBar/BackButton");
    private Label SeedLabel => field ??= GetNode<Label>("Margin/Layout/BottomBar/SeedLabel");
    private LineEdit SeedInput => field ??= GetNode<LineEdit>("Margin/Layout/BottomBar/SeedInput");
    private Button StartButton => field ??= GetNode<Button>("Margin/Layout/BottomBar/StartButton");

    private readonly Dictionary<GameStartOptionViewModel, Button> _optionButtons = [];
    private ButtonGroup? _optionButtonGroup;
    private bool _signalsHooked;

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

    private GameStartOptionViewModel? SelectedOption
    {
        get;
        set
        {
            field = value;
            RefreshDetail(value);
            RefreshOptionSelection(value);
        }
    }

    private bool CanStart
    {
        get;
        set
        {
            field                = value;
            StartButton.Disabled = !value;
        }
    }

    public override void _Ready()
    {
        TitleLabel.Text             = TranslateOrFallback("core:ui.character_select.title", "Select Starting Character");
        EmptyLabel.Text             = TranslateOrFallback("core:ui.character_select.empty", "No starting characters found");
        SeedLabel.Text              = TranslateOrFallback("core:ui.character_select.seed_label", "Seed");
        SeedInput.PlaceholderText   = TranslateOrFallback("core:ui.character_select.seed_placeholder", "Leave empty for random");
        BackButton.Text             = TranslateOrFallback("core:ui.character_select.back", "Back");
        StartButton.Text            = TranslateOrFallback("core:ui.character_select.start", "Embark");

        if (!_signalsHooked)
        {
            _signalsHooked        =  true;
            BackButton.Pressed    += () => BackRequested?.Invoke();
            StartButton.Pressed   += OnStartPressed;
            SeedInput.TextChanged += OnSeedTextChanged;
        }

        Rebind();
    }

    private void Rebind()
    {
        Unbind();
        RebuildOptionList();

        if (ViewModel is not { } viewModel)
        {
            SelectedOption = null;
            CanStart       = false;
            return;
        }

        SeedInput.Text = viewModel.SeedText;

        _binds.AddRange(
            Binder.BindPropertyOneWay(
                viewModel, vm => vm.SelectedOption, this, ui => ui.SelectedOption
            ),
            Binder.BindPropertyOneWay(
                viewModel, vm => vm.CanStart, this, ui => ui.CanStart
            )
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion


    #region UI Refresh

    private void RebuildOptionList()
    {
        _optionButtons.Clear();
        _optionButtonGroup = new ButtonGroup();

        foreach (var child in OptionList.GetChildren())
        {
            OptionList.RemoveChild(child);
            child.QueueFree();
        }

        if (ViewModel is not { } viewModel) return;

        foreach (var option in viewModel.Options)
        {
            var captured = option;
            var button = new Button
            {
                Text                  = GetOptionDisplayName(option.DisplayKey),
                ToggleMode            = true,
                ButtonGroup           = _optionButtonGroup,
                CustomMinimumSize     = new Vector2(0, 52),
                Alignment             = HorizontalAlignment.Left,
                ClipText              = true,
            };
            button.Pressed += () => ViewModel?.Select(captured);
            OptionList.AddChild(button);
            _optionButtons[option] = button;
        }
    }

    private void RefreshOptionSelection(GameStartOptionViewModel? selected)
    {
        if (selected is not null && _optionButtons.TryGetValue(selected, out var button))
            button.SetPressedNoSignal(true);
    }

    private void RefreshDetail(GameStartOptionViewModel? option)
    {
        foreach (var child in DeckList.GetChildren())
        {
            DeckList.RemoveChild(child);
            child.QueueFree();
        }

        if (option is null)
        {
            DetailContent.Visible = false;
            EmptyLabel.Visible    = true;
            return;
        }

        EmptyLabel.Visible    = false;
        DetailContent.Visible = true;

        var key = option.DisplayKey;
        Portrait.Texture      = AssetLoader.Load<Texture2D>("graphic/game_start", key, "png") ?? new PlaceholderTexture2D();
        NameLabel.Text        = GetOptionDisplayName(key);
        DescriptionLabel.Text = TranslateOrFallback($"{key.NameSpace}:game_start.{key.Key}.description", string.Empty);

        var maxHpTemplate = TranslateOrFallback("core:ui.character_select.max_hp", "Starting HP: {0}");
        MaxHPLabel.Text   = string.Format(maxHpTemplate, option.MaxHP);

        var deckTitle     = TranslateOrFallback("core:ui.character_select.starting_deck", "Starting Deck");
        var totalTemplate = TranslateOrFallback("core:ui.character_select.total_cards", "{0} cards");
        DeckHeaderLabel.Text = $"{deckTitle} ({string.Format(totalTemplate, option.TotalCardCount)})";

        var entryTemplate = TranslateOrFallback("core:ui.character_select.card_entry", "{0} × {1}");
        foreach (var entry in option.StartingDeck)
        {
            var cardName = TranslateOrFallback(
                $"{entry.CardKey.NameSpace}:card.{entry.CardKey.Key}.name",
                entry.CardKey.ToString());
            DeckList.AddChild(new Label { Text = string.Format(entryTemplate, cardName, entry.Count) });
        }
    }

    private void OnSeedTextChanged(string text)
    {
        if (ViewModel is { } viewModel)
            viewModel.SeedText = text;
    }

    private void OnStartPressed()
    {
        if (ViewModel is not { } viewModel) return;
        if (viewModel.TryResolveStartRequest(out var startInfo, out var seed))
            StartRunRequested?.Invoke(startInfo, seed);
    }

    private static string GetOptionDisplayName(RegKey key) =>
        TranslateOrFallback($"{key.NameSpace}:game_start.{key.Key}.name", key.ToString());

    private static string TranslateOrFallback(string key, string fallback)
    {
        var translated = TranslationServer.Translate(key);
        return translated == key ? fallback : translated;
    }

    #endregion
}
