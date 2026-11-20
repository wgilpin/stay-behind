module StayBehind.Core.Tests.LoadoutArmouryTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "StayBehind.sln not found"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private loadStayBehindAssembly (contextName: string) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
    repoRoot, loadCtx, asm

[<Fact>]
let ``Operation_seeds_Day1_presets_ArmouryStock_and_folds_surviving_vs_KIA_kit`` () =
    let op = Operation.createNew ()

    // AC-1: Day-1 ArmouryStock starting covert pool is seeded and SupplyStock stays unchanged
    Assert.Equal(Logistics.DefaultStartingAmmo556, op.Supplies.Ammo556)
    Assert.Equal(Logistics.DefaultStartingRations, op.Supplies.Rations)
    Assert.Equal(Logistics.DefaultStartingFuel, op.Supplies.Fuel)
    Assert.Equal(Logistics.DefaultStartingFirstAidKits, op.Supplies.Meds)
    Assert.Equal(Logistics.DefaultStartingDroneBatteries, op.Supplies.DroneBatteries)
    Assert.Equal(0, op.Supplies.Ammo545)
    Assert.Equal(0, op.Supplies.Rifles545)
    Assert.True(op.Armoury.Ammo22Lr > 0)
    Assert.True(op.Armoury.Ammo9mm > 0)
    Assert.True(op.Armoury.Suppressed556Rifles >= 1)
    Assert.True(op.Armoury.SmokeGrenades >= 1)

    // AC-1: Distinct Day-1 role presets on soldier-1..4 with EquippedCalibre in sync
    let s1 = op.Roster.[ActorId "soldier-1"]
    let s2 = op.Roster.[ActorId "soldier-2"]
    let s3 = op.Roster.[ActorId "soldier-3"]
    let s4 = op.Roster.[ActorId "soldier-4"]

    Assert.Equal(PrimaryWeaponKind.Suppressed556, s1.Loadout.PrimaryWeapon)
    Assert.Equal(EntryToolKind.BoltCutters, s1.Loadout.EntryTool)
    Assert.True(s1.Loadout.SmokeGrenades >= 1)
    Assert.Equal(RifleCalibre.Nato556, s1.EquippedCalibre)

    Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, s2.Loadout.PrimaryWeapon)
    Assert.True(s2.Loadout.HasSuppressed9mm)
    Assert.True(s2.Loadout.HasFsDagger)
    Assert.True(s2.Loadout.SmokeGrenades >= 1)
    Assert.Equal(RifleCalibre.Nato556, s2.EquippedCalibre)

    Assert.Equal(PrimaryWeaponKind.Suppressed556, s3.Loadout.PrimaryWeapon)
    Assert.Equal(EntryToolKind.PryBar, s3.Loadout.EntryTool)
    Assert.True(s3.Loadout.DelayPe8Charges >= 1)
    Assert.True(s3.Loadout.ThermiteCharges >= 1)
    Assert.Equal(RifleCalibre.Nato556, s3.EquippedCalibre)

    Assert.Equal(PrimaryWeaponKind.Unsuppressed556, s4.Loadout.PrimaryWeapon)
    Assert.True(s4.Loadout.ClaymoreMines >= 1)
    Assert.True(s4.Loadout.FragGrenades >= 1)
    Assert.Equal(RifleCalibre.Nato556, s4.EquippedCalibre)

    // Calibre toggle keeps Loadout.PrimaryWeapon & ArmouryStock synchronized
    let opWith545 = { op with Supplies = { op.Supplies with Rifles545 = 1 } }
    let afterS1To545 = Operation.toggleSoldierCalibre (ActorId "soldier-1") opWith545
    Assert.Equal(RifleCalibre.Ru545, afterS1To545.Roster.[ActorId "soldier-1"].EquippedCalibre)
    Assert.Equal(PrimaryWeaponKind.Ru545, afterS1To545.Roster.[ActorId "soldier-1"].Loadout.PrimaryWeapon)
    Assert.Equal(op.Armoury.Suppressed556Rifles + 1, afterS1To545.Armoury.Suppressed556Rifles)

    let afterS1BackTo556 = Operation.toggleSoldierCalibre (ActorId "soldier-1") afterS1To545
    Assert.Equal(RifleCalibre.Nato556, afterS1BackTo556.Roster.[ActorId "soldier-1"].EquippedCalibre)
    Assert.NotEqual(PrimaryWeaponKind.Ru545, afterS1BackTo556.Roster.[ActorId "soldier-1"].Loadout.PrimaryWeapon)

    // AC-2: resolveRaid keeps surviving kit & returns surviving unspent .22 LR / 9mm ammo to Armoury, while forfeiting KIA soldier kit & ammo
    let raid = Operation.beginRaid op
    let s2Initial22Lr = raid.Soldiers.[ActorId "soldier-2"].Ammo22LrRounds
    let s2Initial9mm = raid.Soldiers.[ActorId "soldier-2"].Ammo9mmRounds
    Assert.True(s2Initial22Lr > 0)
    Assert.True(s2Initial9mm > 0)

    let raidWithSurvivingS2AndKiaS3 =
        { raid with
            Soldiers =
                raid.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Ammo22LrRounds = s2Initial22Lr - 5
                        Ammo9mmRounds = s2Initial9mm - 2 }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 }))
            Outcome =
                Victory(
                    [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-4" ],
                    [ ActorId "soldier-3" ]) }

    let opAfter = Operation.resolveRaid op raidWithSurvivingS2AndKiaS3
    Assert.Equal(op.Armoury.Ammo22Lr - 5, opAfter.Armoury.Ammo22Lr)
    Assert.Equal(op.Armoury.Ammo9mm - 2, opAfter.Armoury.Ammo9mm)
    // Surviving soldier-2 keeps Suppressed22Lr, 9mm, F-S dagger; KIA soldier-3's PryBar, PE8, Thermite, Suppressed556 are forfeited
    Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, opAfter.Roster.[ActorId "soldier-2"].Loadout.PrimaryWeapon)
    Assert.True(opAfter.Roster.[ActorId "soldier-2"].Loadout.HasSuppressed9mm)
    Assert.True(opAfter.Roster.[ActorId "soldier-2"].Loadout.HasFsDagger)
    Assert.True(opAfter.Roster.[ActorId "soldier-3"].IsDead)
    Assert.Equal(EntryToolKind.None, opAfter.Roster.[ActorId "soldier-3"].Loadout.EntryTool)
    Assert.Equal(0, opAfter.Roster.[ActorId "soldier-3"].Loadout.DelayPe8Charges)
    Assert.Equal(0, opAfter.Roster.[ActorId "soldier-3"].Loadout.ThermiteCharges)
    Assert.Equal(op.Armoury.PryBars, opAfter.Armoury.PryBars)
    Assert.Equal(op.Armoury.DelayPe8Charges, opAfter.Armoury.DelayPe8Charges)
    Assert.Equal(op.Armoury.ThermiteCharges, opAfter.Armoury.ThermiteCharges)
    Assert.Equal(op.Armoury.Suppressed556Rifles, opAfter.Armoury.Suppressed556Rifles)

