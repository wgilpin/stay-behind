namespace StayBehind.Core

module Logistics =
    let BergenSlotCapacity = 4
    let DefaultInteractRadius = 2.2f
    let DefaultContainerSearchSeconds = 2.5f
    let DefaultCorpseSearchSeconds = 2.0f
    let DefaultCorpseCheckInSeconds = 40.0f
    let DefaultCommsRelayRigSeconds = 4.0f
    let CommsRelayNodeId = NodeId "relay-comms"
    let CommsRelayPosition = Vec3.create 8.5f 0.0f -14.0f
    let StandardCombatLoadRounds = 60
    let PersonalCarryAmmoCap = 90
    let PersonalCarry22LrCap = 40
    let PersonalCarry9mmCap = 35
    let DefaultStartingAmmo556 = 120
    let DefaultStartingFirstAidKits = 2
    let DefaultStartingRations = 2
    let DefaultStartingFuel = 2
    let DefaultStartingDroneBatteries = 1
    let DefaultStartingGrenades = 4
    let MaxGrenadesPerSoldier = 2

    let emptySupplyStock : SupplyStock =
        { Rations = 0
          Fuel = 0
          Meds = 0
          DroneBatteries = 0
          Ammo556 = 0
          Ammo545 = 0
          Rifles545 = 0
          DemolitionParts = 0
          RelayCodes = 0 }

    let defaultStartingSupplyStock : SupplyStock =
        { emptySupplyStock with
            Rations = DefaultStartingRations
            Fuel = DefaultStartingFuel
            Meds = DefaultStartingFirstAidKits
            DroneBatteries = DefaultStartingDroneBatteries
            Ammo556 = DefaultStartingAmmo556 }

    let matchesCalibre (calibre: RifleCalibre) (kind: SupplyKind) : bool =
        match calibre, kind with
        | RifleCalibre.Nato556, SupplyKind.Ammo556 -> true
        | RifleCalibre.Ru545, SupplyKind.Ammo545 -> true
        | _ -> false

    let addBundleToStock (stock: SupplyStock) (bundle: SupplyBundle) : SupplyStock =
        if bundle.Quantity <= 0 then
            stock
        else
            let qty = bundle.Quantity
            match bundle.Kind with
            | SupplyKind.Rations -> { stock with Rations = stock.Rations + qty }
            | SupplyKind.Fuel -> { stock with Fuel = stock.Fuel + qty }
            | SupplyKind.Meds -> { stock with Meds = stock.Meds + qty }
            | SupplyKind.Batteries -> { stock with DroneBatteries = stock.DroneBatteries + qty }
            | SupplyKind.Ammo556 -> { stock with Ammo556 = stock.Ammo556 + qty }
            | SupplyKind.Ammo545 -> { stock with Ammo545 = stock.Ammo545 + qty }
            | SupplyKind.Rifle545 -> { stock with Rifles545 = stock.Rifles545 + qty }
            | SupplyKind.DemoParts -> { stock with DemolitionParts = stock.DemolitionParts + qty }
            | SupplyKind.RelayCodes -> { stock with RelayCodes = stock.RelayCodes + qty }
            | _ -> stock

    let addBundlesToStock (stock: SupplyStock) (bundles: SupplyBundle list) : SupplyStock =
        bundles |> List.fold addBundleToStock stock

    let sumBundlesToStock (bundles: SupplyBundle list) : SupplyStock =
        addBundlesToStock emptySupplyStock bundles

    let allocateAmmoEvenly (availableRounds: int) (soldierCount: int) (maxPerSoldier: int) : int list * int =
        if soldierCount <= 0 || availableRounds <= 0 || maxPerSoldier <= 0 then
            List.replicate (max 0 soldierCount) 0, 0
        else
            let totalToAllocate = min availableRounds (soldierCount * maxPerSoldier)
            let basePerSoldier = totalToAllocate / soldierCount
            let remainder = totalToAllocate % soldierCount
            let allocations =
                [ for i in 0 .. soldierCount - 1 do
                      yield basePerSoldier + (if i < remainder then 1 else 0) ]
            allocations, totalToAllocate

    let isCovertSupplyKind (kind: SupplyKind) : bool =
        match kind with
        | SupplyKind.Ammo22Lr
        | SupplyKind.Ammo9mm
        | SupplyKind.SmokeGrenades
        | SupplyKind.ThermiteCharges
        | SupplyKind.DelayPe8Charges
        | SupplyKind.ClaymoreMines -> true
        | _ -> false

    let isLight (kind: SupplyKind) : bool =
        match kind with
        | SupplyKind.Meds
        | SupplyKind.Batteries
        | SupplyKind.Ammo556
        | SupplyKind.Ammo545
        | SupplyKind.RelayCodes
        | SupplyKind.Grenades
        | SupplyKind.Ammo22Lr
        | SupplyKind.Ammo9mm
        | SupplyKind.SmokeGrenades
        | SupplyKind.ThermiteCharges -> true
        | _ -> false

    let isHeavy (kind: SupplyKind) : bool =
        not (isLight kind)

    let classifyWeight (kind: SupplyKind) : SupplyWeightClass =
        if isLight kind then SupplyWeightClass.Light else SupplyWeightClass.Heavy

    let private bulkBergenBundleCount (bundles: SupplyBundle list) : int =
        bundles
        |> List.sumBy (fun b -> if isCovertSupplyKind b.Kind then 0 else 1)

    let canCarryBundle
        (carryingBergen: bool)
        (pocketItem: SupplyBundle option)
        (carriedBergenLoot: SupplyBundle list)
        (bundle: SupplyBundle)
        : bool =
        if bundle.Quantity <= 0 then
            false
        elif carryingBergen then
            isCovertSupplyKind bundle.Kind
            || bulkBergenBundleCount carriedBergenLoot < BergenSlotCapacity
        else
            isLight bundle.Kind && pocketItem.IsNone

    let tryAddBundleToSoldier (soldier: SoldierState) (bundle: SupplyBundle) : SoldierState * bool =
        if not (canCarryBundle soldier.CarryingBergen soldier.PocketItem soldier.CarriedBergenLoot bundle) then
            soldier, false
        elif soldier.CarryingBergen then
            { soldier with CarriedBergenLoot = soldier.CarriedBergenLoot @ [ bundle ] }, true
        else
            { soldier with PocketItem = Some bundle }, true

    let transferLootToSoldierWithAmmo
        (trackAmmo: bool)
        (soldier: SoldierState)
        (contents: SupplyBundle list)
        : SoldierState * SupplyBundle list * SupplyBundle list * int =
        let topUpOrPack
            (currentRounds: int)
            (capRounds: int)
            (applyRounds: SoldierState -> int -> SoldierState)
            (accSoldier: SoldierState)
            (collected: SupplyBundle list)
            (remaining: SupplyBundle list)
            (accMeds: int)
            (bundle: SupplyBundle) =
            let room = max 0 (capRounds - currentRounds)
            let directTake = min room bundle.Quantity
            let surplus = bundle.Quantity - directTake
            let toppedUp = applyRounds accSoldier (currentRounds + directTake)
            if surplus > 0 then
                let surplusBundle = { Kind = bundle.Kind; Quantity = surplus }
                let afterPack, packed = tryAddBundleToSoldier toppedUp surplusBundle
                if packed then
                    afterPack, bundle :: collected, remaining, accMeds
                elif directTake > 0 then
                    toppedUp, { Kind = bundle.Kind; Quantity = directTake } :: collected, surplusBundle :: remaining, accMeds
                else
                    accSoldier, collected, bundle :: remaining, accMeds
            else
                toppedUp, bundle :: collected, remaining, accMeds

        let finalSoldier, revCollected, revRemaining, medsDelta =
            contents
            |> List.fold
                (fun (accSoldier: SoldierState, collected, remaining, accMeds) bundle ->
                    if bundle.Quantity <= 0 then
                        accSoldier, collected, bundle :: remaining, accMeds
                    elif trackAmmo && matchesCalibre accSoldier.EquippedCalibre bundle.Kind then
                        topUpOrPack
                            accSoldier.AmmoRounds
                            PersonalCarryAmmoCap
                            (fun s r -> { s with AmmoRounds = r })
                            accSoldier
                            collected
                            remaining
                            accMeds
                            bundle
                    elif trackAmmo
                         && bundle.Kind = SupplyKind.Ammo22Lr
                         && accSoldier.Loadout.PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr then
                        topUpOrPack
                            accSoldier.Ammo22LrRounds
                            PersonalCarry22LrCap
                            (fun s r -> { s with Ammo22LrRounds = r })
                            accSoldier
                            collected
                            remaining
                            accMeds
                            bundle
                    elif trackAmmo
                         && bundle.Kind = SupplyKind.Ammo9mm
                         && accSoldier.Loadout.HasSuppressed9mm then
                        topUpOrPack
                            accSoldier.Ammo9mmRounds
                            PersonalCarry9mmCap
                            (fun s r -> { s with Ammo9mmRounds = r })
                            accSoldier
                            collected
                            remaining
                            accMeds
                            bundle
                    else
                        let nextSoldier, added = tryAddBundleToSoldier accSoldier bundle
                        if added then
                            let nextMeds =
                                if trackAmmo && bundle.Kind = SupplyKind.Meds then
                                    accMeds + bundle.Quantity
                                else
                                    accMeds
                            nextSoldier, bundle :: collected, remaining, nextMeds
                        else
                            accSoldier, collected, bundle :: remaining, accMeds)
                (soldier, [], [], 0)
        finalSoldier, List.rev revCollected, List.rev revRemaining, medsDelta

    let transferLootToSoldier
        (soldier: SoldierState)
        (contents: SupplyBundle list)
        : SoldierState * SupplyBundle list * SupplyBundle list =
        let finalSoldier, collected, remaining, _ =
            transferLootToSoldierWithAmmo false soldier contents
        finalSoldier, collected, remaining

    let cacheSoldiersBergenLoot
        (soldiers: Map<ActorId, SoldierState>)
        (existingCachedLoot: SupplyBundle list)
        : Map<ActorId, SoldierState> * SupplyBundle list =
        let collected =
            soldiers
            |> Map.toList
            |> List.collect (fun (_, s) -> s.CarriedBergenLoot)
        let clearedSoldiers =
            soldiers
            |> Map.map (fun _ s ->
                { s with
                    CarryingBergen = false
                    CarriedBergenLoot = [] })
        clearedSoldiers, existingCachedLoot @ collected

    let retrieveOrDepositAtCache
        (actorId: ActorId)
        (cachePos: Vec3)
        (interactRadius: float32)
        (soldiers: Map<ActorId, SoldierState>)
        (cachedLoot: SupplyBundle list)
        : Map<ActorId, SoldierState> * SupplyBundle list * BergenCacheState * int * bool =
        match Map.tryFind actorId soldiers with
        | Some actor when actor.Hp > 0 && Vec3.distance actor.Position cachePos <= interactRadius ->
            let inRangeIds =
                soldiers
                |> Map.toList
                |> List.choose (fun (id, s) ->
                    if s.Hp > 0 && Vec3.distance s.Position cachePos <= interactRadius then
                        Some id
                    else
                        None)

            let pocketDeposits =
                inRangeIds
                |> List.choose (fun id ->
                    match soldiers.[id].PocketItem with
                    | Some item -> Some(id, item)
                    | None -> None)

            if not (List.isEmpty pocketDeposits) then
                let depositedItems = pocketDeposits |> List.map snd
                let updatedSoldiers =
                    pocketDeposits
                    |> List.fold
                        (fun acc (id, _) ->
                            Map.change id (Option.map (fun (s: SoldierState) -> { s with PocketItem = None })) acc)
                        soldiers
                updatedSoldiers, cachedLoot @ depositedItems, CachedAt cachePos, depositedItems.Length, false
            else
                let orderedRecipientIds =
                    actorId :: (inRangeIds |> List.filter (fun id -> id <> actorId))

                let updatedSoldiers, remainingLoot =
                    orderedRecipientIds
                    |> List.fold
                        (fun (accSoldiers: Map<ActorId, SoldierState>, remainingLoot: SupplyBundle list) recipientId ->
                            let soldier = Map.find recipientId accSoldiers
                            let mutable slotsLeft = max 0 (BergenSlotCapacity - bulkBergenBundleCount soldier.CarriedBergenLoot)
                            let revTaken, revLeft =
                                remainingLoot
                                |> List.fold
                                    (fun (taken, left) item ->
                                        if isCovertSupplyKind item.Kind then
                                            item :: taken, left
                                        elif slotsLeft > 0 then
                                            slotsLeft <- slotsLeft - 1
                                            item :: taken, left
                                        else
                                            taken, item :: left)
                                    ([], [])
                            let taken = List.rev revTaken
                            let left = List.rev revLeft
                            let updated =
                                { soldier with
                                    CarryingBergen = true
                                    CarriedBergenLoot = soldier.CarriedBergenLoot @ taken }
                            Map.add recipientId updated accSoldiers, left)
                        (soldiers, cachedLoot)

                let nextCacheState =
                    if List.isEmpty remainingLoot then Uncached else CachedAt cachePos

                let reShouldered =
                    remainingLoot.Length < cachedLoot.Length
                    || (orderedRecipientIds |> List.exists (fun id -> not soldiers.[id].CarryingBergen))

                updatedSoldiers, remainingLoot, nextCacheState, 0, reShouldered
        | _ -> soldiers, cachedLoot, CachedAt cachePos, 0, false

    let seedFarmsteadContainers (seed: uint32) : Map<NodeId, LootNode> =
        let rng0 = DeterministicRng.create seed
        let r0, rng1 = DeterministicRng.nextUInt32 rng0
        let r1, rng2 = DeterministicRng.nextUInt32 rng1
        let r2, rng3 = DeterministicRng.nextUInt32 rng2
        let r3, _ = DeterministicRng.nextUInt32 rng3

        let qty (roll: uint32) baseAmt = baseAmt + int (roll % 2u)

        let nodes =
            [ { Id = NodeId "loot-barn"
                Kind = LootNodeKind.Container
                Position = Vec3.create 8.5f 0.0f -15.5f
                Label = "Barn Crate"
                Contents =
                  [ { Kind = SupplyKind.Rations; Quantity = qty r0 1 }
                    { Kind = SupplyKind.Meds; Quantity = qty r1 1 }
                    { Kind = SupplyKind.Ammo22Lr; Quantity = 15 }
                    { Kind = SupplyKind.SmokeGrenades; Quantity = 1 }
                    { Kind = SupplyKind.ClaymoreMines; Quantity = 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-shed"
                Kind = LootNodeKind.Container
                Position = Vec3.create -3.0f 0.0f -6.6f
                Label = "Shed Jerrycan"
                Contents =
                  [ { Kind = SupplyKind.Fuel; Quantity = qty r1 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-west-yard"
                Kind = LootNodeKind.Container
                Position = Vec3.create -8.0f 0.0f -9.5f
                Label = "Yard Supply Box"
                Contents =
                  [ { Kind = SupplyKind.Rations; Quantity = qty r2 1 }
                    { Kind = SupplyKind.RelayCodes; Quantity = 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-east-yard"
                Kind = LootNodeKind.Container
                Position = Vec3.create 12.2f 0.0f -10.5f
                Label = "Trough Cache"
                Contents =
                  [ { Kind = SupplyKind.Fuel; Quantity = qty r3 1 }
                    { Kind = SupplyKind.DemoParts; Quantity = 1 }
                    { Kind = SupplyKind.Batteries; Quantity = qty r2 1 }
                    { Kind = SupplyKind.Grenades; Quantity = 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None } ]

        nodes |> List.map (fun n -> n.Id, n) |> Map.ofList

    let seedRoadsideRelayContainers (seed: uint32) : Map<NodeId, LootNode> =
        let rng0 = DeterministicRng.create seed
        let r0, rng1 = DeterministicRng.nextUInt32 rng0
        let r1, rng2 = DeterministicRng.nextUInt32 rng1
        let r2, rng3 = DeterministicRng.nextUInt32 rng2
        let r3, _ = DeterministicRng.nextUInt32 rng3

        let qty (roll: uint32) baseAmt = baseAmt + int (roll % 2u)

        let nodes =
            [ { Id = NodeId "loot-pharmacy-dispensary"
                Kind = LootNodeKind.Container
                Position = Vec3.create -9.2f 0.0f 5.2f
                Label = "Pharmacy Dispensary"
                Contents =
                  [ { Kind = SupplyKind.Meds; Quantity = qty r0 1 }
                    { Kind = SupplyKind.Batteries; Quantity = qty r1 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-pharmacy-backroom"
                Kind = LootNodeKind.Container
                Position = Vec3.create -12.2f 0.0f 0.5f
                Label = "Pharmacy Backroom"
                Contents =
                  [ { Kind = SupplyKind.Meds; Quantity = qty r1 1 }
                    { Kind = SupplyKind.Batteries; Quantity = qty r2 1 }
                    { Kind = SupplyKind.Grenades; Quantity = 1 }
                    { Kind = SupplyKind.Ammo9mm; Quantity = 12 }
                    { Kind = SupplyKind.ThermiteCharges; Quantity = 1 }
                    { Kind = SupplyKind.DelayPe8Charges; Quantity = 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-roadside-van"
                Kind = LootNodeKind.Container
                Position = Vec3.create 8.5f 0.0f 6.5f
                Label = "Roadside Van"
                Contents =
                  [ { Kind = SupplyKind.Batteries; Quantity = qty r2 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-relay-cabinet"
                Kind = LootNodeKind.Container
                Position = Vec3.create 13.2f 0.0f -11.2f
                Label = "Relay Cabinet"
                Contents =
                  [ { Kind = SupplyKind.Batteries; Quantity = qty r3 1 }
                    { Kind = SupplyKind.DemoParts; Quantity = 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None } ]

        nodes |> List.map (fun n -> n.Id, n) |> Map.ofList

    let createCorpseLootNodeForKill (isSilentKill: bool) (isQrfMember: bool) (patrolId: ActorId) (position: Vec3) : LootNode =
        let contents =
            if isQrfMember then
                [ { Kind = SupplyKind.Ammo545; Quantity = 15 }
                  { Kind = SupplyKind.Rifle545; Quantity = 1 }
                  { Kind = SupplyKind.Grenades; Quantity = 1 } ]
            else
                [ { Kind = SupplyKind.Ammo545; Quantity = 15 }
                  { Kind = SupplyKind.Rifle545; Quantity = 1 } ]
        { Id = NodeId $"corpse-{ActorId.value patrolId}"
          Kind = LootNodeKind.Corpse
          Position = position
          Label = $"Corpse ({ActorId.value patrolId})"
          Contents = contents
          SearchDurationSeconds = DefaultCorpseSearchSeconds
          IsCorpseDiscovered = not isSilentKill
          CheckInRemainingSeconds = if isSilentKill then Some DefaultCorpseCheckInSeconds else None }

    let createCorpseLootNodeForMember (isQrfMember: bool) (patrolId: ActorId) (position: Vec3) : LootNode =
        createCorpseLootNodeForKill false isQrfMember patrolId position

    let createCorpseLootNode (patrolId: ActorId) (position: Vec3) : LootNode =
        createCorpseLootNodeForMember false patrolId position

    let trimGrenadesForRelocation (livingSoldierCount: int) (grenades: int) : int =
        min (max 0 grenades) (max 0 livingSoldierCount * MaxGrenadesPerSoldier)

    let trimGrenadesForForcedBugOut (livingSoldierCount: int) (grenades: int) : int =
        min (max 0 grenades) (max 0 livingSoldierCount)

    let createCommsRelayNode () : LootNode =
        { Id = CommsRelayNodeId
          Kind = LootNodeKind.CommsRelay
          Position = CommsRelayPosition
          Label = "Comms Relay"
          Contents = []
          SearchDurationSeconds = DefaultCommsRelayRigSeconds
          IsCorpseDiscovered = false
          CheckInRemainingSeconds = None }

    let hideoutRelocationCarryLimit (livingSoldierCount: int) : int =
        BergenSlotCapacity * max 0 livingSoldierCount

    let private countSurplusAmmoPacks (surplusRounds: int) : int =
        if surplusRounds <= 0 then 0 else (surplusRounds + 29) / 30

    let countBulkSupplyUnitsForCounts (livingNato556Count: int) (livingRu545Count: int) (stock: SupplyStock) : int =
        let assigned545 = min (max 0 stock.Rifles545) (max 0 livingRu545Count)
        let spare545 = max 0 (stock.Rifles545 - assigned545)
        let personal556 = max 0 livingNato556Count * StandardCombatLoadRounds
        let personal545 = max 0 livingRu545Count * StandardCombatLoadRounds
        let surplus556Packs = countSurplusAmmoPacks (max 0 (stock.Ammo556 - personal556))
        let surplus545Packs = countSurplusAmmoPacks (max 0 (stock.Ammo545 - personal545))
        max 0 stock.DemolitionParts
        + max 0 stock.RelayCodes
        + max 0 stock.Meds
        + max 0 stock.DroneBatteries
        + max 0 stock.Fuel
        + max 0 stock.Rations
        + spare545
        + surplus556Packs
        + surplus545Packs

    let trimStockForRelocationWithCounts
        (livingSoldierCount: int)
        (livingNato556Count: int)
        (livingRu545Count: int)
        (stock: SupplyStock)
        : SupplyStock =
        let mutable remaining = hideoutRelocationCarryLimit livingSoldierCount
        let take (count: int) =
            let kept = min (max 0 count) remaining
            remaining <- remaining - kept
            kept
        let demoParts = take stock.DemolitionParts
        let relayCodes = take stock.RelayCodes
        let meds = take stock.Meds
        let batteries = take stock.DroneBatteries
        let fuel = take stock.Fuel
        let rations = take stock.Rations
        let assigned545 = min (max 0 stock.Rifles545) (max 0 livingRu545Count)
        let spare545 = max 0 (stock.Rifles545 - assigned545)
        let keptSpare545 = take spare545
        let personal556 = min (max 0 stock.Ammo556) (max 0 livingNato556Count * StandardCombatLoadRounds)
        let personal545 = min (max 0 stock.Ammo545) (max 0 livingRu545Count * StandardCombatLoadRounds)
        let surplus556 = max 0 (stock.Ammo556 - personal556)
        let surplus545 = max 0 (stock.Ammo545 - personal545)
        let takeSurplusAmmo (surplus: int) =
            let packs = countSurplusAmmoPacks surplus
            let keptPacks = take packs
            min surplus (keptPacks * 30)
        let keptSurplus556, keptSurplus545 =
            if livingRu545Count > 0 && livingNato556Count = 0 then
                let s545 = takeSurplusAmmo surplus545
                let s556 = takeSurplusAmmo surplus556
                s556, s545
            else
                let s556 = takeSurplusAmmo surplus556
                let s545 = takeSurplusAmmo surplus545
                s556, s545
        { Rations = rations
          Fuel = fuel
          Meds = meds
          DroneBatteries = batteries
          Ammo556 = personal556 + keptSurplus556
          Ammo545 = personal545 + keptSurplus545
          Rifles545 = assigned545 + keptSpare545
          DemolitionParts = demoParts
          RelayCodes = relayCodes }

    let BugOutAmmoRoundsPerSoldier = 30

    let trimStockForForcedBugOutWithCounts
        (livingSoldierCount: int)
        (livingNato556Count: int)
        (livingRu545Count: int)
        (stock: SupplyStock)
        : SupplyStock =
        let assigned545 = min (max 0 stock.Rifles545) (max 0 livingRu545Count)
        let keptAmmo556 = min (max 0 stock.Ammo556) (max 0 livingNato556Count * BugOutAmmoRoundsPerSoldier)
        let keptAmmo545 = min (max 0 stock.Ammo545) (max 0 livingRu545Count * BugOutAmmoRoundsPerSoldier)
        let mutable remainingLight = max 0 livingSoldierCount
        let takeLight (count: int) =
            let kept = min (max 0 count) remainingLight
            remainingLight <- remainingLight - kept
            kept
        let relayCodes = takeLight stock.RelayCodes
        let meds = takeLight stock.Meds
        let batteries = takeLight stock.DroneBatteries
        { Rations = 0
          Fuel = 0
          Meds = meds
          DroneBatteries = batteries
          Ammo556 = keptAmmo556
          Ammo545 = keptAmmo545
          Rifles545 = assigned545
          DemolitionParts = 0
          RelayCodes = relayCodes }
