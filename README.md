# Hungry Hungry Fellhounds

A lightweight clone of *Hungry Hungry Hippos*: four hungry fellhounds snap at
marbles in a central arena — the hound that hauls back the most marbles wins.

Built with **Godot 4.7.2 (.NET / C#)** using the **Compatibility (GL) renderer**,
so it runs on old GPUs, ARM devices and Chromebooks, and plays with both
**keyboard and multi-touch** input.

## How to play

- You vs 3 AI fellhounds in a top-down arena with 24 marbles.
- **Chomp**: your fellhound lunges toward the arena centre and grabs any
  marbles in its mouth, then hauls them back to score.
- **Win**: first to **20 marbles**, or the highest score when the **90 s**
  timer runs out.

### Controls

| Input | Action |
|---|---|
| `Space` (desktop) | Chomp / start / restart |
| Tap the **CHOMP** pad (bottom-right, touch devices) | Chomp / start / restart |

## Download & run

Grab the latest **Release** for your platform (Windows x64 / Linux x64).
Each archive is self-contained — the .NET runtime ships inside it, so there
is nothing else to install:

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

# 3. Or run headless smoke tests (no window)
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path . --quit-after 120
```

Headless self-checks used to gate every build:

```powershell
# Physics: 24 marbles settle, none escape the arena, most of them move
... --headless --path . --check-physics --quit-after 400      # -> PHYSICS CHECK: PASS

# Gameplay: 15 s all-AI autoplay, everyone scores
... --headless --path . --check-gameplay --target-score 100 --time-limit 9999 --quit-after 1200
                                                              # -> GAMEPLAY CHECK: PASS
```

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
  git tag v0.0.0.1 <commit-on-main>
  git push origin v0.0.0.1
  ```

  `.github/workflows/release.yml` re-runs the same gated pipeline and creates
  a real (non-prerelease) GitHub Release on the tag, with release notes
  generated from the commits since the previous tag.
- The version lives in two places, kept in sync: `HungryHungryFellhounds.csproj`
  (`<Version>`) and `project.godot` (`application/config/version`).

## Project structure

```
scenes/Main.tscn        Main scene (game root)
Scripts/
  Main.cs               Game root: state machine, spawning, HUD wiring, self-checks
  Arena.cs              Table bounds, walls, floor
  Marble.cs             RigidBody2D marble (CCD enabled, damped, bouncy)
  Fellhound.cs          Chomp state machine (idle/extend/retract), sweep-grab, AI
  Hud.cs                Score chips + countdown
  Overlay.cs            Menu / game-over screens
  TouchPads.cs          On-screen CHOMP pad (touch devices only)
.github/workflows/
  build.yml             PR CI: checks + Win/Linux export artifacts
  release.yml           Tag-triggered proper release with commit-based notes
```

## Technical notes

- **Renderer**: Compatibility (GL) — lightest footprint, works on old ARM GPUs.
- **Stretch**: `canvas_items` + `aspect: expand`, landscape — the arena stays
  visible on phone/tablet/Chromebook aspect ratios.
- **Physics**: top-down (no gravity), marbles use shape-cast CCD so pile-up
  impulses can never tunnel them through the walls; the physics self-check
  enforces containment on every build.
- **Touch**: the CHOMP pad is a `TouchScreenButton` bound to the same
  `chomp_p1` input action as the Space key — one code path for both.
