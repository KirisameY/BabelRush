namespace BabelRushR.Core.GamePlay.Overlays;

public abstract record GamePlayOverlayEvent(IGamePlayOverlay Overlay) : GamePlayEvent;

public sealed record GamePlayOverlayOpenedEvent(IGamePlayOverlay Overlay) : GamePlayOverlayEvent(Overlay);

public sealed record GamePlayOverlayClosedEvent(IGamePlayOverlay Overlay) : GamePlayOverlayEvent(Overlay);
