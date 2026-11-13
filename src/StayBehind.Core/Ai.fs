namespace StayBehind.Core

module Ai =
    let selectNearestSpottedPatrolTarget
        (soldierId: ActorId)
        (weaponRange: float32)
        (maxSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : (PatrolMemberState * SightlineSample) option =
        let effectiveRange = min weaponRange maxSightRange

        patrol
        |> Map.toSeq
        |> Seq.choose (fun (patrolId, memberState) ->
            if memberState.Hp <= 0 || not memberState.IsSpotted then
                None
            else
                match Map.tryFind (soldierId, patrolId) sightlines with
                | Some sample when
                    sample.HasLineOfSight
                    && sample.Distance >= 0.0f
                    && sample.Distance <= effectiveRange ->
                    Some(memberState, sample)
                | _ -> None)
        |> Seq.sortBy (fun (memberState, sample) -> sample.Distance, ActorId.value memberState.Id)
        |> Seq.tryHead
