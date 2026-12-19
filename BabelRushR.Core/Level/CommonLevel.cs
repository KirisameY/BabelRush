using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Level;

public sealed class CommonLevel(LevelMap map) : ObservableObject, ILevel
{
    public CommonLevel() : this(LevelMap.Empty) { }

    private double _nextStart;
    private readonly Dictionary<LevelNode, int> _placedNodeIndices = [];
    private readonly Dictionary<LevelNode, RoomRange> _roomRanges = [];
    private readonly List<(LevelNode Node, RoomRange Range)> _searchableRooms = [];
    private int _passedCount;

    private EntityRoomTracker RoomTracker => field ??= new(GetRoomAt, HandleEntityRoomEvent);

    private IGamePlay GamePlay { get => field ?? throw new InvalidOperationException($"{nameof(CommonLevel)} uninitialized"); set; }

    public LevelMap Map { get; } = map;

    public LevelNode CurrentRoom
    {
        get;
        private set => SetProperty(ref field, value);
    } = map.StartNode;

    private readonly NotifiableList<LevelNode> _placedNodes = [];
    public IReadOnlyNotifiableList<LevelNode> PlacedNodes => field ??= _placedNodes.AsReadOnlyNotifiableList();

    private readonly NotifiableList<LevelNode> _passedNodes = [];
    public IReadOnlyNotifiableList<LevelNode> PassedNodes => field ??= _passedNodes.AsReadOnlyNotifiableList();

    // 必須在 CurrentFork 之前初始化：屬性的初始化器直接寫 backing field，不經過 setter。
    private readonly NotifiableHashSet<LevelNode> _selectableNodes = [.. map.StartNode.NextNodes];
    public IReadOnlyNotifiableSet<LevelNode> SelectableNodes => field ??= _selectableNodes.AsReadOnlyNotifiableSet();

    public LevelNode CurrentFork
    {
        get;
        private set
        {
            SetProperty(ref field, value);
            _selectableNodes.Clear();
            _selectableNodes.UnionWith(value.NextNodes);
        }
    } = map.StartNode;

    public LevelNode? GetRoomAt(double position)
    {
        if (!double.IsFinite(position) || _searchableRooms.Count == 0) return null;

        var lo = 0;
        var hi = _searchableRooms.Count - 1;
        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            var (node, range) = _searchableRooms[mid];
            if (position < range.Start) hi = mid - 1;
            else if (position >= range.End) lo = mid + 1;
            else return node;
        }

        return null;
    }

    public bool TryGetRoomRange(LevelNode node, out RoomRange range) => _roomRanges.TryGetValue(node, out range);

    public LevelNode? GetRoomOf(IEntity entity) => RoomTracker.GetRoomOf(entity);

    public bool TrySelectNext(LevelNode node)
    {
        if (!_selectableNodes.Contains(node)) return false;

        var chain = BuildChain(node);
        Place(chain, GamePlay);
        CurrentFork = chain[^1];
        return true;
    }

    private static List<LevelNode> BuildChain(LevelNode node)
    {
        var chain = new List<LevelNode> { node };
        var current = node;
        while (current.NextNodes.Count == 1)
        {
            current = current.NextNodes[0];
            chain.Add(current);
        }
        return chain;
    }

    private void Place(IReadOnlyList<LevelNode> chain, IGamePlay gamePlay)
    {
        var contents = new List<(RoomContent Content, double Start)>();
        var placedRanges = new List<(LevelNode Node, RoomRange Range)>(chain.Count);
        var start = _nextStart;

        foreach (var node in chain)
        {
            var length = node.Definition.Length;
            if (!double.IsFinite(length) || length < 0)
                throw new ArgumentOutOfRangeException(nameof(chain), length, "Room length must be a finite non-negative number.");

            placedRanges.Add((node, new RoomRange(start, start + length)));
            foreach (var content in node.Definition.CreateContents())
            {
                contents.Add((content, start));
            }
            start += length;
        }

        // 先校验全部内容再改动状态，避免生成到一半失败时留下半个房间。
        var sceneObjs = new List<ISceneObject>(contents.Count);
        var seen = new HashSet<ISceneObject>();
        foreach (var (content, _) in contents)
        {
            if (!seen.Add(content.Content) || gamePlay.Scene.Objects.Contains(content.Content))
                throw new InvalidOperationException("Room content is already present in the scene.");

            sceneObjs.Add(content.Content);
        }

        // 先落定房间空间索引，确保后续 Scene.AddObject 发布入场事件时能立刻定位实体所在房间。
        foreach (var (node, range) in placedRanges)
        {
            _placedNodeIndices[node] = _placedNodes.Count;
            _placedNodes.Add(node);
            _roomRanges[node] = range;
            if (range.Length > 0) _searchableRooms.Add((node, range));
        }

        _nextStart = start;

        for (var i = 0; i < contents.Count; i++)
        {
            var (content, contentStart) = contents[i];
            content.Content.Position    = contentStart + content.Offset;
            if (!gamePlay.Scene.AddObject(sceneObjs[i]))
                throw new InvalidOperationException("Room content is already present in the scene.");
        }

        RoomTracker.RefreshUntrackedPositions();
    }

    private void HandleEntityRoomEvent(EntityRoomEvent e, RoomLeaveReason reason)
    {
        if (e.Entity != GamePlay.PlayerState.PCEntity) return;
        if (!_placedNodeIndices.TryGetValue(e.Room, out var index)) return;

        switch (e)
        {
            case EntityEnteredRoomEvent:
                CurrentRoom = e.Room;
                AdvancePassedUpTo(index);
                break;
            case EntityLeftRoomEvent:
                // 离场钩子触发时实体仍在场景内，必须按离房原因区分自然越界与被移出。
                if (reason is RoomLeaveReason.Moved
                    && _roomRanges.TryGetValue(e.Room, out var range)
                    && e.Entity.Position >= range.End)
                {
                    AdvancePassedUpTo(index + 1);
                }
                break;
        }
    }

    private void AdvancePassedUpTo(int exclusiveEndIndex)
    {
        while (_passedCount < exclusiveEndIndex)
        {
            _passedNodes.Add(_placedNodes[_passedCount]);
            _passedCount++;
        }
    }

    internal void Attach(IGamePlay gamePlay)
    {
        GamePlay = gamePlay;
        RoomTracker.Attach(gamePlay);
        try
        {
            Place([CurrentRoom], gamePlay);
        }
        catch
        {
            RoomTracker.Detach();
            GamePlay = null!;
            throw;
        }
    }

    void ILevel.Attach(IGamePlay gamePlay) => Attach(gamePlay);

    internal void Unattach()
    {
        RoomTracker.Detach();
        GamePlay = null!; // 似乎破壞了nullable但是無妨，在Unattach狀態下調用功能本就是非法的，這會讓它一如預期地拋出異常
    }

    void ILevel.Unattach() => Unattach();

    void ILevel.NotifySceneObjectAdded(ISceneObject obj) => RoomTracker.NotifySceneObjectAdded(obj);

    void ILevel.NotifyBeforeSceneObjectsRemoved(IReadOnlyList<ISceneObject> objects) => RoomTracker.NotifyBeforeSceneObjectsRemoved(objects);

    void ILevel.NotifyBeforeSceneReplaced(IScene oldScene) => RoomTracker.NotifyBeforeSceneReplaced(oldScene);

    void ILevel.NotifyAfterSceneReplaced(IScene newScene) => RoomTracker.NotifyAfterSceneReplaced(newScene);
}