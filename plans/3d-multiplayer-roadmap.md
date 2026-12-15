# Hungry Hungry Fellhounds — 3D + Multiplayer Roadmap

Take the WC3-replica game from 2D top-down (v0.6.7.0) to **3D on desktop** and
then **multiplayer**, built for a possible Steam release. The existing
architecture (pure-C# `MatchSimulation` + thin view adapters + headless CI
checks) is the foundation; this plan grows it without breaking the checks.

## Locked decisions (2026-12-15, user-confirmed)

| Topic | Decision | Notes |
|---|---|---|
| Order | **3D first, then multiplayer** | Phase A refactor precedes both |
| Renderer | **Forward+ on desktop**, Compatibility stays for mobile/Chromebook exports | Per-export-preset renderer overrides; Godot 4.4+ auto-falls back Vulkan→D3D12→Compatibility if unsupported |
| Simulation geometry | **Stays 2D-planar** (X/Y → X/Z mapping in views) | Determinism + all 4 headless checks survive untouched |
| Camera | Top-down 3/4 view (preserve current tactical readability) | Revisit if playtesting says otherwise |
| Network topology | **Host-authoritative, ENet now** (`MultiplayerAPI`), **Steam transport later** | Steam relay/P2P only works when the game ships on Steam and both players launch via it — not available to the current standalone builds |
| Steam integration | Deferred to Phase 5 (publish decision) | GodotSteam GDExtension 4.24 (Godot 4.8-compatible) + community C# bindings; no official GodotSteam .NET build exists |
| Release cadence | Per AGENTS.md: batch per milestone, small bumps, ASK before tagging | Each phase below splits into sub-batches |

## Current state (baseline for this plan)