[<Fact>]
let ``BeginRaid_hydrates_loadout_weapon_ammo_and_ActiveWeaponSlot_into_SoldierSnapshotDto`` () =
    let op = Operation.createNew ()

    // 1. beginRaid hydrates all 4 soldiers' PrimaryWeapon, ActiveWeaponSlot, sidearm, dagger, entry tool, ammo, and ordnance into SoldierSnapshotDto
    let raidSnap = op |> Interop.BeginRaid |> Interop.ToSnapshot
    let s1 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    Assert.Equal(PrimaryWeaponKind.Suppressed556, s1.PrimaryWeapon)
    Assert.Equal(ActiveWeaponSlot.Primary, s1.ActiveWeaponSlot)
    Assert.False(s1.HasSuppressed9mm)
    Assert.False(s1.HasFsDagger)
    Assert.Equal(EntryToolKind.BoltCutters, s1.EntryTool)
    Assert.Equal(0, s1.Ammo22LrRounds)
    Assert.Equal(0, s1.Ammo9mmRounds)
    Assert.Equal(1, s1.SmokeGrenades)
    Assert.Equal(0, s1.DelayPe8Charges)
    Assert.Equal(0, s1.ThermiteCharges)
    Assert.Equal(0, s1.ClaymoreMines)

    Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, s2.PrimaryWeapon)
    Assert.Equal(ActiveWeaponSlot.Primary, s2.ActiveWeaponSlot)
    Assert.True(s2.HasSuppressed9mm)
    Assert.True(s2.HasFsDagger)
    Assert.Equal(EntryToolKind.None, s2.EntryTool)
    Assert.Equal(Loadout.StandardCombatLoad22LrRounds, s2.Ammo22LrRounds)
    Assert.Equal(Loadout.StandardCombatLoad9mmRounds, s2.Ammo9mmRounds)
    Assert.Equal(1, s2.SmokeGrenades)

    Assert.Equal(PrimaryWeaponKind.Suppressed556, s3.PrimaryWeapon)
    Assert.Equal(EntryToolKind.PryBar, s3.EntryTool)
    Assert.Equal(1, s3.DelayPe8Charges)
    Assert.Equal(1, s3.ThermiteCharges)

    Assert.Equal(PrimaryWeaponKind.Unsuppressed556, s4.PrimaryWeapon)
    Assert.Equal(EntryToolKind.None, s4.EntryTool)
    Assert.Equal(1, s4.ClaymoreMines)
    Assert.Equal(1, s4.Grenades)

    // 2. beginRaidWithMap also hydrates SoldierSnapshotDto loadouts identically
    let mapDefDto : RaidMapDefinitionDto =
        RaidMapDefinitionDto(
            SiteManifest.RoadsideRelayId,
            RaidMapDefinitionDto.Empty.Bounds,
            { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.5f; IsWoodland = true },
            [| { Id = "soldier-1"; Position = Vec3.create -4.0f 0.0f 20.0f }
               { Id = "soldier-2"; Position = Vec3.create -1.0f 0.0f 20.0f }
               { Id = "soldier-3"; Position = Vec3.create 1.0f 0.0f 20.0f }
               { Id = "soldier-4"; Position = Vec3.create 4.0f 0.0f 20.0f } |],
            Array.empty,
            Array.empty,
            Array.empty,
            false,
            Vec3.zero,
            Array.empty,
            Array.empty,
            Array.empty,
            false,
            Vec3.zero)
    let mapRaidSnap = Interop.BeginRaidWithMap op mapDefDto |> Interop.ToSnapshot
    let mapS2 = mapRaidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let mapS3 = mapRaidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, mapS2.PrimaryWeapon)
    Assert.True(mapS2.HasSuppressed9mm)
    Assert.True(mapS2.HasFsDagger)
    Assert.Equal(Loadout.StandardCombatLoad22LrRounds, mapS2.Ammo22LrRounds)
    Assert.Equal(Loadout.StandardCombatLoad9mmRounds, mapS2.Ammo9mmRounds)
    Assert.Equal(EntryToolKind.PryBar, mapS3.EntryTool)
    Assert.Equal(1, mapS3.DelayPe8Charges)
    Assert.Equal(1, mapS3.ThermiteCharges)

    // 3. Standalone Slice 1 scenario preserves Unsuppressed556 + Primary + TrackAmmo = false
    let slice1 = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
    Assert.False(slice1.TrackAmmo)
    let slice1Snap = Interop.ToSnapshot slice1
    Assert.All(slice1Snap.Soldiers, fun s ->
        Assert.Equal(PrimaryWeaponKind.Unsuppressed556, s.PrimaryWeapon)
        Assert.Equal(ActiveWeaponSlot.Primary, s.ActiveWeaponSlot))

