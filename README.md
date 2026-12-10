# Hungry Hungry Fellhounds

A Godot 4.7.2 (.NET/C#) clone of the Warcraft III custom map **"Hungry Hungry
Felhounds"**: in Death's gladiator arena, contestants must keep **passing the
felstone** — the ravenous felhound is drawn to its power and chases whoever
carries it. Last one standing goes home; the rest spend eternity in hell.

Built with the **Compatibility (GL) renderer**, so it runs on old GPUs, ARM
devices and Chromebooks, and plays with both **keyboard and touch** input.

## How to play

- 4 contestants in a top-down arena. One of them starts each round holding the
  **felstone** (the glowing orange orb).
- The **felhound chases the carrier** — and it is faster than any runner. You
  cannot outrun it forever.
- **Pass the stone** to another contestant: the moment the stone leaves a hand,
  the hound retargets the new carrier. Pass at the exact right moment (hound at
  your heels) and it must re-cross the arena — that's the *sling*.
- The hound gets **faster during the round**, and every new round starts faster.
- **Bitten** (or holding the stone too long — idling burns you): lose a life.
  Three lives each. At zero lives you're eliminated.
- **Last contestant standing wins the match.**

### Main menu

The game opens on a proper **main menu** with big buttons for mouse *and*
touch: **PLAY**, **WATCH DEMO** (all-AI), **CAMPAIGN**, plus live **Difficulty**
and **Players** cycle buttons and **QUIT**. Each button also has a keyboard
alias (shown on its label). The demo additionally auto-starts after 25 s idle.

### Controls

| Input | Action |
|---|---|
| `WASD` / arrow keys | Move (P1) |
| `Space` | Pass the felstone (when you carry it) / start / restart |
| `Tab` (menu) | Cycle AI difficulty: Easy → Normal → Hard → Procedural |
| `P` (menu) | Cycle contestant count: 4 → 8 |
| `C` (menu) | Start the campaign at the next unlocked level |
| `Enter` (menu) | Watch the all-AI **demo** (also auto-starts after 25 s idle) |
| Drag the **stick** (bottom-left, touch devices) | Move (P1) — analog: deflection = speed |
| Tap the **PASS** pad (bottom-right, touch devices) | Pass / start / restart (hidden while the menu is up) |

### Command line

Run `--cli-help` for the full list. The headline flags:

| Flag | Effect |
|---|---|
| `--demo` | Launch **straight into the all-AI demo** (attract) mode, skipping the menu |
| `--difficulty easy\|normal\|hard\|procedural` | AI difficulty (default `normal`) |
| `--players 1..8` | Contestant count (default `4`) |
| `--round-time SECS` | Round time limit (default `45`) |
| `--hound-mode seek\|intercept\|cutoff\|mix` | Hound pursuit mode (default `mix`) |
| `--check-physics` / `--check-gameplay` / `--check-demo` | Headless self-checks (CI gates; see below) |
| `--cli-help` | Print usage and quit |

> `--cli-help`, not `--help`/`-h`: the Godot engine consumes `--help`/`-h`
> before the game starts, so they never reach the game's argument parser.

### Difficulty model

The AI plays by the book — same rules as you — through a parameter profile:
movement speed, reaction time, pass-timing threshold, hound prediction and
pass-target smarts, plus the hound's own speed multiplier.

| Profile | AI speed | Reaction | Pass trigger | Target smarts | Hound speed |
|---|---|---|---|---|---|
| Easy | 82% | 0.45 s | 150 px | 0.2 (near-safe handoffs) | ×0.8 |
| Normal | 100% | 0.22 s | 220 px | 0.55 (blended) | ×1.0 |
| Hard | 108% | 0.10 s | 300 px | 0.85 (best slings) | ×1.15 |

Pick difficulty in the menu (`Tab`), or headless: `--difficulty easy|normal|hard`.
Levels scale on top: each round the hound's base speed climbs.
Contestant count: 4 by default; `--players 1..8` scales the ring layout,
player table and HUD chips (headless checks accept it too).

A fourth menu slot — **Procedural** — re-rolls every parameter randomly between
the Easy and Hard bounds (seeded; the rolled seed is in the name), so no two
runs play the same. CLI: `--difficulty procedural`.

### Hound pursuit modes

The hound's basic behaviour is a straight-line chase at the carrier (the WC3
map's behaviour). Skill variants are mixed per round and weighted by
difficulty:

| Mode | Behaviour |
|---|---|
| Seek | straight line at the carrier |
| Intercept | aims ahead of the carrier's velocity (predictive chase) |
| CutOff | aims past the carrier toward the walls, herding them into corners |
| Mix | default: rolls per round (Easy ≈ mostly Seek, Hard uses all three) |

CLI: `--hound-mode seek|intercept|cutoff|mix`; the HUD shows the round's mode.

The hound's run was measured from the reference footage (tilt-corrected) and
tuned to match the base game: **constant speed (~250–300 u/s) with the heading
re-aimed every tick** at the **felstone itself** (drawn to its dark energy —
the aim follows the ball, held or mid-flight, so passes can be intercepted).
Direction changes are **rate-limited carves** (never instant strafes): the
heading turns toward the ball at a rate that caps the turn radius at ~110 px —
≈0.15–0.16 of the arena width, matching the footage's gentle continuous curve
(~66°/s, no snap corners, no orbit). The aim is near-straight (2° kite offset),
so kiting comes from circling the carrier against the turn-rate lag rather than
a permanent side-cut. After a pass the hound **converges head-on at
near-constant speed** (heading snap, near-immediate speed restart). The **body
rotates organically** (always faces the ball) independent of the movement
heading. It is also **elastic**: a spring-driven squash & stretch (underdamped —
it wobbles and overshoots like jelly) purely visual, physics stay rigid-body
correct, and a bite fires a squash impulse that rebounds.

## Download & run

Grab the latest **Release** for your platform (Windows x64 / Linux x64).
Each archive is self-contained — the .NET runtime ships inside it:

- **Windows**: unzip, run `HungryHungryFellhounds.exe`
- **Linux** (also works on Chromebook Linux): unzip,
  `chmod +x HungryHungryFellhounds.x86_64`, then run it

## Building from source

Requirements:

- [Godot 4.7.2-stable **mono**](https://godotengine.org/download) (the .NET build —
  the standard build cannot load C# scripts)
- [.NET SDK 8.0](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
# 1. Compile the C# scripts
dotnet build

# 2. Run the game (from the Godot install directory)
Godot_v4.7.2-stable_mono_win64_console.exe --path .
```

Headless self-checks used to gate every build. They quit themselves after their
game-time budget; `--quit-after` is only a safety net — keep it far above the
budget, since headless idle fps varies wildly per machine (~130-300+) and a
too-small net kills the app before the check ever completes:

```powershell
# Physics: contestants + hound stay in the arena, nobody NaNs, the stone tracks its carrier
... --headless --path . --check-physics --quit-after 5000                  # -> PHYSICS CHECK: PASS

# Gameplay: all-AI autoplay for 22 s — passes happen, rounds resolve, lives are lost
... --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # -> GAMEPLAY CHECK: PASS

# Demo training: all-AI demo mode for 30 s with the containment watchdog —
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
  gameplay self-checks, then Windows + Linux exports uploaded as artifacts
  (no release is cut from PRs).
- A proper release is cut by pushing a version tag:

  ```powershell
  git tag v0.1.0.0 <commit-on-main>
  git push origin v0.1.0.0
  ```

  `.github/workflows/release.yml` re-runs the same gated pipeline and creates
  a real (non-prerelease) GitHub Release on the tag, with release notes
  generated from the commits since the previous tag. Release titles are the
  tag itself.
- The version lives in two places, kept in sync: `HungryHungryFellhounds.csproj`
  (`<Version>`) and `project.godot` (`application/config/version`).

## Project structure

```
scenes/Main.tscn        Main scene (game root)
Scripts/
  Main.cs               Game root: state machine, rounds, passes, lives
  CliOptions.cs         Typed command-line parsing (--demo/--difficulty/--players/--round-time/--hound-mode/checks/--cli-help)
  MatchConfig.cs        Per-match knobs (difficulty, lives, round time) — campaign builds one per level
  CheckRunner.cs        Self-checks (physics/gameplay/demo), demo watchdog, physics-quality sampler
  Arena.cs              Table bounds, walls, floor
  Player.cs             Movable contestant: keyboard + AI steering, lives, carrier state
  FelStone.cs           The hot-potato felstone: held / flying, pulse visuals
  Felhound.cs           The chaser: seeks the carrier, speed ramps, bites
  AiProfile.cs          Difficulty model (Easy/Normal/Hard parameter profiles)
  Hud.cs                Life chips, carrier marker, round/difficulty, round timer
  MenuScreen.cs         Main menu: Play/Demo/Campaign/difficulty/players/quit buttons
  Overlay.cs            Game-over screen (the main menu lives in MenuScreen.cs)
  TouchPads.cs          On-screen PASS pad (touch devices only)
  TouchStick.cs         On-screen move joystick (touch devices only)
.github/workflows/
  build.yml             PR CI: checks + Win/Linux export artifacts
  release.yml           Tag-triggered proper release with commit-based notes
```

## Technical notes

- **Renderer**: Compatibility (GL) — lightest footprint, works on old ARM GPUs.
- **Stretch**: `canvas_items` + `aspect: expand`, landscape — the arena stays
  visible on phone/tablet/Chromebook aspect ratios.
- **Movement**: `CharacterBody2D` + `MoveAndSlide` with circular collision
  shapes (without a shape child, bodies would phase through the walls).
- **Polished physics**: acceleration-limited velocity (contestants ramp up and
  coast to a stop instead of snapping), turn-rate-limited hound (it arcs
  instead of making instant 180s), wrap-safe smoothed facing; the physics
  check samples speed caps and body interpenetration (>4 px overlap) every
  frame, so momentum regressions fail the build. The speed-cap guard fails only
  on *sustained* overshoot (>8 ticks): rare engine-level velocity transients
  self-heal within a few ticks and must not red the build.
- **Arena variants**: the floor/wall palette rotates per round (grass / ice /
  lava / dirt), mirroring the reference footage's arena variety — visual only,
  physics unchanged. Bites flash the victim red as feedback.
- **AI**: reaction-cadence decisions — carriers flee the hound's *future*
  position and pass on a profile-timed trigger; non-carriers hover near the
  carrier at standoff distance, spread out, and dodge walls.
- **Touch**: the PASS pad is a `TouchScreenButton` bound to the same `pass_p1`
  input action as the Space key — one code path for both. The move joystick
  (`TouchStick.cs`) is analog (deflection magnitude = speed) and feeds the same
  human-input path as the keyboard; it only listens for touches during play, so
  menu taps always reach the overlay. Both controls are created only on touch
  devices and hug the viewport corners at any aspect ratio.
- **No escapes / no disappearances**: every contestant runs a per-frame
  containment watchdog (`Player.ContainmentWatchdog`) — a NaN position resets
  to the arena centre, anything outside the arena is clamped back in, and a
  living contestant that somehow goes invisible is restored; each correction is
  logged. The demo-mode watchdog and the headless checks assert the same
  invariants continuously.
- **Demo mode (AI training)**: an all-AI spectator mode (the menu's **WATCH
  DEMO** button / `Enter`, or auto-start after 25 s idle; loops after game
  over). Launch it directly from the command line with `--demo`. A
  once-per-second watchdog verifies every living contestant and the hound is
  present, visible and inside the arena, logging a telemetry line every 10 s.
  Headless: `--check-demo` runs it for a 30 s game-time budget and exits
  `DEMO CHECK: PASS/FAIL` — the 2D scene is the validation stand-in for the
  (future) 2D-coordinate game, so the same AI + watchdog harness trains and
  gates it.
