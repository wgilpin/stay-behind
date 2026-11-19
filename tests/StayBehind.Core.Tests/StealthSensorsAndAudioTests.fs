module StayBehind.Core.Tests.StealthSensorsAndAudioTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindStealthSensorsAudioTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

let private makeSightline (observerId: string) (targetId: string) (dist: float32) =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = true
      TargetCover = CoverGrade.None
      Distance = dist }

let private makeCovertSnapshot () =
    let baseOp = Operation.createNewWithSeed 4242u
    let raid = Operation.beginRaid baseOp
    Interop.ToSnapshot raid

[<Fact>]
let ``SpatialSensorService_expands_22lr_envelope_to_75m_and_filters_undiscovered_corpse_sightlines`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let sightlinesPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors", "SpatialSensorService.Sightlines.cs")
        let sightlinesText = File.ReadAllText(sightlinesPath)
        Assert.Contains("Suppressed22Lr", sightlinesText)
        Assert.Contains("TerrainLayer | ObstacleLayer", sightlinesText)
        Assert.Contains("LootNodeKind.Corpse", sightlinesText)

        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let pairEnvMethod = sensorType.GetMethod("ComputePairSightlineEnvelope", publicStatic)
        let selectCorpsePairsMethod = sensorType.GetMethod("SelectUndiscoveredCorpseSightlinePairs", publicStatic)
        Assert.NotNull(pairEnvMethod)
        Assert.NotNull(selectCorpsePairsMethod)

        let snap0 = makeCovertSnapshot ()
        let soldier2 =
            snap0.Soldiers
            |> Array.find (fun s -> s.Id = "soldier-2")
            |> fun s -> { s with PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr; CarryingBergen = false; Stance = SoldierStance.Standing }
        let soldier4 =
            snap0.Soldiers
            |> Array.find (fun s -> s.Id = "soldier-4")
            |> fun s -> { s with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556; CarryingBergen = false; Stance = SoldierStance.Standing }

        let clearSnap =
            SimulationSnapshotDto(
                snap0.ElapsedSeconds,
                [| soldier2; soldier4 |],
                snap0.Patrol,
                snap0.IsPatrolRouted,
                snap0.Outcome,
                snap0.PatrolRetreatExit,
                snap0.HasBergenCache,
                snap0.BergenCachePosition,
                snap0.FirstAidKits,
                snap0.ExtractedSoldierIds,
                snap0.LostSoldierIds,
                snap0.Drone,
                WeatherCondition.Clear,
                30.0f)

        let env2Clear = pairEnvMethod.Invoke(null, [| box clearSnap; box soldier2 |]) :?> float32
        let env4Clear = pairEnvMethod.Invoke(null, [| box clearSnap; box soldier4 |]) :?> float32
        Assert.True(env2Clear >= 75.0f, $"Expected .22 LR envelope >= 75.0f in clear weather, got {env2Clear}")
        Assert.InRange(env4Clear, 30.0f, 43.0f)
        Assert.True(env2Clear > env4Clear)

        let fogSight = Weather.effectiveSightRange WeatherCondition.Fog 30.0f
        let fogSnap =
            SimulationSnapshotDto(
                snap0.ElapsedSeconds,
                [| soldier2; soldier4 |],
                snap0.Patrol,
                snap0.IsPatrolRouted,
                snap0.Outcome,
                snap0.PatrolRetreatExit,
                snap0.HasBergenCache,
                snap0.BergenCachePosition,
                snap0.FirstAidKits,
                snap0.ExtractedSoldierIds,
                snap0.LostSoldierIds,
                snap0.Drone,
                WeatherCondition.Fog,
                fogSight)
        let env2Fog = pairEnvMethod.Invoke(null, [| box fogSnap; box soldier2 |]) :?> float32
        let expectedFog22 = Acoustics.Varmint22LrRangeMeters * Weather.sightMultiplier WeatherCondition.Fog
        Assert.Equal(expectedFog22, env2Fog, 3)

        // Undiscovered corpse pair filtering within EffectiveSightRange
        let basePatrol = snap0.Patrol.[0]
        let patrolNear = { basePatrol with Id = "patrol-1"; Hp = 60; Posture = PatrolPostureKind.Patrolling; Position = Vec3.create 0.0f 0.0f 0.0f }
        let patrolDead = { basePatrol with Id = "patrol-dead"; Hp = 0; Posture = PatrolPostureKind.Patrolling; Position = Vec3.create 0.0f 0.0f 0.0f }
        let patrolEscaped = { basePatrol with Id = "patrol-esc"; Hp = 60; Posture = PatrolPostureKind.EscapedOffMap; Position = Vec3.create 0.0f 0.0f 0.0f }

        let undiscNear : LootNodeSnapshotDto =
            { Id = "corpse-near"
              Kind = LootNodeKind.Corpse
              Position = Vec3.create 0.0f 0.0f 6.0f
              Label = "Corpse (near)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }
        let undiscMid : LootNodeSnapshotDto =
            { Id = "corpse-mid-10m"
              Kind = LootNodeKind.Corpse
              Position = Vec3.create 0.0f 0.0f 10.0f
              Label = "Corpse (mid)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }
        let undiscFar : LootNodeSnapshotDto =
            { Id = "corpse-far"
              Kind = LootNodeKind.Corpse
              Position = Vec3.create 0.0f 0.0f 45.0f
              Label = "Corpse (far)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }
        let discNear : LootNodeSnapshotDto =
            { Id = "corpse-disc"
              Kind = LootNodeKind.Corpse
              Position = Vec3.create 5.0f 0.0f 0.0f
              Label = "Corpse (disc)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = true
              CheckInRemainingSeconds = 0.0f }
        let containerNear : LootNodeSnapshotDto =
            { Id = "crate-1"
              Kind = LootNodeKind.Container
              Position = Vec3.create 4.0f 0.0f 0.0f
              Label = "Crate"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }

        let corpseSnap =
            SimulationSnapshotDto(
                snap0.ElapsedSeconds,
                [| soldier2; soldier4 |],
                [| patrolNear; patrolDead; patrolEscaped |],
                false,
                MissionOutcomeKind.InProgress,
                snap0.PatrolRetreatExit,
                false,
                Vec3.zero,
                2,
                Array.empty,
                Array.empty,
                snap0.Drone,
                WeatherCondition.Clear,
                28.0f,
                SquadRoe.WeaponsTight,
                PatrolGoalKind.Bivouac,
                false,
                Vec3.zero,
                PatrolFallbackState.NotTriggered,
                false,
                [| undiscNear; undiscMid; undiscFar; discNear; containerNear |],
                Array.empty)

        let rawPairs = selectCorpsePairsMethod.Invoke(null, [| box corpseSnap |]) :?> Array
        Assert.Equal(1, rawPairs.Length)
        let pairObj = rawPairs.GetValue(0)
        let pairPatrol = pairObj.GetType().GetProperty("Patrol").GetValue(pairObj) :?> PatrolMemberSnapshotDto
        let pairCorpse = pairObj.GetType().GetProperty("CorpseNode").GetValue(pairObj) :?> LootNodeSnapshotDto
        Assert.Equal("patrol-1", pairPatrol.Id)
        Assert.Equal("corpse-near", pairCorpse.Id)
    )

[<Fact>]
let ``CombatAudioPresenter_resolves_distinct_acoustic_tier_cues_without_overloads_or_partial_count_drift`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let presentationDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
        let ambiencePartials = Directory.GetFiles(presentationDir, "AmbienceAndUiAudioPresenter*.cs")
        let threatPartials = Directory.GetFiles(presentationDir, "ThreatAudioPresenter*.cs")
        Assert.Equal(3, ambiencePartials.Length)
        Assert.Equal(2, threatPartials.Length)

        let combatPath = Path.Combine(presentationDir, "CombatAudioPresenter.cs")
        let combatText = File.ReadAllText(combatPath)
        Assert.Contains("CorpseDiscovered", combatText)
        Assert.Contains("CheckInMissed", combatText)

        let presenterType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        // Must not be overloaded — single-name GetMethod must succeed without AmbiguousMatchException
        let resolveShotMethod = presenterType.GetMethod("ResolveShotFiredCueKeys", publicStatic)
        let resolveActionMethod = presenterType.GetMethod("TryResolveActionOrStingCue", publicStatic)
        let buildPcmMethod = presenterType.GetMethod("BuildCovertProceduralPcm16Data", publicStatic)
        Assert.NotNull(resolveShotMethod)
        Assert.NotNull(resolveActionMethod)
        Assert.NotNull(buildPcmMethod)

        let snap0 = makeCovertSnapshot ()
        let templateSoldier = snap0.Soldiers.[0]

        let makeSoldier (id: string) (primary: PrimaryWeaponKind) (slot: ActiveWeaponSlot) =
            { templateSoldier with
                Id = id
                PrimaryWeapon = primary
                ActiveWeaponSlot = slot
                HasSuppressed9mm = true
                HasFsDagger = true }

        let sUnsupp = makeSoldier "soldier-4" PrimaryWeaponKind.Unsuppressed556 ActiveWeaponSlot.Primary
        let sRu545 = makeSoldier "soldier-5" PrimaryWeaponKind.Ru545 ActiveWeaponSlot.Primary
        let sSupp556 = makeSoldier "soldier-1" PrimaryWeaponKind.Suppressed556 ActiveWeaponSlot.Primary
        let s22 = makeSoldier "soldier-2" PrimaryWeaponKind.Suppressed22Lr ActiveWeaponSlot.Primary
        let s9mm = makeSoldier "soldier-3" PrimaryWeaponKind.Suppressed22Lr ActiveWeaponSlot.Sidearm9mm
        let sDagger = makeSoldier "soldier-6" PrimaryWeaponKind.Suppressed22Lr ActiveWeaponSlot.DaggerFs

        let mixSnap =
            SimulationSnapshotDto(
                snap0.ElapsedSeconds,
                [| sUnsupp; sRu545; sSupp556; s22; s9mm; sDagger |],
                snap0.Patrol)

        let makeShotEv (actorId: string) (tier: AcousticTier) : SimEventDto =
            { Kind = SimEventKind.ShotFired
              ActorId = actorId
              TargetId = "patrol-1"
              Position = Vec3.zero
              TargetPosition = Vec3.create 0.0f 0.0f -10.0f
              Hit = true
              Damage = 0
              RemainingHp = 0
              AcousticTier = tier }

        let resolveShot (ev: SimEventDto) =
            resolveShotMethod.Invoke(null, [| box mixSnap; box ev; box true |]) :?> string[]

        let cuesUnsupp = resolveShot (makeShotEv "soldier-4" AcousticTier.LoudUnsuppressed)
        let cuesRu545 = resolveShot (makeShotEv "soldier-5" AcousticTier.LoudUnsuppressed)
        let cuesSupp556 = resolveShot (makeShotEv "soldier-1" AcousticTier.SuppressedSupersonic)
        let cues22 = resolveShot (makeShotEv "soldier-2" AcousticTier.SubsonicSilent)
        let cues9mm = resolveShot (makeShotEv "soldier-3" AcousticTier.SubsonicSilent)
        let cuesDagger = resolveShot (makeShotEv "soldier-6" AcousticTier.MeleeSilent)

        Assert.Equal<string[]>([| "sfx_rifle_uk" |], cuesUnsupp)
        Assert.Equal<string[]>([| "sfx_rifle_uk" |], cuesRu545)
        Assert.Single(cuesSupp556) |> ignore
        Assert.Single(cues22) |> ignore
        Assert.Single(cues9mm) |> ignore
        Assert.Single(cuesDagger) |> ignore

        let covertKeys = [ cuesSupp556.[0]; cues22.[0]; cues9mm.[0]; cuesDagger.[0] ]
        for key in covertKeys do
            Assert.NotEqual<string>("sfx_rifle_uk", key)
            Assert.False(String.IsNullOrWhiteSpace(key))

        Assert.Equal(4, covertKeys |> Set.ofList |> Set.count)

        let resolveAction (kind: SimEventKind) =
            let ev : SimEventDto =
                { Kind = kind
                  ActorId = "patrol-2"
                  TargetId = "corpse-patrol-1"
                  Position = Vec3.create 2.0f 0.0f -4.0f
                  TargetPosition = Vec3.create 2.0f 0.0f -4.0f
                  Hit = true
                  Damage = 0
                  RemainingHp = 0
                  AcousticTier = AcousticTier.LoudUnsuppressed }
            let args : obj[] = [| box ev; null; box false |]
            let ok = resolveActionMethod.Invoke(null, args) :?> bool
            ok, (args.[1] :?> string), (args.[2] :?> bool)

        let (okCorpse, corpseCue, _) = resolveAction SimEventKind.CorpseDiscovered
        let (okCheckIn, checkInCue, _) = resolveAction SimEventKind.CheckInMissed
        Assert.True(okCorpse)
        Assert.True(okCheckIn)
        Assert.False(String.IsNullOrWhiteSpace(corpseCue))
        Assert.False(String.IsNullOrWhiteSpace(checkInCue))
        Assert.NotEqual<string>(corpseCue, checkInCue)

        for key in covertKeys @ [ corpseCue; checkInCue ] do
            let pcmBytes = buildPcmMethod.Invoke(null, [| box key |]) :?> byte[]
            Assert.True(pcmBytes.Length >= 4000 && pcmBytes.Length % 2 = 0, $"Expected non-empty PCM16 buffer for {key}")
            let mutable peak = 0
            for i in 0 .. 2 .. pcmBytes.Length - 2 do
                let sample = abs (int (BitConverter.ToInt16(pcmBytes, i)))
                if sample > peak then peak <- sample
            Assert.True(peak > 1000, $"Expected audible non-silent PCM16 peak for {key}, got {peak}")
    )

