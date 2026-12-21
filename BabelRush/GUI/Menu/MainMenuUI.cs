using System;
using System.Diagnostics.CodeAnalysis;

using Godot;

namespace BabelRushR.Game.GUI.Menu;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class MainMenuUI : Control
{
    #region Scene & Lifetime

    private MainMenuUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Menu/MainMenuUI.tscn");
    public static MainMenuUI New() => Scene.Instantiate<MainMenuUI>();

    public event Action? StartGameRequested;
    public event Action? QuitRequested;

    #endregion


    #region Nodes

    private Label TitleLabel => field ??= GetNode<Label>("Center/Panel/TitleLabel");
    private Button StartGameButton => field ??= GetNode<Button>("Center/Panel/StartGameButton");
    private Button QuitButton => field ??= GetNode<Button>("Center/Panel/QuitButton");

    #endregion


    public override void _Ready()
    {
        TitleLabel.Text      = TranslateOrFallback("core:ui.menu.title", "Babel Rush");
        StartGameButton.Text = TranslateOrFallback("core:ui.menu.start_game", "Start Game");
        QuitButton.Text      = TranslateOrFallback("core:ui.menu.quit", "Quit");

        StartGameButton.Pressed += () => StartGameRequested?.Invoke();
        QuitButton.Pressed      += () => QuitRequested?.Invoke();
    }

    private static string TranslateOrFallback(string key, string fallback)
    {
        var translated = TranslationServer.Translate(key);
        return translated == key ? fallback : translated;
    }
}
