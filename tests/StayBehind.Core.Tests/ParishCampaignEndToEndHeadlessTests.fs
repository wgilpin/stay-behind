module StayBehind.Core.Tests.ParishCampaignEndToEndHeadlessTests

open System
open System.Diagnostics
open System.IO
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

[<Fact>]
let ``Headless_godot_seven_night_campaign_verifies_gate_dormant_prep_corkboard_sweep_and_victory`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let scriptPath = Path.Combine(repoRoot, "tests", "StayBehind.Core.Tests", "Scripts", "verify_phase04_campaign_e2e.gd")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"

    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")
    Assert.True(File.Exists(scriptPath), $"Expected headless verification script at {scriptPath}")

    let helperPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.ParishTestHelpers.cs")
    let sessionParishPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.Parish.cs")
    for path in [ helperPath; sessionParishPath ] do
        Assert.True(File.Exists(path), $"Expected {path}")
        let lines = File.ReadAllLines(path)
        Assert.True(lines.Length < 400, $"Expected {Path.GetFileName(path)} < 400 lines, found {lines.Length}")
        Assert.DoesNotContain("BoxMesh", String.Join("\n", lines), StringComparison.OrdinalIgnoreCase)

    let psi = ProcessStartInfo(godotBin)
    psi.Arguments <- $"--headless --path \"{gameDir}\" --script \"{scriptPath}\""
    psi.RedirectStandardOutput <- true
    psi.RedirectStandardError <- true
    psi.UseShellExecute <- false
    psi.Environment.["HOME"] <- "/tmp/godot_home"
    Directory.CreateDirectory("/tmp/godot_home") |> ignore

    use proc = Process.Start(psi)
    let outTask = proc.StandardOutput.ReadToEndAsync()
    let errTask = proc.StandardError.ReadToEndAsync()
    let exited = proc.WaitForExit(90_000)
    if not exited then
        try proc.Kill(true) with _ -> ()
    let stdout = outTask.GetAwaiter().GetResult()
    let stderr = errTask.GetAwaiter().GetResult()

    Assert.True(exited, $"Godot headless verification timed out.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    Assert.True(
        proc.ExitCode = 0 && stdout.Contains("PHASE04_CAMPAIGN_E2E_OK", StringComparison.Ordinal),
        $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
