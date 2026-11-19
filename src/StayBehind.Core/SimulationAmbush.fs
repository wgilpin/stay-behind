namespace StayBehind.Core

module SimulationAmbush =
    let isDeliberateShot (wasSprintingBeforeStep: bool) (soldier: SoldierState) : bool =
        not wasSprintingBeforeStep
        && not soldier.IsSprinting
        && not (Suppression.isPinned soldier.Suppression)

    let private usesCovertOrRaidAmbushRules (state: SimulationState) (soldier: SoldierState) : bool =
        state.TrackAmmo
        || state.EnableQrfTimer
        || Option.isSome state.BaseEntrance
        || soldier.ActiveWeaponSlot <> ActiveWeaponSlot.Primary
        || soldier.Loadout.PrimaryWeapon <> PrimaryWeaponKind.Unsuppressed556

    let isLocalUnseenAmbushStrike
        (state: SimulationState)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (wasSprintingBeforeStep: bool)
        (soldier: SoldierState)
        (target: PatrolMemberState)
        : bool =
        if not (isDeliberateShot wasSprintingBeforeStep soldier)
           || target.Hp <= 0
           || target.Posture = EscapedOffMap
           || not (Acoustics.isTargetUnalerted target) then
            false
        elif Ai.usesTacticalAwareness state.PatrolGoal && usesCovertOrRaidAmbushRules state soldier then
            not (Ai.canPatrolMemberSeeSoldier effectiveSightRange state.Weather sightlines target soldier)
        else
            Acoustics.isGuaranteedStealthStrike soldier target
