namespace StayBehind.Core

open System

[<Struct>]
type GroupMemberOrigin =
    val ActorId: string
    val Position: Vec3
    new(actorId: string, position: Vec3) = { ActorId = actorId; Position = position }

[<Struct>]
type GroupMoveSlot =
    val ActorId: string
    val Destination: Vec3
    new(actorId: string, destination: Vec3) = { ActorId = actorId; Destination = destination }

module SquadFormation =
    [<Literal>]
    let FormationSpacingMeters = 1.8f

    let private slotFactors (count: int) (index: int) : float32 * float32 =
        if count <= 1 then
            0.0f, 0.0f
        elif count = 2 then
            if index = 0 then -0.5f, 0.0f else 0.5f, -0.35f
        elif count = 3 then
            match index with
            | 0 -> 0.0f, 0.5f
            | 1 -> -0.6f, -0.45f
            | _ -> 0.6f, -0.45f
        else
            match index with
            | 0 -> -0.5f, 0.5f
            | 1 -> 0.5f, 0.3f
            | 2 -> -0.65f, -0.5f
            | 3 -> 0.65f, -0.65f
            | i ->
                let row = i / 2
                let lat = if i % 2 = 0 then -0.65f else 0.65f
                lat, 0.5f - float32 row

    let computeGroupMoveDestinations
        (members: GroupMemberOrigin[])
        (target: Vec3)
        (bounds: MapBounds)
        : GroupMoveSlot[] =
        if isNull members || members.Length = 0 then
            Array.empty
        else
            let targetXZ = Vec3.flattenXZ target
            let hasBounds = bounds.MaxX > bounds.MinX && bounds.MaxZ > bounds.MinZ

            if members.Length = 1 then
                let dest = if hasBounds then MapBounds.clampXZ bounds targetXZ else targetXZ
                [| GroupMoveSlot(members.[0].ActorId, dest) |]
            else
                let count = members.Length
                let mutable sumX = 0.0f
                let mutable sumZ = 0.0f
                for i in 0 .. count - 1 do
                    sumX <- sumX + members.[i].Position.X
                    sumZ <- sumZ + members.[i].Position.Z

                let invCount = 1.0f / float32 count
                let centroid = Vec3.create (sumX * invCount) 0.0f (sumZ * invCount)
                let rawDir = Vec3.sub targetXZ centroid
                let fwd =
                    if Vec3.lengthSq rawDir > 1e-4f then
                        Vec3.normalize rawDir
                    else
                        Vec3.create 0.0f 0.0f -1.0f
                let right = Vec3.create -fwd.Z 0.0f fwd.X

                let offsets =
                    Array.init count (fun idx ->
                        let latFactor, fwdFactor = slotFactors count idx
                        let lat = latFactor * FormationSpacingMeters
                        let depth = fwdFactor * FormationSpacingMeters
                        Vec3.add (Vec3.scale lat right) (Vec3.scale depth fwd))

                let anchor =
                    if not hasBounds then
                        targetXZ
                    else
                        let mutable minOffX = 0.0f
                        let mutable maxOffX = 0.0f
                        let mutable minOffZ = 0.0f
                        let mutable maxOffZ = 0.0f
                        for i in 0 .. count - 1 do
                            minOffX <- MathF.Min(minOffX, offsets.[i].X)
                            maxOffX <- MathF.Max(maxOffX, offsets.[i].X)
                            minOffZ <- MathF.Min(minOffZ, offsets.[i].Z)
                            maxOffZ <- MathF.Max(maxOffZ, offsets.[i].Z)

                        let loX = bounds.MinX - minOffX
                        let hiX = bounds.MaxX - maxOffX
                        let loZ = bounds.MinZ - minOffZ
                        let hiZ = bounds.MaxZ - maxOffZ
                        let clampedX =
                            if loX <= hiX then Math.Clamp(targetXZ.X, loX, hiX) else Math.Clamp(targetXZ.X, bounds.MinX, bounds.MaxX)
                        let clampedZ =
                            if loZ <= hiZ then Math.Clamp(targetXZ.Z, loZ, hiZ) else Math.Clamp(targetXZ.Z, bounds.MinZ, bounds.MaxZ)
                        Vec3.create clampedX 0.0f clampedZ

                Array.init count (fun idx ->
                    let rawDest = Vec3.add anchor offsets.[idx]
                    let finalDest = if hasBounds then MapBounds.clampXZ bounds rawDest else rawDest
                    GroupMoveSlot(members.[idx].ActorId, finalDest))
