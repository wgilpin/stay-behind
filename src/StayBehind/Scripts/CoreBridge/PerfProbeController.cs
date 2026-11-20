using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StayBehind.CoreBridge;

/// <summary>
/// Diagnostic performance telemetry & GPU A/B ablation probe activated via <c>--perf-probe</c>.
/// Forces deterministic window/VSync conditions, warms up for 180 frames, then steps through
/// sequential 60-frame ablation windows and prints a single summary table before exiting.
/// </summary>
public partial class PerfProbeController : Node
{
    private const int WarmupFrames = 180;
    private const int SettleFrames = 15;
    private const int SampleFrames = 60;
    private static readonly Vector2I TargetWindowSize = new(3440, 1440);

    private bool _started;
    private bool _waitingForRaidScene;
    private bool _renderTimingEnabled;
    private bool _reportEmitted;
    private int _warmupCounter;

    private int _currentStepIndex = -1;
    private int _stepSettleCounter;
    private int _stepSampleCounter;

    private double _sumFps;
    private double _sumDeltaMs;
    private double _sumProcessMs;
    private double _sumPhysicsMs;
    private double _sumDrawCalls;
    private double _sumPrimitives;

    private readonly List<AblationStep> _steps = new();
    private readonly List<AblationResult> _results = new();

    public static bool IsSamplingMethods { get; set; }
    private static readonly Dictionary<string, (long TotalTicks, int Calls)> _methodTimings = new(StringComparer.Ordinal);

    private sealed class AblationStep
    {
        public required string Name { get; init; }
        public required Action Apply { get; init; }
        public required Action Restore { get; init; }
        public string Note { get; set; } = string.Empty;
    }

    private readonly record struct AblationResult(
        string Name,
        double AvgFps,
        double AvgDeltaMs,
        double AvgProcessMs,
        double AvgPhysicsMs,
        double AvgDrawCalls,
        double AvgPrimitives,
        Vector2I RenderTargetSize,
        string Note);

    public static long BeginMethodSample() => IsSamplingMethods ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;

    public static void EndMethodSample(string methodName, long startTimestamp)
    {
        if (!IsSamplingMethods || startTimestamp == 0L)
        {
            return;
        }

        long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - startTimestamp;
        if (_methodTimings.TryGetValue(methodName, out var entry))
        {
            _methodTimings[methodName] = (entry.TotalTicks + elapsed, entry.Calls + 1);
        }
        else
        {
            _methodTimings[methodName] = (elapsed, 1);
        }
    }

    public static bool IsRequested()
    {
        return HasArg("--perf-probe") || HasArg("--perf-ablation");
    }

    private static bool IsAblationMode() => HasArg("--perf-ablation");

    private static bool HasArg(string flag)
    {
        foreach (string arg in OS.GetCmdlineArgs())
        {
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        CallDeferred(nameof(BeginProbe));
    }

    private void BeginProbe()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        LockMeasurementConditions();
        EnableViewportRenderTiming();

        Node currentScene = GetTree()?.CurrentScene;
        if (currentScene != null &&
            string.Equals(currentScene.SceneFilePath, OperationSession.HideoutScenePath, StringComparison.OrdinalIgnoreCase))
        {
            GD.Print("[PerfProbe] Booted on HideoutScreen; launching Parish raid for 3D GPU A/B ablation...");
            _waitingForRaidScene = true;
            OperationSession.Instance?.LaunchRaid();
        }
    }

