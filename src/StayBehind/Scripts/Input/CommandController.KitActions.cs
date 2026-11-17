using StayBehind.Core;
using System;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public enum GKeyActionKind
    {
        None = 0,
        GroundDrone = 1,
        RetrieveBergens = 2,
        ToggleGrenadeTargeting = 3,
    }

    public static GKeyActionKind ResolveGKeyAction(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool isDroneControlMode,
        bool isGrenadeTargetingMode)
    {
        if (snapshot == null || snapshot.Outcome != MissionOutcomeKind.InProgress)
        {
            return GKeyActionKind.None;
        }

        if (snapshot.HasDrone && snapshot.Drone.FlightMode != DroneFlightMode.Grounded)
        {
            return GKeyActionKind.GroundDrone;
        }

        if (!string.IsNullOrEmpty(selectedSoldierId) &&
            IsLivingSoldier(snapshot, selectedSoldierId) &&
            snapshot.HasBergenCache)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                if (snapshot.Soldiers[i].Id != selectedSoldierId)
                {
                    continue;
                }

                var pos = snapshot.Soldiers[i].Position;
                var cache = snapshot.BergenCachePosition;
                float dx = pos.X - cache.X;
                float dy = pos.Y - cache.Y;
                float dz = pos.Z - cache.Z;
                float distSq = dx * dx + dy * dy + dz * dz;
                if (distSq <= Simulation.DefaultExtractionRadius * Simulation.DefaultExtractionRadius)
                {
                    return GKeyActionKind.RetrieveBergens;
                }

                break;
            }
        }

        if (isGrenadeTargetingMode ||
            (!string.IsNullOrEmpty(selectedSoldierId) && HasAvailableGrenades(snapshot, selectedSoldierId)))
        {
            return GKeyActionKind.ToggleGrenadeTargeting;
        }

        return GKeyActionKind.None;
    }

    public static bool TryResolveUseKitWeaponCommand(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        string weaponSlotKey,
        out PlayerCommandDto command)
    {
        command = default;
        if (snapshot == null ||
            snapshot.Outcome != MissionOutcomeKind.InProgress ||
            snapshot.Soldiers == null ||
            string.IsNullOrEmpty(selectedSoldierId) ||
            string.IsNullOrWhiteSpace(weaponSlotKey))
        {
            return false;
        }

        string trimmed = weaponSlotKey.Trim();
        string itemKey = trimmed.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : $"weapon:{trimmed}";

        var parsedSlot = Loadout.tryParseUseKitWeaponSlot(itemKey);
        if (parsedSlot == null)
        {
            return false;
        }

        var slot = parsedSlot.Value;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id != selectedSoldierId)
            {
                continue;
            }

            if (soldier.Hp <= 0)
            {
                return false;
            }

            bool owned = slot switch
            {
                ActiveWeaponSlot.Primary => true,
                ActiveWeaponSlot.Sidearm9mm => soldier.HasSuppressed9mm,
                ActiveWeaponSlot.DaggerFs => soldier.HasFsDagger,
                _ => false,
            };

            if (!owned)
            {
                return false;
            }

            string canonicalSlot = slot switch
            {
                ActiveWeaponSlot.Sidearm9mm => "Sidearm9mm",
                ActiveWeaponSlot.DaggerFs => "DaggerFs",
                _ => "Primary",
            };

            command = PlayerCommandDto.UseKitItem(selectedSoldierId, $"weapon:{canonicalSlot}");
            return true;
        }

        return false;
    }

    public bool HandleGKeyPressed()
    {
        return HandleGroundDrone() ||
               HandleRetrieveBergens() ||
               HandleToggleGrenadeTargeting();
    }

    public bool HandleUseKitWeapon(string weaponSlotKey)
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
            return false;
        }

        if (!TryResolveUseKitWeaponCommand(_simulationHost.CurrentSnapshot, _selectedSoldierId, weaponSlotKey, out var command))
        {
            return false;
        }

        _simulationHost.EnqueueCommand(command);
        return true;
    }

    public bool HandleSelectKitWeaponSlot(ActiveWeaponSlot slot)
    {
        string slotKey = slot switch
        {
            ActiveWeaponSlot.Sidearm9mm => "Sidearm9mm",
            ActiveWeaponSlot.DaggerFs => "DaggerFs",
            _ => "Primary",
        };
        return HandleUseKitWeapon(slotKey);
    }

    public bool HandleUseKitFragGrenade()
    {
        return HandleToggleGrenadeTargeting();
    }
}
