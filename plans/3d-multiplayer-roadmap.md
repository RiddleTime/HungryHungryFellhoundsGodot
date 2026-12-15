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
Status: Not started

Goal: build the seams multiplayer needs before any feature work. No behavior
changes; all checks must pass with identical numbers.

- [ ] Add `PlayerCommand` value type (move vector, pass request, blink request,
      tick timestamp, serializable) in a new `Scripts/Net/` or `Scripts/Commands.cs`.
- [ ] Route ALL input through commands: human input (keyboard/mouse/touch),
      `PlayerBrain` AI decisions, and CLI/check modes each emit `PlayerCommand`
      instances into the sim; `MatchSimulation.Tick` consumes a command queue.
      Behavior must be identical (same check results, same numbers).
- [ ] Add the net seam to `MatchSimulation`: `Snapshot()` (serializable state
      struct: player transforms, holder, hound position/velocity, round state)
      and `ApplyInput(playerIndex, command)`. Authority (host vs solo) becomes
      a `MatchConfig`/runtime flag, not new code paths.
- [ ] Split `Main.cs`: extract (a) the app state machine (Menu/Playing/Demo/GameOver
      transitions + round-intro/bite/victory beat timers), (b) the input router,
      (c) HUD wiring. Main shrinks to construction + wiring only.
- [ ] Add an xUnit test project (`tests/HungryHungryFellhounds.Tests`) covering
      pure math: bite swept-segment detection, `MoveToward` speed cap,
      `PlayerBrain` release thresholds, RNG determinism (same seed → same match).
      Reference the Godot assemblies so `Vector2`/`Mathf` work.
- [ ] csproj hardening: `Directory.Build.props` with
      `<AnalysisMode>Recommended</AnalysisMode>` + `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
      (fix or suppress existing warnings first — do not let them block the batch).
- [ ] Add a CI job step running `dotnet test` in `build.yml` (before the Godot
      headless checks). Workflow-only change: bundle into this batch's PR, no
      separate PR.

### Verification Plan
- `dotnet build` succeeds; `dotnet test` all green.
- All four headless checks PASS with unchanged numbers (compare check output
  against the pre-refactor run — same PASS lines, same stat values).
- Local demo run (`Start-Process $godot -ArgumentList '--path','.','--demo'`)
  plays identically to v0.6.7.0.
- CI: PR run green (build + checks + exports).

### Phase Summary
_(write when phase completes)_

---

## Phase 2: Renderer switch — Forward+ on desktop
Status: Not started

Small batch on its own. Keep every shader/material renderer-agnostic.

- [ ] `project.godot`: `renderer/rendering_method="forward_plus"`,
      `renderer/rendering_method.mobile="gl_compatibility"`.
- [ ] Export presets: Windows Desktop → Forward+; **Linux preset → Compatibility**
      (Chromebook ARM has poor/no Vulkan); keep the Android preset on Compatibility.
- [ ] Enable debanding (Rendering > Anti Aliasing > Use Debanding) — Forward+
      renders in HDR and banding shows on untextured materials.
- [ ] Check shader pipeline-compilation stutter: Forward+ lacks ubershader
      precompilation defaults tuning; verify no first-seconds hitching in the
      local demo; if present, add precompiled shader variants or warm-up later
      (do not block the batch on it).
- [ ] Confirm the headless checks still PASS (headless has no renderer, but
      verify no scene-load errors under the new settings).
- [ ] Local visual sanity run with the console binary; confirm the 2D-canvas HUD
      still renders correctly over Forward+ (CanvasLayer semantics unchanged).

### Verification Plan
- All headless checks PASS.
- `dotnet build` + local exports: Windows export with Forward+ produces a working
  binary (`Start-Process` the exported exe, play a round).
- Linux export preset overrides verified to still be Compatibility
  (inspect the exported project settings / run the artifact if possible).

### Phase Summary
_(write when phase completes)_

---

## Phase 3: 3D conversion (sub-batches, one release each)
Status: Not started

The simulation stays 2D-planar; only the view layer becomes 3D. Mapping:
sim `(x, y)` → world `(x, 0, y)` at every view boundary.

### 3a — Node3D conversion + placeholder geometry
- [ ] Convert all view adapters: `ArenaView`, `PlayerView`, `FelhoundView`,
      `FelStoneView`, `HoundBody`, `CircleBlob`, `MenuAttract`, `TouchStick/Pads`
      HUD anchors, `Hud`, `Overlay`, menu screens → `Node3D` / 3D UI as needed.
- [ ] Replace `CircleBlob` shapes with placeholder 3D primitives (spheres /
      capsule players, cone-snout hound) — colors preserved from `PlayerTable`.
- [ ] Arena: 3D ground plane + cylindrical wall ring; lava/dirt variants kept
      as material swaps (no new geometry yet).
- [ ] Camera rig: `Camera3D` top-down 3/4 view framing the whole arena
      (preserve the current "whole arena visible" readability); set Near/Far
      for depth precision (avoid z-fighting).
- [ ] Basic lighting: one `DirectionalLight3D` + ambient; no shadow-heavy setup
      yet (keep Compatibility fallback viable).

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
- All four headless checks PASS (sim untouched — this is the regression gate).
- `dotnet build`; local demo + normal play via the console binary; confirm the
  match plays identically (same timing/feel numbers as the pre-3D build).
- Export Windows + Linux artifacts; launch both; visual sanity.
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