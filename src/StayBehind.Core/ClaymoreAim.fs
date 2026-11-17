namespace StayBehind.Core

open System
open System.Globalization

/// Carries the Claymore two-click aim facing through the string-keyed `PlayerCommandDto` kit key
/// (`claymore:tripwire@fx,fz`) so `PlayerCommandKind` stays at 16 cases and the DTO shape is unchanged.
module ClaymoreAim =
    let private separator = '@'

    /// Appends the XZ facing to a Claymore kit key. Non-Claymore keys are returned unchanged.
    let encodeAimedKitKey (itemKey: string) (facing: Vec3) : string =
        if Loadout.isClaymoreTripwireKitKey itemKey || Loadout.isClaymoreCommandKitKey itemKey then
            let inv = CultureInfo.InvariantCulture
            String.Format(inv, "{0}{1}{2},{3}", itemKey.Trim(), separator, facing.X.ToString("R", inv), facing.Z.ToString("R", inv))
        else
            itemKey

    /// Splits `key@fx,fz` into the base key and facing; plain keys yield `None`.
    let tryDecodeAimedKitKey (itemKey: string) : (string * Vec3) option =
        if String.IsNullOrWhiteSpace itemKey then
            None
        else
            match itemKey.Split(separator) with
            | [| baseKey; aim |] ->
                match aim.Split(',') with
                | [| xs; zs |] ->
                    let inv = CultureInfo.InvariantCulture
                    match Single.TryParse(xs, NumberStyles.Float, inv), Single.TryParse(zs, NumberStyles.Float, inv) with
                    | (true, x), (true, z) -> Some(baseKey, Vec3.create x 0.0f z)
                    | _ -> None
                | _ -> None
            | _ -> None

    /// Maps a `UseKitItem` DTO payload onto the matching domain command.
    let toKitCommand (actorId: ActorId) (targetKey: string) (destination: Vec3) : PlayerCommand =
        match tryDecodeAimedKitKey targetKey with
        | Some(baseKey, facing) when Loadout.isPositionedKitKey baseKey -> UseKitItemAimed(actorId, baseKey, destination, facing)
        | _ ->
            if Loadout.isPositionedKitKey targetKey then UseKitItemAt(actorId, targetKey, destination)
            else UseKitItem(actorId, targetKey)
