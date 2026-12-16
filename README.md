# Hungry Hungry Fellhounds

A Godot 4.8 (.NET/C#) **replica** of the Warcraft III custom map **"Hungry
Hungry Felhounds"** — and nothing else: in Death's gladiator arena, contestants
must keep **passing the felstone** — the ravenous felhound is drawn to its
power and chases whoever carries it. Last one standing goes home; the rest
spend eternity in hell.

Built with the **Compatibility (GL) renderer**, so it runs on old GPUs, ARM
devices and Chromebooks, and plays with both **keyboard and touch** input.

## Status & roadmap

- The game is **local play only** for now — no networking yet.
- The current focus is **mechanics fidelity**: replicating the original map's
  movement, pass and charge behaviour as faithfully as possible, measured
  against the reference footage and the recovered map data.
- **Multiplayer and 3D are planned for later phases** — mechanics come first.
- The goal: a proper replica that's **as fun to play as the original**.

## How to play

- Up to **8 contestants** (4 by default — cycle in the menu with `P`, or
  `--players 1..8`) in a true-circle arena with a hound-only band beyond the
  wall.
- Each round opens with a **3-2-1 countdown**: everyone picks a position while
  the hound waits at its spawn. At **GO** a random survivor is revealed as the
  carrier holding the **felstone** (the glowing orange orb).
- The **felhound chases the carrier** — it aims at the stone itself (held or
  mid-flight, so passes are interceptable) and is faster than any runner. You
  cannot outrun it forever.
- **Pass the stone** to another contestant: the stone waits a beat at the
  thrower (a human-reaction wind-up, scaled by difficulty), then flies as a
  **straight constant-speed throw** — one fixed speed set above the hound's
  Kamehameha peak, so the stone always outruns even the ×2 burst — leading a
  running receiver, trailed by a glowing violet **comet trail**. Pass at the
  exact right moment (hound at your heels) and it must re-cross the arena —
  that's the *sling*.
- While you **hold** the stone the hound winds up its **KAMEHAME-HAAA charge**,
  but it only speeds up **slightly** while charging (up to ×1.15, shown as a
  live counter above the hound). Its **real speed is unleashed when you pass**:
  the hound spikes to ×2.00 toward the new carrier with a "HAAA" blast, then
  **ramps back down toward base over ~1.5 s** — a catch does not cut it short
  (the stone moves too fast for that); each new pass re-spikes it.
- Every throw starts a **1.1 s pass cooldown**: while the countdown ring runs
  around the carrier you **cannot pass again** — run and hope it ends (the
  ring vanishing = ready to pass).
- Every contestant also has a **teleport blink** (10 s cooldown): jump straight
  to the cursor (mouse modes) or blink along your steering direction (touch /
  keyboard-only) — a quick way out of a tight spot. The violet ring counts the
  cooldown down; AI carriers blink away from the hound as an emergency reflex.
- The hound gets **faster during the round**, and every new round starts faster.
- **Bitten**: lose a life. Three lives each. At zero lives you're eliminated.
  There is **no round timer** — the match is last-man-standing.
- **Last contestant standing wins the match.** The instant the last rival is eliminated the match is decided, but a **victory beat** keeps the game running ~1 s so the winner's survival time ends up strictly the longest — they *tamed the hound* — before the score screen.
- **Game-over stats table**: the score screen lists every contestant's per-match stats — **passes**, **catches**, **longest / total stone hold**, **survival time** (live play only; the 3-2-1 countdown doesn't count), **blinks** and **sling kills** (throws made while the hound was within range, redirecting its chase). The winner is lit on top; the rest follow sorted by survival time — the order they fell.

### Main menu

The game opens on a proper **main menu** with big buttons for mouse *and*
touch: **PLAY**, **WATCH DEMO** (all-AI), **CAMPAIGN**, **REPLAYS**, live
**Difficulty** and **Players** cycle buttons, **SETTINGS** and **QUIT**. Each
button also has a keyboard alias (shown on its label); `Esc` bails back to the
menu from anywhere.