[<Fact>]
let ``UseKitItem_switches_ActiveWeaponSlot_for_carried_weapons_and_updates_UI_audio`` () =
    // AC-4: PlayerCommandKind widened to 16 (UseKitItem = 15)
    let allKinds = Enum.GetValues<PlayerCommandKind>()
    Assert.Equal(16, allKinds.Length)
    Assert.Equal(15, int PlayerCommandKind.UseKitItem)

    let op = Operation.createNew ()
    let raid = Operation.beginRaid op
    let emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

    // AC-3: soldier-2 carries Suppressed9mm + FsDagger -> switches to Sidearm9mm, DaggerFs, and back to Primary
    let stepSidearm = Interop.Step raid 0.1f [| PlayerCommandDto.UseKitItem("soldier-2", "weapon:Sidearm9mm") |] emptySensors
    let s2Sidearm = stepSidearm.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(ActiveWeaponSlot.Sidearm9mm, s2Sidearm.ActiveWeaponSlot)

    let stepDagger = Interop.Step stepSidearm.State 0.1f [| PlayerCommandDto.UseKitItem("soldier-2", "weapon:DaggerFs") |] emptySensors
    let s2Dagger = stepDagger.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(ActiveWeaponSlot.DaggerFs, s2Dagger.ActiveWeaponSlot)

    let stepPrimary = Interop.Step stepDagger.State 0.1f [| PlayerCommandDto.UseKitItem("soldier-2", "weapon:Primary") |] emptySensors
    let s2Primary = stepPrimary.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(ActiveWeaponSlot.Primary, s2Primary.ActiveWeaponSlot)

    // AC-3: soldier-1 does NOT carry 9mm or F-S dagger -> stays Primary
    let stepUnowned = Interop.Step stepPrimary.State 0.1f [| PlayerCommandDto.UseKitItem("soldier-1", "weapon:Sidearm9mm"); PlayerCommandDto.UseKitItem("soldier-1", "weapon:DaggerFs") |] emptySensors
    let s1Unowned = stepUnowned.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(ActiveWeaponSlot.Primary, s1Unowned.ActiveWeaponSlot)

    // AC-3: dead soldier ignores UseKitItem
    let deadRaid =
        { stepUnowned.State with
            Soldiers = stepUnowned.State.Soldiers |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }
    let stepDead = Interop.Step deadRaid 0.1f [| PlayerCommandDto.UseKitItem("soldier-2", "weapon:DaggerFs") |] emptySensors
    let s2Dead = stepDead.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(ActiveWeaponSlot.Primary, s2Dead.ActiveWeaponSlot)

    // AC-4: AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey maps UseKitItem -> sfx_ui_order_move and keeps 3 partial files
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "StayBehind.sln not found"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    let repoRoot = walk (DirectoryInfo(AppContext.BaseDirectory))
    let presentationDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
    Assert.Equal(3, Directory.GetFiles(presentationDir, "AmbienceAndUiAudioPresenter*.cs").Length)

    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    let loadCtx = AssemblyLoadContext("LoadoutArmouryUiCueTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let uiType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        let resolveCmd = uiType.GetMethod("ResolveCommandUiCueKey", BindingFlags.Public ||| BindingFlags.Static)
        let cueKey = resolveCmd.Invoke(null, [| box (PlayerCommandDto.UseKitItem("soldier-2", "weapon:Sidearm9mm")) |]) :?> string
        Assert.Equal("sfx_ui_order_move", cueKey)
    finally
        loadCtx.Unload()

[<Fact>]
let ``OperationSession_assigns_and_cycles_per_soldier_loadouts_within_ArmouryStock_pool`` () =
    let repoRoot =
        let rec walk (dir: DirectoryInfo) =
            if isNull dir then failwith "StayBehind.sln not found"
            elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
            else walk dir.Parent
        walk (DirectoryInfo(AppContext.BaseDirectory))
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    let loadCtx = AssemblyLoadContext("LoadoutAssignmentPoolTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let baseOp = Operation.createNew ()
        let opWithKia =
            { baseOp with
                Supplies = { baseOp.Supplies with Rifles545 = 1 }
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }
        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box opWithKia |])
        let snapProp = coordType.GetProperty("CurrentSnapshot")
        let assignPrimary = coordType.GetMethod("AssignSoldierPrimaryWeapon")
        let cyclePrimary = coordType.GetMethod("CycleSoldierPrimaryWeapon")
        let assignSidearm = coordType.GetMethod("AssignSoldierSidearm")
        let toggleDagger = coordType.GetMethod("ToggleSoldierDagger")
        let assignTool = coordType.GetMethod("AssignSoldierEntryTool")
        let adjustOrdnance = coordType.GetMethod("AdjustSoldierOrdnance")

        let initSnap = snapProp.GetValue(coord) :?> OperationSnapshotDto
        // Starting spare pool: 1 Suppressed556, 0 Varmint22Lr, 1 Suppressed9mm, 1 FsDagger, 0 BoltCutters, 0 PryBars, 2 Smoke, 1 PE8, 1 Thermite, 1 Claymore
        Assert.Equal(1, initSnap.Armoury.Suppressed556Rifles)
        Assert.Equal(0, initSnap.Armoury.Varmint22LrRifles)

        // 1. KIA soldier-4 ignores loadout edits
        let afterKia = assignSidearm.Invoke(coord, [| box "soldier-4"; box true |]) :?> OperationSnapshotDto
        Assert.False(afterKia.Roster.[3].Loadout.HasSuppressed9mm)
        Assert.Equal(1, afterKia.Armoury.Suppressed9mmPistols)

        // 2. Equipping 1 spare 9mm onto soldier-1 decrements pool to 0; soldier-3 cannot also equip 9mm while pool is 0
        let s1With9mm = assignSidearm.Invoke(coord, [| box "soldier-1"; box true |]) :?> OperationSnapshotDto
        Assert.True(s1With9mm.Roster.[0].Loadout.HasSuppressed9mm)
        Assert.Equal(0, s1With9mm.Armoury.Suppressed9mmPistols)

        let s3Blocked9mm = assignSidearm.Invoke(coord, [| box "soldier-3"; box true |]) :?> OperationSnapshotDto
        Assert.False(s3Blocked9mm.Roster.[2].Loadout.HasSuppressed9mm)
        Assert.Equal(0, s3Blocked9mm.Armoury.Suppressed9mmPistols)

        // 3. Swapping soldier-2 from Suppressed22Lr to Ru545 returns Varmint22LrRifles to 1 and consumes Rifles545
        let s2To545 = assignPrimary.Invoke(coord, [| box "soldier-2"; box PrimaryWeaponKind.Ru545 |]) :?> OperationSnapshotDto
        Assert.Equal(PrimaryWeaponKind.Ru545, s2To545.Roster.[1].Loadout.PrimaryWeapon)
        Assert.Equal(RifleCalibre.Ru545, s2To545.Roster.[1].EquippedCalibre)
        Assert.Equal(1, s2To545.Armoury.Varmint22LrRifles)
        Assert.Equal(0, s2To545.AvailableRifles545)

        // Now soldier-1 can claim the returned Suppressed22Lr (returning Suppressed556 -> pool becomes 2)
        let s1To22 = assignPrimary.Invoke(coord, [| box "soldier-1"; box PrimaryWeaponKind.Suppressed22Lr |]) :?> OperationSnapshotDto
        Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, s1To22.Roster.[0].Loadout.PrimaryWeapon)
        Assert.Equal(0, s1To22.Armoury.Varmint22LrRifles)
        Assert.Equal(2, s1To22.Armoury.Suppressed556Rifles)

        // Cycle primary on soldier-1 moves from Suppressed22Lr -> Unsuppressed556 (since Ru545 pool=0)
        let s1Cycled = cyclePrimary.Invoke(coord, [| box "soldier-1" |]) :?> OperationSnapshotDto
        Assert.Equal(PrimaryWeaponKind.Unsuppressed556, s1Cycled.Roster.[0].Loadout.PrimaryWeapon)
        Assert.Equal(1, s1Cycled.Armoury.Varmint22LrRifles)

        // 4. Dagger toggle + EntryTool return-on-swap + Ordnance step
        let afterDagger = toggleDagger.Invoke(coord, [| box "soldier-1" |]) :?> OperationSnapshotDto
        Assert.True(afterDagger.Roster.[0].Loadout.HasFsDagger)
        Assert.Equal(0, afterDagger.Armoury.FsDaggers)

        // soldier-1 drops BoltCutters -> None (BoltCutters pool becomes 1), soldier-2 picks up BoltCutters
        let s1DropTool = assignTool.Invoke(coord, [| box "soldier-1"; box EntryToolKind.None |]) :?> OperationSnapshotDto
        Assert.Equal(EntryToolKind.None, s1DropTool.Roster.[0].Loadout.EntryTool)
        Assert.Equal(1, s1DropTool.Armoury.BoltCutters)
        let s2PickTool = assignTool.Invoke(coord, [| box "soldier-2"; box EntryToolKind.BoltCutters |]) :?> OperationSnapshotDto
        Assert.Equal(EntryToolKind.BoltCutters, s2PickTool.Roster.[1].Loadout.EntryTool)
        Assert.Equal(0, s2PickTool.Armoury.BoltCutters)

        // soldier-1 already has 1 Smoke; adding +1 Claymore consumes Claymore pool (1 -> 0) and hits MaxOrdnancePerSoldier (2)
        let s1AddClaymore = adjustOrdnance.Invoke(coord, [| box "soldier-1"; box LoadoutOrdnanceKind.Claymore; box 1 |]) :?> OperationSnapshotDto
        Assert.Equal(1, s1AddClaymore.Roster.[0].Loadout.SmokeGrenades)
        Assert.Equal(1, s1AddClaymore.Roster.[0].Loadout.ClaymoreMines)
        Assert.Equal(0, s1AddClaymore.Armoury.ClaymoreMines)
        // Adding +1 PE8 to soldier-1 is blocked by MaxOrdnancePerSoldier = 2
        let s1BlockedPe8 = adjustOrdnance.Invoke(coord, [| box "soldier-1"; box LoadoutOrdnanceKind.DelayPe8; box 1 |]) :?> OperationSnapshotDto
        Assert.Equal(0, s1BlockedPe8.Roster.[0].Loadout.DelayPe8Charges)
        Assert.Equal(1, s1BlockedPe8.Armoury.DelayPe8Charges)
    finally
        loadCtx.Unload()

