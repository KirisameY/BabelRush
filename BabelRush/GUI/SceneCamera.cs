using System.Diagnostics.CodeAnalysis;

using Godot;

namespace BabelRushR.Game.GUI;

[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class SceneCamera : Camera2D
{
    #region Scene & Lifetime

    private SceneCamera() { }

    private static PackedScene Scene => field ??= GD.Load<PackedScene>("res://GUI/SceneCamera.tscn");
    public static SceneCamera New() => Scene.Instantiate<SceneCamera>();

    public override void _EnterTree()
    {
        if (_hasTarget && !_snapped) ApplyPosition();
    }

    #endregion


    #region Follow

    private double _targetX;
    private bool _hasTarget;
    private bool _snapped;

    [Export]
    public Vector2 FollowOffset
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            ApplyPosition();
        }
    } = new(200f, 0f);

    public double TargetX
    {
        get => _targetX;
        set
        {
            _targetX   = value;
            _hasTarget = true;
            ApplyPosition();
        }
    }

    public void ResetSnap() => _snapped = false;

    private void ApplyPosition()
    {
        Position = new Vector2((float)_targetX, 0f) + FollowOffset;
        if (!IsInsideTree() || _snapped) return;
        ResetSmoothing();
        _snapped = true;
    }

    #endregion
}
