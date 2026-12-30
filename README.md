```text
███████╗███████╗███╗   ██╗██╗████████╗██╗  ██╗
╚══███╔╝██╔════╝████╗  ██║██║╚══██╔══╝██║  ██║
  ███╔╝ █████╗  ██╔██╗ ██║██║   ██║   ███████║   v3.4.0 · Win32 / WPF (.NET 4.8 x64)
 ███╔╝  ██╔══╝  ██║╚██╗██║██║   ██║   ██╔══██║   Native Windows Game Performance Utility
███████╗███████╗██║ ╚████║██║   ██║   ██║  ██║   Zero Injection · Zero NuGet · <25 MB RAM
╚══════╝╚══════╝╚═╝  ╚═══╝╚═╝   ╚═╝   ╚═╝  ╚═╝
```

**Zenith Game Optimizer** is a native C# / WPF desktop utility that eliminates frame-pacing jitter, background service contention, and Windows timer quantum stalls across competitive PC and emulator titles — without touching game memory, injecting DLLs, or bloating RAM like Electron dashboards.

## Engineering Spec Sheet

| Invariant | Guarantee |
| :--- | :--- |
| **Runtime Footprint** | `< 25 MB` working set (target `<= 10 MB` trimmed in tray) |
| **Idle CPU Overhead** | `< 0.1%` via native Win32 `GetSystemTimes` sampling |
| **Timer Resolution** | `0.500 ms` multimedia clock (`NtSetTimerResolution` + `timeBeginPeriod(1)`) |
| **External Dependencies** | **0 NuGet packages** — pure .NET Framework 4.8 + native Win32 / DWM P/Invoke |
| **Anti-Cheat Compliance** | **100% External** — strictly compliant with Vanguard, Hyperion (Byfron), ACE, EAC, BattlEye, and VAC |
| **Reversibility** | 1-click restore reverts power plan, process priority, timer quantum, and network settings |

## Per-Game Optimization Tuners (`Services/Tuners/`)

Every supported title runs a dedicated `IGameTuner` strategy (`Apply`, `Restore`, `GetStatus`) dispatched by `GameSpecificTunerService`:

| Game / Engine | Tuner Class | Strategy Highlights |
| :--- | :--- | :--- |
| **Wuthering Waves** *(UE4 / DX12)* | `WutheringWavesTuner` | Kuro/Steam/Epic launcher detection, ACE-safe memory protection, engine pacing without touching protected memory |
| **Valorant** | `ValorantTuner` | `0.500 ms` timer sync, `AboveNormal` render priority + `PriorityBoost`, strict Riot Vanguard compliance |
| **League of Legends** | `LeagueTuner` | Isolates teamfight frame scheduling from background OS contention |
| **Tekken 7 & 8** | `TekkenTuner` | High/Ultimate power plan + DPC spike reduction for locked `16.66 ms` (60.00 FPS) fighting frame data |
| **Mobile Legends** *(BlueStacks)* | `BlueStacksTuner` | Leaves vCPU core affinity unconstrained so `dwm.exe` never starves; blocks aggressive RAM eviction on active VMs |
| **Roblox** | `RobloxTuner` | Zero-drawback engine tuning that preserves visual clarity + dedicated Game Tools integration |
| **Custom / Standalone Titles** | `OtherGamesTuner` | Drag-and-drop custom game library, auto-extracted Shell32 icons, and automatic Steam/Riot/BlueStacks detection |

## Built-In Esports & Telemetry Tools

- **Zero-Focus-Steal DWM FPS Meter (`FpsMeterService` + `FpsMeterOverlay`)** — Background `DwmFlush` pacing thread with EMA smoothing so frametime and FPS digits remain readable without visual flutter.
- **Optical Corridor Bid Sniper (`Services/Sniper/` + `UI/Sniper/`)** — External GDI/DIB screen-sampling tool (`CorridorDibCapture`, `TrackCorridorScanner`, `ColorClassifier`, `ClickDispatchEngine`) with hollow transparent HUD apertures so the sensor never reads Zenith's own overlay.
- **Safe RAM Purge & Network Tweaks** — Trims idle background apps while protecting active games, emulators, and HID/USB peripherals; optional `TCPNoDelay` / `TcpAckFrequency` tuning and USB selective-suspend protection.
- **Tray-Resident Workflow** — Closing the window keeps Zenith active in the Windows system tray with right-click quick actions and zero-allocation theme switching.

## Architecture

```mermaid
flowchart LR
  Config["settings.json<br/>(Cold Storage)"] --> Services
  subgraph Services["Runtime Service Singletons (.Instance)"]
    PM["ProcessMonitorService<br/>+ Telemetry / Optimization"]
    TR["TimerResolutionEngine<br/>(0.500ms NtSetTimerResolution)"]
    GT["GameSpecificTunerService<br/>(IGameTuner Strategy Router)"]
    FM["FpsMeterService<br/>(Background DwmFlush)"]
    MP["MemoryPurgeService<br/>& NetworkOptimizer"]
    SN["RobloxBidSniperService<br/>(DIB Optical Scanner)"]
  end
  Services --> UI["Stateless WPF Dashboard &<br/>Hollow Click-Through Overlays"]
```

## Anti-Cheat Boundary

Zenith never calls `VirtualAllocEx`, `WriteProcessMemory`, `CreateRemoteThread`, or `OpenProcess` with `PROCESS_VM_READ` / `PROCESS_VM_WRITE` / `PROCESS_ALL_ACCESS`. All features operate strictly via standard OS scheduling, official config hooks, and external Win32/DWM APIs.

## Build, Test & Run

### Run Prebuilt Release

```powershell
git clone https://github.com/kurtstanleydev/zenith-game-optimizer.git
cd zenith-game-optimizer
.\Launch-Zenith.bat
# or directly:
.\bin\Release\ZenithOptimizer.exe
```

### Build from Source (Windows / .NET Framework 4.8)

```powershell
msbuild ZenithOptimizer.csproj /p:Configuration=Release /p:Platform=x64
```

### Run the Built-In Verification Suite

Compile and run [`ZenithTests.cs`](ZenithTests.cs) against the release build to verify working-set ceilings, timer pacing, tuner contracts, and overlay invariants.