[<Fact>]
let ``HideoutViewModel_displays_ArmouryStock_and_per_slot_loadout_controls_into_QueueRaid`` () =
    let repoRoot, loadCtx, asm = loadStayBehindAssembly "HideoutViewModelLoadoutTest"
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)

    try
        for i in 0 .. 3 do
            for btnPrefix in [ "CalibreButton"; "TreatSoldierButton"; "PrimaryWeaponButton"; "SidearmButton"; "DaggerButton"; "EntryToolButton"; "OrdnanceButton" ] do
                let m = Text.RegularExpressions.Regex($"""\[node name="{btnPrefix}{i}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""").Match(tscnText)
                Assert.True(m.Success, $"Expected {btnPrefix}{i} Button in HideoutScreen.tscn")
                Assert.Contains("mouse_filter = 0", m.Value)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let baseOp = Operation.createNew ()
        let opWithKia =
            { baseOp with
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }
        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box opWithKia |])
        let snapProp = coordType.GetProperty("CurrentSnapshot")
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        let cycleSlotPrimary = coordType.GetMethod("CycleSlotPrimaryWeapon")
        let toggleSlotSidearm = coordType.GetMethod("ToggleSlotSidearm")
        let toggleSlotDagger = coordType.GetMethod("ToggleSlotDagger")
        let cycleSlotTool = coordType.GetMethod("CycleSlotEntryTool")
        let cycleSlotOrdnance = coordType.GetMethod("CycleSlotOrdnance")
        let queueMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)

        let buildPrimaryMenu = controllerType.GetMethod("BuildPrimaryDropdownItems", BindingFlags.Public ||| BindingFlags.Static)
        let buildSidearmMenu = controllerType.GetMethod("BuildSidearmDropdownItems", BindingFlags.Public ||| BindingFlags.Static)
        let buildDaggerMenu = controllerType.GetMethod("BuildDaggerDropdownItems", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(buildPrimaryMenu)
        Assert.NotNull(buildSidearmMenu)
        Assert.NotNull(buildDaggerMenu)

        // Check HideoutScreenController exposes non-overloaded loadout slot methods
        for name in [ "AssignRosterPrimaryWeapon"; "AssignRosterSidearm"; "AssignRosterDagger"; "CycleRosterPrimaryWeapon"; "ToggleRosterSidearm"; "ToggleRosterDagger"; "CycleRosterEntryTool"; "CycleRosterOrdnance" ] do
            Assert.NotNull(controllerType.GetMethod(name, BindingFlags.Public ||| BindingFlags.Instance))

        Assert.Contains("RosterColumnsHeader", tscnText)

        let snap1 = snapProp.GetValue(coord) :?> OperationSnapshotDto
        let vm1 = buildVmMethod.Invoke(null, [| box snap1 |])
        let stockpile1 = vmType.GetProperty("StockpileSummaryText").GetValue(vm1) :?> string
        let armoury1 = vmType.GetProperty("ArmourySummaryText").GetValue(vm1) :?> string

        // Preserves SupplyStock tokens while reporting ArmouryStock pool counts
        for token in [ "RATIONS:"; "FUEL:"; "MEDS:"; "BATTERIES:"; "5.56MM:"; "5.45MM:"; "5.45 RIFLES:"; "GRENADES:"; "SUPP 5.56:"; ".22 LR:"; "9MM:"; "DAGGER:"; "CUTTERS:"; "PRY:"; "SMOKE:"; "PE8:"; "THERMITE:"; "CLAYMORE:" ] do
            Assert.Contains(token, stockpile1)
        Assert.Contains("SUPP 5.56: 1", armoury1)
        Assert.Contains("9MM: 1 (30 RDS)", armoury1)

        // Day 1 presets & button states (soldier-4 is KIA -> disabled; soldier-2 has EntryTool=None and pool Cutters=0, Pry=0 -> disabled)
        let primaryTexts1 = vmType.GetProperty("PrimaryWeaponButtonTexts").GetValue(vm1) :?> string[]
        let primaryEnabled1 = vmType.GetProperty("PrimaryWeaponButtonEnabled").GetValue(vm1) :?> bool[]
        let sidearmChecked1 = vmType.GetProperty("SidearmButtonChecked").GetValue(vm1) :?> bool[]
        let sidearmEnabled1 = vmType.GetProperty("SidearmButtonEnabled").GetValue(vm1) :?> bool[]
        let toolTexts1 = vmType.GetProperty("EntryToolButtonTexts").GetValue(vm1) :?> string[]
        let toolEnabled1 = vmType.GetProperty("EntryToolButtonEnabled").GetValue(vm1) :?> bool[]
        let ordnanceTexts1 = vmType.GetProperty("OrdnanceButtonTexts").GetValue(vm1) :?> string[]

        Assert.Equal("SUPP 5.56", primaryTexts1.[0])
        Assert.Equal(".22 LR", primaryTexts1.[1])
        Assert.True(primaryEnabled1.[0])
        Assert.False(primaryEnabled1.[3]) // KIA soldier-4
        Assert.False(sidearmChecked1.[0])
        Assert.True(sidearmChecked1.[1])
        Assert.True(sidearmEnabled1.[0]) // 1 spare 9mm in Armoury
        Assert.False(sidearmEnabled1.[3]) // KIA
        Assert.Equal("CUTTERS", toolTexts1.[0])
        Assert.Equal("NO TOOL", toolTexts1.[1])
        Assert.True(toolEnabled1.[0]) // can drop Cutters
        Assert.False(toolEnabled1.[1]) // 0 Cutters/PryBars in pool
        Assert.False(toolEnabled1.[3]) // KIA
        Assert.Contains("SMOKE", ordnanceTexts1.[0])

        // Reassign kit across living soldiers via coordinator slot actions:
        // 1. soldier-1 (slot 0) drops Cutters -> tool pool has 1 BoltCutters, so soldier-2 (slot 1) EntryToolButton becomes enabled and equips Cutters
        let snapAfterDropTool = cycleSlotTool.Invoke(coord, [| box 0 |]) :?> OperationSnapshotDto
        let vmAfterDropTool = buildVmMethod.Invoke(null, [| box snapAfterDropTool |])
        let toolEnabledAfterDrop = vmType.GetProperty("EntryToolButtonEnabled").GetValue(vmAfterDropTool) :?> bool[]
        Assert.True(toolEnabledAfterDrop.[1])
        ignore (cycleSlotTool.Invoke(coord, [| box 1 |]))

        // 2. soldier-1 equips spare 9mm (pool becomes 0 -> soldier-3's SidearmButton still opens dropdown with SUPP 9MM disabled) and spare F-S dagger
        let snapAfter9mm = toggleSlotSidearm.Invoke(coord, [| box 0 |]) :?> OperationSnapshotDto
        let vmAfter9mm = buildVmMethod.Invoke(null, [| box snapAfter9mm |])
        let sidearmEnabledAfter9mm = vmType.GetProperty("SidearmButtonEnabled").GetValue(vmAfter9mm) :?> bool[]
        Assert.True(sidearmEnabledAfter9mm.[0]) // living soldier can open dropdown
        Assert.True(sidearmEnabledAfter9mm.[2]) // living soldier can open dropdown to inspect unavailable 9mm
        let s3SidearmItems = buildSidearmMenu.Invoke(null, [| box snapAfter9mm; box snapAfter9mm.Roster.[2] |]) :?> Array
        let itemType = s3SidearmItems.GetValue(0).GetType()
        let no9mmItem = s3SidearmItems.GetValue(0)
        let supp9mmItem = s3SidearmItems.GetValue(1)
        Assert.True(itemType.GetProperty("Enabled").GetValue(no9mmItem) :?> bool)
        Assert.False(itemType.GetProperty("Enabled").GetValue(supp9mmItem) :?> bool)
        let s1PrimaryItems = buildPrimaryMenu.Invoke(null, [| box snapAfter9mm; box snapAfter9mm.Roster.[0] |]) :?> Array
        Assert.Equal(4, s1PrimaryItems.Length)
        let s3DaggerItems = buildDaggerMenu.Invoke(null, [| box snapAfter9mm; box snapAfter9mm.Roster.[2] |]) :?> Array
        Assert.True(itemType.GetProperty("Enabled").GetValue(s3DaggerItems.GetValue(1)) :?> bool)
        ignore (toggleSlotDagger.Invoke(coord, [| box 0 |]))

        // 3. soldier-2 cycles primary .22 LR -> Unsuppressed556, freeing Varmint22LrRifles; soldier-1 cycles Suppressed556 -> Suppressed22Lr
        ignore (cycleSlotPrimary.Invoke(coord, [| box 1 |]))
        ignore (cycleSlotPrimary.Invoke(coord, [| box 0 |])) // Suppressed556 -> Suppressed22Lr
        // 4. soldier-1 cycles ordnance Smoke x1 -> PE8 x1
        let finalHideoutSnap = cycleSlotOrdnance.Invoke(coord, [| box 0 |]) :?> OperationSnapshotDto
        Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, finalHideoutSnap.Roster.[0].Loadout.PrimaryWeapon)
        Assert.True(finalHideoutSnap.Roster.[0].Loadout.HasSuppressed9mm)
        Assert.True(finalHideoutSnap.Roster.[0].Loadout.HasFsDagger)
        Assert.Equal(EntryToolKind.None, finalHideoutSnap.Roster.[0].Loadout.EntryTool)
        Assert.Equal(1, finalHideoutSnap.Roster.[0].Loadout.DelayPe8Charges)
        Assert.Equal(EntryToolKind.BoltCutters, finalHideoutSnap.Roster.[1].Loadout.EntryTool)

        // QueueRaid hydrates exact reassigned kit into SimulationState
        let raidState = queueMethod.Invoke(coord, Array.empty) :?> SimulationState
        let raidSnap = Interop.ToSnapshot raidState
        let rs1 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let rs2 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
        Assert.Equal(PrimaryWeaponKind.Suppressed22Lr, rs1.PrimaryWeapon)
        Assert.True(rs1.HasSuppressed9mm)
        Assert.True(rs1.HasFsDagger)
        Assert.Equal(EntryToolKind.None, rs1.EntryTool)
        Assert.Equal(1, rs1.DelayPe8Charges)
        Assert.True(rs1.Ammo22LrRounds > 0)
        Assert.True(rs1.Ammo9mmRounds > 0)
        Assert.Equal(PrimaryWeaponKind.Unsuppressed556, rs2.PrimaryWeapon)
        Assert.Equal(EntryToolKind.BoltCutters, rs2.EntryTool)
    finally
        loadCtx.Unload()
