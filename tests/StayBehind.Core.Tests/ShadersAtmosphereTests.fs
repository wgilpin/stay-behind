module StayBehind.Core.Tests.ShadersAtmosphereTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

[<Fact>]
let ``StayBehind_Core_preserves_ADR_0001_Godot_free_boundary_in_Phase_07`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let fsprojText = File.ReadAllText(Path.Combine(coreDir, "StayBehind.Core.fsproj"))

    Assert.DoesNotContain("GodotSharp", fsprojText, StringComparison.OrdinalIgnoreCase)
    Assert.DoesNotContain("Godot", fsprojText, StringComparison.OrdinalIgnoreCase)

    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let source = File.ReadAllText(fsFile)
        Assert.DoesNotContain("open Godot", source, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("GodotSharp", source, StringComparison.OrdinalIgnoreCase)

    let coreAssembly = typeof<SimulationState>.Assembly
    let referencedNames =
        coreAssembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)

    Assert.DoesNotContain(referencedNames, fun name -> not (isNull name) && name.Contains("Godot", StringComparison.OrdinalIgnoreCase))

[<Fact>]
let ``FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let shadersDir = Path.Combine(repoRoot, "src", "StayBehind", "Shaders")
    let shaderPath = Path.Combine(shadersDir, "fog_of_war.gdshader")
    let materialPath = Path.Combine(shadersDir, "mat_fog_of_war.tres")
    let rendererPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "FogOfWarRenderer.cs")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")

    // 1. AC-2: Spatial fog-of-war shader & ShaderMaterial on disk with world-XZ + dimming uniforms
    Assert.True(File.Exists(shaderPath), $"Expected spatial fog shader at {shaderPath}")
    let shaderText = File.ReadAllText(shaderPath)
    Assert.Contains("shader_type spatial;", shaderText)
    Assert.Contains("blend_mix", shaderText)
    Assert.Contains("unshaded", shaderText)
    Assert.Contains("depth_draw_never", shaderText)
    Assert.Contains("uniform sampler2D fog_texture", shaderText)
    Assert.Contains("uniform vec2 map_min", shaderText)
    Assert.Contains("uniform vec2 map_size", shaderText)
    Assert.Contains("uniform float unexplored_darkness", shaderText)
    Assert.Contains("uniform float explored_darkness", shaderText)
    Assert.Contains("MODEL_MATRIX", shaderText)

    Assert.True(File.Exists(materialPath), $"Expected ShaderMaterial .tres at {materialPath}")
    let materialText = File.ReadAllText(materialPath)
    Assert.Contains("""[gd_resource type="ShaderMaterial" """, materialText)
    Assert.Contains("res://Shaders/fog_of_war.gdshader", materialText)

    // 2. AC-3: FogOfWarRenderer.cs maintains 2D Image/ImageTexture, persistent explored memory,
    // soldier EffectiveSightRange + Drone ReconRadius, Jolt obstacle LOS, MaterialOverlay binding,
    // and preserves patrol IsSpotted visibility & SelectionBody collider toggling.
    Assert.True(File.Exists(rendererPath), $"Expected FogOfWarRenderer.cs at {rendererPath}")
    let rendererText = File.ReadAllText(rendererPath)
    Assert.Contains("ImageTexture", rendererText)
    Assert.Contains("EffectiveSightRange", rendererText)
    Assert.Contains("ReconRadius", rendererText)
    Assert.Contains("DroneFlightMode.Grounded", rendererText)
    Assert.Contains("PhysicsRayQueryParameters3D", rendererText)
    Assert.Contains("TerrainLayer", rendererText)
    Assert.Contains("ObstacleLayer", rendererText)
    Assert.Contains("MaterialOverlay", rendererText)
    Assert.Contains("SetShaderParameter", rendererText)
    Assert.Contains("member.IsSpotted", rendererText)
    Assert.Contains("SelectionBody/CollisionShape3D", rendererText)
    Assert.Contains("GetVisibilityAt", rendererText)
    Assert.Contains("GetExploredAt", rendererText)

    // 3. AC-3: FarmsteadSlice1.tscn wires mat_fog_of_war.tres on FogOfWarRenderer with zero BoxMesh regressions
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)
    Assert.Contains("res://Shaders/mat_fog_of_war.tres", tscnText)
    Assert.Contains("""[node name="FogOfWarRenderer" """, tscnText)
    Assert.Contains("""[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"]""", tscnText)

[<Fact>]
let ``FarmsteadSlice1_and_WeatherAtmosphereController_wire_Clear_Rain_Fog_and_Snow_environment_and_GPUParticles3D`` () =
    let repoRoot = findRepoRoot ()
    let controllerPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "WeatherAtmosphereController.cs")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")

    // 1. AC-1 & AC-2: WeatherAtmosphereController.cs exists and handles SnapshotChanged, camera XZ tracking,
    // WorldEnvironment duplication/fog/ambient, DirectionalLight3D, and all four WeatherCondition states.
    Assert.True(File.Exists(controllerPath), $"Expected WeatherAtmosphereController.cs at {controllerPath}")
    let controllerText = File.ReadAllText(controllerPath)
    Assert.Contains("SimulationHost", controllerText)
    Assert.Contains("SnapshotChanged", controllerText)
    Assert.Contains("CurrentSnapshot.Weather", controllerText)
    Assert.Contains("IsometricCameraRig", controllerText)
    Assert.Contains("GlobalPosition", controllerText)
    Assert.Contains("WorldEnvironment", controllerText)
    Assert.Contains("DirectionalLight3D", controllerText)
    Assert.Contains("GPUParticles3D", controllerText)
    Assert.Contains("WeatherCondition.Clear", controllerText)
    Assert.Contains("WeatherCondition.Rain", controllerText)
    Assert.Contains("WeatherCondition.Fog", controllerText)
    Assert.Contains("WeatherCondition.Snow", controllerText)
    Assert.Contains("Duplicate(", controllerText)
    Assert.Contains("FogEnabled", controllerText)
    Assert.Contains("FogDensity", controllerText)
    Assert.Contains("AmbientLightEnergy", controllerText)
    Assert.Contains("LightEnergy", controllerText)
    Assert.Contains("Emitting", controllerText)

    // 2. AC-1 & AC-2: FarmsteadSlice1.tscn wires WeatherAtmosphere + RainParticles/FogParticles/SnowParticles
    // outside NavigationRegion3D, with zero BoxMesh, zero collision shapes, and intact baseline Environment/Light/NavMesh.
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)
    Assert.Contains("res://Scripts/Presentation/WeatherAtmosphereController.cs", tscnText)

    let weatherNodeRx = Regex("""\[node name="WeatherAtmosphere" type="Node3D" parent="\."\]([\s\S]*?)(?=\n\[node |\z)""")
    let weatherMatch = weatherNodeRx.Match(tscnText)
    Assert.True(weatherMatch.Success, "WeatherAtmosphere Node3D must exist directly under root (outside NavigationRegion3D)")
    Assert.DoesNotContain("""parent="NavigationRegion3D/WeatherAtmosphere""", tscnText)
    Assert.DoesNotContain("""CollisionShape3D" parent="WeatherAtmosphere""", tscnText)

    for emitterName in [ "RainParticles"; "FogParticles"; "SnowParticles" ] do
        let emitterRx = Regex($"""\[node name="{emitterName}" type="GPUParticles3D" parent="WeatherAtmosphere"\]([\s\S]*?)(?=\n\[node |\z)""")
        let emitterMatch = emitterRx.Match(tscnText)
        Assert.True(emitterMatch.Success, $"Expected GPUParticles3D node {emitterName} under WeatherAtmosphere")
        let emitterBlock = emitterMatch.Value
        Assert.Contains("emitting = false", emitterBlock)
        Assert.Contains("visibility_aabb = AABB(", emitterBlock)

        let procMatch = Regex("""process_material = SubResource\("([^"]+)"\)""").Match(emitterBlock)
        Assert.True(procMatch.Success, $"{emitterName} must assign process_material SubResource")
        let procId = procMatch.Groups.[1].Value
        Assert.Contains($"""[sub_resource type="ParticleProcessMaterial" id="{procId}"]""", tscnText)

        let drawMatch = Regex("""draw_pass_1 = SubResource\("([^"]+)"\)""").Match(emitterBlock)
        Assert.True(drawMatch.Success, $"{emitterName} must assign draw_pass_1 SubResource")
        let drawId = drawMatch.Groups.[1].Value
        let isValidDrawMesh =
            tscnText.Contains($"""[sub_resource type="QuadMesh" id="{drawId}"]""") ||
            tscnText.Contains($"""[sub_resource type="RibbonTrailMesh" id="{drawId}"]""")
        Assert.True(isValidDrawMesh, $"{emitterName} draw_pass_1 ({drawId}) must be QuadMesh or RibbonTrailMesh (never BoxMesh)")

    let envMatch = Regex("""\[sub_resource type="Environment" id="Environment_uk"\]([\s\S]*?)(?=\n\[)""").Match(tscnText)
    Assert.True(envMatch.Success, "Environment_uk sub_resource missing")
    Assert.Contains("tonemap_mode =", envMatch.Value)
    Assert.Contains("ssao_enabled = true", envMatch.Value)

    let dirLightMatch = Regex("""\[node name="DirectionalLight3D" type="DirectionalLight3D" parent="\."\]([\s\S]*?)(?=\n\[node )""").Match(tscnText)
    Assert.True(dirLightMatch.Success, "DirectionalLight3D node missing")
    Assert.Contains("shadow_enabled = true", dirLightMatch.Value)
    Assert.Contains("light_color =", dirLightMatch.Value)
    Assert.Contains("light_energy =", dirLightMatch.Value)
    Assert.Contains("""[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"]""", tscnText)

[<Fact>]
let ``TacticalHud_and_DroneFeedPresenter_wire_SubViewport_feed_and_range_battery_weather_static_shader`` () =
    let repoRoot = findRepoRoot ()
    let shadersDir = Path.Combine(repoRoot, "src", "StayBehind", "Shaders")
    let shaderPath = Path.Combine(shadersDir, "drone_static.gdshader")
    let materialPath = Path.Combine(shadersDir, "mat_drone_static.tres")
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "DroneFeedPresenter.cs")
    let hudTscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn")

    // 1. AC-1: CanvasItem static shader & ShaderMaterial on disk with static/range/battery/weather uniforms
    Assert.True(File.Exists(shaderPath), $"Expected canvas_item static shader at {shaderPath}")
    let shaderText = File.ReadAllText(shaderPath)
    Assert.Contains("shader_type canvas_item;", shaderText)
    Assert.Contains("uniform float static_intensity", shaderText)
    Assert.Contains("uniform float scanline_strength", shaderText)
    Assert.Contains("uniform float noise_strength", shaderText)
    Assert.Contains("uniform float range_ratio", shaderText)
    Assert.Contains("uniform float battery_level", shaderText)
    Assert.Contains("uniform float weather_degradation", shaderText)

    Assert.True(File.Exists(materialPath), $"Expected ShaderMaterial .tres at {materialPath}")
    let materialText = File.ReadAllText(materialPath)
    Assert.Contains("""[gd_resource type="ShaderMaterial" """, materialText)
    Assert.Contains("res://Shaders/drone_static.gdshader", materialText)

    // 2. AC-2: TacticalHud.tscn defines non-overlapping DroneFeedPanel (1280x720 right-middle band),
    // SubViewportContainer(stretch=true) -> SubViewport -> Camera3D + ColorRect bound to mat_drone_static.tres,
    // and mouse_filter = 2 on every Control node.
    let hudText = File.ReadAllText(hudTscnPath)
    Assert.Contains("res://Shaders/mat_drone_static.tres", hudText)
    Assert.Contains("res://Scripts/Presentation/DroneFeedPresenter.cs", hudText)

    let feedPanelRx = Regex("""\[node name="DroneFeedPanel" type="PanelContainer" parent="\."\]([\s\S]*?)(?=\n\[node |\z)""")
    let feedPanelMatch = feedPanelRx.Match(hudText)
    Assert.True(feedPanelMatch.Success, "Expected DroneFeedPanel PanelContainer directly under TacticalHud")
    let feedBlock = feedPanelMatch.Value
    Assert.Contains("anchor_left = 1.0", feedBlock)
    Assert.Contains("anchor_right = 1.0", feedBlock)

    let parseFloatProp (propName: string) (block: string) =
        let m = Regex($"""{propName} = (-?\d+(?:\.\d+)?)""").Match(block)
        Assert.True(m.Success, $"Expected numeric property {propName} in DroneFeedPanel")
        float m.Groups.[1].Value

    let offsetLeft = parseFloatProp "offset_left" feedBlock
    let offsetRight = parseFloatProp "offset_right" feedBlock
    let offsetTop = parseFloatProp "offset_top" feedBlock
    let offsetBottom = parseFloatProp "offset_bottom" feedBlock

    let feedLeft = 1280.0 + offsetLeft
    let feedRight = 1280.0 + offsetRight
    Assert.True(offsetTop >= 196.0, $"DroneFeedPanel offset_top ({offsetTop}) must clear TopRight (190)")
    Assert.True(offsetBottom <= 656.0, $"DroneFeedPanel offset_bottom ({offsetBottom}) must clear BottomRight (664)")
    Assert.True(feedLeft > 380.0 && feedRight <= 1260.0 && feedLeft < feedRight, $"DroneFeedPanel X [{feedLeft}, {feedRight}] must sit in right band")

    let subViewportContainerRx = Regex("""\[node name="DroneSubViewportContainer" type="SubViewportContainer" [^\]]+\]([\s\S]*?)(?=\n\[node |\z)""")
    let svcMatch = subViewportContainerRx.Match(hudText)
    Assert.True(svcMatch.Success, "Expected DroneSubViewportContainer under DroneFeedPanel")
    Assert.Contains("stretch = true", svcMatch.Value)

    Assert.True(
        Regex.IsMatch(hudText, """\[node name="DroneSubViewport" type="SubViewport" parent="DroneFeedPanel/[^"]*DroneSubViewportContainer"\]"""),
        "Expected DroneSubViewport child under DroneSubViewportContainer")
    Assert.True(
        Regex.IsMatch(hudText, """\[node name="DroneCamera3D" type="Camera3D" parent="DroneFeedPanel/[^"]*DroneSubViewport"\]"""),
        "Expected DroneCamera3D child under DroneSubViewport")
    Assert.True(
        Regex.IsMatch(hudText, """\[node name="StaticOverlay" type="ColorRect" parent="DroneFeedPanel/[^"]+"\]"""),
        "Expected StaticOverlay ColorRect under DroneFeedPanel feed frame")

    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    for m in nodeBlockRx.Matches(hudText) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) then
            if nodeType = "Button" then
                Assert.True(body.Contains("mouse_filter = 0"), $"Button node {nodeName} in TacticalHud.tscn must set mouse_filter = 0 (Stop)")
                Assert.True(body.Contains("focus_mode = 0"), $"Button node {nodeName} in TacticalHud.tscn must set focus_mode = 0 (None) so Spacebar still toggles pause")
            else
                Assert.True(body.Contains("mouse_filter = 2"), $"Control node {nodeName} ({nodeType}) in TacticalHud.tscn must set mouse_filter = 2")

    // 3. AC-3: DroneFeedPresenter.cs binds World3D, sets DroneCamera3D.Current = true, toggles SubViewport.UpdateMode,
    // tracks DroneAltitude, duplicates ShaderMaterial, and exposes static computation + read-only properties.
    Assert.True(File.Exists(presenterPath), $"Expected DroneFeedPresenter.cs at {presenterPath}")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("SimulationHost", presenterText)
    Assert.Contains("SnapshotChanged", presenterText)
    Assert.Contains("FindWorld3D()", presenterText)
    Assert.Contains("Current = true", presenterText)
    Assert.Contains("UpdateMode.WhenVisible", presenterText)
    Assert.Contains("UpdateMode.Disabled", presenterText)
    Assert.Contains("DroneAltitude", presenterText)
    Assert.Contains("Duplicate()", presenterText)
    Assert.Contains("SetShaderParameter", presenterText)
    Assert.Contains("DroneFlightMode.Piloted", presenterText)
    Assert.Contains("DroneFlightMode.HoverLocked", presenterText)
    Assert.Contains("WeatherCondition.Snow", presenterText)
    Assert.Contains("CurrentStaticIntensity", presenterText)
    Assert.Contains("RangeRatio", presenterText)
    Assert.Contains("BatteryLevel", presenterText)
    Assert.Contains("WeatherFactor", presenterText)
    Assert.Contains("ComputeStaticIntensity", presenterText)

[<Fact>]
let ``FogOfWarRenderer_bakes_static_occlusion_once_and_updates_fog_texture_in_Process_without_per_cell_IntersectRay`` () =
    let repoRoot = findRepoRoot ()
    let rendererPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "FogOfWarRenderer.cs")
    let rendererText = File.ReadAllText(rendererPath)

    // 1. Apply() defers fog texture recomputation to _Process (with lazy flush on GetVisibilityAt/GetExploredAt)
    // rather than running expensive work inside _PhysicsProcess or EnqueueCommand.
    Assert.Contains("public override void _Process(", rendererText)
    let applyMatch = Regex("""public void Apply\([\s\S]*?\n    \}""").Match(rendererText)
    Assert.True(applyMatch.Success, "Expected Apply method on FogOfWarRenderer")
    Assert.DoesNotContain("UpdateFogTexture(", applyMatch.Value)

    // 2. Static occlusion baking reads HeightMapShape3D and probes only static obstacle/cover cells once,
    // while UpdateFogTexture performs pure-C# grid LOS without Jolt IntersectRay marshaling.
    Assert.Contains("HeightMapShape3D", rendererText)
    Assert.Contains("EnsureStaticOcclusionBaked", rendererText)
    Assert.Contains("HasGridLos(", rendererText)
    Assert.DoesNotContain("HasRayLos(", rendererText)

    let updateMatch = Regex("""private void UpdateFogTexture\([\s\S]*?\n    \}""").Match(rendererText)
    Assert.True(updateMatch.Success, "Expected UpdateFogTexture method on FogOfWarRenderer")
    Assert.DoesNotContain("IntersectRay", updateMatch.Value)
    Assert.DoesNotContain("PhysicsRayQueryParameters3D", updateMatch.Value)
    Assert.DoesNotContain("SampleTerrainHeight", updateMatch.Value)

    // 3. drone_static.gdshader samples SubViewport feed_texture directly without full-window hint_screen_texture or mipmap pyramid copies.
    let droneShaderPath = Path.Combine(repoRoot, "src", "StayBehind", "Shaders", "drone_static.gdshader")
    let droneShaderText = File.ReadAllText(droneShaderPath)
    Assert.Contains("uniform sampler2D feed_texture", droneShaderText)
    Assert.DoesNotContain("hint_screen_texture", droneShaderText)
    Assert.DoesNotContain("filter_linear_mipmap", droneShaderText)

let private loadStayBehindAssembly (binDir: string) =
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let loadCtx = AssemblyLoadContext("StayBehindWeatherClearingTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    loadCtx, loadCtx.LoadFromAssemblyPath(stayBehindDll)

[<Fact>]
let ``WeatherAtmosphereController_computes_living_soldier_clearing_radii_and_updates_weather_shader_uniforms`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let loadCtx, asm = loadStayBehindAssembly binDir

    try
        let ctrlType = asm.GetType("StayBehind.Presentation.WeatherAtmosphereController", throwOnError = true)
        let extractMethod =
            ctrlType.GetMethod(
                "ExtractLivingSoldierClearingPositions",
                BindingFlags.Public ||| BindingFlags.Static)
        Assert.True(
            not (isNull extractMethod),
            "Expected WeatherAtmosphereController.ExtractLivingSoldierClearingPositions for AC-1")

        let resolveRadiiMethod =
            ctrlType.GetMethod(
                "ResolveClearingRadii",
                BindingFlags.Public ||| BindingFlags.Static)
        Assert.True(
            not (isNull resolveRadiiMethod),
            "Expected WeatherAtmosphereController.ResolveClearingRadii for AC-1")

        let baseRaid = Interop.BeginRaid(Interop.CreateNewOperation())
        let pos1 = Vec3.create -4.0f 0.1f -12.0f
        let pos2 = Vec3.create 2.5f 0.2f -8.5f
        let deadPos = Vec3.create 9.0f 0.0f -4.0f
        let pos4 = Vec3.create -1.0f 0.15f 5.0f

        let soldiers =
            baseRaid.Soldiers
            |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 100; Position = pos1 }))
            |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 45; Position = pos2 }))
            |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0; Position = deadPos }))
            |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 80; Position = pos4 }))

        let snapshot = Interop.ToSnapshot { baseRaid with Soldiers = soldiers }
        let extracted = extractMethod.Invoke(null, [| box snapshot; box 4 |]) :?> Vec3[]

        Assert.Equal(3, extracted.Length)
        Assert.Contains(extracted, fun p -> Vec3.distance p pos1 < 0.01f)
        Assert.Contains(extracted, fun p -> Vec3.distance p pos2 < 0.01f)
        Assert.Contains(extracted, fun p -> Vec3.distance p pos4 < 0.01f)
        Assert.DoesNotContain(extracted, fun p -> Vec3.distance p deadPos < 0.01f)

        let capped = extractMethod.Invoke(null, [| box snapshot; box 2 |]) :?> Vec3[]
        Assert.Equal(2, capped.Length)

        let emptyExtracted = extractMethod.Invoke(null, [| null; box 4 |]) :?> Vec3[]
        Assert.Empty(emptyExtracted)

        let radiiArgs: obj[] = [| box 2.6f; box 5.4f; null; null |]
        resolveRadiiMethod.Invoke(null, radiiArgs) |> ignore
        let innerR = radiiArgs.[2] :?> float32
        let outerR = radiiArgs.[3] :?> float32
        Assert.True(innerR > 0.0f && outerR > innerR, $"Expected 0 < inner ({innerR}) < outer ({outerR})")

        let invalidRadiiArgs: obj[] = [| box 3.0f; box 1.5f; null; null |]
        resolveRadiiMethod.Invoke(null, invalidRadiiArgs) |> ignore
        let clampedInner = invalidRadiiArgs.[2] :?> float32
        let clampedOuter = invalidRadiiArgs.[3] :?> float32
        Assert.True(clampedOuter > clampedInner, $"Expected clamped outer ({clampedOuter}) > inner ({clampedInner})")

        let resolveOverlayAlphaMethod =
            ctrlType.GetMethod(
                "ResolveAtmosphereFogOverlayAlpha",
                BindingFlags.Public ||| BindingFlags.Static)
        Assert.True(
            not (isNull resolveOverlayAlphaMethod),
            "Expected WeatherAtmosphereController.ResolveAtmosphereFogOverlayAlpha for AC-2")

        let clearOverlay = resolveOverlayAlphaMethod.Invoke(null, [| box WeatherCondition.Clear |]) :?> float32
        let rainOverlay = resolveOverlayAlphaMethod.Invoke(null, [| box WeatherCondition.Rain |]) :?> float32
        let fogOverlay = resolveOverlayAlphaMethod.Invoke(null, [| box WeatherCondition.Fog |]) :?> float32
        let snowOverlay = resolveOverlayAlphaMethod.Invoke(null, [| box WeatherCondition.Snow |]) :?> float32
        Assert.Equal(0.0f, clearOverlay)
        Assert.True(fogOverlay > rainOverlay && rainOverlay > snowOverlay && snowOverlay > 0.0f)

        let controllerText =
            File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "WeatherAtmosphereController.cs"))
        Assert.Contains("player_count", controllerText)
        Assert.Contains("player_positions", controllerText)
        Assert.Contains("clear_inner_radius", controllerText)
        Assert.Contains("clear_outer_radius", controllerText)
        Assert.Contains("weather_fog_overlay.gdshader", controllerText)
        Assert.Contains("SetShaderParameter", controllerText)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Weather_particle_shader_and_both_map_scenes_wire_player_radius_clearing_for_Rain_Fog_and_Snow`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let shaderPath = Path.Combine(gameDir, "Shaders", "weather_particle.gdshader")
    let fogOverlayShaderPath = Path.Combine(gameDir, "Shaders", "weather_fog_overlay.gdshader")

    Assert.True(File.Exists(shaderPath), $"Expected weather_particle.gdshader at {shaderPath}")
    let shaderText = File.ReadAllText(shaderPath)
    Assert.Contains("shader_type spatial;", shaderText)
    Assert.Contains("uniform int player_count", shaderText)
    Assert.Contains("uniform vec3 player_positions[4]", shaderText)
    Assert.Contains("uniform float clear_inner_radius", shaderText)
    Assert.Contains("uniform float clear_outer_radius", shaderText)
    Assert.Contains("uniform float cleared_min_alpha", shaderText)
    Assert.Contains("uniform bool billboard_enabled", shaderText)
    Assert.Contains("uniform bool has_albedo_texture", shaderText)
    Assert.Contains("MODELVIEW_MATRIX", shaderText)
    Assert.Contains("INV_VIEW_MATRIX", shaderText)
    Assert.Contains("COLOR", shaderText)
    Assert.Contains("smoothstep(", shaderText)

    Assert.True(File.Exists(fogOverlayShaderPath), $"Expected weather_fog_overlay.gdshader at {fogOverlayShaderPath}")
    let fogOverlayText = File.ReadAllText(fogOverlayShaderPath)
    Assert.Contains("shader_type spatial;", fogOverlayText)
    Assert.Contains("hint_depth_texture", fogOverlayText)
    Assert.Contains("INV_PROJECTION_MATRIX", fogOverlayText)
    Assert.Contains("INV_VIEW_MATRIX", fogOverlayText)
    Assert.Contains("uniform vec3 player_positions[4]", fogOverlayText)
    Assert.Contains("smoothstep(", fogOverlayText)

    let sceneExpectations =
        [ "FarmsteadSlice1.tscn", "NavigationMesh_farmstead"
          "RoadsideRelay.tscn", "NavigationMesh_roadside_relay" ]

    for sceneName, navMeshId in sceneExpectations do
        let tscnPath = Path.Combine(gameDir, "Scenes", "Maps", sceneName)
        let tscnText = File.ReadAllText(tscnPath)

        Assert.DoesNotContain("BoxMesh", tscnText)
        Assert.Contains("res://Shaders/weather_particle.gdshader", tscnText)
        Assert.DoesNotContain("""parent="NavigationRegion3D/WeatherAtmosphere""", tscnText)
        Assert.DoesNotContain("""CollisionShape3D" parent="WeatherAtmosphere""", tscnText)
        Assert.Contains($"""[sub_resource type="NavigationMesh" id="{navMeshId}"]""", tscnText)
        Assert.Contains("""[sub_resource type="Environment" id="Environment_uk"]""", tscnText)
        Assert.Contains("""[node name="DirectionalLight3D" type="DirectionalLight3D" parent="."]""", tscnText)

        for emitterName, expectedMatId, expectBillboard, expectTexture in
            [ "RainParticles", "ShaderMaterial_rain", false, false
              "FogParticles", "ShaderMaterial_fog", true, true
              "SnowParticles", "ShaderMaterial_snow", true, true ] do
            let emitterRx = Regex($"""\[node name="{emitterName}" type="GPUParticles3D" parent="WeatherAtmosphere"\]([\s\S]*?)(?=\n\[node |\z)""")
            let emitterMatch = emitterRx.Match(tscnText)
            Assert.True(emitterMatch.Success, $"Expected {emitterName} in {sceneName}")
            let drawMatch = Regex("""draw_pass_1 = SubResource\("([^"]+)"\)""").Match(emitterMatch.Value)
            Assert.True(drawMatch.Success, $"Expected draw_pass_1 on {emitterName} in {sceneName}")
            let drawId = drawMatch.Groups.[1].Value

            let quadRx = Regex($"""\[sub_resource type="QuadMesh" id="{drawId}"\]([\s\S]*?)(?=\n\[)""")
            let quadMatch = quadRx.Match(tscnText)
            Assert.True(quadMatch.Success, $"Expected QuadMesh {drawId} in {sceneName}")
            Assert.Contains($"""material = SubResource("{expectedMatId}")""", quadMatch.Value)

            let matRx = Regex($"""\[sub_resource type="ShaderMaterial" id="{expectedMatId}"\]([\s\S]*?)(?=\n\[)""")
            let matMatch = matRx.Match(tscnText)
            Assert.True(matMatch.Success, $"Expected ShaderMaterial {expectedMatId} in {sceneName}")
            Assert.Contains("shader = ExtResource(", matMatch.Value)
            Assert.Contains($"""shader_parameter/billboard_enabled = {if expectBillboard then "true" else "false"}""", matMatch.Value)
            Assert.Contains($"""shader_parameter/has_albedo_texture = {if expectTexture then "true" else "false"}""", matMatch.Value)

    // AC-3: FogOfWarRenderer, SpatialSensorService, and StayBehind.Core remain untouched by weather clearing
    let fogRendererText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "FogOfWarRenderer.cs"))
    let sensorText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))
    Assert.DoesNotContain("clear_inner_radius", fogRendererText)
    Assert.DoesNotContain("clear_inner_radius", sensorText)
    for fsFile in Directory.GetFiles(Path.Combine(repoRoot, "src", "StayBehind.Core"), "*.fs") do
        let src = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", src, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("weather_particle", src, StringComparison.OrdinalIgnoreCase)
