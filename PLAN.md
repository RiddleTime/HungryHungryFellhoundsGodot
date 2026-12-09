# Plan — Hungry Hungry Fellhounds (Godot 4.7.2 .NET)

A lightweight clone of *Hungry Hungry Hippos*: hungry fellhounds snap at marbles in a
central arena; the hound that hauls back the most marbles wins. Built with Godot
4.7.2-stable **mono (.NET 8 / C#)**, Compatibility renderer (old-GPU / ARM / Chromebook
friendly), playable with keyboard **and** touch. Physics and gameplay come first;
graphics polish (custom shaders) comes after a working PoC.

## Decisions (locked in)

| Topic | Decision | Why |
|---|---|---|
| Engine | Godot 4.7.2-stable mono | User has it locally at `C:\Users\Reinier\Documents\Godot_v4.7.2-stable_mono_win64` |
| Language | C# via `Godot.NET.Sdk/4.7.2`, TFM `net8.0` | GodotSharp 4.7.2 only ships `net8.0` → .NET 8 is the latest possible |
| Renderer | Compatibility (GL) | Old ARM GPU on Chromebook, Android phones, lightest footprint |
| Resolution | `canvas_items` stretch + `aspect: expand`, landscape | Whole arena visible; adapts to phone/tablet/Chromebook aspect ratios |
| Input | Keyboard (desktop) + multi-touch corner pads (mobile) | Touch-playable without extra UI framework |
| Graphics | Plain shapes first; custom shader effects later | PoC first, per user request |
| Repo | `github.com/RiddleTime/HungryHungryFellhoundsGodot`, small commits | User request |
| Branches | Develop on `dev`; `main` = protected default shipping branch (updated only via PRs from `dev`, CI must pass); `release` branch retired/deleted | User choice |
| CI | PR workflow (`.github/workflows/build.yml`) on PRs `dev` → `main` (+ manual dispatch), never on plain pushes: Windows x64 + Linux x64 exports + artifacts only. Proper releases: push `v*` tag → `.github/workflows/release.yml` cuts a real (non-prerelease) GitHub Release with notes | User choice (releases page kept clean) |
| Versioning | `0.0.0.0` four-part version; csproj `<Version>` + `project.godot config/version`; release tags `v<version>` | User choice 2026-12-09 |
| Branch protection | **Convention only** (private repo on Free plan can't enforce it — GitHub 403): nobody pushes directly to `main`; `dev` → PR → merge is the only path; CI gates the PR | User choice 2026-12-09 |

## Game design (PoC scope)

- Arena: rounded-rect table, ~24 marbles (RigidBody2D circles) scattered in the middle.
- 4 fellhounds, one per side. P1 = human; P2–P4 = AI by default (simple state machine:
  idle → reach nearest marble → chomp → retract → score).
- Chomp: press/hold action → head extends toward arena center (kinematic tween),
  grabs any marble inside its mouth Area2D, retracts, marble counts for the player.
  Short cooldown between chomps.
- Win: first to 20 marbles, or most marbles when the 90 s timer expires (tie → sudden death optional, PoC: highest score wins).
- Controls: desktop `Space` (P1) or tap P1's pad; touch = tap/hold the pad in your corner (multi-touch supported).
- HUD: marble counts per player, timer, start/pause/game-over screens.

## Phases & checkboxes

### Phase 0 — Repo & plan setup
- [x] PLAN.md + .gitignore committed
- [x] Repo hygiene: .gitignore for Godot `.godot/`, C# `bin/`, `obj/`

### Phase 1 — Project scaffold (.NET)
- [x] `project.godot` (main scene, Compatibility renderer, C# feature flag)
- [x] `HungryHungryFellhounds.csproj` (Godot.NET.Sdk/4.7.2, net8.0) + `.sln`
- [x] Minimal `Main.tscn` + `Main.cs` that runs
- [x] Verify: `dotnet build` succeeds; `godot --headless --quit-after` runs clean

### Phase 2 — PoC: physics & gameplay (no polish)
- [x] Arena walls + marble physics (friction/bounce tuning) — commit `75f33e9`
- [x] Fellhound chomp mechanic (extend/sweep-grab/retract/score) — commit `6609d56`
- [x] Keyboard input for P1 (`chomp_p1` = Space)
- [x] AI opponents (P2–P4, cadence-limited state machine)
- [x] Scoring, 90 s timer, win condition (first to 20 or highest at time-up), game-over
- [x] Menu/start screen + HUD (score chips + countdown) + tap-to-start/restart
- [x] Verify each step headless; automated checks: `--check-physics` (PASS 24/24) and
      `--check-gameplay` (PASS, ~10 marbles/15 s all-AI autoplay)

### Phase 3 — Touch support (Chromebook / Android)
- [x] On-screen CHOMP pad (`Scripts/TouchPads.cs`: TouchScreenButton bound to
      `chomp_p1`, touch devices only, bottom-right corner, viewport-hugging) —
      replaces tap-anywhere; commit `4c7c59e`; headless checks still PASS
- [ ] Manual test on Chromebook (Linux export artifact) & Android phone — needs the
      user's devices; Android additionally needs an Android export preset (+ keystore)
      if native APK is wanted; Chromebook can run the plain Linux build

### Phase 4 — CI: GitHub Actions desktop builds (main branch)
- [x] `export_presets.cfg` (Windows x64 + Linux x64 release presets)
- [x] PR workflow `.github/workflows/build.yml`: triggers `pull_request: branches: [main]`
      + `workflow_dispatch` only (never on push); .NET 8 + Godot 4.7.2 mono headless
      export; physics + gameplay self-checks gate the build; per-system artifacts
      **only** (no release is cut from PRs)
- [x] Proper release workflow `.github/workflows/release.yml`: pushing a `v*` tag runs
      the same gated export pipeline and cuts a **real (non-prerelease) GitHub Release**
      on the tag, with curated release notes + both zips
- [x] Version metadata `0.0.0.0`: csproj `<Version>` + `project.godot config/version`
- [x] Old `pr-*` prereleases + tags deleted (clean releases page going forward)
- [x] Repo reorg via API: PR `dev` → `main` opened (#1); `release` branch deleted
- [x] Branch protection on `main`: convention only (private Free plan can't enforce —
      GitHub 403); rule: never push to `main` directly, only via PR from `dev`
- [x] Export pipeline validated on CI: both Windows + Linux exports succeed, artifacts
      verified complete (exe + pck + `data_*` folder with bundled .NET runtime →
      no .NET prerequisite for players, good for Steam)
- [x] Flaky physics check fixed: shape-cast CCD on marbles + 2px check tolerance
      (solver penetration during pile-ups, not tunnelling) — commit `4f73cd5`
- [x] First PR CI run fully green — run `48230243761`; PR #1 merged into `main` (`fd1a194`)
- [x] First proper release `v0.0.0.0` cut from `main` — run `48232219716`:
      non-prerelease, Windows 69.7 MB + Linux 59.8 MB zips, curated notes
- [x] README.md: game/rules/controls, download+run, build from source,
      self-checks, release process, project structure, technical notes
- [x] Release notes are now commit-based: `release.yml` lists commits since the
      previous tag (`git describe` + `git log`, `--notes-file`)
- [x] Version `0.0.0.1`: released — run `48233275031`, non-prerelease, title = tag only,
      commit-based notes ("Changes since v0.0.0.0"), README live on `main`

### Phase 7 — Game identity check (PENDING USER INPUT — blocked)
User directive: verify against "the provided video" that the game matches the real
target — described as: a **chasing thing**, an **item that attracts it**, players
who **move around**, and **slinging** the chaser by passing the ball to the next
player at the exact right timing; AI should play like that with a **difficulty/
levels model**.
- [ ] **BLOCKED**: video not available in this session (searched repo, git history,
      issues/PRs, session context — nothing). Need: video link, exact file path,
      or user confirmation of the gap analysis (current static-heads Hippos clone
      vs. described movable/chase/pass/sling game).
- [ ] If pivot confirmed: rework gameplay (movable avatars, chase-attracted-to-ball,
      timed-pass sling mechanic), AI difficulty/levels model; CI/release plumbing
      carries over unchanged.

### Phase 5 — Graphics polish (after PoC is fun)
- [ ] Custom shaders: marble shine/glint, arena felt, chomp dust/spark effects
- [ ] Sprites/animations for fellhounds; icon; sound placeholders

### Phase 6 — Steam-ready
- [ ] Steam build layout (exe + data), .NET runtime strategy (bundle vs. prerequisite)
- [ ] Linux build for Steam Deck (same project, Compatibility renderer)
- [ ] Store assets, achievements-ready hooks (later)

## Verification commands (run from repo root)

```powershell
dotnet build                                            # C# compiles
& "C:\Users\Reinier\Documents\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path . --quit-after 120   # game runs N frames without errors
```

## Status log

| Date | What happened |
|---|---|
| 2026-12-09 | Plan created; environment verified (Godot 4.7.2 mono present, .NET SDK 10/11 local, nuget.org reachable, GodotSharp 4.7.2 = net8.0 only) |
| 2026-12-09 | Scaffold committed (net8.0, Compatibility renderer); physics PoC: arena + 24 marbles, headless self-check PASS 24/24. Branch model chosen: dev + release + main |
| 2026-12-09 | Fellhound chomp mechanic (sweep-grab lunge) + AI + gameplay self-check PASS (8 marbles/15s autoplay). Branch model final: dev → PR → protected main; release branch retired |
| 2026-12-09 | Phase 2 complete: HUD, menu/game-over overlays, 90 s timer, win condition, tap-to-start, AI gating. Physics PASS 24/24, gameplay PASS. PR #1 (dev→main) opened, CI run started; release branch deleted; branch protection blocked (private repo → Pro needed) |
| 2026-12-09 | CI fixes: build C# before checks, zip full export dir, mono Linux editor binary (plain Linux build can't load C#), mono export templates. Branch protection decision: convention only |
| 2026-12-09 | CI saga resolved layer by layer: runtime binary-name discovery; templates under `4.7.2.stable.mono`; `gh release create --repo`. Exports + artifacts green; flaky physics check fixed (CCD shape-cast + 2px tolerance). Cross-checked RiddleTime/HoldTheSpot workflow — same patterns, nothing to adopt |
| 2026-12-09 | **CI fully green** (run `48230243761`): Windows + Linux exports, artifacts, tagged prerelease `pr-1-48230243761`. PR #1 merged → `main` = `fd1a194`. Phase 4 complete |
| 2026-12-09 | Release process reworked per user: old `pr-*` prerelease + tag deleted; PR workflow now artifacts-only; new `release.yml` cuts proper `v*`-tagged releases with curated notes; version `0.0.0.0` set in csproj + project.godot. Touchpad (Phase 3) committed (`4c7c59e`) |
| 2026-12-09 | **Proper release `v0.0.0.0` live** (run `48232219716`, PR #2 merged `4af5287`): non-prerelease, both zips, notes rendered. Follow-ups per user: README.md added, release notes now generated from commits since previous tag, version bumped to `0.0.0.1` for the next cut |
| 2026-12-09 | **Release `v0.0.0.1` live** (run `48233275031`, PR #3 merged `cc8edc6`): title = tag only, commit-based notes verified, README on main. New user directive pending: verify game identity against "the provided video" (chase/item-attracts/sling-pass mechanics + AI difficulty levels) — **blocked**, video not in session; asked user for link/path/confirmation |