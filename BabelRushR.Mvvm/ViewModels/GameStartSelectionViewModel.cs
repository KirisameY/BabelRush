using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Hashing;
using System.Runtime.InteropServices;

using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class GameStartSelectionViewModel : ViewModelBase
{
    private readonly Func<ulong> _randomSeedFactory;

    public GameStartSelectionViewModel(
        IEnumerable<GameStartInfo> startInfos,
        Func<RegKey, IEntityType>? entityTypeResolver = null,
        Func<ulong>? randomSeedFactory = null)
    {
        _randomSeedFactory = randomSeedFactory ?? DefaultRandomSeed;
        Options =
        [
            .. startInfos
              .OrderBy(info => info.ID.ToString(), StringComparer.Ordinal)
              .Select(info => new GameStartOptionViewModel(info, entityTypeResolver)),
        ];
        SelectedOption = Options.Count > 0 ? Options[0] : null;
    }

    public IReadOnlyList<GameStartOptionViewModel> Options { get; }

    public GameStartOptionViewModel? SelectedOption
    {
        get;
        private set
        {
            if (value is not null && !Options.Contains(value)) return;
            if (!SetProperty(ref field, value)) return;
            OnPropertyChanged(nameof(CanStart));
        }
    }

    public bool CanStart => SelectedOption is not null;

    public string SeedText
    {
        get;
        set => SetProperty(ref field, value ?? string.Empty);
    } = string.Empty;

    public bool Select(GameStartOptionViewModel option)
    {
        if (!Options.Contains(option)) return false;
        SelectedOption = option;
        return true;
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