**SETTINGS** opens a sub-menu with three categories: **Controls** (cycle the
input scheme — see below), **Graphics** (the smooth-edges toggle) and
**Replays** (the auto-save toggle). All choices persist across restarts.

### Replays

Every finished match is **saved as a replay** (auto-save ON by default —
toggle it in Settings > Replays; when OFF the game-over screen asks
"Save replay?" and `Space` saves it). The last **20** are kept, oldest evicted.

A replay is an **input-log replay**: only the human's commands are recorded
(a few KB); the re-run re-runs the real seeded simulation, so the AI
re-decides identically and every beat, sound effect and stat works for free.
The match is **seeded by construction**, and the gameplay self-check carries a
**determinism gate** — it re-runs its own recorded match in a fresh sim and
asserts identical final stats, so a replay that ever diverges reds the build.

Watch one from the menu's **REPLAYS** entry (or `R`): the list shows date /
players / winner / duration per saved match — pick one (click, or arrows +
`Space`) and it re-plays; `Esc` returns to the menu. Headless:
`--replay=PATH` re-runs a saved file and prints `REPLAY CHECK: PASS/FAIL`.

**CAMPAIGN** is the seeded procedural ladder: one seed per level defines its
challenge (a rolled difficulty profile, fewer lives and shorter rounds on
higher rungs), and progress persists in `user://campaign.json`. Groundwork
stage: the level pick and saved progress are wired, but a campaign run still
plays with the menu's picks — the per-level parameters land in the campaign
phase.

### Controls

You pick the control scheme in **Settings > Controls** (it persists, and the
menu hint + HUD status card always show what the selected scheme does). Touch
mode is forceable on any device — the stick and pads appear even on a desktop.

| Mode | Move | Pass | Blink | Aim |
|---|---|---|---|---|
| **Keyboard + mouse** (desktop default) | `WASD` / arrow keys | `Space` or left-click — the stone goes to the contestant closest to the cursor | `E` or right-click — jumps to the cursor | mouse cursor (aim only — the mouse never steers) |
| **Keyboard only** | `WASD` / arrow keys | `Space` | `E` — blinks along your move direction | along your facing |
| **Mouse only** | move toward the mouse cursor (idles inside a 40 px dead zone) | left-click — closest to the cursor | right-click — jumps to the cursor | mouse cursor |
| **Touch** | drag the **stick** (bottom-left) — analog: deflection = speed | tap the **PASS** pad (bottom-right) | tap the **BLINK** pad (beside PASS) — along your facing | along your facing |

Menu keys: `Tab` cycles AI difficulty (Easy → Normal → Hard → Procedural),
`P` cycles contestant count (4 → 8), `C` starts the campaign, `R` opens the
replays list, `Enter` watches the all-AI demo, `S` opens Settings,
`Esc` bails back to the menu — any time, including mid-match and from the
game-over screen.

### Command line

Run `--cli-help` for the full list. The headline flags:

| Flag | Effect |
|---|---|
| `--demo` | Launch **straight into the all-AI demo** (attract) mode, skipping the menu |
| `--replay=PATH` | Headless re-run of a saved replay file — prints `REPLAY CHECK: PASS/FAIL` (the determinism-gate tool) |
| `--difficulty easy\|normal\|hard\|procedural` | AI difficulty (default `normal`) |
| `--players 1..8` | Contestant count (default `4`) |
| `--round-time SECS` | Round time limit — default `0` = **last-man-standing** (no timer); the headless checks set it to resolve rounds fast |
| `--hound-mode seek\|intercept\|cutoff\|mix` | Hound pursuit label for the round (default `mix`; see below) |
| `--drift-feel` | Restore the legacy drifting hound carve (kite offset + scaled reaction delay) — the OG **committed chase is the default** |
| `--og-fidelity` | No-op alias (committed chase is already the default) |
| `--instant-pass` | Stone transfers instantly (OG item swap) instead of the thrown flight (default OFF) |
| `--telemetry[=path]` | Record motion telemetry to a CSV/JSONL (default OFF; bare flag writes `telemetry.csv`) |
| `--check-physics` / `--check-gameplay` / `--check-catch` / `--check-demo` | Headless self-checks (CI gates; budgets 6 s / 30 s / 20 s / 40 s game time; see below) |
| `--cli-help` | Print usage and quit |

