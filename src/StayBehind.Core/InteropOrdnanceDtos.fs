namespace StayBehind.Core

[<Struct>]
type ActiveSmokeCloudDto =
    { Id: int
      ThrowerId: string
      Center: Vec3
      Radius: float32
      RemainingSeconds: float32
      TotalSeconds: float32 }
