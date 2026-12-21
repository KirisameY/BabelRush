using System.ComponentModel;

using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;

using KirisameY.EventBus;

namespace BabelRushR.Core.App;

public interface IApp : INotifyPropertyChanged, IUpdatable, IDisposable
{
    [Immutable] IEventBus<AppEvent> EventBus { get; }

    IGamePlay? ActiveGamePlay { get; }

    bool IsInGame => ActiveGamePlay is not null;

    IEnumerable<GameStartInfo> AvailableGameStartInfos { get; }

    IGamePlay StartGamePlay(ulong seed, GameStartInfo startInfo);

    void EndGamePlay();

    bool Disposed { get; }

    event Action? Disposing;
}