> `--cli-help`, not `--help`/`-h`: the Godot engine consumes `--help`/`-h`
> before the game starts, so they never reach the game's argument parser.

### Difficulty model

The AI plays by the book — same rules as you — through a parameter profile:
movement speed, reaction time, pass-target smarts, steering jitter,
panic-fumble chance, and the hound's own speed multiplier.

| Profile | AI speed | Reaction | Target smarts | Jitter | Panic fumble | Hound speed |
|---|---|---|---|---|---|---|
| Easy | 82% | 0.45 s | 0.2 (near-safe handoffs) | 0.55 | 35% | ×0.8 |
| Normal | 100% | 0.22 s | 0.55 (blended) | 0.2 | 12% | ×1.0 |
| Hard | 108% | 0.10 s | 0.85 (best slings) | 0 | 2% | ×1.15 |

The carrier's pass is the shared skill moment for every profile: the carrier
**kites** the hound in a fixed-direction circle while its KAMEHAME-HAAA charge
builds, then **releases** — the charge hitting ×1.10, or the hound's estimated
time-to-bite dropping to 0.35 s, whichever comes first. The panic roll happens
once per release window: a fumble freezes the carrier for 0.4 s — that's how
weak AI gets bitten.

Throwing the stone starts a **pass cooldown** (a fixed 1.1 s skill cooldown):
while the countdown ring runs around the carrier you **cannot pass again** —
you run and hope it ends.
The intended rhythm is catch → kite → charge ready → cooldown done →
full-strength pass; the ring vanishing means the next pass is allowed.

Every contestant also carries a **teleport blink** (10 s cooldown): the human
jumps straight to the cursor (mouse modes) or blinks along the steering
direction (touch / keyboard-only), and the AI carriers blink away from the
hound's projected spot as an emergency reflex when the estimated time-to-bite
hits 0.5 s. Blinking is
disabled in the headless checks so the AI runs stay deterministic.

Pick difficulty in the menu (`Tab`), or headless: `--difficulty easy|normal|hard`.
Levels scale on top: each round the hound's base speed climbs.
Contestant count: 4 by default; `--players 1..8` scales the ring layout,
player table and HUD chips (headless checks accept it too).

A fourth menu slot — **Procedural** — re-rolls every parameter randomly between
the Easy and Hard bounds (seeded; the rolled seed is in the name), so no two
runs play the same. CLI: `--difficulty procedural`.

### Hound pursuit modes (labels)

The hound always locks onto the **felstone** — the aim follows the ball, held
or mid-flight, so passes can be intercepted. The old per-mode aim offsets were
removed when the hound became a true ball-chaser, so Seek / Intercept / CutOff /
Mix survive as **per-round labels** the HUD shows and difficulty weights
(Easy ≈ mostly Seek, Hard uses all three) — telemetry of the round's flavor,
not different run behaviours.

CLI: `--hound-mode seek|intercept|cutoff|mix` fixes the label; the HUD round
line shows it.

The hound's run keeps the frame-burst-analyzed WC3 feel — a fast, committed
run at the **felstone itself** (held or mid-flight). The **OG committed chase
is the default** (settled in the v0.6.3.0 batch after the og-behavior-clone
plan): no kite offset, near-instant redirect commit — the hound runs straight
at the ball and commits to new targets fast. The legacy drifting carve is now
an opt-in behind `--drift-feel`:

