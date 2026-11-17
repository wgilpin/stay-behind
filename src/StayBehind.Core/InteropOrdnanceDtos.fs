namespace StayBehind.Core

[<Struct>]
type ActiveSmokeCloudDto =
    { Id: int
      ThrowerId: string
      Center: Vec3
      Radius: float32
      RemainingSeconds: float32
      TotalSeconds: float32 }

[<Struct>]
type EmplacedClaymoreDto =
    { Id: int
      OwnerId: string
      Position: Vec3
      Facing: Vec3
      Mode: ClaymoreTriggerMode
      IsArmed: bool
      ArmingRemainingSeconds: float32 }