[<Fact>]
let ``ActorPresenter_and_TacticalHud_suppress_silent_tracers_and_format_armour_investigating_and_checkin_status`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
        let scriptsDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts")
        let scenesDir = Path.Combine(repoRoot, "src", "StayBehind", "Scenes")

        for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.AllDirectories) do
            let lines = File.ReadAllLines(fsFile).Length
            Assert.True(lines < 750, $"{Path.GetFileName(fsFile)} has {lines} lines (>= 750)")

        for csFile in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories) do
            let lines = File.ReadAllLines(csFile).Length
            Assert.True(lines < 750, $"{Path.GetFileName(csFile)} has {lines} lines (>= 750)")
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(csFile))

        let checkedScenes =
            [ Path.Combine(scenesDir, "Maps", "RaidHost.tscn")
              Path.Combine(scenesDir, "Maps", "FarmsteadSlice1.tscn")
              Path.Combine(scenesDir, "Maps", "RoadsideRelay.tscn")
              Path.Combine(scenesDir, "Ui", "TacticalHud.tscn")
              Path.Combine(scenesDir, "Ui", "HideoutScreen.tscn")
              Path.Combine(scenesDir, "Actors", "BergenStashActor.tscn") ]
        for tscnFile in checkedScenes do
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(tscnFile))

        let actorPresenterMainText = File.ReadAllText(Path.Combine(scriptsDir, "Presentation", "ActorPresenter.cs"))
        Assert.Contains("ShouldSpawnShotTracer", actorPresenterMainText)

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let lootType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        let shouldSpawnTracer = actorType.GetMethod("ShouldSpawnShotTracer", publicStatic)
        let formatPatrolSuffix = actorType.GetMethod("FormatPatrolStatusSuffix", publicStatic)
        let formatPatrolNodeSuffix = actorType.GetMethod("FormatPatrolNodeStatusSuffix", publicStatic)
        let shouldDisplayLoot = lootType.GetMethod("ShouldDisplayLootNode", publicStatic)
        let formatLootLabel = lootType.GetMethod("FormatLootNodeLabelText", publicStatic)
        let formatHudPatrol = hudType.GetMethod("FormatPatrolStatusText", publicStatic)
        let formatHudQrf = hudType.GetMethod("FormatQrfStatusText", publicStatic)

        Assert.NotNull(shouldSpawnTracer)
        Assert.NotNull(formatPatrolSuffix)
        Assert.NotNull(formatPatrolNodeSuffix)
        Assert.NotNull(shouldDisplayLoot)
        Assert.NotNull(formatLootLabel)
        Assert.NotNull(formatHudPatrol)
        Assert.NotNull(formatHudQrf)

        // 1. Tracer gating across all four AcousticTier values
        Assert.True(shouldSpawnTracer.Invoke(null, [| box AcousticTier.LoudUnsuppressed |]) :?> bool)
        Assert.True(shouldSpawnTracer.Invoke(null, [| box AcousticTier.SuppressedSupersonic |]) :?> bool)
        Assert.False(shouldSpawnTracer.Invoke(null, [| box AcousticTier.SubsonicSilent |]) :?> bool)
        Assert.False(shouldSpawnTracer.Invoke(null, [| box AcousticTier.MeleeSilent |]) :?> bool)

        // 2. Patrol [ARMOUR], [INVESTIGATING], and downed-corpse check-in countdown tags
        let snap0 = makeCovertSnapshot ()
        let pTemplate = snap0.Patrol.[0]
        let pArmoured = { pTemplate with Id = "patrol-1"; Hp = 60; Posture = PatrolPostureKind.Patrolling; IsArmoured = true; Awareness = 0.0f }
        let pInvestigating = { pTemplate with Id = "patrol-2"; Hp = 60; Posture = PatrolPostureKind.Investigating; IsArmoured = true; Awareness = 0.65f }
        let pDowned = { pTemplate with Id = "patrol-3"; Hp = 0; Posture = PatrolPostureKind.Patrolling; IsArmoured = false }

        let armouredSuffix = formatPatrolSuffix.Invoke(null, [| box pArmoured |]) :?> string
        let invSuffix = formatPatrolSuffix.Invoke(null, [| box pInvestigating |]) :?> string
        Assert.Contains("[ARMOUR]", armouredSuffix)
        Assert.Contains("[INVESTIGATING]", invSuffix)
        Assert.Contains("[ARMOUR]", invSuffix)

        let undiscCorpse : LootNodeSnapshotDto =
            { Id = "corpse-patrol-3"
              Kind = LootNodeKind.Corpse
              Position = Vec3.zero
              Label = "Corpse (patrol-3)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 18.2f }

        Assert.True(shouldDisplayLoot.Invoke(null, [| box undiscCorpse |]) :?> bool)
        let corpseLabel = formatLootLabel.Invoke(null, [| box undiscCorpse; box snap0 |]) :?> string
        Assert.Contains("UNDISCOVERED", corpseLabel)
        Assert.Contains("CHK 19s", corpseLabel)

        let stealthSnap =
            SimulationSnapshotDto(
                snap0.ElapsedSeconds,
                snap0.Soldiers,
                [| pArmoured; pInvestigating; pDowned |],
                false,
                MissionOutcomeKind.InProgress,
                snap0.PatrolRetreatExit,
                snap0.HasBergenCache,
                snap0.BergenCachePosition,
                snap0.FirstAidKits,
                snap0.ExtractedSoldierIds,
                snap0.LostSoldierIds,
                snap0.Drone,
                WeatherCondition.Clear,
                28.0f,
                SquadRoe.WeaponsTight,
                PatrolGoalKind.Bivouac,
                false,
                Vec3.zero,
                PatrolFallbackState.NotTriggered,
                false,
                [| undiscCorpse |],
                Array.empty,
                true,
                false,
                Array.empty,
                true,
                false,
                0.0f,
                false,
                false,
                false,
                snap0.MapBounds,
                false,
                snap0.BaseEntranceZone,
                false,
                false,
                BaseExposureSummary.Empty,
                QrfPhaseKind.Dormant,
                0,
                false,
                Array.empty,
                true,
                5.4f)

        let downedNodeSuffix = formatPatrolNodeSuffix.Invoke(null, [| box stealthSnap; box pDowned |]) :?> string
        Assert.Contains("CHK 19s", downedNodeSuffix)

        // 3. TacticalHud patrol/QRF status readouts
        let hudPatrolText = formatHudPatrol.Invoke(null, [| box stealthSnap |]) :?> string
        Assert.Contains("INVESTIGATING", hudPatrolText)
        Assert.Contains("ARMOUR", hudPatrolText)
        Assert.Contains("CHK 19s", hudPatrolText)

        let hudQrfText = formatHudQrf.Invoke(null, [| box stealthSnap |]) :?> string
        Assert.Contains("RADIO CONFIRM", hudQrfText)
        Assert.Contains("6s", hudQrfText)
    )
