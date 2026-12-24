using KirisameY.Registration.Data;

namespace BabelRushR.Core.GamePlay.Overlays;

public interface IGamePlayOverlay
{
    RegKey? MovementBlockReason => null;

    protected internal void OnOpened(IGamePlay gamePlay) { }

    protected internal void OnClosed(IGamePlay gamePlay) { }
}
