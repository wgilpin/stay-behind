using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter
{
    private void ResetPresentationCachesOnRewind()
    {
        _previousPositions.Clear();
        _actorMovingStates.Clear();
        _moveStateHoldTimers.Clear();
        _currentAnimStates.Clear();
        _shotFireTimers.Clear();
        _shotTargetPositions.Clear();
        ResetGrenadePresentationCaches();
    }

    private void HideEscapedPatrolNode(string patrolId)
    {
        _shotFireTimers.Remove(patrolId);
        if (_patrolNodes.TryGetValue(patrolId, out var escapedNode))
        {
            escapedNode.Visible = false;
            if (escapedNode.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D escapedShape)
            {
                escapedShape.Disabled = true;
            }

            if (escapedNode.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D escapedPresence)
            {
                escapedPresence.Disabled = true;
            }
        }
    }

    private void ApplyPatrolFogVisibilityFallback(SimulationSnapshotDto snapshot)
    {
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (_patrolNodes.TryGetValue(patrol.Id, out var node))
            {
                bool isEscaped = patrol.Posture == PatrolPostureKind.EscapedOffMap;
                node.Visible = !isEscaped && patrol.IsSpotted;
                if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
                {
                    shape.Disabled = isEscaped || !patrol.IsSpotted || patrol.Hp <= 0;
                }

                if (node.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D presenceShape)
                {
                    presenceShape.Disabled = isEscaped || patrol.Hp <= 0;
                }
            }
        }
    }

    private Vector3? ResolveSoldierFireTarget(SimulationSnapshotDto snapshot, SoldierSnapshotDto soldier)
    {
        if (_shotTargetPositions.TryGetValue(soldier.Id, out var recordedTarget))
        {
            return recordedTarget;
        }

        if (!string.IsNullOrEmpty(soldier.AttackTargetId))
        {
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (patrol.Id == soldier.AttackTargetId)
                {
                    return new Vector3(patrol.Position.X, 0.0f, patrol.Position.Z);
                }
            }
        }

        return ResolveNearestSpottedPatrolPos(snapshot, new Vector3(soldier.Position.X, 0.0f, soldier.Position.Z));
    }

    private static Vector3? ResolveNearestSpottedPatrolPos(SimulationSnapshotDto snapshot, Vector3 fromPos)
    {
        float bestDistSq = float.MaxValue;
        Vector3? bestPos = null;
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Hp <= 0 || patrol.Posture == PatrolPostureKind.EscapedOffMap || !patrol.IsSpotted)
            {
                continue;
            }

            float dx = patrol.Position.X - fromPos.X;
            float dz = patrol.Position.Z - fromPos.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestPos = new Vector3(patrol.Position.X, 0.0f, patrol.Position.Z);
            }
        }

        return bestPos;
    }

    public static string FormatSuppressionTag(float suppression, bool isPinned)
    {
        if (isPinned || suppression >= Suppression.PinnedThreshold)
        {
            return " [PINNED]";
        }

        if (suppression >= Suppression.SuppressedThreshold)
        {
            return " [SUPP]";
        }

        return "";
    }

    public static string FormatPatrolStatusSuffixCore(PatrolMemberSnapshotDto patrol)
    {
        string suppressionTag = FormatSuppressionTag(patrol.Suppression, patrol.IsPinned);
        string armourTag = patrol.IsArmoured ? " [ARMOUR]" : "";
        if (patrol.Posture == PatrolPostureKind.Routing)
        {
            return " [ROUTING]" + armourTag + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.RunningOffMap)
        {
            return " [RUNNER!]" + armourTag + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.FallingBack)
        {
            return " [FALLBACK]" + armourTag + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.Investigating)
        {
            return " [INVESTIGATING]" + armourTag + suppressionTag;
        }

        if (patrol.ShockRemainingSeconds > 0.0f)
        {
            return " [SHOCKED]" + armourTag + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.Patrolling && patrol.Awareness > 0.05f && patrol.Awareness < 1.0f)
        {
            return $" [{Mathf.RoundToInt(patrol.Awareness * 100.0f)}%]" + armourTag + suppressionTag;
        }

        return armourTag + suppressionTag;
    }

    public static string FormatPatrolNodeStatusSuffix(SimulationSnapshotDto snapshot, PatrolMemberSnapshotDto patrol)
    {
        if (patrol.Hp > 0)
        {
            return FormatPatrolStatusSuffix(patrol);
        }

        if (snapshot?.LootNodes != null && !string.IsNullOrEmpty(patrol.Id))
        {
            string expectedCorpseId = $"corpse-{patrol.Id}";
            for (int i = 0; i < snapshot.LootNodes.Length; i++)
            {
                var node = snapshot.LootNodes[i];
                if (node.Kind == LootNodeKind.Corpse
                    && !node.IsCorpseDiscovered
                    && string.Equals(node.Id, expectedCorpseId, System.StringComparison.Ordinal))
                {
                    if (node.CheckInRemainingSeconds > 0.0f)
                    {
                        return $" [CHK {Mathf.CeilToInt(node.CheckInRemainingSeconds)}s]";
                    }

                    return " [UNDISCOVERED]";
                }
            }
        }

        return "";
    }

    public static string FormatSoldierStatusSuffix(SoldierSnapshotDto soldier)
    {
        string pilotSuffix = soldier.OrderKind == OrderKind.PilotDrone ? " [PILOT]" : "";
        string searchSuffix = soldier.IsRigging ? " [RIG]" : (soldier.IsSearching ? " [SEARCH]" : "");
        string stanceSuffix = TacticalHud.FormatSoldierStanceTag(soldier.Stance);
        return pilotSuffix + searchSuffix + stanceSuffix + FormatSuppressionTag(soldier.Suppression, soldier.IsPinned);
    }

    private Vector3? ResolvePatrolFireTarget(SimulationSnapshotDto snapshot, PatrolMemberSnapshotDto patrol, Vector3 fromPos)
    {
        if (_shotTargetPositions.TryGetValue(patrol.Id, out var recordedTarget))
        {
            return recordedTarget;
        }

        if (patrol.HasKnownThreat)
        {
            return new Vector3(patrol.KnownThreatPosition.X, 0.0f, patrol.KnownThreatPosition.Z);
        }

        float bestDistSq = float.MaxValue;
        Vector3? bestPos = null;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Hp <= 0)
            {
                continue;
            }

            float dx = soldier.Position.X - fromPos.X;
            float dz = soldier.Position.Z - fromPos.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestPos = new Vector3(soldier.Position.X, 0.0f, soldier.Position.Z);
            }
        }

        return bestPos;
    }

    private void PresentDrone(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasDrone)
        {
            if (_droneNode != null)
            {
                _droneNode.Visible = false;
            }
            return;
        }

        if (_droneNode == null)
        {
            var scene = DroneScene ?? ResourceLoader.Load<PackedScene>("res://Scenes/Actors/DroneActor.tscn");
            _droneNode = scene != null ? scene.Instantiate<Node3D>() : new Node3D();
            _droneNode.Name = "DroneActor";
            AddChild(_droneNode);
        }

        var drone = snapshot.Drone;
        if (drone.FlightMode == DroneFlightMode.Grounded)
        {
            float droneGroundY = SampleGroundY(drone.Position.X, drone.Position.Z);
            _droneNode.GlobalPosition = new Vector3(drone.Position.X, droneGroundY + 0.8f, drone.Position.Z);
            _droneNode.Visible = false;
            if (_droneNode.GetNodeOrNull<Label3D>("Label3D") is Label3D groundedLabel)
            {
                groundedLabel.Text = "DRONE [GROUNDED]";
            }
            return;
        }

        _droneNode.GlobalPosition = new Vector3(drone.Position.X, Sensors.SpatialSensorService.DroneAltitude, drone.Position.Z);
        _droneNode.Visible = true;

        if (_droneNode.GetNodeOrNull<Label3D>("Label3D") is Label3D droneLabel)
        {
            string modeLabel = drone.FlightMode == DroneFlightMode.Piloted ? "PILOTED" : "HOVER-LOCKED";
            int batteryPct = Mathf.RoundToInt(Mathf.Clamp(drone.Battery, 0.0f, 1.0f) * 100.0f);
            droneLabel.Text = $"DRONE [{modeLabel}] {batteryPct}%";
        }
    }

    private static Node3D BuildCampfireNode(string nodeName)
    {
        var root = new Node3D { Name = nodeName };

        var stoneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.36f, 0.35f, 0.33f),
            Roughness = 0.9f
        };
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.Tau / 8.0f;
            var stone = new MeshInstance3D
            {
                Name = $"RingStone_{i}",
                Mesh = new SphereMesh { Radius = 0.13f, Height = 0.16f },
                MaterialOverride = stoneMat,
                Position = new Vector3(Mathf.Cos(angle) * 0.42f, 0.06f, Mathf.Sin(angle) * 0.42f)
            };
            root.AddChild(stone);
        }

        var logMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.24f, 0.15f, 0.09f),
            Roughness = 0.92f
        };
        for (int i = 0; i < 3; i++)
        {
            var log = new MeshInstance3D
            {
                Name = $"FireLog_{i}",
                Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = 0.65f },
                MaterialOverride = logMat,
                Position = new Vector3(0.0f, 0.08f, 0.0f),
                Rotation = new Vector3(Mathf.DegToRad(82.0f), i * Mathf.DegToRad(60.0f), 0.0f)
            };
            root.AddChild(log);
        }

        var flameOuter = new MeshInstance3D
        {
            Name = "CampfireFlameOuter",
            Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.20f, Height = 0.46f },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(1.0f, 0.46f, 0.12f, 0.92f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.48f, 0.12f),
                EmissionEnergyMultiplier = 2.2f
            },
            Position = new Vector3(0.0f, 0.25f, 0.0f)
        };
        root.AddChild(flameOuter);

        var fireLight = new OmniLight3D
        {
            Name = "CampfireLight",
            Position = new Vector3(0.0f, 0.48f, 0.0f),
            LightColor = new Color(1.0f, 0.58f, 0.24f),
            LightEnergy = 2.6f,
            OmniRange = 9.0f,
            ShadowEnabled = false
        };
        root.AddChild(fireLight);

        return root;
    }

    public static bool ShouldHighlightPatrolDownedTorso(int hp)
    {
        return hp <= 0;
    }

    public static bool IsPatrolTorsoBoneName(string boneName)
    {
        for (int i = 0; i < PatrolTorsoBoneNames.Length; i++)
        {
            if (string.Equals(PatrolTorsoBoneNames[i], boneName, System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryBuildPatrolTorsoSplitMesh(
        ArrayMesh origMesh,
        Skeleton3D skeleton,
        out ArrayMesh splitMesh,
        out int torsoSurfaceIndex)
    {
        splitMesh = null;
        torsoSurfaceIndex = -1;

        var torsoBoneIndices = new HashSet<int>();
        for (int i = 0; i < PatrolTorsoBoneNames.Length; i++)
        {
            int boneIndex = skeleton.FindBone(PatrolTorsoBoneNames[i]);
            if (boneIndex >= 0)
            {
                torsoBoneIndices.Add(boneIndex);
            }
        }

        if (torsoBoneIndices.Count == 0)
        {
            return false;
        }

        var s0Arrays = origMesh.SurfaceGetArrays(0);
        var verts = s0Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var bones = s0Arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
        var weights = s0Arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        var indices = s0Arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (verts == null || verts.Length == 0 || bones == null || weights == null || indices == null || indices.Length < 3)
        {
            return false;
        }

        int stride = bones.Length / verts.Length;
        if (stride <= 0 || bones.Length != verts.Length * stride || weights.Length != verts.Length * stride)
        {
            return false;
        }

        var isTorsoVertex = new bool[verts.Length];
        for (int v = 0; v < verts.Length; v++)
        {
            int bestBone = -1;
            float bestWeight = -1.0f;
            int offset = v * stride;
            for (int k = 0; k < stride; k++)
            {
                float w = weights[offset + k];
                if (w > bestWeight)
                {
                    bestWeight = w;
                    bestBone = bones[offset + k];
                }
            }

            isTorsoVertex[v] = torsoBoneIndices.Contains(bestBone);
        }

        var bodyIndices = new List<int>(indices.Length);
        var torsoIndices = new List<int>(indices.Length / 4);
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = indices[t];
            int b = indices[t + 1];
            int c = indices[t + 2];
            if (isTorsoVertex[a] && isTorsoVertex[b] && isTorsoVertex[c])
            {
                torsoIndices.Add(a);
                torsoIndices.Add(b);
                torsoIndices.Add(c);
            }
            else
            {
                bodyIndices.Add(a);
                bodyIndices.Add(b);
                bodyIndices.Add(c);
            }
        }

        if (torsoIndices.Count == 0 || bodyIndices.Count == 0)
        {
            return false;
        }

        var origFormat = origMesh.SurfaceGetFormat(0);
        var origUniformMat = origMesh.SurfaceGetMaterial(0);
        var mesh = new ArrayMesh();

        var bodyArrays = s0Arrays.Duplicate();
        bodyArrays[(int)Mesh.ArrayType.Index] = Variant.From(bodyIndices.ToArray());
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, bodyArrays, null, null, origFormat);
        mesh.SurfaceSetMaterial(0, origUniformMat);

        int origSurfaceCount = origMesh.GetSurfaceCount();
        for (int s = 1; s < origSurfaceCount; s++)
        {
            mesh.AddSurfaceFromArrays(
                Mesh.PrimitiveType.Triangles,
                origMesh.SurfaceGetArrays(s),
                null,
                null,
                origMesh.SurfaceGetFormat(s));
            mesh.SurfaceSetMaterial(s, origMesh.SurfaceGetMaterial(s));
        }

        var torsoArrays = s0Arrays.Duplicate();
        torsoArrays[(int)Mesh.ArrayType.Index] = Variant.From(torsoIndices.ToArray());
        torsoSurfaceIndex = origSurfaceCount;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, torsoArrays, null, null, origFormat);
        mesh.SurfaceSetMaterial(torsoSurfaceIndex, origUniformMat);

        splitMesh = mesh;
        return true;
    }

    private void UpdateSelectionRings(SimulationSnapshotDto snapshot = null)
    {
        foreach (var (id, node) in _soldierNodes)
        {
            if (node.GetNodeOrNull<Node3D>("SelectionRing") is Node3D ring)
            {
                bool isAlive = true;
                if (snapshot != null)
                {
                    for (int i = 0; i < snapshot.Soldiers.Length; i++)
                    {
                        if (snapshot.Soldiers[i].Id == id)
                        {
                            isAlive = snapshot.Soldiers[i].Hp > 0;
                            break;
                        }
                    }
                }

                ring.Visible = isAlive && id == _selectedSoldierId;
            }
        }
    }

    private void UpdateFocusReticles(SimulationSnapshotDto snapshot)
    {
        var focusedTargets = new HashSet<string>();
        if (snapshot != null)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                var soldier = snapshot.Soldiers[i];
                if (soldier.Hp > 0 &&
                    soldier.OrderKind == OrderKind.AttackTarget &&
                    !string.IsNullOrEmpty(soldier.AttackTargetId))
                {
                    focusedTargets.Add(soldier.AttackTargetId);
                }
            }
        }

        foreach (var (patrolId, node) in _patrolNodes)
        {
            if (node.GetNodeOrNull<Node3D>("FocusReticle") is not Node3D reticle)
            {
                continue;
            }

            bool isVisibleTarget = false;
            if (snapshot != null && focusedTargets.Contains(patrolId))
            {
                for (int i = 0; i < snapshot.Patrol.Length; i++)
                {
                    var patrol = snapshot.Patrol[i];
                    if (patrol.Id == patrolId)
                    {
                        isVisibleTarget = patrol.Hp > 0 && patrol.Posture != PatrolPostureKind.EscapedOffMap && patrol.IsSpotted;
                        break;
                    }
                }
            }

            reticle.Visible = isVisibleTarget;
        }
    }
}
