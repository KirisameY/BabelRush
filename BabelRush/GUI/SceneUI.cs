using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Game.Binding;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.BindingBridge;
using KirisameY.BindingBridge.CollectionBinding.SimpleCollectionObservers;
using KirisameY.GenericUtils;

namespace BabelRushR.Game.GUI;

/// <summary>
///     场景的视图节点：以 <see cref="ICollection{T}"/> 的身份承载场景里的物件节点，
///     内容由 <see cref="SceneViewModel.Objects"/> 经数据绑定驱动。
/// </summary>
[SuppressMessage("ReSharper", "ClassCannotBeInstantiated")]
public partial class SceneUI : Node2D, ISimpleCollectionObserver<SceneObjectViewModel>
{
    #region Scene & Lifetime

    private SceneUI() { }

    public override void _EnterTree() => Rebind();

    public override void _ExitTree()
    {
        Unbind();
        _hasCameraTarget = false;
    }

    #endregion


    #region Camera

    private Camera2D Camera => field ??= GetNode<Camera2D>("Camera");

    [Export]
    public Vector2 CameraOffset { get; set; } = new(200f, 0f);

    private double _cameraTargetX;
    private bool _hasCameraTarget;
    private bool _cameraSnapped;

    public double CameraTargetX
    {
        get => _cameraTargetX;
        set
        {
            _cameraTargetX   = value;
            _hasCameraTarget = true;
            UpdateCameraPosition();
        }
    }

    private void UpdateCameraPosition()
    {
        if (!IsInsideTree()) return;
        Camera.Position = new Vector2((float)_cameraTargetX, 0f) + CameraOffset;
        if (_cameraSnapped) return;
        Camera.ResetSmoothing();
        _cameraSnapped = true;
    }

    #endregion


    #region Binding

    private readonly Dictionary<SceneObjectViewModel, SceneObjectUI> _views = [];
    private readonly List<IBindHandle> _binds = [];

    public SceneViewModel? ViewModel
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (value is null)
            {
                _hasCameraTarget = false;
                _cameraSnapped   = false;
            }
            if (IsInsideTree()) Rebind();
            else Unbind();
        }
    }


    private void Rebind()
    {
        Unbind();
        if (ViewModel is not { } viewModel) return;

        // 集合绑定在构造时就会做一次全量同步（先 Clear 再逐个 Add），上一批物件节点在这里被清掉。
        _binds.Add(
            DataBinding.Binder.BindCollection(
                viewModel, vm => vm.Objects,
                this, ui => ui, TypeA.Of<SceneObjectViewModel>()
            )
        );

        // 切场景时保留已有目标坐标并立刻瞬移对齐，避免从原场景位置平滑滑入。
        if (_hasCameraTarget) UpdateCameraPosition();
    }

    private void Unbind()
    {
        _cameraSnapped = false;
        _binds.ForEach(b => b.Dispose());
        _binds.Clear();
    }

    #endregion


    #region Collection Observe

    public void Add(SceneObjectViewModel item)
    {
        if (_views.ContainsKey(item)) return;

        if (!SceneObjectViews.Dispatch.TryCreate(item, out var view))
            throw new InvalidOperationException($"No view registered for '{item.GetType()}'.");
        if (view is null) return;

        AddChild(view);
        _views.Add(item, view);
    }

    public void Remove(SceneObjectViewModel item)
    {
        if (!_views.Remove(item, out var view)) return;
        Detach(view);
    }

    public void Replace(SceneObjectViewModel oldElement, SceneObjectViewModel newElement)
    {
        // 不同原型的节点不能复用，直接按移除 + 新增处理。
        Remove(oldElement);
        Add(newElement);
    }

    public void Clear()
    {
        foreach (var view in _views.Values) Detach(view);
        _views.Clear();
    }


    /// <summary>
    ///     把物件节点从本节点上摘下并释放。解绑由节点自己的 <c>_ExitTree</c> 完成，这里不代劳。
    /// </summary>
    private void Detach(SceneObjectUI view)
    {
        RemoveChild(view);
        view.QueueFree();
    }

    #endregion
}