- **Speed**: base 310 u/s (faster than any runner's 275), +22 per round,
  +3.5 u/s per second within a round, × the difficulty multiplier, × the
  KAMEHAME-HAAA multiplier (slight build up to ×1.15 while held; ×2.00 spike
  on the pass that ramps down toward base over ~1.5 s).
- **Committed chase (default)**: heading points straight at the ball (kite 0;
  on a held stone the aim carries a small velocity lead — the convergence
  guard that keeps it from orbiting kiters); each pass commits the redirect
  near-instantly (a difficulty-scaled reaction delay, then a fast snap). Wide
  circling cannot lazy it out — the hound converges on kiters.
- **Drifting carve (`--drift-feel`, legacy)**: it runs where its body points —
  the heading turns toward the ball at a rate limit (floor 1.25 rad/s, turn
  radius capped at 200 px so it still converges at high speed). Wide, lazy
  turns; circling contestants can kite it. A 10° kite offset keeps every
  approach cutting slightly to one side, so the nose never fully locks.
- **Gaze decoupled from movement**: the drawn hound always rotates toward the
  ball instantly, wherever the body happens to be heading.
- **Sling snap**: each pass snaps the heading straight onto the new target.
  Under the KAMEHAME rework the redirect **arrives fast** — it starts at 85%
  of the unleashed speed and ramps up quickly (the pass-unleash is the lethal
  moment).
- **KAMEHAME-HAAA charge (two stages)**: while the stone is held, after 1.2 s
  of calm the charge climbs (+0.25/s) but caps at a **slight ×1.15** — only a
  small speed-up. A live multiplier counter floats above the hound (yellow →
  angry red); a rising hum + chant rides the build. When the stone is
  **passed**, the hound **unleashes its real speed** — spiking to ×2.00 toward
  the new carrier with a fast snap and a "HAAA" blast, then **ramping back down
  toward base over ~1.5 s**. A catch does not cut the burst short (the stone is
  passed/caught immediately, so a catch-reset would end it instantly) — it just
  decays on its own timer, and each new pass re-spikes it.
- **Bites are swept**: the bite tests the hound's whole movement segment
  (previous → current position), so it can't tunnel past the carrier at speed.
- **Elastic**: a spring-driven squash & stretch (underdamped — it wobbles and
  overshoots like jelly) purely visual, physics stay rigid-body correct; a
  bite fires a squash impulse that rebounds.
- **Demo only**: a dotted preview of the hound's own upcoming carve.

## Download & run

Grab the latest **Release** for your platform (Windows x64 / Linux x64).
Each archive is self-contained — the .NET runtime ships inside it:

- **Windows**: unzip, run `HungryHungryFellhounds.exe`
- **Linux** (also works on Chromebook Linux): unzip,
  `chmod +x HungryHungryFellhounds.x86_64`, then run it

## Building from source

Requirements:

- [Godot 4.8-stable **mono**](https://godotengine.org/download/archive/4.8-stable/) (the .NET build —
  the standard build cannot load C# scripts)
- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (Godot 4.8's minimum)

```powershell
# 1. Compile the C# scripts
dotnet build

# 2. Run the game (from the Godot install directory)
Godot_v4.8-stable_mono_win64_console.exe --path .
```

Headless self-checks used to gate every build. They quit themselves after their
game-time budget (counted in physics ticks — true game time, robust to headless
pacing); `--quit-after` is only a safety net — keep it far above the budget,
since headless idle fps varies wildly per machine (~130-300+) and a too-small
net kills the app before the check ever completes:

```powershell
# Physics (6 s game-time budget): contestants + hound stay in the arena,
# nobody NaNs, the stone tracks its carrier, speed caps respected
... --headless --path . --check-physics --quit-after 5000                  # -> PHYSICS CHECK: PASS

# Gameplay (30 s budget): all-AI autoplay — passes happen, rounds resolve, lives are lost;
# also re-runs its own recorded match in a fresh sim and asserts identical stats
# (the replay determinism gate)
... --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # -> GAMEPLAY CHECK: PASS

# Catch (20 s budget): forces a carrier to HOLD + kite — asserts the hound
# BITES within budget (anti-loop convergence gate)
... --headless --path . --check-catch --quit-after 60000                     # -> CATCH CHECK: PASS

# Demo training (40 s budget): all-AI demo mode with the containment watchdog —
# nobody escapes/disappears (violations must be 0), AI keeps passing + resolving rounds
... --headless --path . --check-demo --round-time 8 --difficulty hard --quit-after 90000  # -> DEMO CHECK: PASS
```

To watch the demo yourself (no check, no budget — it loops forever until you
close it): `--demo`.

To export desktop builds, the repo ships `export_presets.cfg` for
**Windows Desktop** and **Linux** (C# exports produce
`binary + .pck + data_*` — keep the `data_*` folder next to the binary).

## How releases work

- `dev` is the development branch; `main` is the shipping branch and is only
  updated via pull requests from `dev`.
- Every PR targeting `main` runs `.github/workflows/build.yml`: physics +
  gameplay + catch self-checks, then Windows + Linux exports uploaded as artifacts
  (no release is cut from PRs).
- A proper release is cut by tagging a commit on `main` (after merging a green
  `dev` PR). The playbook in `AGENTS.md` creates the lightweight tag on main's
  head through the GitHub API — no local tag push needed, and it keeps the
  no-direct-push-to-main convention.
- `.github/workflows/release.yml` re-runs the same gated pipeline and creates
  a real (non-prerelease) GitHub Release on the tag, with release notes
  generated from the commits since the previous tag. Release titles are the
  tag itself.
- The version lives in two places, kept in sync: `HungryHungryFellhounds.csproj`
  (`<Version>`) and `project.godot` (`application/config/version`).

## Project structure

```
scenes/Main.tscn        Main scene (game root)
Scripts/
  Main.cs               Game root: state machine, rounds + 3-2-1 countdown, lives, campaign entry
  CliOptions.cs         Typed command-line parsing (--demo/--difficulty/--players/--round-time/--hound-mode/
                        --drift-feel/--og-fidelity/--instant-pass/--telemetry/checks/--cli-help)
  MatchConfig.cs        Per-match knobs (difficulty, lives, round time, round intro) — campaign builds one per level
  CheckRunner.cs        Self-checks (physics 6 s / gameplay 30 s / catch 20 s / demo 40 s budgets), demo watchdog, speed-cap sampler
  Domain.cs             Shared vocabulary: lifecycle, hound pursuit modes, stone state (no circular includes)
  Balance.cs            Gameplay feel constants — one home for balance tuning
  AiProfile.cs          Difficulty model (Easy/Normal/Hard profiles + seeded Procedural rolls)
  ArenaView.cs          Arena view: true-circle play area + hound-only outer band; palette variants per round
  PlayerView.cs         Contestant view: body, name tag, holder glow, countdown rings, bite flash; input routing
  FelStoneView.cs       Felstone view: pulse visuals + the luminous violet comet trail while flying
  FelhoundView.cs       Felhound view: elastic squash & stretch, ball-facing gaze, charge label, demo arc preview
  Hud.cs                Life chips, carrier marker, round/difficulty, 3-2-1 countdown, status card
  MenuScreen.cs         Main menu: Play/Demo/Campaign/Replays/Difficulty/Players/Settings/Quit buttons
  SettingsScreen.cs     Settings sub-menu: Controls (input mode) + Graphics (smooth edges) + Replays (auto-save)
  ReplayListScreen.cs   Replays list: date/players/winner/duration per saved match, pick to watch
  Campaign.cs           Seeded procedural campaign levels + saved progress (groundwork)
  CircleBlob.cs         Runtime-drawn circles (optional edge anti-aliasing)
  Sfx.cs                Procedural sound effects — all synthesized at runtime, no audio assets
  VisualOptions.cs      Rendering options (smooth edges), persisted to user://settings.json
  InputOptions.cs       Input mode (Touch / Keyboard only / Keyboard+mouse / Mouse only), persisted to user://input.json
  Overlay.cs            Game-over screen + the per-match stats table (the main menu lives in MenuScreen.cs)
  TouchPads.cs          On-screen PASS + BLINK pads (built always; shown in Touch mode)
  TouchStick.cs         On-screen move joystick (built always; shown in Touch mode)
  Simulation/
    MatchSimulation.cs  Plain-C# rules engine: rounds, hound carve (committed chase / drift opt-in),
                        stone flight (constant-speed throw + wind-up), bites, containment
    PlayerBrain.cs      AI steering: flee/kite, hover, the carrier's charge-release loop, blink reflex
    SimState.cs         Gameplay state types (SimPlayer / SimStone / SimHound / SimArena) — no Godot nodes
    PlayerStats.cs      Per-contestant match stats (passes/catches/holds/survival time/blinks/sling kills)
  Telemetry/
    MotionTelemetry.cs  Motion telemetry ring buffer + event log, CSV/JSONL export (--telemetry, off by default)
  Replay/
    ReplayData.cs       One saved replay: config essentials + recorded commands + recorded final stats
    ReplayRecorder.cs   Records the HUMAN commands at the command seam (dedupe unchanged moves)
    ReplayFile.cs       user://replays/<timestamp>.bin format (versioned header), keep last 20
    ReplayFeeder.cs     Feeds recorded commands per tick (synthesizes the held move — dedup-safe)
    ReplayHarness.cs    Determinism gate: re-run a recorded match in a fresh sim, assert identical stats
    ReplayOptions.cs    Auto-save preference, persisted to user://replay.json
.github/workflows/
  build.yml             PR CI: checks + Win/Linux export artifacts
  release.yml           Tag-triggered proper release with commit-based notes
```

## Technical notes

- **Renderer**: Compatibility (GL) — lightest footprint, works on old ARM GPUs.
- **Stretch**: `canvas_items` + `aspect: expand`, landscape — the arena stays
  visible on phone/tablet/Chromebook aspect ratios.
- **Movement**: `CharacterBody2D` + `MoveAndSlide`, acceleration-limited
  velocity (contestants ramp up at 2600 px/s² and coast to a stop instead of
  snapping), wrap-safe smoothed facing. **No collision shapes anywhere**: the
  true-circle arena has no wall bodies — containment is exact radial
  projection (bodies slide along the wall), contestants move *through* each
  other by design, and the hound's bite is a swept distance test. The teleport
  blink is a position jump (velocity untouched), projected back inside the
  play circle.
- **Polished physics**: the hound defaults to the OG committed chase (straight
  heading at the ball, near-instant redirect commit); `--drift-feel` restores
  the legacy rate-limited drifting arcs (radius capped at 200 px). The drawn
  gaze tracks the ball instantly either way, decoupled from the movement
  heading; charge-scaled pass-snap speed recovery. the physics
  check samples speed caps every frame, so momentum regressions fail the build.
  The speed-cap guard fails only on *sustained* overshoot (>8 ticks): rare
  engine-level velocity transients self-heal within a few ticks and must not
  red the build. (No interpenetration assertion — contestants pass through
  each other by design.)
- **Arena**: a mathematically true circle drawn as layered filled circles (no
  polygon chords anywhere) plus a hound-only band beyond the wall. The
  floor/wall palette rotates per round (grass / ice / lava / dirt), mirroring
  the reference footage's arena variety — visual only, physics unchanged.
  Bites flash the victim red as feedback.
- **AI**: reaction-cadence decisions — carriers steer from the hound's
  **last-seen** spot (human perception lag), flee it and **kite** it in a
  fixed-direction circle while its charge builds, releasing at charge
  ≥ ×1.10 or time-to-bite ≤ 0.35 s: the emergency sling fires immediately as
  a fast reflex, the planned one after a short scaled delay (panic fumbles
  per profile). The hound likewise commits to redirects with a difficulty-
  scaled reaction delay. Non-carriers hover near the carrier at standoff
  distance, spread out, and dodge walls. Human passes aim at the contestant
  closest to the mouse cursor. Carriers also **blink away from the hound** as
  an emergency teleport reflex when time-to-bite ≤ 0.5 s (disabled in the
  headless checks).
- **Audio**: procedural sound effects — everything synthesized at runtime (no
  audio assets): pass whoosh, a dull denied blip on a pass (or blink) attempted
  during its cooldown, a bright your-catch chime vs. a muted others'-catch thud,
  the charge hum + chant riding the hound, the "HAAA" blast at the charge peak,
  and a warp chirp for the teleport blink. All through an "SFX" bus with reverb; the 2D
  listener is pinned to the arena centre (there is no camera). Headless dummy
  driver = silent no-ops.
- **Rendering**: runtime-drawn circles (`CircleBlob`) with optional edge
  anti-aliasing — the Compatibility renderer has no 2D MSAA, so the feather
  comes from the draw parameter; the menu's **Smooth edges** toggle persists
  to `user://settings.json`. Draw output is engine-cached: the feather
  geometry is generated once per state change, not per frame.
- **Campaign**: groundwork — `Campaign.cs` defines seeded procedural levels
  (rolled difficulty profile, lives, round budget, pinned arena variant per
  rung) and persists progress in `user://campaign.json`; the menu entry and
  `C` key are wired, per-level match parameters land in the campaign phase.
- **Input modes**: the control scheme is a persisted preference
  (`InputOptions.cs`, `user://input.json`) cycled in Settings > Controls —
  Touch, Keyboard only, Keyboard + mouse (desktop default), Mouse only.
  Move / pass / blink / aim route by the selected mode in `Main`; the menu
  hint and the HUD status card show the selected mode's controls. Touch mode
  is forceable on any device (no hardware check).
- **Touch**: the PASS pad is a `TouchScreenButton` bound to the same `pass_p1`
  input action as the Space key, and the BLINK pad is bound to `teleport_p1`
  (same as the E key) — one code path for both. The move joystick
  (`TouchStick.cs`) is analog (deflection magnitude = speed) and feeds the same
  human-input path as the keyboard; it only listens for touches during play, so
  menu taps always reach the overlay. Both are built on every device and hug
  the viewport corners; they are shown only while the input mode is Touch and
  the match is live.
- **No escapes / no disappearances**: every contestant runs a per-frame
  containment watchdog (`Player.ContainmentWatchdog`) — a NaN position resets
  to the arena centre, anything outside the arena is clamped back in, and a
  living contestant that somehow goes invisible is restored; each correction is
  logged. The demo-mode watchdog and the headless checks assert the same
  invariants continuously.
- **Demo mode (AI training)**: an all-AI spectator mode (the menu's **WATCH
  DEMO** button / `Enter`; loops after game
  over; `Space` / `Enter` / `Esc` leave it). Demo-only teaching aid: a dotted
  preview of the hound's own upcoming carve. Launch it directly from the
  command line with `--demo`. A once-per-second watchdog verifies every living
  contestant and the hound is present, visible and inside the arena, logging a
  telemetry line every 10 s. Headless: `--check-demo` runs it for a 40 s
  game-time budget and exits `DEMO CHECK: PASS/FAIL` — the 2D scene is the
  validation stand-in for the (future) 2D-coordinate game, so the same AI +
  watchdog harness trains and gates it.
