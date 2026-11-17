module StayBehind.Core.Tests.LoadoutArmouryTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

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
        { RaidMapDefinitionDto.Empty with
            SiteId = SiteManifest.RoadsideRelayId
            SquadSpawns =
                [| { Id = "soldier-1"; Position = Vec3.create -4.0f 0.0f 20.0f }
                   { Id = "soldier-2"; Position = Vec3.create -1.0f 0.0f 20.0f }
                   { Id = "soldier-3"; Position = Vec3.create 1.0f 0.0f 20.0f }
                   { Id = "soldier-4"; Position = Vec3.create 4.0f 0.0f 20.0f } |]
            BaseEntranceZone = { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.5f; IsWoodland = true } }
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
