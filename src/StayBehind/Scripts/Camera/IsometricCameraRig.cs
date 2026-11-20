using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Camera;

/// <summary>
/// Orthogonal isometric camera rig supporting yaw-aligned XZ panning and clamped orthographic zoom.
/// Runs in _Process so camera navigation remains responsive when simulation physics ticks are paused.
/// </summary>
public partial class IsometricCameraRig : Node3D
{
    [Export]
    public NodePath CameraPath { get; set; } = new("Camera3D");

    [Export]
    public float YawDegrees { get; set; } = 45.0f;

    [Export]
    public float PanSpeed { get; set; } = 18.0f;

    [Export]
    public float ZoomStep { get; set; } = 2.0f;

    [Export]
    public float MinOrthoSize { get; set; } = 8.0f;

    [Export]
    public float MaxOrthoSize { get; set; } = 40.0f;

    [Export]
    public float InitialOrthoSize { get; set; } = 24.0f;

    [Export]
    public float BoundsMinX { get; set; } = -28.0f;

    [Export]
    public float BoundsMaxX { get; set; } = 28.0f;

    [Export]
    public float BoundsMinZ { get; set; } = -28.0f;

    [Export]
    public float BoundsMaxZ { get; set; } = 28.0f;

    [Export]
    public float Smoothing { get; set; } = 14.0f;

    [Export]
    public float EdgePanMarginPx { get; set; } = 16.0f;

    [Export]
    public bool FullscreenEdgePanEnabled { get; set; } = true;

    private Camera3D _camera;
    private Vector3 _targetPosition;
    private float _targetOrthoSize;

    public Vector3 TargetPosition => _targetPosition;

    public float TargetOrthoSize => _targetOrthoSize;

    public Camera3D Camera => _camera;

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>(CameraPath);
        _camera.Projection = Camera3D.ProjectionType.Orthogonal;

        var clampedStart = Interop.CameraMath.StepPan(
            ToVec3(Position),
            new Vec2(0.0f, 0.0f),
            YawDegrees,
            PanSpeed,
            0.0f,
            GetMapBounds());
        _targetPosition = ToVector3(clampedStart);
        Position = _targetPosition;

