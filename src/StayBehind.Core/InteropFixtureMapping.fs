namespace StayBehind.Core

/// Fixture and sabotage mapping split out of `InteropSnapshotMapping` to keep both files under the line cap.
module internal InteropFixtureMapping =
    let toTacticalFixtureSnapshotDto (fixture: TacticalFixture) : TacticalFixtureSnapshotDto =
        let stateKind, isLocked, isOpen, timerRem =
            match fixture.State with
            | TacticalFixtureState.Locked -> TacticalFixtureStateKind.Locked, true, false, 0.0f
            | TacticalFixtureState.Open -> TacticalFixtureStateKind.Open, false, true, 0.0f
            | TacticalFixtureState.Intact -> TacticalFixtureStateKind.Intact, false, false, 0.0f
            | TacticalFixtureState.DormantPe8 -> TacticalFixtureStateKind.DormantPe8, false, false, 0.0f
            | TacticalFixtureState.DormantThermite -> TacticalFixtureStateKind.DormantThermite, false, false, 0.0f
            | TacticalFixtureState.DelayArmed rem -> TacticalFixtureStateKind.DelayArmed, false, false, max 0.0f rem
            | TacticalFixtureState.BurningThermite rem -> TacticalFixtureStateKind.BurningThermite, false, false, max 0.0f rem
            | TacticalFixtureState.DestroyedSilent -> TacticalFixtureStateKind.DestroyedSilent, false, false, 0.0f
            | TacticalFixtureState.DestroyedBlast -> TacticalFixtureStateKind.DestroyedBlast, false, false, 0.0f
        { Id = NodeId.value fixture.Id
          Kind = fixture.Kind
          Position = fixture.Position
          Label = fixture.Label
          State = stateKind
          RequiredTool = Sabotage.requiredEntryTool fixture.Kind
          IsLocked = isLocked
          IsOpen = isOpen
          TimerRemainingSeconds = timerRem }

    /// Maps Phase 04 sabotage simulation events to their DTOs.
    let toSabotageEventDto (ev: SimEvent) : SimEventDto =
        let make kind actorId targetId pos tier : SimEventDto =
            { Kind = kind
              ActorId = actorId
              TargetId = targetId
              Position = pos
              TargetPosition = pos
              Hit = true
              Damage = 0
              RemainingHp = 0
              AcousticTier = tier }
        match ev with
        | Pe8Armed(actorId, fixtureId, pos) ->
            make SimEventKind.Pe8Armed (ActorId.value actorId) (NodeId.value fixtureId) pos AcousticTier.MeleeSilent
        | ThermiteStarted(actorId, fixtureId, pos) ->
            make SimEventKind.ThermiteStarted (ActorId.value actorId) (NodeId.value fixtureId) pos AcousticTier.MeleeSilent
        | FixtureDestroyed(fixtureId, pos, isBlast) ->
            let tier = if isBlast then AcousticTier.LoudUnsuppressed else AcousticTier.MeleeSilent
            make SimEventKind.FixtureDestroyed "" (NodeId.value fixtureId) pos tier
        | HeadworksGateBlocked(actorId, fixtureId, pos) ->
            { Kind = SimEventKind.HeadworksGateBlocked
              ActorId = ActorId.value actorId
              TargetId = NodeId.value fixtureId
              Position = pos
              TargetPosition = pos
              Hit = false
              Damage = 0
              RemainingHp = 0
              AcousticTier = AcousticTier.MeleeSilent }
        | DormantChargeStaged(actorId, fixtureId, pos, isThermite) ->
            { Kind = SimEventKind.DormantChargeStaged
              ActorId = ActorId.value actorId
              TargetId = NodeId.value fixtureId
              Position = pos
              TargetPosition = pos
              Hit = isThermite
              Damage = 0
              RemainingHp = 0
              AcousticTier = AcousticTier.MeleeSilent }
        | _ -> invalidArg "ev" "Not a sabotage event."
