using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.GUI.Cards;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;

using static BabelRushR.Game.Binding.DataBinding;

namespace BabelRushR.Game.GUI.BattleSettlement.SubScreens;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class CardChoiceOptionUI : MarginContainer
{
    #region Scene & Lifetime

    private CardChoiceOptionUI() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/BattleSettlement/SubScreens/CardChoiceOptionUI.tscn");
    public static CardChoiceOptionUI New() => Scene.Instantiate<CardChoiceOptionUI>();

    public override void _EnterTree() => Rebind();

    public override void _ExitTree() => Unbind();

    #endregion


    #region Nodes & Binding

    private CardUI CardUI => field ??= GetNode<CardUI>("CardUI");
    private readonly List<IBindHandle> _binds = [];

    public CardChoiceOptionViewModel? ViewModel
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
        if (ViewModel is not { } option) return;

        CardUI.ViewModel = option.Card;
        _binds.Add(Binder.BindEvent(CardUI, nameof(Button.Pressed), option, o => (Action)o.Choose));
    }

    private void Unbind()
    {
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
        if (GetNodeOrNull<CardUI>("CardUI") is { } cardUi)
            cardUi.ViewModel = null;
    }

    #endregion
}
