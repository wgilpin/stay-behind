using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public readonly struct LeftClickHitCandidate
    {
        public LeftClickHitCandidate(uint collisionLayer, string actorId)
        {
            CollisionLayer = collisionLayer;
            ActorId = actorId;
        }

        public uint CollisionLayer { get; }
        public string ActorId { get; }
    }

    public void SelectSoldier(string actorId)
    {
        if (string.IsNullOrEmpty(actorId))
        {
            ClearSelection();
            return;
        }

        ApplySelectedSoldierIds(new[] { actorId }, forceEmit: true);
    }

    public void ClearSelection()
    {
        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        if (_isGrenadeTargetingMode)
        {
            SetGrenadeTargetingMode(false);
        }

        ApplySelectedSoldierIds(System.Array.Empty<string>(), forceEmit: true);
    }

    public bool HandleLeftClickAt(Vector2 screenPosition)
    {
        return HandleLeftClickWithModifiers(screenPosition, shiftPressed: false);
    }

    public bool HandleLeftClickWithModifiers(Vector2 screenPosition, bool shiftPressed)
    {
        if (_isGrenadeTargetingMode && _simulationHost != null)
        {
            return TryHandleGrenadeClick(screenPosition, _simulationHost.CurrentSnapshot);
        }

        var exclude = new Godot.Collections.Array<Rid>();
        for (int pass = 0; pass < MaxClickRaycastPasses; pass++)
        {
            var hit = RaycastFromScreen(
                screenPosition,
                LeftClickCollisionMask,
                additionalExclude: exclude);

            if (hit.Count == 0 ||
                !hit.TryGetValue("collider", out var colliderVariant) ||
                colliderVariant.AsGodotObject() is not CollisionObject3D collider)
            {
                break;
            }

            if ((collider.CollisionLayer & SoldierCollisionLayer) != 0)
            {
                string actorId = ExtractActorId(collider);
                if (!string.IsNullOrEmpty(actorId) && IsSoldierAlive(actorId))
                {
                    if (shiftPressed)
                    {
                        return ToggleSoldierInSelection(actorId);
                    }

                    SelectSoldier(actorId);
                    return true;
                }

                exclude.Add(collider.GetRid());
                continue;
            }

            break;
        }

        if (!shiftPressed)
        {
            ClearSelection();
        }

        return false;
    }

    private static bool IsActionOrKeyPressed(InputEvent @event, string actionName, Key key)
    {
        return @event.IsActionPressed(actionName, allowEcho: false) ||
            (@event is InputEventKey keyEv &&
             keyEv.Pressed &&
             !keyEv.Echo &&
             (keyEv.Keycode == key || keyEv.PhysicalKeycode == key));
    }

    private Godot.Collections.Dictionary RaycastFromScreen(
        Vector2 screenPosition,
        uint collisionMask,
        bool allowCutawayBuildingInteriorEntry = false,
        Godot.Collections.Array<Rid> additionalExclude = null)
    {
        var camera = GetViewport()?.GetCamera3D();
        if (camera == null)
        {
            return new Godot.Collections.Dictionary();
        }

        var world3d = camera.GetWorld3D();
        if (world3d == null)
        {
            return new Godot.Collections.Dictionary();
        }

        var rayOrigin = camera.ProjectRayOrigin(screenPosition);
        var rayEnd = rayOrigin + camera.ProjectRayNormal(screenPosition) * RayLength;
        var exclude = additionalExclude != null
            ? new Godot.Collections.Array<Rid>(additionalExclude)
            : new Godot.Collections.Array<Rid>();

        for (int attempt = 0; attempt < 4; attempt++)
        {
            var query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, collisionMask);
            if (exclude.Count > 0)
            {
                query.Exclude = exclude;
            }

            var hit = world3d.DirectSpaceState.IntersectRay(query);
            if (hit.Count > 0 &&
                hit.TryGetValue("collider", out var colliderVariant) &&
                colliderVariant.AsGodotObject() is CollisionObject3D collider)
            {
                if (collider.HasMeta("cutaway_active") && collider.GetMeta("cutaway_active").AsBool())
                {
                    exclude.Add(collider.GetRid());
                    continue;
                }

                if (allowCutawayBuildingInteriorEntry &&
                    collider.HasMeta("cutaway_building") &&
                    collider.GetMeta("cutaway_building").AsBool())
                {
                    var buildingRoot = collider.GetParent();
                    var probeExclude = new Godot.Collections.Array<Rid>(exclude) { collider.GetRid() };
                    var probeQuery = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, collisionMask);
                    probeQuery.Exclude = probeExclude;
                    var behindHit = world3d.DirectSpaceState.IntersectRay(probeQuery);
                    if (behindHit.Count > 0 &&
                        behindHit.TryGetValue("collider", out var behindVariant) &&
                        behindVariant.AsGodotObject() is CollisionObject3D behindCollider &&
                        buildingRoot != null &&
                        behindCollider.GetParent() == buildingRoot &&
                        (behindCollider.CollisionLayer & TerrainCollisionLayer) != 0)
                    {
                        return behindHit;
                    }
                }
            }

            return hit;
        }

        return new Godot.Collections.Dictionary();
    }

    private static bool IsLivingSoldier(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot == null || string.IsNullOrEmpty(actorId) || snapshot.Soldiers == null)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp > 0;
            }
        }

        return false;
    }

    private bool IsSoldierAlive(string actorId)
    {
        return _simulationHost != null && IsLivingSoldier(_simulationHost.CurrentSnapshot, actorId);
    }

    private static bool IsSoldierDowned(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot == null || string.IsNullOrEmpty(actorId) || snapshot.Soldiers == null)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp <= 0;
            }
        }

        return false;
    }

    private static bool IsSpottedLivingPatrol(SimulationSnapshotDto snapshot, string patrolId)
    {
        if (snapshot == null || string.IsNullOrEmpty(patrolId) || snapshot.Patrol == null)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Id == patrolId)
            {
                return patrol.Hp > 0 && patrol.IsSpotted;
            }
        }

        return false;
    }

    private static string ExtractActorId(Node collider)
    {
        if (collider.HasMeta("actor_id"))
        {
            return collider.GetMeta("actor_id").AsString();
        }

        return collider.GetParent()?.Name.ToString();
    }

    public static bool TryResolveLeftClickSelection(
        SimulationSnapshotDto snapshot,
        LeftClickHitCandidate[] hitsAlongRay,
        out string selectedActorId)
    {
        selectedActorId = null;
        if (snapshot == null || hitsAlongRay == null)
        {
            return false;
        }

        for (int i = 0; i < hitsAlongRay.Length; i++)
        {
            var hit = hitsAlongRay[i];
            if ((hit.CollisionLayer & ObstacleCollisionLayer) != 0)
            {
                continue;
            }

            if ((hit.CollisionLayer & SoldierCollisionLayer) != 0)
            {
                if (!string.IsNullOrEmpty(hit.ActorId) && IsLivingSoldier(snapshot, hit.ActorId))
                {
                    selectedActorId = hit.ActorId;
                    return true;
                }

                continue;
            }

            if ((hit.CollisionLayer & TerrainCollisionLayer) != 0)
            {
                return false;
            }
        }

        return false;
    }
}
