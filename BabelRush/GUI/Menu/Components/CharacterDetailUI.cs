using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Assets;
using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.Menu.Components;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CharacterDetailUI : PanelContainer
{
    #region Lifetime

    private CharacterDetailUI() { }

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private VBoxContainer DetailContent => field ??= GetNode<VBoxContainer>("DetailMargin/DetailContent");
    private TextureRect Portrait => field ??= GetNode<TextureRect>("DetailMargin/DetailContent/Header/Portrait");
    private Label NameLabel => field ??= GetNode<Label>("DetailMargin/DetailContent/Header/Meta/NameLabel");
    private Label MaxHPLabel => field ??= GetNode<Label>("DetailMargin/DetailContent/Header/Meta/MaxHPLabel");
    private Label DescriptionLabel => field ??= GetNode<Label>("DetailMargin/DetailContent/DescriptionLabel");
    private Label DeckHeaderLabel => field ??= GetNode<Label>("DetailMargin/DetailContent/DeckHeaderLabel");
    private VBoxContainer DeckList => field ??= GetNode<VBoxContainer>("DetailMargin/DetailContent/DeckScroll/DeckList");
    private Label EmptyLabel => field ??= GetNode<Label>("DetailMargin/EmptyLabel");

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

        if (ViewModel is not { } option)
        {
            DetailContent.Visible = false;
            EmptyLabel.Visible    = true;
            return;
        }

        EmptyLabel.Visible    = false;
        DetailContent.Visible = true;

        var key = option.DisplayKey;
        Portrait.Texture      = AssetLoader.Load<Texture2D>("graphic/game_start", key, "png") ?? new PlaceholderTexture2D();
        NameLabel.Text        = TranslationServer.Translate($"{key.NameSpace}:game_start.{key.Key}.name");
        DescriptionLabel.Text = TranslationServer.Translate($"{key.NameSpace}:game_start.{key.Key}.description");
        MaxHPLabel.Text       = string.Format(TranslationServer.Translate("core:ui.character_select.max_hp"), option.MaxHP);
        DeckHeaderLabel.Text  = $"{TranslationServer.Translate("core:ui.character_select.starting_deck")} ({string.Format(TranslationServer.Translate("core:ui.character_select.total_cards"), option.TotalCardCount)})";

        _binds.Add(Binder.BindCollection(option.StartingDeck, DeckList, CreateDeckEntryLabel));
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    private static Label CreateDeckEntryLabel(StartingDeckEntryViewModel entry)
    {
        var cardName = TranslationServer.Translate($"{entry.CardKey.NameSpace}:card.{entry.CardKey.Key}.name");
        var template = TranslationServer.Translate("core:ui.character_select.card_entry");
        return new Label { Text = string.Format(template, cardName, entry.Count) };
    }

    #endregion
}
