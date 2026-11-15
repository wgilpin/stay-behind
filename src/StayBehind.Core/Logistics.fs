namespace StayBehind.Core

module Logistics =
    let BergenSlotCapacity = 4
    let DefaultInteractRadius = 2.2f
    let DefaultContainerSearchSeconds = 2.5f
    let DefaultCorpseSearchSeconds = 2.0f

    let isLight (kind: SupplyKind) : bool =
        match kind with
        | SupplyKind.Meds
        | SupplyKind.Batteries
        | SupplyKind.Ammo556
        | SupplyKind.Ammo545
        | SupplyKind.RelayCodes -> true
        | _ -> false

    let isHeavy (kind: SupplyKind) : bool =
        not (isLight kind)

    let classifyWeight (kind: SupplyKind) : SupplyWeightClass =
        if isLight kind then SupplyWeightClass.Light else SupplyWeightClass.Heavy

    let canCarryBundle
        (carryingBergen: bool)
        (pocketItem: SupplyBundle option)
        (carriedBergenLoot: SupplyBundle list)
        (bundle: SupplyBundle)
        : bool =
        if bundle.Quantity <= 0 then
            false
        elif carryingBergen then
            carriedBergenLoot.Length < BergenSlotCapacity
        else
            isLight bundle.Kind && pocketItem.IsNone

    let tryAddBundleToSoldier (soldier: SoldierState) (bundle: SupplyBundle) : SoldierState * bool =
        if not (canCarryBundle soldier.CarryingBergen soldier.PocketItem soldier.CarriedBergenLoot bundle) then
            soldier, false
        elif soldier.CarryingBergen then
            { soldier with CarriedBergenLoot = soldier.CarriedBergenLoot @ [ bundle ] }, true
        else
            { soldier with PocketItem = Some bundle }, true

    let transferLootToSoldier
        (soldier: SoldierState)
        (contents: SupplyBundle list)
        : SoldierState * SupplyBundle list * SupplyBundle list =
        let finalSoldier, revCollected, revRemaining =
            contents
            |> List.fold
                (fun (accSoldier, collected, remaining) bundle ->
                    let nextSoldier, added = tryAddBundleToSoldier accSoldier bundle
                    if added then
                        nextSoldier, bundle :: collected, remaining
                    else
                        accSoldier, collected, bundle :: remaining)
                (soldier, [], [])
        finalSoldier, List.rev revCollected, List.rev revRemaining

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

                let updatedSoldiers, _ =
                    orderedRecipientIds
                    |> List.fold
                        (fun (accSoldiers: Map<ActorId, SoldierState>, remainingLoot: SupplyBundle list) recipientId ->
                            let soldier = Map.find recipientId accSoldiers
                            let availableSlots = max 0 (BergenSlotCapacity - soldier.CarriedBergenLoot.Length)
                            let takeCount = min availableSlots remainingLoot.Length
                            let taken = remainingLoot |> List.take takeCount
                            let left = remainingLoot |> List.skip takeCount
                            let updated =
                                { soldier with
                                    CarryingBergen = true
                                    CarriedBergenLoot = soldier.CarriedBergenLoot @ taken }
                            Map.add recipientId updated accSoldiers, left)
                        (soldiers, cachedLoot)

                updatedSoldiers, [], Uncached, 0, true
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
                    { Kind = SupplyKind.Meds; Quantity = qty r1 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds }
              { Id = NodeId "loot-shed"
                Kind = LootNodeKind.Container
                Position = Vec3.create -3.0f 0.0f -6.6f
                Label = "Shed Jerrycan"
                Contents =
                  [ { Kind = SupplyKind.Fuel; Quantity = qty r1 1 }
                    { Kind = SupplyKind.Batteries; Quantity = qty r2 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds }
              { Id = NodeId "loot-west-yard"
                Kind = LootNodeKind.Container
                Position = Vec3.create -8.0f 0.0f -9.5f
                Label = "Yard Supply Box"
                Contents =
                  [ { Kind = SupplyKind.Rations; Quantity = qty r2 1 }
                    { Kind = SupplyKind.Batteries; Quantity = qty r3 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds }
              { Id = NodeId "loot-east-yard"
                Kind = LootNodeKind.Container
                Position = Vec3.create 12.2f 0.0f -10.5f
                Label = "Trough Cache"
                Contents =
                  [ { Kind = SupplyKind.Fuel; Quantity = qty r3 1 }
                    { Kind = SupplyKind.Meds; Quantity = qty r0 1 } ]
                SearchDurationSeconds = DefaultContainerSearchSeconds } ]

        nodes |> List.map (fun n -> n.Id, n) |> Map.ofList

    let createCorpseLootNode (patrolId: ActorId) (position: Vec3) : LootNode =
        { Id = NodeId $"corpse-{ActorId.value patrolId}"
          Kind = LootNodeKind.Corpse
          Position = position
          Label = $"Corpse ({ActorId.value patrolId})"
          Contents =
            [ { Kind = SupplyKind.Ammo545; Quantity = 15 }
              { Kind = SupplyKind.Rifle545; Quantity = 1 } ]
          SearchDurationSeconds = DefaultCorpseSearchSeconds }
