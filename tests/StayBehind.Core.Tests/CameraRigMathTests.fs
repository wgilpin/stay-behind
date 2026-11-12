module StayBehind.Core.Tests.CameraRigMathTests

open System
open StayBehind.Core
open Xunit

[<Fact>]
let ``StepPan_rotates_screen_input_to_isometric_xz_axes_with_normalized_diagonals`` () =
    let origin = Vec3.create 0.0f 1.5f 0.0f
    let bounds = { MinX = -26.0f; MaxX = 26.0f; MinZ = -26.0f; MaxZ = 26.0f }
    let yawDegrees = 45.0f
    let panSpeed = 10.0f
    let dt = 1.0f
    let invSqrt2 = 1.0f / MathF.Sqrt(2.0f)

    let pannedRight =
        Interop.CameraMath.StepPan origin (Vec2.create 1.0f 0.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(panSpeed * invSqrt2, pannedRight.X, 4)
    Assert.Equal(1.5f, pannedRight.Y, 4)
    Assert.Equal(-panSpeed * invSqrt2, pannedRight.Z, 4)

    let pannedUp =
        Interop.CameraMath.StepPan origin (Vec2.create 0.0f 1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(-panSpeed * invSqrt2, pannedUp.X, 4)
    Assert.Equal(1.5f, pannedUp.Y, 4)
    Assert.Equal(-panSpeed * invSqrt2, pannedUp.Z, 4)

    let pannedDiag =
        Interop.CameraMath.StepPan origin (Vec2.create 1.0f 1.0f) yawDegrees panSpeed dt bounds

    let diagDistance = Vec3.distance origin pannedDiag
    Assert.Equal(panSpeed, diagDistance, 4)
    Assert.Equal(0.0f, pannedDiag.X, 4)
    Assert.Equal(1.5f, pannedDiag.Y, 4)
    Assert.Equal(-panSpeed, pannedDiag.Z, 4)

    let pannedIdle =
        Interop.CameraMath.StepPan origin Vec2.zero yawDegrees panSpeed dt bounds

    Assert.Equal(origin, pannedIdle)

[<Fact>]
let ``StepPan_clamps_camera_target_within_map_bounds`` () =
    let bounds = { MinX = -26.0f; MaxX = 26.0f; MinZ = -26.0f; MaxZ = 26.0f }
    let yawDegrees = 45.0f
    let panSpeed = 10.0f
    let dt = 1.0f
    let elevation = 2.25f

    let atMinX =
        Interop.CameraMath.StepPan (Vec3.create -25.0f elevation 0.0f) (Vec2.create -1.0f 1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MinX, atMinX.X, 4)
    Assert.Equal(elevation, atMinX.Y, 4)

    let atMaxX =
        Interop.CameraMath.StepPan (Vec3.create 25.0f elevation 0.0f) (Vec2.create 1.0f -1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MaxX, atMaxX.X, 4)
    Assert.Equal(elevation, atMaxX.Y, 4)

    let atMinZ =
        Interop.CameraMath.StepPan (Vec3.create 0.0f elevation -25.0f) (Vec2.create 1.0f 1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MinZ, atMinZ.Z, 4)
    Assert.Equal(elevation, atMinZ.Y, 4)

    let atMaxZ =
        Interop.CameraMath.StepPan (Vec3.create 0.0f elevation 25.0f) (Vec2.create -1.0f -1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MaxZ, atMaxZ.Z, 4)
    Assert.Equal(elevation, atMaxZ.Y, 4)

[<Fact>]
let ``StepZoom_clamps_orthographic_size_between_min_and_max`` () =
    let minOrtho = 8.0f
    let maxOrtho = 40.0f

    let mutable size = 24.0f
    let zoomInSteps = ResizeArray<float32>()
    for _ in 1..5 do
        let nextSize = Interop.CameraMath.StepZoom size -6.0f minOrtho maxOrtho
        Assert.True(nextSize <= size, $"Expected monotonic zoom-in: {nextSize} <= {size}")
        Assert.InRange(nextSize, minOrtho, maxOrtho)
        zoomInSteps.Add(nextSize)
        size <- nextSize

    Assert.Equal(18.0f, zoomInSteps.[0], 4)
    Assert.Equal(12.0f, zoomInSteps.[1], 4)
    Assert.Equal(8.0f, zoomInSteps.[2], 4)
    Assert.Equal(8.0f, zoomInSteps.[4], 4)

    let zoomOutSteps = ResizeArray<float32>()
    for _ in 1..6 do
        let nextSize = Interop.CameraMath.StepZoom size 8.0f minOrtho maxOrtho
        Assert.True(nextSize >= size, $"Expected monotonic zoom-out: {nextSize} >= {size}")
        Assert.InRange(nextSize, minOrtho, maxOrtho)
        zoomOutSteps.Add(nextSize)
        size <- nextSize

    Assert.Equal(16.0f, zoomOutSteps.[0], 4)
    Assert.Equal(40.0f, zoomOutSteps.[3], 4)
    Assert.Equal(40.0f, zoomOutSteps.[5], 4)
