namespace StayBehind.Core

open System

type OperationOutcomeKind =
    | Active = 0
    | Victory = 1
    | Defeat = 2

[<Struct>]
type PersistentSoldierSnapshotDto =
    { Id: string
      Hp: int
      RevivedCap: int
      IsDead: bool
      EquippedCalibre: RifleCalibre
      Food: float32
      Hydration: float32
      Warmth: float32
      Dryness: float32
      MedicalRestDays: int
      Loadout: SoldierLoadout }
    member this.MaxStamina =
        Readiness.maxStamina
            { Food = this.Food
              Hydration = this.Hydration
              Warmth = this.Warmth
              Dryness = this.Dryness }
    member this.AccuracyMultiplier =
        Readiness.accuracyMultiplier
            { Food = this.Food
              Hydration = this.Hydration
              Warmth = this.Warmth
              Dryness = this.Dryness }

[<Struct>]
type HideoutDayPlanPreviewDto =
    { FuelCost: int
      RationsCost: int
      MedsCost: int
      CompromiseDelta: int
      ProjectedCompromise: int
      CanCookHotMeal: bool
      CanDryKit: bool
      CanChargeDrone: bool
      CanTreatSoldiers: bool[]
      TreatSoldiersChecked: bool[]
      SelectedRadioMode: RadioMode }

