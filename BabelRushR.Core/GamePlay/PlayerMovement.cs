using System.Collections.ObjectModel;

using BabelRushR.Core.Common;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Numeric.CommonModifiers;

using JetBrains.Annotations;

using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.GamePlay;

public sealed class PlayerMovement(double initialSpeed = PlayerMovement.DefaultSpeed) : ObservableObject
{
    public const double DefaultSpeed = 120.0;

    private readonly double _initialSpeed = initialSpeed; // 避免 CS9124
    private readonly HashSet<BlockHandle> _activeBlocks = [];

    public IModifierEditableNumeric<double, CommonNumericModifyOrder> Speed =>
        field ??= INumeric.CreateReadonly<double, CommonNumericModifyOrder>(_initialSpeed)
                          .WithModifier(new CommonLimitModifier(min: 0))
                          .WithUpdateHandler(PropertyChangedHandler());

    public bool IsBlocked => _activeBlocks.Count > 0;

    public int BlockCount => _activeBlocks.Count;

    public IReadOnlySet<BlockHandle> ActiveBlocks => field ??= new ReadOnlySet<BlockHandle>(_activeBlocks);

    [MustDisposeResource]
    public BlockHandle Block(RegKey reason)
    {
        var wasBlocked = IsBlocked;
        var handle = new BlockHandle(this, reason);
        _activeBlocks.Add(handle);
        OnPropertyChanged(nameof(BlockCount));
        if (!wasBlocked) OnPropertyChanged(nameof(IsBlocked));
        return handle;
    }

    private void Release(BlockHandle handle)
    {
        if (!_activeBlocks.Remove(handle)) return;
        OnPropertyChanged(nameof(BlockCount));
        if (_activeBlocks.Count == 0) OnPropertyChanged(nameof(IsBlocked));
    }

    [MustDisposeResource]
    public sealed class BlockHandle : IDisposable
    {
        private PlayerMovement? _owner;

        internal BlockHandle(PlayerMovement owner, RegKey reason)
        {
            _owner = owner;
            Reason = reason;
        }

        public RegKey Reason { get; }

        public bool IsDisposed => Volatile.Read(ref _owner) is null;

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.Release(this);
        }
    }
}
