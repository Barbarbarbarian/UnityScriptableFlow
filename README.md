<p align="right">English | <a href="README.zh-CN.md">简体中文</a></p>

# ScriptableFlow

A ScriptableObject-based editor pipeline framework for Unity: it turns repetitive build chores into composable, reusable flow assets — double-click an asset to run the whole pipeline.

Originally an internal team tool, iterated and battle-tested in real production for three years, saving the author and the team a great deal of time and attention. The original version was built on Odin Inspector; this project is the rewrite with the Odin dependency removed, cleared for public release.

## Why it exists

### Compared to Unity's classic build flow (Ctrl + Shift + B)

Classic Build Settings gives you one global configuration — switching platforms or clients means manually re-configuring. With this tool, every build is an independent flow asset:

- Multiple build configurations side by side: one flow asset per platform or client, no interference
- Auto-incrementing build number, structured output naming (productName_info_type_platform_BuildN), plus a `BuildInfo.txt` metadata file
- Pre/post operations (table conversion, copying, symbol stripping, zipping, uploading) run automatically within the same flow — no manual sequencing, no build callbacks to write
- Double-click a flow asset to run the whole pipeline; Pipeline Runner previews the plan first, then one click runs it
- Every flow asset records its last run time and result for troubleshooting

### Compared to Unity 6+ Build Profiles

