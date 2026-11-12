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
