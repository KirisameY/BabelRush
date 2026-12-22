using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Hashing;
using System.Runtime.InteropServices;

using BabelRushR.Core.App.States;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class GameStartSelectionViewModel : ViewModelBase, IScreenViewModel
{
    #region Construction

    public GameStartSelectionViewModel(GameStartSelectionAppState state)
    {
        _state = state;
        _options =
        [
            .. state.AvailableStartInfos
                    .OrderBy(info => info.ID.ToString(), StringComparer.Ordinal)
                    .Select(info => Track(new GameStartOptionViewModel(info, state.ResolveEntityType, option => Select(option)))),
        ];
        SelectedOption = _options.Count > 0 ? _options[0] : null;
    }

    private readonly GameStartSelectionAppState _state;

    #endregion


    #region Selection

    private readonly NotifiableList<GameStartOptionViewModel> _options;
    public IReadOnlyNotifiableList<GameStartOptionViewModel> Options =>
        field ??= _options.AsReadOnlyNotifiableList();

    public GameStartOptionViewModel? SelectedOption
    {
        get;
        private set
        {
            if (value is not null && !_options.Contains(value)) return;
            var old = field;
            if (!SetProperty(ref field, value)) return;
            if (old is not null) old.IsSelected = false;
            if (value is not null) value.IsSelected = true;
            OnPropertyChanged(nameof(CanStart));
        }
    }

    public bool CanStart => SelectedOption is not null;

    public bool Select(GameStartOptionViewModel option)
    {
        if (!_options.Contains(option)) return false;
        SelectedOption = option;
        return true;
    }

    #endregion


    #region Seed & Commands

    public string SeedText
    {
        get;
        set => SetProperty(ref field, value ?? string.Empty);
    } = string.Empty;

    public void SetSeedText(string text) => SeedText = text;

    public void Back()
    {
        if (IsDisposed) return;
        _state.Back();
    }

    public void Start()
    {
        if (IsDisposed) return;
        if (TryResolveStartRequest(out var startInfo, out var seed))
            _state.StartGame(seed, startInfo);
    }

    public bool TryResolveStartRequest([NotNullWhen(true)] out GameStartInfo? startInfo, out ulong seed)
    {
        if (SelectedOption is not { } selected)
        {
            startInfo = null;
            seed      = 0;
            return false;
        }

        startInfo = selected.Source;
        seed      = ResolveSeed(SeedText, _state.NextRandomSeed);
        return true;
    }

    private static ulong ResolveSeed(string seedText, Func<ulong> randomSeedFactory)
    {
        var trimmed = seedText.Trim();
        if (trimmed.Length == 0)
            return randomSeedFactory();

        if (ulong.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return parsed;

        return XxHash64.HashToUInt64(MemoryMarshal.AsBytes(trimmed.AsSpan()));
    }

    #endregion
}