- Pre/post steps are prebuilt reusable assets (symbol cleanup, zipping, diff patches, uploading) — no per-project Build Action code
- Parameters flow between steps automatically: the build output path feeds straight into zip/upload steps (Build Actions share no context)
- Auto-incrementing build numbers and structured output naming; Build Profiles has no build-number concept (6.7's custom build location only picks a directory)
- Flow assets are reusable across projects; Pipeline Runner previews the full plan before one-click execution
- Works on Unity 2021.3+ (Build Profiles require Unity 2023.2+)

### Compared to hand-rolled build scripts

- Configuration lives in the Inspector: non-programmers can adjust and run flows — no code changes, no recompiles
- Prebuilt flows (build, copy, symbol cleanup, zip, diff patch, shell) — no need to write from scratch
- Uniform chained execution semantics: any failing step aborts with a clear error, output paths flow between steps automatically — things you would reinvent per project in raw scripts
- Common pitfalls handled for you: `.meta` sync, spaces in paths, pwsh→powershell fallback, Unity-managed directory detection
- Execution & observability: Pipeline Runner previews the whole plan (with cycle detection), double-click to run, last-run results kept on the asset, taskbar flash on completion
- Every flow is both a standalone asset and a composable building block, shareable across projects via version control

## Beyond build pipelines

The framework's core idea is "turn repetitive editor operations into assets" — building is just the line with the most complete presets. The same mechanism serves scenarios beyond build pipelines:

- **Table conversion**: designers edit Excel/CSV, then double-click a pipeline that converts — `ExecuteShellCmd` calls the external converter (xlsx → bytes/JSON), `CleanUpDir` clears old tables, `CopyFiles` copies results into StreamingAssets (auto Refresh when the destination is under Assets). No code involved
- **StreamingAssets content switching**: one `FlowSequence` per environment (dev/test/prod) or channel — clear the current config folder, copy in the environment's files. Double-click to switch, instead of manually shuffling files
- **Generated artifacts & viewing**: after a custom flow produces reports, charts or visual maps, implement `GetGeneratedFilePath()` to get an "Open Generated File" button in the Inspector (HTML opens in the browser, click-and-see)
- **Batch asset ops**: folder cleanup (`CleanUpDir`), archiving (`CompressAndCopy`), external tool batches (`ExecuteShellCmd`) — any "I do this by hand every week" editor chore can become a reusable asset

## Features

### Overall

- The flow system is built on Unity ScriptableObject
- Flows are editor assets — move and copy them freely under Assets
- Each flow runs standalone, and can carry pre-/post-processing lists for composing flows in the Inspector
- 8 prebuilt flows (build, folder copy, copy-to-build, cleanup, debug symbol cleanup, zip, diff patch, shell) plus the `FlowSequence` container — full list under [Built-in flows](#built-in-flows)
- Flows pass parameters and results downstream: the build flow reports success and the output directory, which the zip flow consumes
- Create your own flows
- Zero external dependencies

### Build flow (BuildScript)

The built-in build flow (BuildScript) beefs up Unity's build: combine it with other flows into your own build pipeline, and keep multiple differently-configured build flows in one project — e.g. separate release flows per platform or per client. Each build flow configures:

- Build output directory (`BuildResultPath`)
- Scenes to include (an "Add Scene..." button under the list opens a file dialog, normalizes the pick to a project-relative path and appends it; scenes outside the project are rejected with a warning)
- Scene list validation: fail-fast at execution listing every invalid entry (empty / missing file / not .unity / outside project / duplicates), mirrored as a warning in the Inspector; the static `ValidateScenes` lets agents pre-flight it
- Target platform (Windows 64 / Windows / Android, ...)
- Development build toggle (maps to the Debug/Release type and debug-related build options)
- Wait for debugger (the built Player suspends at startup until a debugger attaches)
- Build number (auto-increments after every successful build; optionally included in the output folder name)
- Product name override (temporarily replaces `PlayerSettings.productName` during the build; always restored, success or not)
- Additional info (a segment in the output naming, e.g. hotfix, channel name)
- Output naming rules
- Pre-/post-processing flow lists

After a successful build it also writes `BuildInfo.txt` (build number, date, additional info) into the output folder; the asset's context menu offers "Open Build Folder" to jump straight to the output.

### Shell command (ExecuteShellCmd)

- Runs PowerShell commands or scripts (prefers pwsh, falls back to powershell automatically)
- Upstream flow data can be converted into a PowerShell hashtable for the script: build number, output path and friends are directly available
- DryRun by default: prints the command without executing, preventing accidents
- Typical spot: end of a pipeline to upload artifacts, or to call external tools (table conversion, signing, obfuscation)

### Diff package (CreateDiffPacket)

- Calls an external diff script (PowerShell) with old/new/output paths passed automatically
- Rolling baseline: the first run records the current build as the baseline (persisted); every later run diffs against the previous build
- Suits hot-update / patch-style releases

### Debug symbol cleanup (DeleteDebugSymbols)

- Verified safe presets: IL2CPP backup symbols (`*_BackUpThisFolder_ButDontShipItWithYourGame`), Burst symbols (`*_BurstDebugInformation_DoNotShip`), `Symbols` (GameAssembly debug PDBs)
- gitignore-like pattern rules: patterns without `/` match folder names at any depth; patterns with `/` match the relative path under the build directory
- Only strips shipping-irrelevant debug data — never touches runtime-required files (like `global-metadata.dat` inside `il2cpp_data`)

## Core concepts

Terminology: a **flow** is an executable asset unit (built-in or custom; the sequence container is a flow too); a **step** is a link in the execution chain ("pre-processing step", "any step fails").

| Concept | In one line |
|---|---|
| `ScriptableFlowBase` | Base class of all flows: `PreProcesses → self → PostProcesses` chained execution, any failing link aborts the chain; pre-execution cycle detection (rejects with zero side effects) + a recursion depth guard as backstop; cancellation token, last-run recording |
| `FlowResult` | Context passed between flows: `Success` / `ErrorMessage` / the `Data` dictionary (cross-flow parameters like `BuildPath`); shared keys live in `FlowResultKeys` |
| `FlowSequence` | Sequence container: orders several flow assets into one overall flow |

Execution order across pre / self / post — `FlowResult` is passed between flows, and any failing step aborts the chain:

```mermaid
flowchart LR
    run([Run: double-click / Inspector / Pipeline Runner]) --> p1[Pre ①]
    p1 -->|FlowResult| p2[Pre ②]
    p2 -->|FlowResult| main["Self ExecuteInternal<br/>(e.g. build, writes BuildPath)"]
    main -->|FlowResult| q1[Post ①]
    q1 -->|FlowResult| q2[Post ②]
    q2 --> done([Done: records time & result])
    p1 -. fails .-> abort([Returns the failure reason, chain stops])
    main -. fails .-> abort
    q2 -. fails .-> abort
```

### FlowSequence

Right-click `Create → Scriptable Flow → Process Sequence` — that's this one (the asset file defaults to `FlowSequence`). It is more than "stringing flows together"; a few semantics worth knowing:

- The sequence runs its `Processes` list in order; after a failing flow the rest are skipped and the whole sequence returns the failure reason
- **FlowSequence vs Pre/Post**: want it as an independently runnable flow (listed as a root in Pipeline Runner, double-click to run, reusable across projects) → FlowSequence; want flows to run only around a specific flow (table conversion before a build, zipping after) → hang them on that flow's `PreProcesses` / `PostProcesses`
- Mix freely: sequences can be nested into other flows' pre/post; Pipeline Runner previews recursively, with cycle detection and a recursion depth guard as backstop
- Only BuildScript and FlowSequence appear as runnable roots in Pipeline Runner — wrap a non-build flow in a FlowSequence to make it standalone

## Installation

Requires Unity 2021.3+, zero external dependencies.

**Option 1: embed into Packages/**
Clone/copy this repo into the target project's `Packages/` folder (during development, a junction to the source repo works fine).

**Option 2: UPM git URL**
`Package Manager → Add package from git URL` with the repo address, or add to your project's `Packages/manifest.json` dependencies:

```json
"scriptable_flow": "https://github.com/Barbarbarbarian/UnityScriptableFlow.git"
```

## Quick start

1. `Create → Scriptable Flow → Custom Build Script` creates a build asset; configure `BuildResultPath` (output directory) and `TargetPlatform`. For `Scenes`, type paths manually or use the "Add Scene..." button under the list
2. Add a `CopyFiles` to `PreProcesses` (`Create → Scriptable Flow → Copy Files From Folder`): copies your config folder into `Assets/StreamingAssets`
3. Put `DeleteDebugSymbols` → `CompressAndCopy` → `ExecuteShellCmd` into `PostProcesses`
4. `Tools → Pipeline Runner` previews the whole plan (pre → build → post); click "Run" to execute

The result, configured in the Sandbox project (DemoBuild asset + Pipeline Runner preview):

![DemoBuild asset: build configuration, pre/post lists and the Add Scene picker](Documentation~/images/buildscript-inspector.png)

![Pipeline Runner preview: pre → build → post](Documentation~/images/pipeline-runner-preview.png)

## Built-in flows

| Flow | What it does |
|---|---|
| `BuildScript` | Calls BuildPipeline; output folder auto-named (productName_info_type_platform_BuildN), BuildNum auto-increments, writes `BuildInfo.txt`, passes results (incl. `BuildPath`) downstream |
| `CopyFiles` | Folder copy (typically into `Assets/StreamingAssets`); extension filter, recursion, clean-before-copy, `.meta` sync |
| `CopyToBuild` | Copies a folder into the upstream build output (depends on `Data["BuildPath"]`) |
| `CleanUpDir` | Deletes files by extension (`.meta` included) |
| `DeleteDebugSymbols` | Deletes debug symbol folders by pattern (`*_BackUpThisFolder_ButDontShipItWithYourGame`, `*_BurstDebugInformation_DoNotShip`, `Symbols`) |
| `CompressAndCopy` | Zips the build output (optional 24h-clock timestamp); writes `Data["ZipPath"]` |
| `CreateDiffPacket` | Calls an external PowerShell diff script; `OldDir` rolls to the latest build automatically |
| `ExecuteShellCmd` | Runs pwsh (falls back to powershell); converts upstream Data into a PS hashtable; `DryRun` prints only |
| `FlowSequence` | Sequence container: orders several flow assets into one overall flow (see Core concepts) |

## Editor integration

- **Pipeline Runner** (`Tools/Pipeline Runner`): lists every runnable root flow (BuildScript / FlowSequence), expands them into a plan preview grouped by Pre-processing / Flow / Post-processing; marks and disables execution on cycle detection, one-click run
- **Inspector**: a "Run" button plus last-run time/result under every flow asset; flows implementing `GetGeneratedFilePath()` also get "Open Generated File" (HTML opens in the browser, others are located in Explorer)
- **Double-click to run**: double-click a flow asset in Project → confirm dialog → executes
- `[FolderPath]` / `[FilePath]` fields come with a "..." browse button (stored project-relative by default); `[ShowIf]` conditional display
- The Windows taskbar flashes when a pipeline finishes

## Agent usage via UnityUse

Beyond the GUI, every flow is drivable through the static `ScriptableFlowRunner` API, paired with [UnityUse](https://github.com/Barbarbarbarian/UnityUse) (a Unity Editor CLI / UCMD automation tool) for fully unattended execution. Two addons ship with the package and are discovered by `list_addons` out of the box:

```bash
# Discover runnable flows (with a purpose summary: user-written Description, falling back to the type hint)
UnityUse execute_script Packages/scriptable_flow/Addons/list_flows.ucmd

# Inspect a flow's full chain (pre -> root -> post, each step with description and actual config; max_depth bounds expansion, deeper chains appear as "truncated" entries)
UnityUse execute_script Packages/scriptable_flow/Addons/describe_flow.ucmd --args '{"asset_path":"Assets/FlowDemo/DemoBuild.asset", "max_depth": 32}'

# Dispatch (returns a jobId immediately; long flows don't block the caller)
UnityUse execute_script Packages/scriptable_flow/Addons/run_flow.ucmd --args '{"asset_path":"Assets/FlowDemo/DemoBuild.asset"}'

# Collect the result (on completion the Console logs a "[ScriptableFlow] DONE {json}" marker with success/durationSec/Data)
UnityUse await_log --filter "ScriptableFlow DONE" --since "<dispatch time>" --timeout 600
```

Flow assets take a `Description` field for their purpose; when empty the API falls back to a type-level summary (`TypeHint`). `Describe(path)` expands the full chain incl. pre/post, inlining **the asset's actual configuration** per step (`ConfigSummary` — curated for builtin flows, reflected from public fields for custom ones) so agents understand "what does this flow do, to what input" before dispatching. `ToString()` renders the same summary, keeping logs and `log()` output readable.

Runner-driven execution enters **Headless mode** automatically: cancelable progress bars and per-step confirmation dialogs are suppressed (`DeleteDebugSymbols`'s `RequireConfirmation` and `ExecuteShellCmd`'s `PauseOnFinished` are ignored in this mode) so modal UI can never stall an unattended session; a concurrency mutex and compile-time rejection guard come included. Short flows can also use the synchronous `ScriptableFlowRunner.Run(path)` to get a `FlowResult` back directly.

> Addon discovery requires this package to be embedded/junctioned under `Packages/`; installed via Package Manager (git URL / registry) it lives in `Library/PackageCache`, which UnityUse does not scan — copy the `.ucmd` files from `Addons/` anywhere inside your project instead (the `ScriptableFlowRunner` API is unaffected).

## Writing custom flows

```csharp
[CreateAssetMenu(fileName = "MyFlow", menuName = "Scriptable Flow/My Flow")]
public class MyFlow : ScriptableFlowBase {
    protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
        // Read upstream parameters: input.Data[FlowResultKeys.BuildPath]
        // ...do the work...
        // Pass results downstream: input.Data["MyOut"] = "...";
        return input;   // on failure: return FlowResult.Fail("reason")
    }

    // Optional: declare a single artifact path and the Inspector shows an "Open Generated File" button
    // public override string GetGeneratedFilePath() => "Builds/report.html";
}
```

After `GetGeneratedFilePath()` returns an artifact path (absolute or project-relative), the Inspector gains an "Open Generated File" button: HTML files open in the default browser (click-and-see), other files are located in Explorer (binaries are never launched); clicking before the file exists only hints "run once first". The method is evaluated on every Inspector repaint, so it can reference serialized fields directly — change the config and the button follows.

Conventions and notes:

- Data keys go through the `FlowResultKeys` constants; existing keys (like `BuildPath`) stay stable
- Exceptions are converted to `FlowResult.Fail` by the base class — the editor never breaks; the Console keeps the full stack
- Pre/Post nesting and sequence composition: see the FlowSequence section under Core concepts

## Example pipeline

Take "building for different clients on different platforms":

- Client A: MainMenu + A + C scenes, Windows only
- Client B: MainMenu + B + C scenes, Windows + macOS

Create one BuildScript asset per build; only scenes and platform differ (`AdditionalInfo` carries the client name, the output folder picks it up automatically: `MyGame_ClientA_Debug_StandaloneWindows64_Build12`):

| Build asset | Scenes | Platform |
|---|---|---|
| `Build_A` | MainMenu, A, C | Windows 64 |
| `Build_B_Win` | MainMenu, B, C | Windows 64 |
| `Build_B_Mac` | MainMenu, B, C | macOS |

**Pre-processing** (one per client):

- `GenAppConfig` (custom flow): generates that client's AppConfig
- Table conversion: runs the config tool for that client's tables, copying results into `Assets/StreamingAssets`

**Post-processing** (shared assets configured once, reused three times; manuals are per client):

- `DeleteDebugSymbols`: strips debug symbols (all three builds reference the same asset)
- `CopyToBuild`: copies the client's manual into the build output — the source differs per client, the destination comes from upstream `BuildPath` automatically
- `CompressAndCopy`: zips the build folder — also receives `BuildPath` automatically

```mermaid
flowchart LR
    subgraph pre["Pre-processing (one per client)"]
        cfgA["Client A: GenAppConfig + tables"]
        cfgB["Client B: GenAppConfig + tables"]
    end

    subgraph builds["Build assets"]
        buildA["Build_A<br/>MainMenu+A+C · Win64"]
        buildBW["Build_B_Win<br/>MainMenu+B+C · Win64"]
        buildBM["Build_B_Mac<br/>MainMenu+B+C · macOS"]
    end

    cfgA --> buildA
    cfgB --> buildBW
    cfgB --> buildBM

    buildA -->|"Data: BuildPath"| sym["DeleteDebugSymbols<br/>strip symbols (shared)"]
    buildBW -->|"BuildPath"| sym
    buildBM -->|"BuildPath"| sym

    sym --> manA["CopyToBuild: manual A (client A's copy)"]
    sym --> manB["CopyToBuild: manual B (client B's copy)"]

    manA --> zip["CompressAndCopy<br/>zip (shared)"]
    manB --> zip
```

Pipeline Runner lists three full execution plans (pre → build → post expanded per config); run each with "Run", or double-click the build asset directly.

## Known limitations

- Progress/cancellation: the cancelable progress bar only appears when a flow calls `progress.Report()` — none of the builtin flows do yet
- Double-clicking an asset = run-confirm dialog, it no longer opens the Inspector (by design)
- Shell flows are Windows-first (pwsh → powershell fallback); the "Open Generated File" Explorer locate is Windows-only

## License

MIT — see [LICENSE](LICENSE).
