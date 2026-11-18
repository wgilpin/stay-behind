namespace StayBehind.Core

open System

module Combat =
    let DefaultWeaponRange = 22.0f
    let DefaultWeaponCooldownSeconds = 0.75f
    let DefaultWeaponDamage = 25
    let DefaultRevivedHpCap = 25
    let MinInjuredMoveSpeedMultiplier = 0.25f
    let DefaultFirstAidKits = Logistics.DefaultStartingFirstAidKits
    let CoverAlignmentThreshold = 0.35f

    let canSoldierFire (trackAmmo: bool) (ammoRounds: int) : bool =
        not trackAmmo || ammoRounds > 0

    let consumeShotAmmo (trackAmmo: bool) (ammoRounds: int) : int =
        if trackAmmo then max 0 (ammoRounds - 1) else ammoRounds
    let ProneRangedCoverMinDistance = 4.0f
    let KneelingOpenGroundHitMultiplier = 0.75f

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

    let effectiveCoverGradeForStance
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (targetStance: SoldierStance)
        (distance: float32)
        : CoverGrade =
        let baseCover = effectiveCoverGrade shooterPos targetPos targetCoverSlot sightlineCover
        if targetStance = SoldierStance.Prone
           && distance >= ProneRangedCoverMinDistance
           && int baseCover < int CoverGrade.Partial then
            CoverGrade.Partial
        else
            baseCover

    let hitProbabilityWithAccuracy
        (distance: float32)
        (weaponRange: float32)
        (coverGrade: CoverGrade)
        (accuracyMultiplier: float32)
        : float32 =
        let safeRange = MathF.Max(1.0f, weaponRange)
        let rangeRatio = Math.Clamp(distance / safeRange, 0.0f, 1.0f)
        let baseChance = 0.80f - 0.20f * rangeRatio
        let coverMultiplier =
            match coverGrade with
            | CoverGrade.Partial -> 0.45f
            | CoverGrade.High -> 0.25f
            | _ -> 1.0f
        let safeAccuracy = Math.Max(0.0f, accuracyMultiplier)
        Math.Clamp(baseChance * coverMultiplier * safeAccuracy, 0.05f, 0.95f)

    let hitProbability (distance: float32) (weaponRange: float32) (coverGrade: CoverGrade) : float32 =
        hitProbabilityWithAccuracy distance weaponRange coverGrade 1.0f

    let shotHitProbabilityForStance
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (targetStance: SoldierStance)
        (distance: float32)
        (weaponRange: float32)
        (accuracyMultiplier: float32)
        : float32 =
        let cover =
            effectiveCoverGradeForStance
                shooterPos
                targetPos
                targetCoverSlot
                sightlineCover
                targetStance
                distance
        let stanceAccuracy =
            if targetStance = SoldierStance.Kneeling
               && cover = CoverGrade.None
               && distance >= ProneRangedCoverMinDistance then
                accuracyMultiplier * KneelingOpenGroundHitMultiplier
            else
                accuracyMultiplier
        hitProbabilityWithAccuracy distance weaponRange cover stanceAccuracy

    let resolveShotWithAccuracyForStance
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (targetStance: SoldierStance)
        (distance: float32)
        (weaponRange: float32)
        (accuracyMultiplier: float32)
        (rng: DeterministicRng)
        : bool * DeterministicRng =
        let prob =
            shotHitProbabilityForStance
                shooterPos
                targetPos
                targetCoverSlot
                sightlineCover
                targetStance
                distance
                weaponRange
                accuracyMultiplier
        let roll, nextRng = DeterministicRng.nextFloat01 rng
        roll < prob, nextRng

    let resolveShotWithAccuracy
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (distance: float32)
        (weaponRange: float32)
        (accuracyMultiplier: float32)
        (rng: DeterministicRng)
        : bool * DeterministicRng =
        resolveShotWithAccuracyForStance
            shooterPos
            targetPos
            targetCoverSlot
            sightlineCover
            SoldierStance.Standing
            distance
            weaponRange
            accuracyMultiplier
            rng

    let resolveShotForStance
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (targetStance: SoldierStance)
        (distance: float32)
        (weaponRange: float32)
        (rng: DeterministicRng)
        : bool * DeterministicRng =
        resolveShotWithAccuracyForStance
            shooterPos
            targetPos
            targetCoverSlot
            sightlineCover
            targetStance
            distance
            weaponRange
            1.0f
            rng

    let resolveShot
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (targetCoverSlot: CoverSlot option)
        (sightlineCover: CoverGrade)
        (distance: float32)
        (weaponRange: float32)
        (rng: DeterministicRng)
        : bool * DeterministicRng =
        resolveShotForStance
            shooterPos
            targetPos
            targetCoverSlot
            sightlineCover
            SoldierStance.Standing
            distance
            weaponRange
            rng

    let applyDamage (currentHp: int) (damage: int) : int * int * bool =
        if currentHp <= 0 then
            0, 0, false
        else
            let nextHp = max 0 (currentHp - max 0 damage)
            let applied = currentHp - nextHp
            let downedNow = nextHp = 0
            nextHp, applied, downedNow

    let hpRatio (hp: int) : float32 =
        Math.Clamp(float32 hp / 100.0f, 0.0f, 1.0f)

    let moveSpeedMultiplier (hp: int) : float32 =
        if hp <= 0 then
            0.0f
        else
            max MinInjuredMoveSpeedMultiplier (hpRatio hp)

    let applyHealing (currentHp: int) (revivedCap: int) (amount: int) : int =
        let cap = Math.Clamp(revivedCap, 0, 100)
        Math.Clamp(currentHp + max 0 amount, 0, cap)
