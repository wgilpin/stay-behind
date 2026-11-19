namespace StayBehind.Core

module internal InteropActorSnapshotMapping =
    let toSupplyBundleDto (bundle: SupplyBundle) : SupplyBundleDto =
        { Kind = bundle.Kind
          WeightClass = Logistics.classifyWeight bundle.Kind
          Quantity = bundle.Quantity }

    let toLootNodeSnapshotDto (node: LootNode) : LootNodeSnapshotDto =
        { Id = NodeId.value node.Id
          Kind = node.Kind
          Position = node.Position
          Label = node.Label
          Contents = node.Contents |> List.map toSupplyBundleDto |> List.toArray
          SearchDurationSeconds = node.SearchDurationSeconds
          IsCorpseDiscovered = node.IsCorpseDiscovered
          CheckInRemainingSeconds = node.CheckInRemainingSeconds |> Option.map (max 0.0f) |> Option.defaultValue 0.0f }

    let toSoldierSnapshotDto (soldier: SoldierState) : SoldierSnapshotDto =
        let orderKind, moveTarget, attackTargetId, reviveTargetId, interactTargetId =
            match soldier.ActiveOrder with
            | Hold -> OrderKind.Hold, Vec3.zero, "", "", ""
            | MoveTo dest -> OrderKind.MoveTo, dest, "", "", ""
            | AttackTarget targetId -> OrderKind.AttackTarget, Vec3.zero, ActorId.value targetId, "", ""
            | ReviveAlly allyId -> OrderKind.ReviveAlly, Vec3.zero, "", ActorId.value allyId, ""
            | CacheBergens -> OrderKind.CacheBergens, Vec3.zero, "", "", ""
            | PilotDrone dest -> OrderKind.PilotDrone, dest, "", "", ""
            | Extract -> OrderKind.Extract, Vec3.zero, "", "", ""
            | Interact nodeId -> OrderKind.Interact, Vec3.zero, "", "", NodeId.value nodeId
            | RetreatMapEdge -> OrderKind.RetreatMapEdge, Vec3.zero, "", "", ""

        let isSearching, isRigging, isBreaching, activeNodeId, remainingSec, durationSec =
            match soldier.ActiveInteraction with
            | Some(Searching(nodeId, rem, total)) -> true, false, false, NodeId.value nodeId, rem, total
            | Some(RiggingRelay(nodeId, rem, total)) -> false, true, false, NodeId.value nodeId, rem, total
            | Some(Breaching(nodeId, rem, total)) -> false, false, true, NodeId.value nodeId, rem, total
            | None -> false, false, false, "", 0.0f, 0.0f

        let hasPocketItem, pocketItemDto =
            match soldier.PocketItem with
            | Some item -> true, toSupplyBundleDto item
            | None -> false, SupplyBundleDto.Empty

        let carriedLootDtos =
            soldier.CarriedBergenLoot
            |> List.map toSupplyBundleDto
            |> List.toArray

        let coverGrade, coverNormal =
            match soldier.Cover with
            | Some slot when slot.Grade <> CoverGrade.None -> slot.Grade, slot.Normal
            | _ -> CoverGrade.None, Vec3.zero

        { Id = ActorId.value soldier.Id
          Position = soldier.Position
          Hp = soldier.Hp
          RevivedCap = soldier.RevivedCap
          HpRatio = Combat.hpRatio soldier.Hp
          CarryingBergen = soldier.CarryingBergen
          Food = soldier.Readiness.Food
          Hydration = soldier.Readiness.Hydration
          Warmth = soldier.Readiness.Warmth
          Dryness = soldier.Readiness.Dryness
          Stamina = soldier.Stamina
          MaxStamina = Readiness.maxStamina soldier.Readiness
          IsSprinting = soldier.IsSprinting
          Stance = soldier.Stance
          AccuracyMultiplier = Readiness.accuracyMultiplier soldier.Readiness * Suppression.accuracyMultiplier soldier.Suppression
          OrderKind = orderKind
          MoveTarget = moveTarget
          AttackTargetId = attackTargetId
          ReviveTargetId = reviveTargetId
          InteractTargetId = interactTargetId
          IsSearching = isSearching
          IsRigging = isRigging
          IsBreaching = isBreaching
          ActiveInteractionNodeId = activeNodeId
          InteractionRemainingSeconds = remainingSec
          InteractionDurationSeconds = durationSec
          HasPocketItem = hasPocketItem
          PocketItem = pocketItemDto
          CarriedBergenLoot = carriedLootDtos
          InCover = coverGrade <> CoverGrade.None
          CoverGrade = coverGrade
          CoverNormal = coverNormal
          WeaponCooldown = soldier.WeaponCooldown
          EquippedCalibre = soldier.EquippedCalibre
          AmmoRounds = soldier.AmmoRounds
          Suppression = soldier.Suppression
          IsPinned = Suppression.isPinned soldier.Suppression
          Grenades = soldier.Grenades
          PrimaryWeapon = soldier.Loadout.PrimaryWeapon
          ActiveWeaponSlot = soldier.ActiveWeaponSlot
          HasSuppressed9mm = soldier.Loadout.HasSuppressed9mm
          HasFsDagger = soldier.Loadout.HasFsDagger
          EntryTool = soldier.Loadout.EntryTool
          Ammo22LrRounds = soldier.Ammo22LrRounds
          Ammo9mmRounds = soldier.Ammo9mmRounds
          SmokeGrenades = soldier.Loadout.SmokeGrenades
          DelayPe8Charges = soldier.Loadout.DelayPe8Charges
          ThermiteCharges = soldier.Loadout.ThermiteCharges
          ClaymoreMines = soldier.Loadout.ClaymoreMines }

    let toPatrolMemberSnapshotDto (memberState: PatrolMemberState) : PatrolMemberSnapshotDto =
        let coverGrade, coverNormal =
            match memberState.Cover with
            | Some slot when slot.Grade <> CoverGrade.None -> slot.Grade, slot.Normal
            | _ -> CoverGrade.None, Vec3.zero

        let posture =
            match memberState.Posture with
            | Patrolling -> PatrolPostureKind.Patrolling
            | Investigating -> PatrolPostureKind.Investigating
            | Engaging -> PatrolPostureKind.Engaging
            | Routing -> PatrolPostureKind.Routing
            | FallingBack -> PatrolPostureKind.FallingBack
            | RunningOffMap -> PatrolPostureKind.RunningOffMap
            | EscapedOffMap -> PatrolPostureKind.EscapedOffMap

        let hasWaypoint, currentWaypoint =
            match memberState.Waypoints with
            | [] -> false, Vec3.zero
            | waypoints ->
                let idx =
                    if memberState.CurrentWaypointIndex >= 0 then
                        memberState.CurrentWaypointIndex % waypoints.Length
                    else
                        0
                true, waypoints.[idx]

        let hasMoveTarget, moveTarget =
            match memberState.MoveTarget with
            | Some target -> true, target
            | None -> false, Vec3.zero

        let hasKnownThreat, knownThreatPos =
            match memberState.KnownThreatPosition with
            | Some pos -> true, pos
            | None -> false, Vec3.zero

        let isSeekingRadioCover =
            match memberState.AlarmPhase with
            | SeekingRadioCover _ -> true
            | _ -> false

        let isRadioCalling =
            match memberState.AlarmPhase with
            | TransmittingRadio _ -> true
            | _ -> false

        { Id = ActorId.value memberState.Id
          Position = memberState.Position
          Hp = memberState.Hp
          IsSpotted = memberState.IsSpotted
          CoverGrade = coverGrade
          CoverNormal = coverNormal
          Posture = posture
          CurrentWaypoint = currentWaypoint
          HasWaypoint = hasWaypoint
          WeaponCooldown = memberState.WeaponCooldown
          Facing = memberState.Facing
          Stance = memberState.Stance
          HasMoveTarget = hasMoveTarget
          MoveTarget = moveTarget
          Awareness = memberState.Awareness
          ShockRemainingSeconds = memberState.ShockRemainingSeconds
          HasKnownThreat = hasKnownThreat
          KnownThreatPosition = knownThreatPos
          IsQrfMember = memberState.IsQrfMember
          Suppression = memberState.Suppression
          IsPinned = Suppression.isPinned memberState.Suppression
          IsArmoured = memberState.IsArmoured
          IsSeekingRadioCover = isSeekingRadioCover
          IsRadioCalling = isRadioCalling }