        _targetOrthoSize = Interop.CameraMath.StepZoom(InitialOrthoSize, 0.0f, MinOrthoSize, MaxOrthoSize);
        _camera.Size = _targetOrthoSize;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("camera_zoom_in", allowEcho: true))
        {
            ApplyZoomDelta(-ZoomStep);
            GetViewport()?.SetInputAsHandled();
        }
        else if (@event.IsActionPressed("camera_zoom_out", allowEcho: true))
        {
            ApplyZoomDelta(ZoomStep);
            GetViewport()?.SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            ProcessCameraRig(delta);
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("IsometricCameraRig._Process", t0);
        }
    }

    private void ProcessCameraRig(double delta)
    {
        if (_camera == null)
        {
            return;
        }

        float dt = (float)delta;
        float panX = Input.GetAxis("camera_pan_left", "camera_pan_right");
        float panY = Input.GetAxis("camera_pan_down", "camera_pan_up");
        var panInput = CombinePanInput(
            new Vec2(panX, panY),
            SampleFullscreenEdgePan());

        var nextTarget = Interop.CameraMath.StepPan(
            ToVec3(_targetPosition),
            panInput,
            YawDegrees,
            PanSpeed,
            dt,
            GetMapBounds());
        _targetPosition = ToVector3(nextTarget);

        if (Smoothing <= 0.0f)
        {
            Position = _targetPosition;
            _camera.Size = _targetOrthoSize;
        }
        else
        {
            float weight = 1.0f - MathF.Exp(-Smoothing * dt);
            Position = Position.Lerp(_targetPosition, weight);
            _camera.Size = Mathf.Lerp(_camera.Size, _targetOrthoSize, weight);
        }
    }

    private void ApplyZoomDelta(float delta)
    {
        _targetOrthoSize = Interop.CameraMath.StepZoom(_targetOrthoSize, delta, MinOrthoSize, MaxOrthoSize);
    }

    public static Vec2 ComputeFullscreenEdgePan(bool isFullscreen, Vec2 mousePos, Vec2 viewportSize, float edgeMarginPx)
    {
        if (!isFullscreen ||
            edgeMarginPx <= 0.0f ||
            viewportSize.X <= 0.0f ||
            viewportSize.Y <= 0.0f ||
            mousePos.X < 0.0f ||
            mousePos.X > viewportSize.X ||
            mousePos.Y < 0.0f ||
            mousePos.Y > viewportSize.Y)
        {
            return new Vec2(0.0f, 0.0f);
        }

        float x = (mousePos.X <= edgeMarginPx ? -1.0f : 0.0f) +
                  (mousePos.X >= viewportSize.X - edgeMarginPx ? 1.0f : 0.0f);
        float y = (mousePos.Y <= edgeMarginPx ? 1.0f : 0.0f) +
                  (mousePos.Y >= viewportSize.Y - edgeMarginPx ? -1.0f : 0.0f);
        return new Vec2(x, y);
    }

    public static Vec2 CombinePanInput(Vec2 keyboardInput, Vec2 edgeInput)
    {
        return new Vec2(
            Math.Clamp(keyboardInput.X + edgeInput.X, -1.0f, 1.0f),
            Math.Clamp(keyboardInput.Y + edgeInput.Y, -1.0f, 1.0f));
    }

    private Vec2 SampleFullscreenEdgePan()
    {
        if (!FullscreenEdgePanEnabled || !IsFullscreenWindow())
        {
            return new Vec2(0.0f, 0.0f);
        }

        var viewport = GetViewport();
        if (viewport == null)
        {
            return new Vec2(0.0f, 0.0f);
        }

        var viewportSize = viewport.GetVisibleRect().Size;
        var mousePos = viewport.GetMousePosition();
        return ComputeFullscreenEdgePan(
            true,
            new Vec2(mousePos.X, mousePos.Y),
            new Vec2(viewportSize.X, viewportSize.Y),
            EdgePanMarginPx);
    }

    public static bool IsFullscreenWindowMode(Window.ModeEnum mode)
    {
        return mode == Window.ModeEnum.Fullscreen ||
               mode == Window.ModeEnum.ExclusiveFullscreen;
    }

    public static bool IsFullscreenDisplayMode(DisplayServer.WindowMode mode)
    {
        return mode == DisplayServer.WindowMode.Fullscreen ||
               mode == DisplayServer.WindowMode.ExclusiveFullscreen;
    }

    private bool IsFullscreenWindow()
    {
        var window = GetWindow();
        if (window == null || !window.HasFocus())
        {
            return false;
        }

        return IsFullscreenWindowMode(window.Mode) ||
               IsFullscreenDisplayMode(DisplayServer.WindowGetMode());
    }

    public static MapBounds InsetMapBounds(MapBounds bounds, float edgeInsetMeters = 2.0f)
    {
        float loX = MathF.Min(bounds.MinX, bounds.MaxX);
        float hiX = MathF.Max(bounds.MinX, bounds.MaxX);
        float loZ = MathF.Min(bounds.MinZ, bounds.MaxZ);
        float hiZ = MathF.Max(bounds.MinZ, bounds.MaxZ);
        float inset = MathF.Max(0.0f, edgeInsetMeters);

        float minX = loX + inset;
        float maxX = hiX - inset;
        if (minX > maxX)
        {
            float midX = (loX + hiX) * 0.5f;
            minX = midX;
            maxX = midX;
        }

        float minZ = loZ + inset;
        float maxZ = hiZ - inset;
        if (minZ > maxZ)
        {
            float midZ = (loZ + hiZ) * 0.5f;
            minZ = midZ;
            maxZ = midZ;
        }

        return new MapBounds(minX, maxX, minZ, maxZ);
    }

    public void ConfigureMapBounds(MapBounds bounds, float edgeInsetMeters = 2.0f)
    {
        var insetBounds = InsetMapBounds(bounds, edgeInsetMeters);
        BoundsMinX = insetBounds.MinX;
        BoundsMaxX = insetBounds.MaxX;
        BoundsMinZ = insetBounds.MinZ;
        BoundsMaxZ = insetBounds.MaxZ;

        if (_camera != null)
        {
            var clampedTarget = Interop.CameraMath.StepPan(
                ToVec3(_targetPosition),
                new Vec2(0.0f, 0.0f),
                YawDegrees,
                PanSpeed,
                0.0f,
                insetBounds);
            _targetPosition = ToVector3(clampedTarget);
        }
    }

    public static Vec3 ComputeFocusTarget(SoldierSpawnDto[] squadSpawns, Vec3 fallbackPosition, MapBounds bounds)
    {
        float targetX = fallbackPosition.X;
        float targetZ = fallbackPosition.Z;
        if (squadSpawns != null && squadSpawns.Length > 0)
        {
            float sumX = 0.0f;
            float sumZ = 0.0f;
            for (int i = 0; i < squadSpawns.Length; i++)
            {
                sumX += squadSpawns[i].Position.X;
                sumZ += squadSpawns[i].Position.Z;
            }

            targetX = sumX / squadSpawns.Length;
            targetZ = sumZ / squadSpawns.Length;
        }

        float loX = MathF.Min(bounds.MinX, bounds.MaxX);
        float hiX = MathF.Max(bounds.MinX, bounds.MaxX);
        float loZ = MathF.Min(bounds.MinZ, bounds.MaxZ);
        float hiZ = MathF.Max(bounds.MinZ, bounds.MaxZ);
        return new Vec3(
            Math.Clamp(targetX, loX, hiX),
            0.0f,
            Math.Clamp(targetZ, loZ, hiZ));
    }

    public void FocusOnSquadSpawns(SoldierSpawnDto[] squadSpawns, Vec3 fallbackPosition)
    {
        var target = ComputeFocusTarget(squadSpawns, fallbackPosition, GetMapBounds());
        _targetPosition = ToVector3(target);
        Position = _targetPosition;
    }

    public MapBounds GetMapBounds()
    {
        return new MapBounds(
            MathF.Min(BoundsMinX, BoundsMaxX),
            MathF.Max(BoundsMinX, BoundsMaxX),
            MathF.Min(BoundsMinZ, BoundsMaxZ),
            MathF.Max(BoundsMinZ, BoundsMaxZ));
    }

    private static Vec3 ToVec3(Vector3 v) => new(v.X, v.Y, v.Z);

    private static Vector3 ToVector3(Vec3 v) => new(v.X, v.Y, v.Z);
}
