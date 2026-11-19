namespace StayBehind.Core

open System

/// Hideout roster loadout, calibre, sidearm, entry tool, and ordnance assignment helpers.
module OperationHideoutLoadout =
    let availableRifles545 (op: OperationState) : int =
        let assigned =
            op.Roster
            |> Map.toSeq
            |> Seq.sumBy (fun (_, ps) ->
                if not ps.IsDead && ps.Hp > 0 && ps.EquippedCalibre = RifleCalibre.Ru545 then 1 else 0)
        max 0 (op.Supplies.Rifles545 - assigned)

    let private tryEditLivingSoldier
        (actorId: ActorId)
        (op: OperationState)
        (edit: PersistentSoldier -> OperationState -> OperationState)
        : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            match Map.tryFind actorId op.Roster with
            | Some ps when not ps.IsDead && ps.Hp > 0 -> edit ps op
            | _ -> op

    let toggleSoldierCalibre (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            match ps.EquippedCalibre with
            | RifleCalibre.Nato556 when availableRifles545 state > 0 ->
                let nextArmoury = Loadout.returnPrimaryToArmoury ps.Loadout.PrimaryWeapon state.Armoury
                let nextLoadout = { ps.Loadout with PrimaryWeapon = PrimaryWeaponKind.Ru545 }
                { state with
                    Armoury = nextArmoury
                    Roster = Map.add actorId { ps with EquippedCalibre = RifleCalibre.Ru545; Loadout = nextLoadout } state.Roster }
            | RifleCalibre.Ru545 ->
                let nextLoadout = { ps.Loadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }
                { state with
                    Roster = Map.add actorId { ps with EquippedCalibre = RifleCalibre.Nato556; Loadout = nextLoadout } state.Roster }
            | _ -> state)

    let availableFragGrenades (op: OperationState) : int =
        let assigned =
            op.Roster
            |> Map.toSeq
            |> Seq.sumBy (fun (_, ps) ->
                if not ps.IsDead && ps.Hp > 0 then max 0 ps.Loadout.FragGrenades else 0)
        max 0 (op.Grenades - assigned)

    let private canEquipPrimaryWeapon (current: PrimaryWeaponKind) (target: PrimaryWeaponKind) (op: OperationState) : bool =
        if current = target then true
        else
            match target with
            | PrimaryWeaponKind.Unsuppressed556 -> true
            | PrimaryWeaponKind.Suppressed556 -> op.Armoury.Suppressed556Rifles > 0
            | PrimaryWeaponKind.Suppressed22Lr -> op.Armoury.Varmint22LrRifles > 0
            | PrimaryWeaponKind.Ru545 -> availableRifles545 op > 0
            | _ -> false

    let assignSoldierPrimaryWeapon (actorId: ActorId) (weapon: PrimaryWeaponKind) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.PrimaryWeapon = weapon || not (canEquipPrimaryWeapon ps.Loadout.PrimaryWeapon weapon state) then
                state
            else
                let nextArmoury =
                    state.Armoury
                    |> Loadout.returnPrimaryToArmoury ps.Loadout.PrimaryWeapon
                    |> Loadout.checkoutPrimaryFromArmoury weapon
                let nextCalibre =
                    if weapon = PrimaryWeaponKind.Ru545 then RifleCalibre.Ru545 else RifleCalibre.Nato556
                let nextLoadout = { ps.Loadout with PrimaryWeapon = weapon }
                { state with
                    Armoury = nextArmoury
                    Roster = Map.add actorId { ps with EquippedCalibre = nextCalibre; Loadout = nextLoadout } state.Roster })

    let private primaryWeaponCycleOrder =
        [| PrimaryWeaponKind.Unsuppressed556
           PrimaryWeaponKind.Suppressed556
           PrimaryWeaponKind.Suppressed22Lr
           PrimaryWeaponKind.Ru545 |]

    let cycleSoldierPrimaryWeapon (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            let idx =
                primaryWeaponCycleOrder
                |> Array.tryFindIndex (fun w -> w = ps.Loadout.PrimaryWeapon)
                |> Option.defaultValue 0
            let nextWeapon =
                seq { 1 .. primaryWeaponCycleOrder.Length - 1 }
                |> Seq.map (fun offset -> primaryWeaponCycleOrder.[(idx + offset) % primaryWeaponCycleOrder.Length])
                |> Seq.tryFind (fun candidate -> canEquipPrimaryWeapon ps.Loadout.PrimaryWeapon candidate state)
            match nextWeapon with
            | Some weapon -> assignSoldierPrimaryWeapon actorId weapon state
            | None -> state)

    let assignSoldierSidearm (actorId: ActorId) (equip: bool) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.HasSuppressed9mm = equip then state
            elif equip then
                if state.Armoury.Suppressed9mmPistols <= 0 then state
                else
                    { state with
                        Armoury = { state.Armoury with Suppressed9mmPistols = state.Armoury.Suppressed9mmPistols - 1 }
                        Roster = Map.add actorId { ps with Loadout = { ps.Loadout with HasSuppressed9mm = true } } state.Roster }
            else
                { state with
                    Armoury = { state.Armoury with Suppressed9mmPistols = state.Armoury.Suppressed9mmPistols + 1 }
                    Roster = Map.add actorId { ps with Loadout = { ps.Loadout with HasSuppressed9mm = false } } state.Roster })

    let toggleSoldierSidearm (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state -> assignSoldierSidearm actorId (not ps.Loadout.HasSuppressed9mm) state)

    let assignSoldierDagger (actorId: ActorId) (equip: bool) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.HasFsDagger = equip then state
            elif equip then
                if state.Armoury.FsDaggers <= 0 then state
                else
                    { state with
                        Armoury = { state.Armoury with FsDaggers = state.Armoury.FsDaggers - 1 }
                        Roster = Map.add actorId { ps with Loadout = { ps.Loadout with HasFsDagger = true } } state.Roster }
            else
                { state with
                    Armoury = { state.Armoury with FsDaggers = state.Armoury.FsDaggers + 1 }
                    Roster = Map.add actorId { ps with Loadout = { ps.Loadout with HasFsDagger = false } } state.Roster })

    let toggleSoldierDagger (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state -> assignSoldierDagger actorId (not ps.Loadout.HasFsDagger) state)

    let private canEquipEntryTool (current: EntryToolKind) (target: EntryToolKind) (op: OperationState) : bool =
        if current = target then true
        else
            match target with
            | EntryToolKind.None -> true
            | EntryToolKind.BoltCutters -> op.Armoury.BoltCutters > 0
            | EntryToolKind.PryBar -> op.Armoury.PryBars > 0
            | _ -> false

    let assignSoldierEntryTool (actorId: ActorId) (tool: EntryToolKind) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.EntryTool = tool || not (canEquipEntryTool ps.Loadout.EntryTool tool state) then state
            else
                let nextArmoury =
                    state.Armoury
                    |> Loadout.returnEntryToolToArmoury ps.Loadout.EntryTool
                    |> Loadout.checkoutEntryToolFromArmoury tool
                { state with
                    Armoury = nextArmoury
                    Roster = Map.add actorId { ps with Loadout = { ps.Loadout with EntryTool = tool } } state.Roster })

    let private entryToolCycleOrder =
        [| EntryToolKind.None; EntryToolKind.BoltCutters; EntryToolKind.PryBar |]

    let cycleSoldierEntryTool (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            let idx =
                entryToolCycleOrder
                |> Array.tryFindIndex (fun t -> t = ps.Loadout.EntryTool)
                |> Option.defaultValue 0
            let nextTool =
                seq { 1 .. entryToolCycleOrder.Length - 1 }
                |> Seq.map (fun offset -> entryToolCycleOrder.[(idx + offset) % entryToolCycleOrder.Length])
                |> Seq.tryFind (fun candidate -> canEquipEntryTool ps.Loadout.EntryTool candidate state)
            match nextTool with
            | Some tool -> assignSoldierEntryTool actorId tool state
            | None -> state)

    let adjustSoldierOrdnance (actorId: ActorId) (kind: LoadoutOrdnanceKind) (delta: int) (op: OperationState) : OperationState =
        if delta = 0 then op
        else
            tryEditLivingSoldier actorId op (fun ps state ->
                if kind = LoadoutOrdnanceKind.FragGrenade then
                    let held = max 0 ps.Loadout.FragGrenades
                    let nextCount =
                        if delta > 0 then
                            let capRemaining = max 0 (Logistics.MaxGrenadesPerSoldier - held)
                            held + min delta (min capRemaining (availableFragGrenades state))
                        else max 0 (held + delta)
                    if nextCount = held then state
                    else { state with Roster = Map.add actorId { ps with Loadout = { ps.Loadout with FragGrenades = nextCount } } state.Roster }
                elif not (Enum.IsDefined(typeof<LoadoutOrdnanceKind>, kind)) then state
                else
                    let held = Loadout.ordnanceCountForKind kind ps.Loadout
                    if delta > 0 then
                        let capRemaining = max 0 (Loadout.MaxOrdnancePerSoldier - Loadout.covertOrdnanceCount ps.Loadout)
                        let addAmt = min delta (min capRemaining (Loadout.armouryOrdnanceCount kind state.Armoury))
                        if addAmt <= 0 then state
                        else
                            { state with
                                Armoury = Loadout.adjustArmouryOrdnance kind -addAmt state.Armoury
                                Roster = Map.add actorId { ps with Loadout = Loadout.setOrdnanceCountForKind kind (held + addAmt) ps.Loadout } state.Roster }
                    else
                        let subAmt = min (-delta) held
                        if subAmt <= 0 then state
                        else
                            { state with
                                Armoury = Loadout.adjustArmouryOrdnance kind subAmt state.Armoury
                                Roster = Map.add actorId { ps with Loadout = Loadout.setOrdnanceCountForKind kind (held - subAmt) ps.Loadout } state.Roster })

    let private covertOrdnanceCycleOrder : LoadoutOrdnanceKind option[] =
        [| None; Some LoadoutOrdnanceKind.SmokeGrenade; Some LoadoutOrdnanceKind.DelayPe8; Some LoadoutOrdnanceKind.Thermite; Some LoadoutOrdnanceKind.Claymore |]

    let cycleSoldierOrdnance (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            let currentIdx =
                if ps.Loadout.ClaymoreMines > 0 then 4
                elif ps.Loadout.ThermiteCharges > 0 then 3
                elif ps.Loadout.DelayPe8Charges > 0 then 2
                elif ps.Loadout.SmokeGrenades > 0 then 1
                else 0
            let returnedArmoury = Loadout.returnCovertOrdnanceToArmoury ps.Loadout state.Armoury
            let clearedLoadout = Loadout.clearCovertOrdnance ps.Loadout
            let nextChoice =
                seq { 1 .. covertOrdnanceCycleOrder.Length - 1 }
                |> Seq.map (fun offset -> covertOrdnanceCycleOrder.[(currentIdx + offset) % covertOrdnanceCycleOrder.Length])
                |> Seq.tryFind (function None -> true | Some kind -> Loadout.armouryOrdnanceCount kind returnedArmoury > 0)
                |> Option.defaultValue None
            let finalLoadout, finalArmoury =
                match nextChoice with
                | None -> clearedLoadout, returnedArmoury
                | Some kind -> Loadout.setOrdnanceCountForKind kind 1 clearedLoadout, Loadout.adjustArmouryOrdnance kind -1 returnedArmoury
            if finalLoadout = ps.Loadout && finalArmoury = state.Armoury then state
            else { state with Armoury = finalArmoury; Roster = Map.add actorId { ps with Loadout = finalLoadout } state.Roster })
