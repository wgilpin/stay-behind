module StayBehind.Core.Tests.ContainerPropsTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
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
    let root = findRepoRoot ()
    let dllPath = Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug", "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = StayBehindAssemblyContext(Path.GetDirectoryName(dllPath))
    try
        let asm = ctx.LoadFromAssemblyPath(dllPath)
        action asm
    finally
        ctx.Unload()

[<Fact>]
let ``ISS_30_Farmstead_and_RoadsideRelay_containers_match_labels_and_Shed_Jerrycan_holds_only_Fuel`` () =
    for seed in [ 0u; 1u; 42u; 20261115u ] do
        let farm = Logistics.seedFarmsteadContainers seed

        let shed = farm.[NodeId "loot-shed"]
        Assert.Equal("Shed Jerrycan", shed.Label)
        Assert.NotEmpty(shed.Contents)
        Assert.All(shed.Contents, fun b -> Assert.Equal(SupplyKind.Fuel, b.Kind))

        let barn = farm.[NodeId "loot-barn"]
        Assert.Equal("Barn Crate", barn.Label)
        Assert.Contains(barn.Contents, fun b -> b.Kind = SupplyKind.Rations && b.Quantity >= 1)
        Assert.Contains(barn.Contents, fun b -> b.Kind = SupplyKind.Meds && b.Quantity >= 1)

        let westYard = farm.[NodeId "loot-west-yard"]
        Assert.Equal("Yard Supply Box", westYard.Label)
        Assert.Contains(westYard.Contents, fun b -> b.Kind = SupplyKind.Rations && b.Quantity >= 1)
        Assert.Contains(westYard.Contents, fun b -> b.Kind = SupplyKind.RelayCodes && b.Quantity = 1)

        let eastYard = farm.[NodeId "loot-east-yard"]
        Assert.Equal("Trough Cache", eastYard.Label)
        Assert.Contains(eastYard.Contents, fun b -> b.Kind = SupplyKind.Fuel && b.Quantity >= 1)
        Assert.Contains(eastYard.Contents, fun b -> b.Kind = SupplyKind.DemoParts && b.Quantity = 1)
        Assert.Contains(eastYard.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)

        let relay = Logistics.seedRoadsideRelayContainers (seed + 101u)

        let dispensary = relay.[NodeId "loot-pharmacy-dispensary"]
        Assert.Equal("Pharmacy Dispensary", dispensary.Label)
        Assert.Contains(dispensary.Contents, fun b -> b.Kind = SupplyKind.Meds && b.Quantity >= 1)
        Assert.Contains(dispensary.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)

        let backroom = relay.[NodeId "loot-pharmacy-backroom"]
        Assert.Equal("Pharmacy Backroom", backroom.Label)
        Assert.Contains(backroom.Contents, fun b -> b.Kind = SupplyKind.Meds && b.Quantity >= 1)
        Assert.Contains(backroom.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)

        let van = relay.[NodeId "loot-roadside-van"]
        Assert.Equal("Roadside Van", van.Label)
        Assert.All(van.Contents, fun b -> Assert.Equal(SupplyKind.Batteries, b.Kind))

        let cabinet = relay.[NodeId "loot-relay-cabinet"]
        Assert.Equal("Relay Cabinet", cabinet.Label)
        Assert.Contains(cabinet.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)
        Assert.Contains(cabinet.Contents, fun b -> b.Kind = SupplyKind.DemoParts && b.Quantity = 1)

