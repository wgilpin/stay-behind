module StayBehind.Core.Tests.CorpseDownedVisualTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private findStayBehindAssemblyPath () : string =
    let root = findRepoRoot ()
    let candidates =
        [ Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug", "StayBehind.dll")
          Path.Combine(root, "src", "StayBehind", "bin", "Debug", "net9.0", "StayBehind.dll") ]

    match candidates |> List.tryFind File.Exists with
    | Some p -> p
    | None -> failwithf "StayBehind.dll not found in expected build output folders: %A" candidates

type private StayBehindAssemblyContext(assemblyDir: string) =
    inherit AssemblyLoadContext(isCollectible = true)

    override _.Load(assemblyName: AssemblyName) : Assembly =
        if String.Equals(assemblyName.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(assemblyDir, $"{assemblyName.Name}.dll")
            if File.Exists(candidate) && assemblyName.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase) then
                base.LoadFromAssemblyPath(candidate)
            else
                null

let private withStayBehindAssembly (action: Assembly -> 'T) : 'T =
    let dllPath = findStayBehindAssemblyPath ()
    let ctx = StayBehindAssemblyContext(Path.GetDirectoryName(dllPath))
    try
        let asm = ctx.LoadFromAssemblyPath(dllPath)
        action asm
    finally
        ctx.Unload()

let private readFloatMember (instance: obj) (memberName: string) : float32 =
    let t = instance.GetType()
    match t.GetField(memberName, BindingFlags.Public ||| BindingFlags.Instance) with
    | f when not (isNull f) -> unbox<float32> (f.GetValue(instance))
    | _ ->
        let p = t.GetProperty(memberName, BindingFlags.Public ||| BindingFlags.Instance)
        if isNull p then
            failwithf "Missing member %s on %s" memberName t.FullName
        unbox<float32> (p.GetValue(instance))

[<Fact>]
let ``ISS_29_LootInteractablePresenter_omits_CylinderMesh_marker_for_Corpse_while_preserving_InteractBody_and_Label3D`` () =
    let repoRoot = findRepoRoot ()
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "LootInteractablePresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)

    Assert.DoesNotContain("BoxMesh", presenterText)
    Assert.DoesNotContain("_corpseMaterial", presenterText)
    Assert.DoesNotContain("_containerMaterial", presenterText)

    let buildRx = Regex("""private Node3D BuildLootNodeVisual\(LootNodeSnapshotDto dto\)[\s\S]*?\n    \}""")
    let buildMatch = buildRx.Match(presenterText)
    Assert.True(buildMatch.Success, "Expected BuildLootNodeVisual method in LootInteractablePresenter.cs")
    let body = buildMatch.Value
    Assert.Contains("InteractBody", body)
    Assert.Contains("InteractablesCollisionLayer", body)
    Assert.Contains("loot_node_id", body)
    Assert.Contains("InteractShape", body)
    Assert.Contains("ShouldBuildMarkerMesh(dto.Kind)", body)
    Assert.Contains("BuildLootPropVisual(dto)", body)
    Assert.Contains("Label3D", body)

    withStayBehindAssembly (fun asm ->
        let presenterType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        let shouldBuild = presenterType.GetMethod("ShouldBuildMarkerMesh", BindingFlags.Public ||| BindingFlags.Static)
        let shouldDisplay = presenterType.GetMethod("ShouldDisplayLootNode", BindingFlags.Public ||| BindingFlags.Static)
        let formatLabel = presenterType.GetMethod("FormatLootNodeLabelText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldBuild)
        Assert.NotNull(shouldDisplay)
        Assert.NotNull(formatLabel)

        Assert.False(unbox<bool> (shouldBuild.Invoke(null, [| box LootNodeKind.Corpse |])))
        Assert.True(unbox<bool> (shouldBuild.Invoke(null, [| box LootNodeKind.Container |])))
        Assert.True(unbox<bool> (shouldBuild.Invoke(null, [| box LootNodeKind.CommsRelay |])))

        let fullCorpse : LootNodeSnapshotDto =
            { Id = "corpse-patrol-1"
              Kind = LootNodeKind.Corpse
              Position = Vec3.zero
              Label = "Corpse (patrol-1)"
              Contents =
                [| { Kind = SupplyKind.Ammo545
                     WeightClass = SupplyWeightClass.Light
                     Quantity = 15 }
                   { Kind = SupplyKind.Rifle545
                     WeightClass = SupplyWeightClass.Heavy
                     Quantity = 1 } |]
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = true
              CheckInRemainingSeconds = 0.0f }
        let emptyCorpse : LootNodeSnapshotDto =
            { Id = "corpse-patrol-1"
              Kind = LootNodeKind.Corpse
              Position = Vec3.zero
              Label = "Corpse (patrol-1)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = true
              CheckInRemainingSeconds = 0.0f }

        Assert.True(unbox<bool> (shouldDisplay.Invoke(null, [| box fullCorpse |])))
        Assert.False(unbox<bool> (shouldDisplay.Invoke(null, [| box emptyCorpse |])))
        Assert.Equal("Corpse (patrol-1) [2]", unbox<string> (formatLabel.Invoke(null, [| box fullCorpse; null |])))
    )

[<Fact>]
let ``ISS_29_ActorPresenter_colours_downed_patrol_torso_red_and_keeps_living_patrol_normal`` () =
    let repoRoot = findRepoRoot ()
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath) + File.ReadAllText(presenterPath.Replace("ActorPresenter.cs", "ActorPresenter.RigBindingsAndHealthBars.cs"))

    Assert.DoesNotContain("BoxMesh", presenterText)
    Assert.Contains("preparePatrolDownedTorso: true", presenterText)
    Assert.Contains("TryBuildPatrolTorsoSplitMesh", presenterText)
    Assert.Contains("ShouldHighlightPatrolDownedTorso(hp)", presenterText)
    Assert.Contains("SetSurfaceOverrideMaterial(torsoTarget.TorsoSurfaceIndex, _patrolDownedTorsoMaterial)", presenterText)
    Assert.Contains("SetSurfaceOverrideMaterial(torsoTarget.TorsoSurfaceIndex, null)", presenterText)

    withStayBehindAssembly (fun asm ->
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let colorField = actorType.GetField("PatrolDownedTorsoColor", BindingFlags.Public ||| BindingFlags.Static)
        let shouldHighlight = actorType.GetMethod("ShouldHighlightPatrolDownedTorso", BindingFlags.Public ||| BindingFlags.Static)
        let isTorsoBone = actorType.GetMethod("IsPatrolTorsoBoneName", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(colorField)
        Assert.NotNull(shouldHighlight)
        Assert.NotNull(isTorsoBone)

        let torsoColor = colorField.GetValue(null)
        let r = readFloatMember torsoColor "R"
        let g = readFloatMember torsoColor "G"
        let b = readFloatMember torsoColor "B"
        Assert.True(r > 0.65f, $"Expected strong red channel on PatrolDownedTorsoColor, got {r}")
        Assert.True(g < 0.25f, $"Expected low green channel on PatrolDownedTorsoColor, got {g}")
        Assert.True(b < 0.25f, $"Expected low blue channel on PatrolDownedTorsoColor, got {b}")

        Assert.True(unbox<bool> (shouldHighlight.Invoke(null, [| box 0 |])))
        Assert.True(unbox<bool> (shouldHighlight.Invoke(null, [| box -5 |])))
        Assert.False(unbox<bool> (shouldHighlight.Invoke(null, [| box 1 |])))
        Assert.False(unbox<bool> (shouldHighlight.Invoke(null, [| box 100 |])))

        for bone in [ "Spine"; "Chest"; "UpperChest" ] do
            Assert.True(unbox<bool> (isTorsoBone.Invoke(null, [| box bone |])), $"Expected {bone} to be a torso bone")

        for nonTorsoBone in [ "Hips"; "Head"; "LeftUpperArm"; "RightUpperArm"; "LeftUpperLeg"; "RightUpperLeg" ] do
            Assert.False(unbox<bool> (isTorsoBone.Invoke(null, [| box nonTorsoBone |])), $"Expected {nonTorsoBone} not to be a torso bone")
    )
