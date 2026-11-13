namespace StayBehind.Core

open System

module Combat =
    let DefaultWeaponRange = 22.0f
    let DefaultWeaponCooldownSeconds = 0.75f
    let DefaultWeaponDamage = 25
    let CoverAlignmentThreshold = 0.35f

    let effectiveCoverGrade
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        : CoverGrade =
        let slotGrade =
            match targetCoverSlot with
            | Some slot when slot.Grade <> CoverGrade.None ->
                let toShooter = Vec3.normalize (Vec3.flattenXZ (Vec3.sub shooterPos targetPos))
                let coverDir = Vec3.normalize (Vec3.flattenXZ slot.Normal)
                if Vec3.dot coverDir toShooter > CoverAlignmentThreshold then
                    slot.Grade
                else
                    CoverGrade.None
            | _ -> CoverGrade.None

        if int slotGrade >= int sightlineCover then
            slotGrade
        else
            sightlineCover

    let hitProbability (distance: float32) (weaponRange: float32) (coverGrade: CoverGrade) : float32 =
        let safeRange = MathF.Max(1.0f, weaponRange)
        let rangeRatio = Math.Clamp(distance / safeRange, 0.0f, 1.0f)
        let baseChance = 0.80f - 0.20f * rangeRatio
        let coverMultiplier =
            match coverGrade with
            | CoverGrade.Partial -> 0.45f
            | CoverGrade.High -> 0.25f
            | _ -> 1.0f
        Math.Clamp(baseChance * coverMultiplier, 0.05f, 0.95f)

    let resolveShot
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (distance: float32)
        (weaponRange: float32)
        (rng: DeterministicRng)
        : bool * DeterministicRng =
        let cover = effectiveCoverGrade shooterPos targetPos targetCoverSlot sightlineCover
        let prob = hitProbability distance weaponRange cover
        let roll, nextRng = DeterministicRng.nextFloat01 rng
        roll < prob, nextRng

    let applyDamage (currentHp: int) (damage: int) : int * int * bool =
        if currentHp <= 0 then
            0, 0, false
        else
            let nextHp = max 0 (currentHp - max 0 damage)
            let applied = currentHp - nextHp
            let downedNow = nextHp = 0
            nextHp, applied, downedNow