[<Fact>]
let ``ISS_30_LootInteractablePresenter_maps_containers_to_distinct_props_without_BoxMesh_or_yellow_cylinder_placeholder`` () =
    let root = findRepoRoot ()
    let presenterCs = File.ReadAllText(Path.Combine(root, "src", "StayBehind", "Scripts", "Presentation", "LootInteractablePresenter.cs"))
    let propsCs = File.ReadAllText(Path.Combine(root, "src", "StayBehind", "Scripts", "Presentation", "LootInteractablePresenter.Props.cs"))

    for txt in [ presenterCs; propsCs ] do
        Assert.DoesNotContain("BoxMesh", txt)
        Assert.DoesNotContain("_containerMaterial", txt)

    Assert.Contains("SurfaceTool", propsCs)
    Assert.Contains("ArrayMesh", propsCs)

    withStayBehindAssembly (fun asm ->
        let presenterType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        let propKindType = presenterType.GetNestedType("ContainerPropKind", BindingFlags.Public)
        let resolveMethod = presenterType.GetMethod("ResolveContainerPropKind", BindingFlags.Public ||| BindingFlags.Static)
        let labelHeightMethod = presenterType.GetMethod("ResolveLabelHeight", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(propKindType)
        Assert.NotNull(resolveMethod)
        Assert.NotNull(labelHeightMethod)

        let resolve (id: string) (label: string) (kind: LootNodeKind) =
            resolveMethod.Invoke(null, [| box id; box label; box kind |]).ToString()

        let farm = Logistics.seedFarmsteadContainers 42u
        let relay = Logistics.seedRoadsideRelayContainers 143u
        let comms = Logistics.createCommsRelayNode ()
        let corpse = Logistics.createCorpseLootNode (ActorId "patrol-1") Vec3.zero

        Assert.Equal("Jerrycan", resolve (NodeId.value farm.[NodeId "loot-shed"].Id) farm.[NodeId "loot-shed"].Label LootNodeKind.Container)
        Assert.Equal("WoodenCrate", resolve (NodeId.value farm.[NodeId "loot-barn"].Id) farm.[NodeId "loot-barn"].Label LootNodeKind.Container)
        Assert.Equal("SupplyBox", resolve (NodeId.value farm.[NodeId "loot-west-yard"].Id) farm.[NodeId "loot-west-yard"].Label LootNodeKind.Container)
        Assert.Equal("TroughCache", resolve (NodeId.value farm.[NodeId "loot-east-yard"].Id) farm.[NodeId "loot-east-yard"].Label LootNodeKind.Container)

        Assert.Equal("PharmacyCabinet", resolve (NodeId.value relay.[NodeId "loot-pharmacy-dispensary"].Id) relay.[NodeId "loot-pharmacy-dispensary"].Label LootNodeKind.Container)
        Assert.Equal("PharmacyShelf", resolve (NodeId.value relay.[NodeId "loot-pharmacy-backroom"].Id) relay.[NodeId "loot-pharmacy-backroom"].Label LootNodeKind.Container)
        Assert.Equal("VanCargoCrate", resolve (NodeId.value relay.[NodeId "loot-roadside-van"].Id) relay.[NodeId "loot-roadside-van"].Label LootNodeKind.Container)
        Assert.Equal("RelayCabinet", resolve (NodeId.value relay.[NodeId "loot-relay-cabinet"].Id) relay.[NodeId "loot-relay-cabinet"].Label LootNodeKind.Container)

        Assert.Equal("CommsRelayStation", resolve (NodeId.value comms.Id) comms.Label comms.Kind)
        Assert.Equal("CorpseMarkerless", resolve (NodeId.value corpse.Id) corpse.Label corpse.Kind)

        // Label keyword fallback resolution for custom nodes
        Assert.Equal("Jerrycan", resolve "custom-1" "Field Jerrycan" LootNodeKind.Container)
        Assert.Equal("WoodenCrate", resolve "custom-2" "Farm Crate" LootNodeKind.Container)
        Assert.Equal("PharmacyCabinet", resolve "custom-3" "Medical Dispensary" LootNodeKind.Container)
        Assert.Equal("VanCargoCrate", resolve "custom-4" "Utility Van" LootNodeKind.Container)

        // All 8 containers + CommsRelay have distinct visual prop kinds
        let distinctSiteProps =
            [ yield! farm |> Map.toList |> List.map (fun (_, n) -> resolve (NodeId.value n.Id) n.Label n.Kind)
              yield! relay |> Map.toList |> List.map (fun (_, n) -> resolve (NodeId.value n.Id) n.Label n.Kind)
              yield resolve (NodeId.value comms.Id) comms.Label comms.Kind ]
            |> Set.ofList
        Assert.Equal(9, distinctSiteProps.Count)

        let cabProp = Enum.Parse(propKindType, "PharmacyCabinet")
        let relayProp = Enum.Parse(propKindType, "CommsRelayStation")
        Assert.True(unbox<float32> (labelHeightMethod.Invoke(null, [| cabProp |])) >= 1.3f)
        Assert.True(unbox<float32> (labelHeightMethod.Invoke(null, [| relayProp |])) >= 1.7f)
    )