type OperationSnapshotDto
    (
        day: int,
        maxDays: int,
        firstAidKits: int,
        weather: WeatherCondition,
        targetSiteName: string,
        outcome: OperationOutcomeKind,
        roster: PersistentSoldierSnapshotDto[],
        supplies: SupplyStock,
        availableRifles545: int,
        parishAlert: int,
        hideoutCompromise: int,
        expectedPatrolCount: int,
        expectedQrfSeconds: int,
        droneCharge: float32,
        hasRadioWeatherIntel: bool,
        hasRadioPatrolIntel: bool,
        expectedPatrolGoal: PatrolGoalKind,
        expectedPatrolHp: int,
        relocationCarryCap: int,
        currentBulkSupplyUnits: int,
        wasForcedBugOut: bool,
        targetSite: RaidSiteKind,
        targetSiteContainers: LootNodeSnapshotDto[],
        targetSiteId: string,
        targetRecipePath: string,
        grenades: int,
        armoury: ArmouryStock,
        isParishOperation: bool,
        openBreachIds: string[],
        destroyedFixtureIds: string[],
        discoveredOccupationIds: string[],
        parishStatus: ParishStatusSnapshotDto,
        nightMinutes: float32,
        dawnLightLevel: float32,
        clockText: string
    ) =
    new(day: int, maxDays: int, firstAidKits: int, weather: WeatherCondition, targetSiteName: string, outcome: OperationOutcomeKind, roster: PersistentSoldierSnapshotDto[], supplies: SupplyStock, availableRifles545: int, parishAlert: int, hideoutCompromise: int, expectedPatrolCount: int, expectedQrfSeconds: int, droneCharge: float32, hasRadioWeatherIntel: bool, hasRadioPatrolIntel: bool, expectedPatrolGoal: PatrolGoalKind, expectedPatrolHp: int, relocationCarryCap: int, currentBulkSupplyUnits: int, wasForcedBugOut: bool, targetSite: RaidSiteKind, targetSiteContainers: LootNodeSnapshotDto[], targetSiteId: string, targetRecipePath: string, grenades: int, armoury: ArmouryStock, isParishOperation: bool, openBreachIds: string[], destroyedFixtureIds: string[], discoveredOccupationIds: string[], parishStatus: ParishStatusSnapshotDto) =
        OperationSnapshotDto(
            day, maxDays, firstAidKits, weather, targetSiteName, outcome, roster, supplies,
            availableRifles545, parishAlert, hideoutCompromise, expectedPatrolCount, expectedQrfSeconds,
            droneCharge, hasRadioWeatherIntel, hasRadioPatrolIntel, expectedPatrolGoal, expectedPatrolHp,
            relocationCarryCap, currentBulkSupplyUnits, wasForcedBugOut, targetSite, targetSiteContainers,
            targetSiteId, targetRecipePath, grenades, armoury, isParishOperation, openBreachIds, destroyedFixtureIds, discoveredOccupationIds, parishStatus, 0.0f, 0.0f, "22:00")
    new(day: int, maxDays: int, firstAidKits: int, weather: WeatherCondition, targetSiteName: string, outcome: OperationOutcomeKind, roster: PersistentSoldierSnapshotDto[], supplies: SupplyStock, availableRifles545: int, parishAlert: int, hideoutCompromise: int, expectedPatrolCount: int, expectedQrfSeconds: int, droneCharge: float32, hasRadioWeatherIntel: bool, hasRadioPatrolIntel: bool, expectedPatrolGoal: PatrolGoalKind, expectedPatrolHp: int, relocationCarryCap: int, currentBulkSupplyUnits: int, wasForcedBugOut: bool, targetSite: RaidSiteKind, targetSiteContainers: LootNodeSnapshotDto[], targetSiteId: string, targetRecipePath: string, grenades: int, armoury: ArmouryStock, isParishOperation: bool, openBreachIds: string[], destroyedFixtureIds: string[], discoveredOccupationIds: string[]) =
        OperationSnapshotDto(
            day, maxDays, firstAidKits, weather, targetSiteName, outcome, roster, supplies,
            availableRifles545, parishAlert, hideoutCompromise, expectedPatrolCount, expectedQrfSeconds,
            droneCharge, hasRadioWeatherIntel, hasRadioPatrolIntel, expectedPatrolGoal, expectedPatrolHp,
            relocationCarryCap, currentBulkSupplyUnits, wasForcedBugOut, targetSite, targetSiteContainers,
            targetSiteId, targetRecipePath, grenades, armoury, isParishOperation, openBreachIds, destroyedFixtureIds, discoveredOccupationIds, ParishStatusSnapshotDto.Empty)

    new(day: int, maxDays: int, firstAidKits: int, weather: WeatherCondition, targetSiteName: string, outcome: OperationOutcomeKind, roster: PersistentSoldierSnapshotDto[], supplies: SupplyStock, availableRifles545: int, parishAlert: int, hideoutCompromise: int, expectedPatrolCount: int, expectedQrfSeconds: int, droneCharge: float32, hasRadioWeatherIntel: bool, hasRadioPatrolIntel: bool, expectedPatrolGoal: PatrolGoalKind, expectedPatrolHp: int, relocationCarryCap: int, currentBulkSupplyUnits: int, wasForcedBugOut: bool, targetSite: RaidSiteKind, targetSiteContainers: LootNodeSnapshotDto[], targetSiteId: string, targetRecipePath: string, grenades: int, armoury: ArmouryStock, isParishOperation: bool) =
        OperationSnapshotDto(
            day, maxDays, firstAidKits, weather, targetSiteName, outcome, roster, supplies,
            availableRifles545, parishAlert, hideoutCompromise, expectedPatrolCount, expectedQrfSeconds,
            droneCharge, hasRadioWeatherIntel, hasRadioPatrolIntel, expectedPatrolGoal, expectedPatrolHp,
            relocationCarryCap, currentBulkSupplyUnits, wasForcedBugOut, targetSite, targetSiteContainers,
            targetSiteId, targetRecipePath, grenades, armoury, isParishOperation, Array.empty, Array.empty, Array.empty)

    new(day: int, maxDays: int, firstAidKits: int, weather: WeatherCondition, targetSiteName: string, outcome: OperationOutcomeKind, roster: PersistentSoldierSnapshotDto[], supplies: SupplyStock, availableRifles545: int, parishAlert: int, hideoutCompromise: int, expectedPatrolCount: int, expectedQrfSeconds: int, droneCharge: float32, hasRadioWeatherIntel: bool, hasRadioPatrolIntel: bool, expectedPatrolGoal: PatrolGoalKind, expectedPatrolHp: int, relocationCarryCap: int, currentBulkSupplyUnits: int, wasForcedBugOut: bool, targetSite: RaidSiteKind, targetSiteContainers: LootNodeSnapshotDto[], targetSiteId: string, targetRecipePath: string, grenades: int, armoury: ArmouryStock) =
        OperationSnapshotDto(
            day, maxDays, firstAidKits, weather, targetSiteName, outcome, roster, supplies,
            availableRifles545, parishAlert, hideoutCompromise, expectedPatrolCount, expectedQrfSeconds,
            droneCharge, hasRadioWeatherIntel, hasRadioPatrolIntel, expectedPatrolGoal, expectedPatrolHp,
            relocationCarryCap, currentBulkSupplyUnits, wasForcedBugOut, targetSite, targetSiteContainers,
            targetSiteId, targetRecipePath, grenades, armoury, false)

    new(day: int, maxDays: int, firstAidKits: int, weather: WeatherCondition, targetSiteName: string, outcome: OperationOutcomeKind, roster: PersistentSoldierSnapshotDto[], supplies: SupplyStock, availableRifles545: int, parishAlert: int, hideoutCompromise: int, expectedPatrolCount: int, expectedQrfSeconds: int, droneCharge: float32, hasRadioWeatherIntel: bool, hasRadioPatrolIntel: bool, expectedPatrolGoal: PatrolGoalKind, expectedPatrolHp: int, relocationCarryCap: int, currentBulkSupplyUnits: int, wasForcedBugOut: bool, targetSite: RaidSiteKind, targetSiteContainers: LootNodeSnapshotDto[], targetSiteId: string, targetRecipePath: string, grenades: int) =
        OperationSnapshotDto(
            day, maxDays, firstAidKits, weather, targetSiteName, outcome, roster, supplies,
            availableRifles545, parishAlert, hideoutCompromise, expectedPatrolCount, expectedQrfSeconds,
            droneCharge, hasRadioWeatherIntel, hasRadioPatrolIntel, expectedPatrolGoal, expectedPatrolHp,
            relocationCarryCap, currentBulkSupplyUnits, wasForcedBugOut, targetSite, targetSiteContainers,
            targetSiteId, targetRecipePath, grenades, Loadout.emptyArmouryStock)

    new(day: int, maxDays: int, firstAidKits: int, weather: WeatherCondition, targetSiteName: string, outcome: OperationOutcomeKind, roster: PersistentSoldierSnapshotDto[], supplies: SupplyStock, availableRifles545: int, parishAlert: int, hideoutCompromise: int, expectedPatrolCount: int, expectedQrfSeconds: int, droneCharge: float32, hasRadioWeatherIntel: bool, hasRadioPatrolIntel: bool, expectedPatrolGoal: PatrolGoalKind, expectedPatrolHp: int, relocationCarryCap: int, currentBulkSupplyUnits: int, wasForcedBugOut: bool, targetSite: RaidSiteKind, targetSiteContainers: LootNodeSnapshotDto[], targetSiteId: string, targetRecipePath: string) =
        OperationSnapshotDto(
            day, maxDays, firstAidKits, weather, targetSiteName, outcome, roster, supplies,
            availableRifles545, parishAlert, hideoutCompromise, expectedPatrolCount, expectedQrfSeconds,
            droneCharge, hasRadioWeatherIntel, hasRadioPatrolIntel, expectedPatrolGoal, expectedPatrolHp,
            relocationCarryCap, currentBulkSupplyUnits, wasForcedBugOut, targetSite, targetSiteContainers,
            targetSiteId, targetRecipePath, Logistics.DefaultStartingGrenades)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int,
            relocationCarryCap: int,
            currentBulkSupplyUnits: int,
            wasForcedBugOut: bool,
            targetSite: RaidSiteKind,
            targetSiteContainers: LootNodeSnapshotDto[]
        ) =
        let inferredSiteId =
            if targetSite = RaidSiteKind.RoadsideRelay
               || (not (isNull targetSiteName)
                   && targetSiteName.Contains("Roadside", StringComparison.OrdinalIgnoreCase)) then
                SiteManifest.RoadsideRelayId
            elif not (isNull targetSiteName)
                 && (targetSiteName.Contains("Woodland", StringComparison.OrdinalIgnoreCase)
                     || targetSiteName.Contains("Approach", StringComparison.OrdinalIgnoreCase)) then
                SiteManifest.WoodlandApproachId
            else
                SiteManifest.FarmsteadId
        let inferredRecipePath = (SiteManifest.getOrDefault inferredSiteId).RecipePath
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            relocationCarryCap,
            currentBulkSupplyUnits,
            wasForcedBugOut,
            targetSite,
            targetSiteContainers,
            inferredSiteId,
            inferredRecipePath)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int,
            relocationCarryCap: int,
            currentBulkSupplyUnits: int,
            wasForcedBugOut: bool,
            targetSite: RaidSiteKind
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            relocationCarryCap,
            currentBulkSupplyUnits,
            wasForcedBugOut,
            targetSite,
            Array.empty)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int,
            relocationCarryCap: int,
            currentBulkSupplyUnits: int,
            wasForcedBugOut: bool
        ) =
        let inferredSite =
            if not (isNull targetSiteName)
               && targetSiteName.Contains("Roadside", StringComparison.OrdinalIgnoreCase) then
                RaidSiteKind.RoadsideRelay
            else
                RaidSiteKind.Farmstead

        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            relocationCarryCap,
            currentBulkSupplyUnits,
            wasForcedBugOut,
            inferredSite)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int
        ) =
        let livingCount, natoCount, ruCount =
            if isNull (box roster) then
                0, 0, 0
            else
                roster
                |> Array.fold
                    (fun (total, nato, ru) s ->
                        if not s.IsDead && s.Hp > 0 then
                            match s.EquippedCalibre with
                            | RifleCalibre.Ru545 -> total + 1, nato, ru + 1
                            | _ -> total + 1, nato + 1, ru
                        else
                            total, nato, ru)
                    (0, 0, 0)
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            Logistics.hideoutRelocationCarryLimit livingCount,
            Logistics.countBulkSupplyUnitsForCounts natoCount ruCount supplies,
            false)
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            true,
            true,
            PatrolGoalKind.Bivouac,
            60)
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            1.0f)
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            0,
            0,
            6,
            120)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock
        ) =
        let assignedRu545 =
            if isNull (box roster) then
                0
            else
                roster
                |> Array.sumBy (fun s ->
                    if not s.IsDead && s.Hp > 0 && s.EquippedCalibre = RifleCalibre.Ru545 then 1 else 0)
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            max 0 (supplies.Rifles545 - assignedRu545),
            0,
            0,
            6,
            120)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[]
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            { Logistics.emptySupplyStock with Meds = max 0 firstAidKits },
            0,
            0,
            0,
            6,
            120)

    member _.Day = day
    member _.MaxDays = maxDays
    member _.FirstAidKits = firstAidKits
    member _.Weather = weather
    member _.TargetSiteName = targetSiteName
    member _.TargetSiteKind = targetSite
    member _.TargetSiteId = if isNull targetSiteId then "" else targetSiteId
    member _.TargetRecipePath = if isNull targetRecipePath then "" else targetRecipePath
    member _.Outcome = outcome
    member _.Roster = if isNull (box roster) then Array.empty else roster
    member _.Supplies = supplies
    member _.Rations = supplies.Rations
    member _.Fuel = supplies.Fuel
    member _.Meds = supplies.Meds
    member _.DroneBatteries = supplies.DroneBatteries
    member _.Ammo556 = supplies.Ammo556
    member _.Ammo545 = supplies.Ammo545
    member _.Rifles545 = supplies.Rifles545
    member _.AvailableRifles545 = max 0 availableRifles545
    member _.ParishAlert = Math.Clamp(parishAlert, 0, 100)
    member _.HideoutCompromise = Math.Clamp(hideoutCompromise, 0, 100)
    member _.ExpectedPatrolCount = max 0 expectedPatrolCount
    member _.ExpectedQrfSeconds = max 0 expectedQrfSeconds
    member _.DroneCharge = Math.Clamp(droneCharge, 0.0f, 1.0f)
    member _.HasRadioWeatherIntel = hasRadioWeatherIntel
    member _.HasRadioPatrolIntel = hasRadioPatrolIntel
    member _.ExpectedPatrolGoal = expectedPatrolGoal
    member _.ExpectedPatrolHp = max 0 expectedPatrolHp
    member _.RelocationCarryCap = max 0 relocationCarryCap
    member _.CurrentBulkSupplyUnits = max 0 currentBulkSupplyUnits
    member _.WasForcedBugOut = wasForcedBugOut
    member _.DemolitionParts = max 0 supplies.DemolitionParts
    member _.RelayCodes = max 0 supplies.RelayCodes
    member _.IsDemolitionReady = supplies.DemolitionParts >= 1 && supplies.RelayCodes >= 1
    member _.TargetSiteContainers =
        if isNull (box targetSiteContainers) then Array.empty else targetSiteContainers
    member _.TargetSiteRemainingContainerCount =
        if isNull (box targetSiteContainers) then
            0
        else
            targetSiteContainers
            |> Array.sumBy (fun c ->
                if not (isNull (box c.Contents)) && c.Contents.Length > 0 then 1 else 0)
    member _.TargetSiteTotalContainerCount =
        if isNull (box targetSiteContainers) then 0 else targetSiteContainers.Length
    member _.Grenades = max 0 grenades
    member _.Armoury = armoury
    member _.IsParishOperation = isParishOperation
    member _.OpenBreachIds = if isNull (box openBreachIds) then Array.empty else openBreachIds
    member _.DestroyedFixtureIds = if isNull (box destroyedFixtureIds) then Array.empty else destroyedFixtureIds
    member _.DiscoveredOccupationIds = if isNull (box discoveredOccupationIds) then Array.empty else discoveredOccupationIds
    member _.ParishStatus = parishStatus
    member _.NightMinutes = nightMinutes
    member _.DawnLightLevel = Math.Clamp(dawnLightLevel, 0.0f, 1.0f)
    member _.ClockText = if String.IsNullOrWhiteSpace clockText then NightClock.formatClock24h nightMinutes else clockText