- `dev` clean, v0.6.7.0, 1 merge commit ahead of `origin/dev` (sync before next batch).
- `Main.cs` 898 lines (orchestration god-object); `MatchSimulation` 735 lines (pure C# engine, manual integration, deterministic fixed-step ticks).
- Headless checks gate CI: physics 6 s / gameplay 30 s / catch 20 s / demo 40 s game time, counted in physics ticks.
- No unit tests outside runtime self-checks; no analyzer/warning policy in csproj.
- All views are `Node2D` + `Vector2`; placeholders are `CircleBlob` shapes.
- Godot 4.8-stable mono, .NET 10, Compatibility renderer everywhere, Windows+Linux CI exports.
- Godot 4.8 is EOL (Nov 2026) — track a future 4.9+ migration but do not block on it.

## For Future Agents

As work proceeds: mark checkboxes `- [x]` as items complete; when a phase is
done, set its status to `Complete` and write its **Phase Summary** (what was
done, key decisions, anything needed to continue with zero context); run the
phase's **Verification Plan** and record the result before moving on. When all
phases are done, fill in **Final Recap** and **Deployment Plan**.

Verification baseline for every phase (run before every commit/push):

```powershell
dotnet build
$godot = "C:\Users\Reinier\Documents\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
& $godot --headless --path . --check-physics --quit-after 5000                    # PHYSICS CHECK: PASS
& $godot --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # GAMEPLAY CHECK: PASS
& $godot --headless --path . --check-catch --quit-after 60000                     # CATCH CHECK: PASS
```

---

## Phase 1: Foundations refactor (behavior-identical)
Status: Complete (2026-12-15)

Goal: build the seams multiplayer needs before any feature work. No behavior
changes; all checks must pass with identical numbers.

- [x] Add `PlayerCommand` value type (move vector, pass request, blink request,
      tick timestamp, serializable) in a new `Scripts/Net/` or `Scripts/Commands.cs`.
      → landed as `Scripts/Commands.cs` (binary WriteTo/ReadFrom for the net phase).
- [x] Route ALL input through commands: human input (keyboard/mouse/touch),
      `PlayerBrain` AI decisions, and CLI/check modes each emit `PlayerCommand`
      instances into the sim; `MatchSimulation.Tick` consumes a command queue.
      Behavior must be identical (same check results, same numbers).
- [x] Add the net seam to `MatchSimulation`: `Snapshot()` (serializable state
      struct: player transforms, holder, hound position/velocity, round state)
      and `ApplyInput(playerIndex, command)`. Authority (host vs solo) becomes
      a `MatchConfig`/runtime flag, not new code paths.
      → `MatchConfig.Authority` + `MatchSimulation.IsAuthority`; `SimSnapshot` /
      `SimPlayerSnapshot` in `Scripts/Simulation/Snapshot.cs`.
- [x] Split `Main.cs`: extract (a) the app state machine (Menu/Playing/Demo/GameOver
      transitions + round-intro/bite/victory beat timers), (b) the input router,
      (c) HUD wiring. Main shrinks to construction + wiring only.
      → `Scripts/AppFlow.cs` (state machine + beats + menu flow + contestant
      lifecycle + HUD wiring + feedback handlers) + `Scripts/InputRouter.cs`.
- [x] Add an xUnit test project (`tests/HungryHungryFellhounds.Tests`) covering
      pure math: bite swept-segment detection, `MoveToward` speed cap,
      `PlayerBrain` release thresholds, RNG determinism (same seed → same match).
      Reference the Godot assemblies so `Vector2`/`Mathf` work.
- [x] csproj hardening: `Directory.Build.props` with
      `<AnalysisMode>Recommended</AnalysisMode>` + `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
      (fix or suppress existing warnings first — do not let them block the batch).
      → refactored the public-field data model to properties (not suppressed);
      build fully clean, zero suppressions.
- [x] Add a CI job step running `dotnet test` in `build.yml` (before the Godot
      headless checks). Workflow-only change: bundle into this batch's PR, no
      separate PR.

### Verification Plan
- [x] `dotnet build` succeeds; `dotnet test` all green (4/4 tests pass).
- [x] All four headless checks PASS with unchanged numbers — seeded `--seed 4242`
      runs reproduce the pre-refactor baseline EXACTLY: gameplay
      passes=24/lifeLosses=4/houndBites=4/rounds=4; demo passes=32/lifeLosses=5/
      rounds=5/survivors=3; physics moved=4/4/speedViolations=0; catch
      houndBites=3/passes=0/rounds=3.
- [x] `dotnet build` clean under the new gate (0 warnings, 0 suppressions).

### Phase Summary
Complete 2026-12-15, behavior-identical. Every check reproduces the pre-refactor
baseline exactly (seeded runs — see Verification Plan). All 4 unit tests green;
build clean under the new analyzer gate.

What landed:
- `PlayerCommand` (`Scripts/Commands.cs`): move vector + pass/blink requests +
  aim/destination + tick stamp; binary-serializable (WriteTo/ReadFrom).
- ALL input flows through the sim's command queue. `MatchSimulation.Tick`
  consumes it via THREE drains that preserve the exact pre-refactor ordering:
  (1) a pre-tick drain (human input enqueued between frames executes at the same
  point the old Main applied it), (2) a per-contestant skill drain INSIDE
  `PlayerBrain.Steer` (`ConsumeSkillCommands` — the AI's pass/blink fire at the
  same tick point as the old inline `ExecutePass`/`DoTeleport` calls), (3) a
  move-command drain per AI iteration. Human pass/blink validation moved into the
  sim (`PassDenied` event drives the rate-limited blip).
- Net seam: `Snapshot()` / `ApplyInput()` / `IsAuthority` + `MatchConfig.Authority`.
- Main split into `AppFlow` (state machine) + `InputRouter`; Main = construction
  + wiring only.
- xUnit tests + the game csproj excludes `tests/` from its compile glob
  (Godot.NET.Sdk globs every .cs under the project folder).
- csproj hardening: `Directory.Build.props` (Recommended + warnings-as-errors).
  The sim data model's public fields were REFACTORED to `{ get; set; }`
  properties (user decision: fix, not suppress) and `SimArena.Contain` was
  restructured off `ref` (properties can't be passed by ref). Analyzer cleanups:
  CA1822 (static), CA1859 (narrowed texture return types), CA1305 (invariant
  culture), CA1805 (redundant default inits). Zero suppressions.
- CI: `build.yml` runs `dotnet test` before the Godot headless checks.
- Added a `--seed N` CLI flag (seeded match RNG) so the determinism gate is
  reproducible — the netcode (Phase 4) and campaign both rely on it.

Key decisions for continuing (zero-context notes):
- Commands are REQUESTS the sim validates (holder/cooldown gates). The
  host-authoritative netcode (Phase 4) feeds client commands through the SAME
  `ApplyInput` path — no new code paths.
- The AI's skill commands execute inside `Steer` (`ConsumeSkillCommands`). Do
  NOT collapse them into a tick-start-only drain — that shifts the AI pass a
  tick and changes the RNG sequence (the seeded numbers would drift).
- `SimArena.ContainPlayer/ContainHound` now copy → contain → write back (no
  `ref` on the properties). Keep that shape if you touch containment.
- Verification baseline is SEEDED: use `--seed 4242` to compare check numbers
  across refactors (the match RNG is otherwise time-based, so unseeded runs
  differ run-to-run by design).
- The test project is referenced by the game csproj's EXCLUSION (`tests/**`);
  keep it excluded or the game will try to compile the xUnit files.

---

## Phase 2: Renderer switch — Forward+ on desktop
Status: Complete (2026-12-15)

Small batch on its own. Keep every shader/material renderer-agnostic.

- [x] `project.godot`: `renderer/rendering_method="forward_plus"`,
      `renderer/rendering_method.mobile="gl_compatibility"`.
- [x] Export presets: Windows Desktop → Forward+ (the project default).
      Linux: see the note below — Godot 4 has NO per-preset desktop renderer
      override (per-platform selection is project-setting-based: `.mobile` /
      `.web`, plus runtime auto-fallback), so the Linux desktop export shares
      the Forward+ default and AUTO-FALLS BACK to Compatibility when Vulkan is
      absent. The Chromebook-ARM concern is the ANDROID export, which uses the
      `renderer/rendering_method.mobile="gl_compatibility"` override (no Android
      preset exists yet; the mobile setting is ready for one).
- [x] Enable debanding — `anti_aliasing/quality/use_debanding=true` (the key was
      verified against Godot 4.8: full path `rendering/anti_aliasing/quality/
      use_debanding`, a Bool). Forward+ renders in HDR; debanding is a cheap
      fullscreen post pass.
- [x] Shader pipeline-compilation stutter: the local Forward+ run was clean —
      no first-seconds hitching or shader warnings observed (no warm-up needed).
- [x] Headless checks still PASS (all four, identical seeded numbers — the
      renderer does not affect headless, but this confirms no scene-load errors).
- [x] Local visual sanity run with the console binary: Forward+ initialized on
      Vulkan ("Vulkan 1.4.315 - Forward+ - Using Device #0: AMD Radeon RX 6950
      XT"), demo ran clean; the 2D-canvas HUD (CanvasLayer) is renderer-agnostic.

### Verification Plan
- [x] All headless checks PASS (physics moved=4/4; gameplay passes=24/lifeLosses=4/
      houndBites=4/rounds=4; catch houndBites=3; demo passes=32/rounds=5 — all
      identical to the Phase 1 baseline at `--seed 4242`).
- [x] `dotnet build` + local exports: Windows export with Forward+ produced a
      working binary (ran the exported exe, `--demo`, exited cleanly code=0;
      data_* folder bundled). Linux export also succeeded (data_* bundled).

### Phase Summary
Complete 2026-12-15. The desktop renderer is now Forward+ with the mobile
Compatibility fallback + debanding enabled; every check and the local Forward+
run are clean.

What landed:
- `project.godot` `[rendering]`: `renderer/rendering_method="forward_plus"`,
  `renderer/rendering_method.mobile="gl_compatibility"` (unchanged), and
  `anti_aliasing/quality/use_debanding=true` (NEW).
- Verified the exact setting keys against Godot 4.8 before editing (the
  debanding key is the consolidated `quality/use_debanding` path, NOT
  `anti_aliasing/use_debanding`).
- Local run confirmed Forward+ on Vulkan with no errors/stutter; both export
  presets build (Windows + Linux, data_* folders bundled); the exported Windows
  exe runs cleanly.

Key facts for continuing (zero-context notes):
- Godot 4 renderer selection is RUNTIME + project-setting based: the desktop
  default (`renderer/rendering_method`), the `.mobile` / `.web` platform
  overrides, the `--rendering-method` CLI flag, and an automatic
  Vulkan→D3D12→Compatibility fallback when the backend is unavailable. There is
  NO per-export-preset desktop renderer key — Windows and Linux desktop both
  take the desktop default. Do NOT assume a "Linux preset → Compatibility"
  override exists; Linux desktop is Forward+ with auto-fallback.
- Chromebook ARM is served by the ANDROID export (mobile=gl_compatibility), not
  the Linux x86_64 export. If an explicit Linux→Compatibility is ever required,
  it needs two export configs or a launcher `--rendering-method` flag — not a
  preset key.
- The game is still 2D; Forward+ vs Compatibility look nearly identical for the
  current 2D canvas. The Forward+ payoff arrives with Phase 3 (3D conversion).
- Debanding key: `rendering/anti_aliasing/quality/use_debanding` (Bool).

---

## Phase 3: 3D conversion (sub-batches, one release each)
Status: In progress — 3a COMPLETE (2026-12-15); 3b/3c pending

The simulation stays 2D-planar; only the view layer becomes 3D. Mapping:
sim `(x, y)` → world `(x, 0, y)` at every view boundary (`Scripts/ViewSpace.cs`).

### 3a — Node3D conversion + placeholder geometry
- [x] Convert all view adapters: `ArenaView`, `PlayerView`, `FelhoundView`,
      `FelStoneView`, `HoundBody`, `MenuAttract` → `Node3D`; `Main` + `Main.tscn`
      → `Node3D`. UI stays canvas (Hud/Overlay/MenuScreen/SettingsScreen/
      TouchStick/Pads are already `CanvasLayer` — screen-space UI over the 3D
      viewport is the standard pattern; "3D UI as needed" resolved as "keep UI
      canvas"). `CircleBlob` deleted (replaced by 3D primitives).
- [x] Placeholder 3D primitives: capsule body + nose sphere (players), sphere
      hound + snout + eyes, sphere stone + glow + comet-head; colors preserved
      from `PlayerTable`/view constants. New `Ring3D` helper (ArrayMesh arc
      strip, unshaded + translucent) keeps the pass/blink/echo countdown rings
      with the SAME sweep-depletion readability. Name tags → `Label3D`
      billboards (the 2D marquee scrolling is deferred — roster names are all
      short; revisit in 3c if needed).
- [x] Arena: 3D ground discs (layered, no z-fighting) + torus wall rings;
      lava/dirt variants kept as material swaps (`ApplyVariant`).
- [x] Camera rig (`Scripts/CameraRig.cs`): `Camera3D` top-down 3/4 view (60°
      above the horizon, distance sized to frame the outer arena), Near=1/Far=
      4000 for depth precision. Also owns the screen→arena unprojection
      (`ProjectRayOrigin/Normal` → floor-plane intersection) the input router
      needs for mouse aim/blink/follow.
- [x] Basic lighting: one `DirectionalLight3D` + flat ambient/background
      `WorldEnvironment`; no shadows (Compatibility fallback stays viable).
- [x] Demo arc preview → pool of emissive spheres (fade reads as shrinking);
      stone comet trail → pool of additive-blend emissive spheres (the 3b
      ribbon/particle trail refines it). Menu attract moved into the 3D world
      (flies over the arena disc, visible through the translucent menu
      backdrop); `VisualOptions.Antialiased` repurposed to viewport MSAA 3D.
- [x] Headless checks: all four PASS; seeded `--seed 4242` reproduces the
      Phase 1 baseline EXACTLY (gameplay 24/4/4/4, demo 32/5/5/3, physics 4/4).
      `dotnet test` 4/4 green; build clean (0 warnings).

### 3b — Real assets + animation
- [ ] glTF models via Blender (player capsule, hound, felstone, arena props);
      import as `.glb`; keep poly counts low (Chromebook target).
- [ ] Move the elastic squash-and-stretch dressing into `AnimationPlayer`
      states (`run` / `bite` / `idle`); sim math stays, views animate from
      speed/pressure values.
- [ ] Positional audio: convert `Sfx` emitters to `AudioStreamPlayer3D` at
      world positions (procedural SFX kept — no audio assets).
- [ ] Stone flight trail: 3D ribbon/particle trail for the violet comet
      (renderer-agnostic: avoid volumetric fog / SSR which Compatibility lacks).

### 3c — Polish pass
- [ ] Shadows on the directional light (Forward+ desktop only; disable or
      simplify under Compatibility).
- [ ] Name tags → `Label3D` billboards or screen-space projection.
- [ ] Re-verify touch input paths still work (pads are canvas UI over the 3D
      viewport; confirm hit-testing under the new camera).

### Verification Plan (every sub-batch)
- [x] All four headless checks PASS (sim untouched — this is the regression gate).
- [x] `dotnet build` + `dotnet test` green; seeded determinism baseline intact.
- [ ] Local demo + normal play via the console binary; confirm the match plays
      identically (same timing/feel numbers as the pre-3D build). (Demo running;
      user playtest pending.)
- [x] Export Windows + Linux artifacts (both exit 0, data_* bundled); demo run
      for visual sanity (user confirming controls/arena).
- Each sub-batch = its own commit + batched release (small bump), per cadence rules.

### Phase Summary
_(write when phase completes)_

---

## Phase 4: Multiplayer (ENet, host-authoritative)
Status: Not started

Pattern (standard authoritative-server design): clients send **input commands**;
the host runs `MatchSimulation` and broadcasts **delta-encoded snapshots at
~30 Hz**; the local player uses **prediction + reconciliation** (ring buffer of
unacked commands, reset-and-replay on mismatch); remote entities use
**interpolation** (~2 snapshot intervals behind) with dead-reckoning fallback
(100–250 ms window) when snapshots arrive late. No `MultiplayerSynchronizer`
per-property RPCs — the deterministic sim serializes whole snapshots.

### 4a — Session + lobby
- [ ] `Scripts/Net/NetSession.cs`: ENet host/join via `MultiplayerAPI`
      (`ENetMultiplayerPeer.CreateServer/CreateClient`), peer-id assignment,
      lobby list UI (simple: host advertises, clients browse/join).
- [ ] Per-peer colors/names derived from peer id (reuse `PlayerTable` colors);
      player count = peer count (menu selection becomes host-only).
- [ ] Disconnect handling: peer drop → AI takeover or elimination (decide:
      AI takeover, keep match alive); host-quit → match ends.

### 4b — Sync loop
- [ ] Host: tick sim, build `Snapshot()`, delta-encode against each client's
      last-acked snapshot, send unreliable-ordered snapshots; receive client
      commands via reliable channel, enqueue into sim.
- [ ] Clients: run local prediction of own player's movement only; reconcile
      against snapshot acks; interpolate all other entities + hound + stone.
- [ ] Charge/blink/pass cooldowns validated host-side (commands are requests,
      not facts — rate-limit and validate).

### 4c — Determinism check
- [ ] Headless net-check: replay a recorded command log through
      `MatchSimulation.ApplyInput` and assert state equality (determinism
      regression gate for netcode).
- [ ] Two-instance local test (host + client on one machine, LAN port) —
      play a full match; verify no desync drift over 60 s.

### Verification Plan
- All headless checks + the new net-replay check PASS.
- Two-instance local match plays to completion, stats table matches the
  host's authority state.
- `dotnet test` still green.

### Phase Summary
_(write when phase completes)_

---

## Phase 5: Steamworks (only when the user decides to publish on Steam)
Status: Not started

- [ ] Decide GodotSteam path: GDExtension plugin 4.24 (Godot 4.8-compatible,
      standard export templates + shipped `steam_api64.dll`/`libsteam_api.so`)
      + community C# bindings (LauraWebdev GodotSteam_CSharpBindings, open
      beta, Godot 4.4+) OR Steamworks.NET directly. Spike both; pick one.
- [ ] Dev testing: `steam_appid.txt` (or app ID 480 SpaceWar) beside the exe;
      Steam client required at runtime.
- [ ] Swap the transport seam: ENet peer → Steam `connectP2P` /
      `createListenSocketP2P` (Networking Sockets class, relayed via SDR).
      The snapshot/command protocol is unchanged — this is the payoff of Phase 1.
- [ ] Lobbies: Steam matchmaking lobbies replace the manual lobby list.
- [ ] Steam features: achievements (sling kills, rounds survived, last-man-
      standing), stats, rich presence ("In match — N players"), overlay-friendly
      input actions.
- [ ] Steam export preset + release pipeline extension (release.yml gains a
      Steam-upload step only when publishing).

### Verification Plan
- Steam-init spike runs under app ID 480 in dev; P2P connect between two
  Steam-launched instances succeeds (relay path).
- All headless checks + net-replay check still PASS after the transport swap.

### Phase Summary
_(write when phase completes)_

---

## Final Recap
_(write when all phases complete)_

## Deployment Plan
_(write when all phases complete — expected: GitHub releases per batch as today,
plus Steam release steps once Phase 5 lands)_