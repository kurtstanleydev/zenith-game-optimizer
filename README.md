<div align="center">

<img src=".github/readme-banner.svg" alt="Zenith Game Optimizer v3.4.0 — Native Windows Performance Telemetry" width="100%" />

<p>
  <a href="#what-zenith-refuses-to-do">Anti-Bloat Pact</a>
  &nbsp;&middot;&nbsp;
  <a href="#paddock-notes-per-game-tuners-servicestuners">Game Tuners</a>
  &nbsp;&middot;&nbsp;
  <a href="#precision-instruments-built-in">Tools</a>
  &nbsp;&middot;&nbsp;
  <a href="#architecture">Architecture</a>
  &nbsp;&middot;&nbsp;
  <a href="#build-test--run">Build &amp; Run</a>
</p>

</div>

Most "game boosters" are 300 MB Electron skins draped in fake neon speedometers that chew up more RAM than they free. **Zenith** goes the opposite direction: a lean, native Win32/WPF utility that fixes Windows timer stalls, background service contention, and game-specific scheduling bottlenecks — then gets out of the way in your system tray.

## What Zenith Refuses To Do

```text
  [✕] No DLL injection or hooks            (never touches VirtualAllocEx / WriteProcessMemory)
  [✕] No game process memory reading       (100% safe with Vanguard, Hyperion, ACE, EAC, VAC)
  [✕] No Electron / Chromium bloat         (< 25 MB working set; <= 10 MB trimmed in tray)
  [✕] No third-party NuGet dependencies    (pure .NET Framework 4.8 + native Win32/DWM APIs)
  [✕] No permanent registry damage         (1-click restore reverts every OS tweak cleanly)
```

## Paddock Notes: Per-Game Tuners (`Services/Tuners/`)

Every supported title gets a dedicated `IGameTuner` strategy (`Apply`, `Restore`, `GetStatus`) tuned around its actual engine bottleneck — not a generic one-size-fits-all switch:

| Title | Tuner | Why This Specific Strategy Matters |
| :--- | :--- | :--- |
| **Wuthering Waves** *(UE4 / DX12)* | `WutheringWavesTuner` | Detects Kuro/Steam/Epic installs and tunes engine pacing with strict **ACE anti-cheat** memory protection |
| **Valorant** | `ValorantTuner` | Locks `0.500 ms` multimedia timer (`NtSetTimerResolution`) + `AboveNormal` priority boost with zero Vanguard conflict |
| **League of Legends** | `LeagueTuner` | Shields teamfight frame dispatch from Windows background task contention |
| **Tekken 7 & 8** | `TekkenTuner` | Fighting physics are hardcoded to `60.00 FPS` — switches power scheme and trims DPC jitter to protect `16.66 ms` frame delivery |
| **Mobile Legends** *(BlueStacks)* | `BlueStacksTuner` | Pinning VM affinity or purging active RAM chokes `dwm.exe` and causes page-fault stutters; Zenith leaves vCPU affinity unconstrained and protects emulator RAM |
| **Roblox** | `RobloxTuner` | Zero-drawback tuning that preserves visual clarity, paired with dedicated Roblox Game Tools |
| **Custom Library** | `OtherGamesTuner` | Drag-and-drop custom titles, Shell32 icon extraction, and Steam/Riot/BlueStacks auto-detection |

## Precision Instruments Built In

- **Zero-Focus-Steal DWM FPS Overlay (`FpsMeterService`)** — Runs on a dedicated background `DwmFlush` thread with EMA smoothing so frametime and FPS numbers stay calm instead of fluttering every millisecond.
- **Optical Corridor Bid Sniper (`Services/Sniper/` + `UI/Sniper/`)** — External Win32 DIB screen-sampling utility with **hollow transparent HUD apertures**, guaranteeing the optical sensor reads genuine game pixels and never contaminates itself with Zenith's own overlay.
- **Safe RAM Trimmer & Network Tuning** — Evicts idle background apps (browsers, chat clients) while strictly protecting active games, emulators, and HID/USB input devices (plus USB suspend guard & optional `TCPNoDelay`).

## Architecture

```mermaid
flowchart LR
  Disk["settings.json<br/>(Cold Storage)"] --> Core
  subgraph Core["Authoritative Service Singletons (.Instance)"]
    PM["ProcessMonitorService<br/>(<0.1% Idle CPU)"]
    TR["TimerResolutionEngine<br/>(15.625ms -> 0.500ms)"]
    GT["GameSpecificTunerService<br/>(IGameTuner Router)"]
    FM["FpsMeterService<br/>(Background DwmFlush)"]
    SN["RobloxBidSniperService<br/>(Zero-Alloc DIB Scanner)"]
  end
  Core --> UI["Stateless WPF Dashboard &<br/>Hollow Click-Through Overlays"]
```

## Build, Test & Run

```powershell
git clone https://github.com/kurtstanleydev/zenith-game-optimizer.git
cd zenith-game-optimizer

# Launch prebuilt Release x64 binary (minimizes cleanly to system tray on close)
.\Launch-Zenith.bat

# Or build from source (.NET Framework 4.8 / MSBuild x64)
msbuild ZenithOptimizer.csproj /p:Configuration=Release /p:Platform=x64
```

Run [`ZenithTests.cs`](ZenithTests.cs) to verify working-set ceilings, timer pacing, tuner contracts, and overlay invariants.