    private static void LockMeasurementConditions()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(TargetWindowSize);
    }

    private void EnableViewportRenderTiming()
    {
        Viewport vp = GetViewport();
        if (vp == null)
        {
            return;
        }

        Rid vpRid = vp.GetViewportRid();
        if (vpRid.IsValid)
        {
            RenderingServer.ViewportSetMeasureRenderTime(vpRid, true);
            _renderTimingEnabled = true;
        }
    }

    public override void _Process(double delta)
    {
        if (!_started || _reportEmitted)
        {
            return;
        }

        Node currentScene = GetTree()?.CurrentScene;
        if (currentScene == null)
        {
            return;
        }

        if (_waitingForRaidScene)
        {
            if (string.Equals(currentScene.SceneFilePath, OperationSession.HideoutScenePath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _waitingForRaidScene = false;
            LockMeasurementConditions();
            GD.Print($"[PerfProbe] Active 3D scene loaded: {currentScene.SceneFilePath} ({currentScene.Name})");
        }

        if (!_renderTimingEnabled)
        {
            EnableViewportRenderTiming();
        }

        if (_warmupCounter < WarmupFrames)
        {
            _warmupCounter++;
            if (_warmupCounter == WarmupFrames)
            {
                BuildAblationSteps(currentScene, GetViewport());
                StartStep(0);
            }

            return;
        }

        if (_currentStepIndex < 0 || _currentStepIndex >= _steps.Count)
        {
            return;
        }

        if (_stepSettleCounter < SettleFrames)
        {
            _stepSettleCounter++;
            return;
        }

        _sumFps += Performance.GetMonitor(Performance.Monitor.TimeFps);
        _sumDeltaMs += delta * 1000.0;
        _sumProcessMs += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
        _sumPhysicsMs += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0;
        _sumDrawCalls += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        _sumPrimitives += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);

        _stepSampleCounter++;
        if (_stepSampleCounter >= SampleFrames)
        {
            FinishCurrentStepAndAdvance(currentScene, GetViewport());
        }
    }

    private void StartStep(int index)
    {
        _currentStepIndex = index;
        _stepSettleCounter = 0;
        _stepSampleCounter = 0;
        _sumFps = 0;
        _sumDeltaMs = 0;
        _sumProcessMs = 0;
        _sumPhysicsMs = 0;
        _sumDrawCalls = 0;
        _sumPrimitives = 0;

        AblationStep step = _steps[index];
        step.Apply();
        GD.Print($"[PerfProbe] Running step {index + 1}/{_steps.Count}: {step.Name} ({step.Note})");
    }

    private void FinishCurrentStepAndAdvance(Node activeScene, Viewport vp)
    {
        double n = Math.Max(1, _stepSampleCounter);
        AblationStep step = _steps[_currentStepIndex];

        Vector2I rtSize = GetActual3DRenderTargetSize(vp);
        _results.Add(new AblationResult(
            step.Name,
            _sumFps / n,
            _sumDeltaMs / n,
            _sumProcessMs / n,
            _sumPhysicsMs / n,
            _sumDrawCalls / n,
            _sumPrimitives / n,
            rtSize,
            step.Note));

        step.Restore();

        int next = _currentStepIndex + 1;
        if (next < _steps.Count)
        {
            StartStep(next);
        }
        else
        {
            _reportEmitted = true;
            EmitAblationReportAndQuit(activeScene, vp);
        }
    }

    private void BuildAblationSteps(Node activeScene, Viewport vp)
    {
        _steps.Clear();
        _results.Clear();

        // Collect scene targets once
        var weatherParticles = new List<(GpuParticles3D Node, bool OrigVisible)>();
        var fogOverlayNodes = new List<(GeometryInstance3D Node, Material OrigOverlay)>();
        var groundMeshes = new List<(MeshInstance3D Node, Material OrigOverride)>();
        var wallParallaxMats = new List<(BaseMaterial3D Mat, bool OrigHeightmap)>();
        var seenMats = new HashSet<ulong>();
        WorldEnvironment worldEnv = null;

        CollectSceneTargetsRecursive(activeScene, weatherParticles, fogOverlayNodes, groundMeshes, wallParallaxMats, seenMats, ref worldEnv);

        var simpleGroundMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.36f, 0.22f),
            Roughness = 0.9f,
        };

        // 1. Baseline
        _steps.Add(new AblationStep
        {
            Name = "Baseline (scale=1.00)",
            Note = $"all visuals active ({groundMeshes.Count} visible ground mesh(es))",
            Apply = () => { },
            Restore = () => { },
        });

        if (!IsAblationMode())
        {
            return;
        }

        // 2. No Weather / Fog Billboards
        _steps.Add(new AblationStep
        {
            Name = "No Weather / Fog Billboards",
            Note = $"{weatherParticles.Count} GpuParticles3D hidden",
            Apply = () =>
            {
                foreach (var item in weatherParticles) item.Node.Visible = false;
            },
            Restore = () =>
            {
                foreach (var item in weatherParticles) item.Node.Visible = item.OrigVisible;
            },
        });

        // 3. No FogOfWar Overlay
        _steps.Add(new AblationStep
        {
            Name = "No FogOfWar Overlay",
            Note = $"{fogOverlayNodes.Count} MaterialOverlay cleared",
            Apply = () =>
            {
                foreach (var item in fogOverlayNodes) item.Node.MaterialOverlay = null;
            },
            Restore = () =>
            {
                foreach (var item in fogOverlayNodes) item.Node.MaterialOverlay = item.OrigOverlay;
            },
        });

        // 4. Simple Ground Material
        _steps.Add(new AblationStep
        {
            Name = "Simple Ground Material",
            Note = $"{groundMeshes.Count} woodland_ground_blend meshes overridden",
            Apply = () =>
            {
                foreach (var item in groundMeshes) item.Node.MaterialOverride = simpleGroundMat;
            },
            Restore = () =>
            {
                foreach (var item in groundMeshes) item.Node.MaterialOverride = item.OrigOverride;
            },
        });

        // 5. No SSAO
        bool origSsao = worldEnv?.Environment?.SsaoEnabled ?? false;
        _steps.Add(new AblationStep
        {
            Name = "No SSAO",
            Note = worldEnv?.Environment != null ? $"SsaoEnabled {origSsao} -> false" : "no WorldEnvironment found",
            Apply = () =>
            {
                if (worldEnv?.Environment != null) worldEnv.Environment.SsaoEnabled = false;
            },
            Restore = () =>
            {
                if (worldEnv?.Environment != null) worldEnv.Environment.SsaoEnabled = origSsao;
            },
        });

        // 6. No Wall Deep Parallax
        _steps.Add(new AblationStep
        {
            Name = "No Wall Deep Parallax",
            Note = $"{wallParallaxMats.Count} dry-stone wall material(s) HeightmapEnabled=false",
            Apply = () =>
            {
                foreach (var item in wallParallaxMats) item.Mat.HeightmapEnabled = false;
            },
            Restore = () =>
            {
                foreach (var item in wallParallaxMats) item.Mat.HeightmapEnabled = item.OrigHeightmap;
            },
        });

        // 7. 3D Upscaling (MetalFXSpatial / FSR2 at 0.67)
        Viewport.Scaling3DModeEnum origScaleMode = vp.Scaling3DMode;
        float origScale = vp.Scaling3DScale;
        Viewport.Scaling3DModeEnum upscaleMode = ResolveUpscaleMode();
        _steps.Add(new AblationStep
        {
            Name = $"3D Upscaling ({upscaleMode} @ 0.67)",
            Note = $"Scaling3DScale=0.67, mode={upscaleMode}",
            Apply = () =>
            {
                vp.Scaling3DMode = upscaleMode;
                vp.Scaling3DScale = 0.67f;
            },
            Restore = () =>
            {
                vp.Scaling3DMode = origScaleMode;
                vp.Scaling3DScale = origScale;
            },
        });
    }

    private static Viewport.Scaling3DModeEnum ResolveUpscaleMode()
    {
        if (Enum.TryParse("MetalfxSpatial", ignoreCase: true, out Viewport.Scaling3DModeEnum metalFx))
        {
            return metalFx;
        }

        if (Enum.TryParse("Fsr2", ignoreCase: true, out Viewport.Scaling3DModeEnum fsr2))
        {
            return fsr2;
        }

        return Viewport.Scaling3DModeEnum.Bilinear;
    }

    private static void CollectSceneTargetsRecursive(
        Node node,
        List<(GpuParticles3D, bool)> weatherParticles,
        List<(GeometryInstance3D, Material)> fogOverlayNodes,
        List<(MeshInstance3D, Material)> groundMeshes,
        List<(BaseMaterial3D, bool)> wallParallaxMats,
        HashSet<ulong> seenMats,
        ref WorldEnvironment worldEnv)
    {
        if (node is WorldEnvironment we && worldEnv == null)
        {
            worldEnv = we;
        }

        if (node is GpuParticles3D particles)
        {
            weatherParticles.Add((particles, particles.Visible));
        }

        if (node is GeometryInstance3D geo && geo.MaterialOverlay != null)
        {
            fogOverlayNodes.Add((geo, geo.MaterialOverlay));
        }

        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            bool isGroundBlend = false;
            int surfCount = mi.Mesh.GetSurfaceCount();
            for (int s = 0; s < surfCount; s++)
            {
                Material mat = mi.GetActiveMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
                if (mat is ShaderMaterial sm &&
                    sm.Shader != null &&
                    sm.Shader.ResourcePath.Contains("woodland_ground_blend", StringComparison.OrdinalIgnoreCase))
                {
                    isGroundBlend = true;
                }

                if (mat is BaseMaterial3D bm &&
                    bm.HeightmapEnabled &&
                    string.Equals(bm.ResourceName, "ProceduralDryStoneWallPbr", StringComparison.OrdinalIgnoreCase) &&
                    seenMats.Add(bm.GetInstanceId()))
                {
                    wallParallaxMats.Add((bm, bm.HeightmapEnabled));
                }
            }

            if (isGroundBlend && mi.IsVisibleInTree())
            {
                groundMeshes.Add((mi, mi.MaterialOverride));
            }
        }

        foreach (Node child in node.GetChildren())
        {
            CollectSceneTargetsRecursive(child, weatherParticles, fogOverlayNodes, groundMeshes, wallParallaxMats, seenMats, ref worldEnv);
        }
    }

    private static Vector2I GetActual3DRenderTargetSize(Viewport vp)
    {
        Vector2 backing = vp.GetTexture()?.GetSize() ?? Vector2.Zero;
        float scale = vp.Scaling3DScale;
        return new Vector2I(
            (int)MathF.Round(backing.X * scale),
            (int)MathF.Round(backing.Y * scale));
    }

    private void EmitAblationReportAndQuit(Node activeScene, Viewport vp)
    {
        Vector2 visibleRect = vp.GetVisibleRect().Size;
        Vector2I windowSize = DisplayServer.WindowGetSize();
        Vector2I screenSize = DisplayServer.ScreenGetSize();
        float screenScale = DisplayServer.ScreenGetScale();
        Vector2 viewportBacking = vp.GetTexture()?.GetSize() ?? Vector2.Zero;
        DisplayServer.VSyncMode vsync = DisplayServer.WindowGetVsyncMode();

        GD.Print("==================== GPU A/B ABLATION REPORT ====================");
        GD.Print($"Scene:                    {activeScene.SceneFilePath} ({activeScene.Name})");
        GD.Print($"Renderer:                 {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()})");
        GD.Print($"VSync Mode:               {vsync}");
        GD.Print($"Screen Size / Scale:      {screenSize.X} x {screenSize.Y} (scale={screenScale:F2}x)");
        GD.Print($"Window Size (px):         {windowSize.X} x {windowSize.Y}");
        GD.Print($"Viewport Visible Rect:    {visibleRect.X:F0} x {visibleRect.Y:F0}");
        GD.Print($"Viewport Backing Texture: {viewportBacking.X} x {viewportBacking.Y}");
        GD.Print($"Warmup / Settle / Sample: {WarmupFrames} / {SettleFrames} / {SampleFrames} frames");
        GD.Print("-----------------------------------------------------------------");

        double baseMs = _results.Count > 0 ? _results[0].AvgDeltaMs : 0.0;
        GD.Print($"{"Step",-36} | {"FPS",6} | {"ms/fr",7} | {"Delta",8} | {"3D RT px",11} | {"Draws",5} | {"Prims",9} | Notes");
        GD.Print(new string('-', 120));
        foreach (AblationResult r in _results)
        {
            double deltaMs = r.AvgDeltaMs - baseMs;
            string deltaStr = deltaMs >= 0 ? $"+{deltaMs:F2}ms" : $"{deltaMs:F2}ms";
            string rtStr = $"{r.RenderTargetSize.X}x{r.RenderTargetSize.Y}";
            GD.Print($"{r.Name,-36} | {r.AvgFps,6:F2} | {r.AvgDeltaMs,7:F2} | {deltaStr,8} | {rtStr,11} | {r.AvgDrawCalls,5:F0} | {r.AvgPrimitives,9:N0} | {r.Note}");
        }

        GD.Print("=================================================================");
        GetTree().Quit(0);
    }
}
