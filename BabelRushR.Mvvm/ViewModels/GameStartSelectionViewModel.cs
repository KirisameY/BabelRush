using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Hashing;
using System.Runtime.InteropServices;

using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.NotifiableCollections.Collections;
using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class GameStartSelectionViewModel : ViewModelBase, IScreenViewModel
{
    private readonly Func<ulong> _randomSeedFactory;
    private readonly Action? _onBack;
    private readonly Action<ulong, GameStartInfo>? _onStart;
    private readonly NotifiableList<GameStartOptionViewModel> _options;

    public GameStartSelectionViewModel(
        IEnumerable<GameStartInfo> startInfos,
        Func<RegKey, IEntityType>? entityTypeResolver = null,
        Func<ulong>? randomSeedFactory = null,
        Action? onBack = null,
        Action<ulong, GameStartInfo>? onStart = null)
    {
        _randomSeedFactory = randomSeedFactory ?? DefaultRandomSeed;
        _onBack            = onBack;
        _onStart           = onStart;
        _options =
        [
            .. startInfos
              .OrderBy(info => info.ID.ToString(), StringComparer.Ordinal)
              .Select(info => Track(new GameStartOptionViewModel(info, entityTypeResolver, option => Select(option)))),
        ];
        SelectedOption = _options.Count > 0 ? _options[0] : null;
    }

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

    public string SeedText
    {
        get;
        set => SetProperty(ref field, value ?? string.Empty);
    } = string.Empty;

    public void SetSeedText(string text) => SeedText = text;

    public bool Select(GameStartOptionViewModel option)
    {
        if (!_options.Contains(option)) return false;
        SelectedOption = option;
        return true;
    }

    public void Back()
    {
        if (IsDisposed) return;
        _onBack?.Invoke();
    }

    public void Start()
    {
        if (IsDisposed) return;
        if (TryResolveStartRequest(out var startInfo, out var seed))
            _onStart?.Invoke(seed, startInfo);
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
        seed      = ResolveSeed(SeedText, _randomSeedFactory);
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

    private static ulong DefaultRandomSeed() => unchecked((ulong)Random.Shared.NextInt64());
}
