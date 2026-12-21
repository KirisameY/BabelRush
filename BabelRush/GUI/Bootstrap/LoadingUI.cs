using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;

using Godot;

using KirisameY.BindingBridge;

namespace BabelRushR.Game.GUI.Bootstrap;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class LoadingUI : Control
{
    #region Scene & Lifetime

    private LoadingUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/Bootstrap/LoadingUI.tscn");
    public static LoadingUI New() => Scene.Instantiate<LoadingUI>();

    public event Action? QuitRequested;

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes

    private Label TitleLabel => field ??= GetNode<Label>("Center/Panel/TitleLabel");
    private Label StatusLabel => field ??= GetNode<Label>("Center/Panel/StatusLabel");
    private Label ErrorLabel => field ??= GetNode<Label>("Center/Panel/ErrorLabel");
    private Button QuitButton => field ??= GetNode<Button>("Center/Panel/QuitButton");

    #endregion


    #region Binding

    private readonly List<IBindHandle> _binds = [];

    private void Rebind()
    {
        Unbind();
        _binds.Add(
            DataBinding.Binder.BindEvent(QuitButton, nameof(Button.Pressed), this, ui => (Action)ui.OnQuitPressed)
        );
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    private void OnQuitPressed() => QuitRequested?.Invoke();

    #endregion


    public override void _Ready()
    {
        TitleLabel.Text  = TranslateOrFallback("core:ui.loading.title", "Babel Rush");
        StatusLabel.Text = TranslateOrFallback("core:ui.loading.solving_content_packs", "Scanning content packs...");
        QuitButton.Text  = TranslateOrFallback("core:ui.loading.quit", "Quit");
    }

    public void SetProgress(IReadOnlyList<string> stage)
    {
        if (stage.Count == 0) return;

        var key = stage[0];
        var trKey = $"core:ui.loading.{key}";
        var fallback = key switch
        {
            "solving_content_packs"   => "Scanning content packs...",
            "validating_dependencies" => "Validating dependencies...",
            "loading_assemblies"      => "Loading assemblies...",
            "solving_load_order"      => "Resolving load order...",
            "scanning_loaders"        => "Scanning loaders...",
            "loading_pack_data"       => "Loading content pack: {0}",
            "finalizing"              => "Finalizing initialization...",
            _                         => key,
        };

        var template = TranslateOrFallback(trKey, fallback);
        StatusLabel.Text = stage.Count >= 2 ? string.Format(template, stage[1]) : template;
    }

    public void ShowError(string message)
    {
        StatusLabel.Text   = TranslateOrFallback("core:ui.loading.failed", "Startup failed");
        ErrorLabel.Text    = message;
        ErrorLabel.Visible = true;
        QuitButton.Text    = TranslateOrFallback("core:ui.loading.quit", "Quit");
        QuitButton.Visible = true;
    }

    // 启动加载界面在 core 内容包加载完成前就会显示，需要保留回退文案。
    private static string TranslateOrFallback(string key, string fallback)
    {
        var translated = TranslationServer.Translate(key);
        return translated == key ? fallback : translated;
    }
}
