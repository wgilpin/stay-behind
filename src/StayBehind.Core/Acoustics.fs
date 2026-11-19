namespace StayBehind.Core

open System

module Acoustics =
    let Varmint22LrRangeMeters = 75.0f
    let Sidearm9mmRangeMeters = 12.0f
    let DaggerFsRangeMeters = 2.2f
    let SuppressedSupersonicRadiusMeters = 32.0f
    let SuppressedSupersonicMaskRadiusMeters = 12.0f
    let SubsonicSilentRadiusMeters = 4.0f
    let MeleeSilentRadiusMeters = 1.5f
    let DefaultInvestigateAwareness = 0.65f
    let DefaultInvestigateDurationSeconds = 12.0f
    let AmbushMaxTargetAwareness = 0.25f
    let AmbushVolleyWindowSeconds = 0.4f
    let DistantGunshotSectorJitterMeters = 15.0f
    let Armoured22LrChipDamage = 5
    let AlertedUnarmoured22LrDamage = 20
    let SilentKillDamage = 100
    let SidearmAlertedDamage = 35
    let DefaultCorpseCheckInSeconds = Logistics.DefaultCorpseCheckInSeconds
    let SiteRadioConfirmSeconds = 6.0f

    let tierForSoldier (soldier: SoldierState) : AcousticTier =
        match soldier.ActiveWeaponSlot with
        | ActiveWeaponSlot.DaggerFs -> AcousticTier.MeleeSilent
        | ActiveWeaponSlot.Sidearm9mm -> AcousticTier.SubsonicSilent
        | ActiveWeaponSlot.Primary ->
            match soldier.Loadout.PrimaryWeapon with
            | PrimaryWeaponKind.Suppressed22Lr -> AcousticTier.SubsonicSilent
            | PrimaryWeaponKind.Suppressed556 -> AcousticTier.SuppressedSupersonic
            | _ -> AcousticTier.LoudUnsuppressed
        | _ -> AcousticTier.LoudUnsuppressed

    let hearingRadius (tier: AcousticTier) : float32 =
        match tier with
        | AcousticTier.LoudUnsuppressed -> Single.PositiveInfinity
        | AcousticTier.SuppressedSupersonic -> SuppressedSupersonicRadiusMeters
        | AcousticTier.SubsonicSilent -> SubsonicSilentRadiusMeters
        | AcousticTier.MeleeSilent -> MeleeSilentRadiusMeters
        | _ -> Single.PositiveInfinity

    let effectiveWeaponRange (baseWeaponRange: float32) (weather: WeatherCondition) (soldier: SoldierState) : float32 =
        match soldier.ActiveWeaponSlot with
        | ActiveWeaponSlot.DaggerFs -> DaggerFsRangeMeters
        | ActiveWeaponSlot.Sidearm9mm -> Sidearm9mmRangeMeters
        | ActiveWeaponSlot.Primary ->
            match soldier.Loadout.PrimaryWeapon with
            | PrimaryWeaponKind.Suppressed22Lr -> Varmint22LrRangeMeters * Weather.sightMultiplier weather
            | _ -> baseWeaponRange
        | _ -> baseWeaponRange

    let effectiveSoldierSightRangeWithLight (maxSightRange: float32) (weather: WeatherCondition) (dawnLightLevel: float32) (soldier: SoldierState) : float32 =
        let baseSight = Weather.effectiveSightRangeWithLight weather dawnLightLevel maxSightRange
        if soldier.Loadout.PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr then
            max baseSight (Varmint22LrRangeMeters * Weather.sightMultiplier weather * NightClock.sightMultiplierForLight dawnLightLevel)
        else
            baseSight

    let effectiveSoldierSightRange (maxSightRange: float32) (weather: WeatherCondition) (soldier: SoldierState) : float32 =
        effectiveSoldierSightRangeWithLight maxSightRange weather 0.0f soldier

    let canSoldierAttackWithActiveWeapon (trackAmmo: bool) (soldier: SoldierState) : bool =
        match soldier.ActiveWeaponSlot with
        | ActiveWeaponSlot.DaggerFs -> true
        | ActiveWeaponSlot.Sidearm9mm -> not trackAmmo || soldier.Ammo9mmRounds > 0
        | ActiveWeaponSlot.Primary ->
            match soldier.Loadout.PrimaryWeapon with
            | PrimaryWeaponKind.Suppressed22Lr -> not trackAmmo || soldier.Ammo22LrRounds > 0
            | _ -> Combat.canSoldierFire trackAmmo soldier.AmmoRounds
        | _ -> Combat.canSoldierFire trackAmmo soldier.AmmoRounds

    let consumeActiveWeaponAmmo (trackAmmo: bool) (soldier: SoldierState) : SoldierState =
        match soldier.ActiveWeaponSlot with
        | ActiveWeaponSlot.DaggerFs -> soldier
        | ActiveWeaponSlot.Sidearm9mm ->
            { soldier with Ammo9mmRounds = Combat.consumeShotAmmo trackAmmo soldier.Ammo9mmRounds }
        | ActiveWeaponSlot.Primary ->
            match soldier.Loadout.PrimaryWeapon with
            | PrimaryWeaponKind.Suppressed22Lr ->
                { soldier with Ammo22LrRounds = Combat.consumeShotAmmo trackAmmo soldier.Ammo22LrRounds }
            | _ ->
                { soldier with AmmoRounds = Combat.consumeShotAmmo trackAmmo soldier.AmmoRounds }
        | _ ->
            { soldier with AmmoRounds = Combat.consumeShotAmmo trackAmmo soldier.AmmoRounds }

    let isTargetUnalerted (target: PatrolMemberState) : bool =
        target.Awareness < 1.0f
        && target.Posture <> Engaging
        && target.Posture <> FallingBack
        && target.Posture <> Routing
        && target.Posture <> RunningOffMap

    let isTargetUnsuspecting (target: PatrolMemberState) : bool =
        target.Posture = Patrolling
        && target.Awareness < AmbushMaxTargetAwareness

    let resolveShotDamage
        (isAmbushStrike: bool)
        (isSubsonicWitnessSilencing: bool)
        (baseWeaponDamage: int)
        (soldier: SoldierState)
        (target: PatrolMemberState)
        : int =
        if isAmbushStrike || isSubsonicWitnessSilencing then
            SilentKillDamage
        else
            match soldier.ActiveWeaponSlot with
            | ActiveWeaponSlot.DaggerFs -> SilentKillDamage
            | ActiveWeaponSlot.Sidearm9mm -> SidearmAlertedDamage
            | ActiveWeaponSlot.Primary ->
                match soldier.Loadout.PrimaryWeapon with
                | PrimaryWeaponKind.Suppressed22Lr ->
                    if target.IsArmoured then Armoured22LrChipDamage else AlertedUnarmoured22LrDamage
                | _ -> baseWeaponDamage
            | _ -> baseWeaponDamage

    let resolveWeaponAttackDamage (baseWeaponDamage: int) (soldier: SoldierState) (target: PatrolMemberState) : int =
        resolveShotDamage (isTargetUnsuspecting target) false baseWeaponDamage soldier target

    let isGuaranteedStealthStrike (soldier: SoldierState) (target: PatrolMemberState) : bool =
        match soldier.ActiveWeaponSlot with
        | ActiveWeaponSlot.DaggerFs -> true
        | ActiveWeaponSlot.Sidearm9mm -> isTargetUnalerted target
        | ActiveWeaponSlot.Primary when soldier.Loadout.PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr ->
            isTargetUnalerted target
        | _ -> false

    let isSilentElimination (tier: AcousticTier) (targetBeforeHit: PatrolMemberState) : bool =
        match tier with
        | AcousticTier.SubsonicSilent
        | AcousticTier.MeleeSilent -> true
        | AcousticTier.SuppressedSupersonic -> isTargetUnalerted targetBeforeHit
        | _ -> false

    let isDesignatedFlankLookoutId (actorId: ActorId) : bool =
        let raw = ActorId.value actorId
        if String.IsNullOrWhiteSpace raw then
            false
        else
            let normalized = raw.Trim().ToLowerInvariant()
            let baseId =
                let colonIdx = normalized.LastIndexOf(':')
                if colonIdx >= 0 && colonIdx + 1 < normalized.Length then
                    normalized.Substring(colonIdx + 1)
                else
                    normalized
            baseId.Contains("lookout")
            || baseId = "patrol-4"
            || baseId = "sweep-4"
            || baseId = "sweep-5"

    let assignDefaultCampaignPatrolArmour (patrol: Map<ActorId, PatrolMemberState>) : Map<ActorId, PatrolMemberState> =
        let hasExplicitLookouts =
            patrol
            |> Map.exists (fun id m ->
                not m.IsQrfMember && (m.IsCampfireWarmer || isDesignatedFlankLookoutId id))

        let fallbackLookoutIds =
            if hasExplicitLookouts then
                Set.empty
            else
                patrol
                |> Map.toList
                |> List.choose (fun (id, m) -> if not m.IsQrfMember then Some id else None)
                |> List.sortBy ActorId.value
                |> List.mapi (fun idx id -> if idx % 2 = 0 then Some id else None)
                |> List.choose id
                |> Set.ofList

        patrol
        |> Map.map (fun id m ->
            let isGarrisonSentry =
                ParishIds.tryInstancePrefix (ActorId.value id) = Some ParishIds.RussianGarrisonPoiInstanceId
            let isArmoured =
                if m.IsQrfMember || isGarrisonSentry then true
                elif m.IsCampfireWarmer || isDesignatedFlankLookoutId id then false
                elif hasExplicitLookouts then true
                else not (Set.contains id fallbackLookoutIds)
            { m with IsArmoured = isArmoured })
