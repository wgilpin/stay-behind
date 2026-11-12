namespace StayBehind.Core

open System

type ActorId = ActorId of string

module ActorId =
    let value (ActorId id) = id

[<Struct>]
type Vec3 =
    { X: float32
      Y: float32
      Z: float32 }

module Vec3 =
    let zero = { X = 0.0f; Y = 0.0f; Z = 0.0f }

    let create x y z = { X = x; Y = y; Z = z }

    let add (a: Vec3) (b: Vec3) =
        { X = a.X + b.X
          Y = a.Y + b.Y
          Z = a.Z + b.Z }

    let sub (a: Vec3) (b: Vec3) =
        { X = a.X - b.X
          Y = a.Y - b.Y
          Z = a.Z - b.Z }

    let scale (s: float32) (v: Vec3) =
        { X = v.X * s
          Y = v.Y * s
          Z = v.Z * s }

    let lengthSq (v: Vec3) =
        v.X * v.X + v.Y * v.Y + v.Z * v.Z

    let dot (a: Vec3) (b: Vec3) =
        a.X * b.X + a.Y * b.Y + a.Z * b.Z

    let length (v: Vec3) =
        MathF.Sqrt(lengthSq v)

    let distance (a: Vec3) (b: Vec3) =
        length (sub b a)

    let normalize (v: Vec3) =
        let len = length v
        if len > 1e-6f then
            scale (1.0f / len) v
        else
            zero

[<Struct>]
type Vec2 =
    { X: float32
      Y: float32 }

module Vec2 =
    let zero = { X = 0.0f; Y = 0.0f }

    let create x y = { X = x; Y = y }

    let scale (s: float32) (v: Vec2) =
        { X = v.X * s; Y = v.Y * s }

    let lengthSq (v: Vec2) =
        v.X * v.X + v.Y * v.Y

    let length (v: Vec2) =
        MathF.Sqrt(lengthSq v)

    let normalize (v: Vec2) =
        let len = length v
        if len > 1e-6f then
            scale (1.0f / len) v
        else
            zero

[<Struct>]
type MapBounds =
    { MinX: float32
      MaxX: float32
      MinZ: float32
      MaxZ: float32 }

module MapBounds =
    let create minX maxX minZ maxZ =
        { MinX = MathF.Min(minX, maxX)
          MaxX = MathF.Max(minX, maxX)
          MinZ = MathF.Min(minZ, maxZ)
          MaxZ = MathF.Max(minZ, maxZ) }

    let clampXZ (bounds: MapBounds) (v: Vec3) =
        let loX = MathF.Min(bounds.MinX, bounds.MaxX)
        let hiX = MathF.Max(bounds.MinX, bounds.MaxX)
        let loZ = MathF.Min(bounds.MinZ, bounds.MaxZ)
        let hiZ = MathF.Max(bounds.MinZ, bounds.MaxZ)
        { X = Math.Clamp(v.X, loX, hiX)
          Y = v.Y
          Z = Math.Clamp(v.Z, loZ, hiZ) }
