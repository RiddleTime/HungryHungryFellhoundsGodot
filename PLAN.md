# Plan — Hungry Hungry Fellhounds (Godot 4.8 .NET)

A lightweight **replica** of the Warcraft III custom map **"Hungry Hungry
Felhounds"** — and nothing else: contestants keep passing the **felstone**
while the ravenous felhound, drawn to its dark energy, chases whoever carries
it — a bite burns a life, last one standing goes home. Built with Godot
4.8-stable **mono (.NET 10 / C#)**, Compatibility renderer (old-GPU / ARM /
Chromebook friendly), playable with **keyboard + mouse and touch**. Physics and
gameplay come first; graphics polish (custom shaders) comes after a working
PoC.

## Decisions (locked in)

| Topic | Decision | Why |
|---|---|---|
| Engine | Godot 4.8-stable mono | User has it locally at `C:\Users\Reinier\Documents\Godot_v4.8-stable_mono_win64` (migrated from 4.7.2 on 2026-12-11) |
| Language | C# via `Godot.NET.Sdk/4.8.0`, TFM `net10.0` | Godot 4.8 requires .NET 10 as the minimum TFM |
| Renderer | Compatibility (GL) | Old ARM GPU on Chromebook, Android phones, lightest footprint |
| Resolution | `canvas_items` stretch + `aspect: expand`, landscape | Whole arena visible; adapts to phone/tablet/Chromebook aspect ratios |
| Input | Keyboard (desktop) + multi-touch corner pads (mobile) | Touch-playable without extra UI framework |
| Graphics | Plain shapes first; custom shader effects later | PoC first, per user request |
| Repo | `github.com/RiddleTime/HungryHungryFellhoundsGodot`, small commits | User request |
| Branches | Develop on `dev`; `main` = protected default shipping branch (updated only via PRs from `dev`, CI must pass); `release` branch retired/deleted | User choice |
| CI | PR workflow (`.github/workflows/build.yml`) on PRs `dev` → `main` (+ manual dispatch), never on plain pushes: Windows x64 + Linux x64 exports + artifacts only. Proper releases: push `v*` tag → `.github/workflows/release.yml` cuts a real (non-prerelease) GitHub Release with notes | User choice (releases page kept clean) |
| Versioning | `0.0.0.0` four-part version; each part 0-9, overflow carries left (`0.7.2.9` +1 -> `0.7.3.0`); csproj `<Version>` + `project.godot config/version`; release tags `v<version>` | User choice 2026-12-09; digit/carry rule 2026-12-17 |
| Branch protection | **Convention only** (private repo on Free plan can't enforce — GitHub 403): nobody pushes directly to `main`; `dev` → PR → merge is the only path; CI gates the PR | User choice 2026-12-09 |
| UI | **No WC3 UI replication** — only the essentials that convey the control scheme (a minimal bottom-right status card, like the video's unit panel) | User choice 2026-12-09 |

## Game design — CONFIRMED identity: WC3 "Hungry Hungry Felhounds"

The target is the Warcraft III custom map **Hungry Hungry Felhounds** (original
by TheZizz, many remixes). Mechanics verified against map archives
(w3reforged.com, wc3map.com, epicwar.com) **and the user-provided reference
MP4** (18 min gameplay; octagonal arena with ice/lava/dirt/grass variants,
"KAMEHAMEHA" charge in chat log, right-click-to-pass loading screen):

- "Keep passing the felstone, for the ravenous felhounds of the Burning Legion
  are drawn to its dark energy!" — the **felstone** is the attracting item.
- "Survive and pass the felstone balls with skills before the felhound bites you!"
- v2.9 summary: "A random player begins each round holding the felstone, and a
  felhound chases whoever carries it, so the stone has to be passed along by
  right-clicking another player."
- v3.42 summary: "Each round centers on a felhound that pursues an elf carrying
  a stone, and its speed rises steadily as the round goes on. Players who go
  idle lose lives over time."
- v5.0 description: "In Death's gladiator arena the unlucky contestants must
  pass the Felstone to avoid the wrath of the Felhound which is drawn to its
  power, last man alive gets sent back to earth, the rest spend eternity in hell."

### Core loop (rework target)

- Arena with N movable players (PoC: P1 human + 3 AI).
- One **felstone** (hot potato); random holder at round start.
- The **felhound chases the current holder**; speed ramps up during the round.
- **Pass** the stone to another player — passing **redirects the hound** to the
  new holder. Skill: pass at the exact right moment (hound at your heels) so it
  must re-cross the arena ("slinging" the hound, per the user's description).
- **Bite** (hound touches holder) → holder loses a life; 0 lives = eliminated.
- Round ends when one player remains → winner ("last man alive").
- **AI plays by the same rules** with a difficulty model: movement speed,
  reaction time, pass-timing threshold, hound-position prediction, pass-target
  choice. Levels: round progression (hound speed ramp; later: extra hounds,
  hazards, charge/"Kamehameha" and sprint/blink from later map versions).

### Controls

- Desktop: WASD/arrows or mouse-follow to move; `Space` / left-click to pass
  (the stone goes to the contestant closest to the cursor); `E` / right-click
  to teleport-blink (jump straight to the cursor, 10 s cooldown). Touch: move
  joystick + PASS pad + BLINK pad. Keyboard and the pads bind to one input
  action each.

## Architecture — growth seams (v0.2.4.0 refactor)

Main.cs was a 930-line god object (flow + CLI + checks + watchdog + sampler).
The refactor extracted three seams so the codebase can grow without touching
flow code; behavior is identical (same checks, same numbers):

| Seam | File | Grows by… |
|---|---|---|
| CLI | `Scripts/CliOptions.cs` | adding a flag (`--seed`, `--level`, …) — parse + validate in one place |
| Match definition | `Scripts/MatchConfig.cs` | adding a per-match knob; **the campaign builds one MatchConfig per level** (seeded difficulty, lives, round time, player count) |
| Checks & invariants | `Scripts/CheckRunner.cs` (+ `MatchStats`) | adding a self-check / invariant / watchdog rule — new method + budget const, never in Main |

Shared match counters live in `MatchStats` (one object, Main writes,
CheckRunner reads) so checks never duplicate match state.

Growth roadmap that these seams unlock (see Phase 8): campaign levels =
`MatchConfig` instances; new mechanics (Kamehameha, sprint/blink, extra
hounds) = new actor scripts + profile knobs, gated by CheckRunner invariants;
arena variants are already data (`Arena.Variants`).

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
- [x] Touch move joystick (`Scripts/TouchStick.cs`: bottom-left, analog
      deflection = speed, only listens during play so menu taps reach the
      overlay; keyboard wins when used) — touch play is now complete: move +
      pass, no keyboard required

### Phase 4 — CI: GitHub Actions desktop builds (main branch)
- [x] `export_presets.cfg` (Windows x64 + Linux x64 release presets)
- [x] PR workflow `.github/workflows/build.yml`: triggers `pull_request: branches: [main]`
      + `workflow_dispatch` only (never on push); .NET 10 + Godot 4.8 mono headless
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

### Phase 7 — Gameplay rework: WC3 Felhounds mechanics (IN PROGRESS)
- [x] Identify target game: WC3 "Hungry Hungry Felhounds" custom map — user
      confirmed; mechanics verified against map archives (sources in Game design)
- [x] AGENTS.md: release-cadence rule (Actions time is limited — batch, don't
      over-release) + branch/version/verify/credentials conventions
- [x] `Player.cs`: movable avatars (P1 WASD/arrows; AI steering), lives, holder state
- [x] `FelStone.cs`: single hot-potato item — carried by holder, pass redirects hound
- [x] `Felhound.cs` (rework of Fellhound): chases current holder, speed ramps per
      round, bite = life loss (base 290 > runner 275 — the hound IS the threat)
- [x] Round loop + win condition (last player alive); AI difficulty profiles
      (Easy/Normal/Hard: speed, reaction, pass threshold, target smarts, panic
      fumble, hound multiplier) selectable in menu (Tab) + CLI `--difficulty`
- [x] Self-checks reworked: game-time budgets (3 s physics / 22 s gameplay),
      containment + movement + stone-tracking check; all-AI autoplay check
      (passes/bites/rounds) — verified locally: physics 2/2, gameplay easy/
      normal/hard all PASS with differentiated bite rates
- [x] HUD/overlays: lives, carrier marker, round/difficulty, round timer, winner
      screen; touch pad repurposed to PASS (same `pass_p1` action as Space)
- [x] Fixed during rework: CharacterBody2D collision shapes (bodies phased
      through walls without them), idle-frame vs game-time check budgets
- [x] ONE PR → CI → merge → ONE release (v0.1.0.0) per the AGENTS.md cadence rule —
      PR #4 (head `60d2d2d`, CI green `48237754796`) merged `d07c9dc`; tag `v0.1.0.0`
      cut on main via API; release workflow built both exports
- [x] Containment watchdog (`Player.ContainmentWatchdog`, per physics frame):
      NaN reset to arena centre, clamp-to-bounds, visibility restore for living
      contestants; every correction logged — **nobody escapes or disappears**;
      demo watchdog + headless checks assert the same invariants (violations=0)
- [x] Demo mode (all-AI attract/training): `Enter` from menu, loops after game
      over; 1 Hz watchdog + 10 s telemetry lines;
      headless `--demo` runs a 30 s `DEMO CHECK` (violations must be 0, passes +
      rounds must happen) — the 2D scene is the validation stand-in for the
      (future) 2D-coordinate game
- [x] Elastic felhound: underdamped-spring squash & stretch, **visual only**
      (physics stay rigid-body correct), bite fires a squash impulse that
      rebounds — the WC3 map's bouncy look (reference MP4)
- [x] Hound pursuit modes: Seek (straight line at the carrier, the WC3
      behaviour) / Intercept (predictive lead) / CutOff (wall-herding) / Mix
      (per-round, difficulty-weighted); CLI `--hound-mode`; HUD shows the
      round's mode
- [x] Procedural difficulty: menu slot re-rolls every profile parameter between
      the Easy and Hard bounds (seeded; seed in the name); CLI
      `--difficulty procedural`
- [x] Reference video watched (user-provided MP4): octagonal arena variants
      (ice/lava/dirt/grass), "KAMEHAMEHA" charge, right-click-to-pass; UI
      policy locked in (no WC3 chrome)
- [x] Minimal bottom-right status card (`Hud.cs`): local player's lives + stone
      state + one-line control hint (keyboard or touch); hidden in demo —
      the essentials of the video's unit panel, without the WC3 UI
- [x] Up to 8 contestants: `--players 1..8` (CliOptions → MatchConfig.PlayerCount,
      clamped to MatchConfig.MaxPlayers); ring spawn layout scales to any count;
      8-entry player table; HUD chips/physics checks scale automatically
- [x] Menu player-count cycle (`P` in the menu, 4→8, scene reload; picks survive
      the reload) so the demo isn't stuck at 4 without a CLI flag
- [x] Video-faithful hound run (frame-burst analysis of the reference MP4:
      constant speed ~250-300 u/s, straight segments, per-frame re-aim; the
      KAMEHAMEHA burst is a PLAYER skill, not the hound) + loop-around orbit
      bias fading inside bite range — shipped in v0.3.1.0
- [x] Hound chases the **felstone** (aim = stone position, held or mid-flight
      → passes interceptable) + rate-limited organic body rotation (~3 rad/s)
      while movement tracks instantly (user feedback rounds)
- [x] Crash fix found in live play: `TouchStick.RecenterKnob` NullReference on
      game-over for non-touch devices (knob never built; Active setter now
      null-safe) — reproduced from the user's session log
- [x] Physics polish: acceleration-limited contestant movement (ramp + coast
      instead of snapping), turn-rate-limited hound (arcs, no instant 180s),
      wrap-safe smoothed facing; physics check now samples speed caps +
      interpenetration every frame (new assertions)
- [x] Arena palette rotates per round (grass/ice/lava/dirt, like the reference
      footage); bite flash feedback on the victim
- [x] Hound turn carve (TurnAccel 1500→3200 px/s² — carves instead of sliding
      "on ice") + speed-cap guard made spike-tolerant (fails only on sustained
      >8-tick overshoot; rare engine-level velocity transients self-heal in
      ≤6 ticks and must not red the build — reproduced 3/30 locally, instrumented:
      over-cap velocity arrives at tick start with dirLen=1, decays under cap)
- [x] **Proper main menu** (`MenuScreen.cs`): real buttons for mouse + touch
      (PLAY / WATCH DEMO / CAMPAIGN / Difficulty / Players / QUIT) with the
      keyboard shortcuts kept as on-label aliases; live difficulty/players/
      campaign-level labels; the PASS pad hides while the menu is up. Replaces
      the old text-only overlay (Overlay.cs now = game-over only).
      **CLI demo flag**: `--demo` launches straight into the all-AI demo
      (attract) mode, skipping the menu; the headless check flag is renamed
      `--check-demo` (old `--demo-check` kept as an alias); `--cli-help` prints
      usage (`--help`/`-h` are engine-reserved and never reach the game)
- [ ] Later: sprint/blink + charge ("Kamehameha") from later WC3 map versions,
      graphics polish (Phase 5), Steam (Phase 6)

### Phase 5 — Graphics polish (after PoC is fun)
- [ ] Custom shaders: felstone shine/glint, arena felt, bite dust/spark effects
- [ ] Sprites/animations for fellhounds; icon
- [x] Sound: procedural SFX shipped (`Sfx.cs` — pass whoosh, distinct
      your-catch chime vs. others'-catch thud, KAMEHAME-HAAA charge hum +
      chant + "HAAA" blast; everything synthesized at runtime, no audio
      assets) — v0.5.1.0
- [x] Lightweight edge anti-aliasing for runtime-drawn circles (`CircleBlob` +
      `VisualOptions`, menu "Smooth edges" toggle, persisted) — v0.5.2.0

### Phase 6 — Steam-ready
- [ ] Steam build layout (exe + data), .NET runtime strategy (bundle vs. prerequisite)
- [ ] Linux build for Steam Deck (same project, Compatibility renderer)
- [ ] Store assets, achievements-ready hooks (later)

### Phase 8 — Campaign (groundwork shipped; ladder wiring pending)
- [x] Groundwork (`Campaign.cs`, carried in v0.4.0.0): seeded procedural
      levels — one seed per level → one AiProfile + lives + round-time budget
      + pinned arena variant; progress persists in `user://campaign.json`;
      menu CAMPAIGN button + `C` key entry showing the unlocked level
- [ ] Wire level parameters into the match: build a MatchConfig per level
      (seeded difficulty, lives, round budget, player count) and apply the
      pinned arena variant; record wins to unlock the next rung
- [ ] Level-select overlay; win/lose per level
- [ ] Later-map mechanics as campaign twists: extra hounds, hazards,
      sprint/blink (the KAMEHAME-HAAA charge already lives in the core loop)
- [ ] Arena theming (ice/lava/dirt/grass like the reference video) per level
      (variants exist; the per-level pin lands with the wiring above)

### Phase 9 — Refactor for growth (v0.2.4.0)
- [x] `CliOptions.cs`: typed CLI parsing extracted from Main (`--difficulty`,
      `--round-time`, `--hound-mode`, check flags); new flags parse here
- [x] `MatchConfig.cs`: per-match knobs (difficulty, hound mode, round time,
      player count, lives, intro) — the campaign will build one per level
- [x] `CheckRunner.cs` + `MatchStats`: physics/gameplay/demo checks, demo
      watchdog, physics-quality sampler and shared counters moved out of Main
- [x] Main.cs 932 → 536 lines; behavior identical (all checks PASS, same
      budgets/exit codes); build 0 errors before commit

## Verification commands (run from repo root)

```powershell
dotnet build   # C# compiles
$godot = "C:\Users\Reinier\Documents\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
& $godot --headless --path . --check-physics --quit-after 5000                    # -> PHYSICS CHECK: PASS
& $godot --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # -> GAMEPLAY CHECK: PASS
& $godot --headless --path . --check-demo --round-time 8 --difficulty hard --quit-after 90000  # -> DEMO CHECK: PASS
# The demo-check flag is --check-demo (old --demo-check alias kept). To LAUNCH the
# demo (attract mode, skips the menu, loops forever) use --demo; --cli-help prints usage.
# Checks quit themselves after their game-time budgets (6 s / 30 s / 40 s);
# --quit-after is a safety net only — keep it far above the budget (idle fps
# varies per machine).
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
| 2026-12-09 | Game identity **confirmed**: WC3 custom map "Hungry Hungry Felhounds" (felstone hot-potato, hound chases carrier, pass redirects hound, bite = life loss, last man alive). Mechanics verified against map archives. AGENTS.md created (release-cadence rule: Actions time limited — batch releases). Phase 7 rework started: movable players, felstone, chasing hound, AI difficulty model |
| 2026-12-09 | **Phase 7 rework complete + verified**: movable contestants (WASD/arrows), felstone hot potato with pass-sling (hound retargets on every pass), hound faster than runners (290 vs 275) with per-round ramp, lives + rounds + last-standing win, Easy/Normal/Hard AI profiles incl. panic fumbles (Easy bites, Hard rarely does). Fixed: missing CharacterBody2D shapes (wall phasing), frame-vs-game-time check budgets. Local: physics 2/2 PASS, gameplay easy/normal/hard all PASS. Docs: README rewritten, AGENTS cadence 15-60 min, version 0.1.0.0. Old Marble/Fellhound scripts removed |
| 2026-12-09 | CI lesson (PR #4 first run): `--quit-after` safety net raced the game-time check budget — CI idle ~141 fps hit 400 frames at 2.84 s, before the 3 s physics check completed (exit 1, no summary). Net raised to 5000/60000 in both workflows + docs |
| 2026-12-09 | **Release `v0.1.0.0` cut**: PR #4 merged (`d07c9dc`, CI green on `60d2d2d`), lightweight tag created on main via API → release.yml builds Win+Linux exports. AGENTS.md gained a Fast-run playbook (copy-paste verify/merge/tag/release commands, state snapshot, don't-redo list) so future agent prompts run faster |
| 2026-12-09 | Touch move joystick (`TouchStick.cs`): analog bottom-left stick, gated to play-time only, keyboard wins when used — touch play complete (move + pass). Local: build clean, physics PASS 4/4 moved, gameplay PASS (27 passes / 3 life losses / 3 rounds). Version → 0.1.0.1, docs synced |
| 2026-12-09 | **Batch v0.2.0.0**: containment watchdog (per-frame NaN/clamp/visibility restore — nobody escapes or disappears), all-AI demo mode (Enter / 25 s idle / loop; headless `--demo` DEMO CHECK), elastic felhound (visual-only squash & stretch), pursuit modes Seek/Intercept/CutOff/Mix (`--hound-mode`, difficulty-weighted Mix), procedural difficulty slot, minimal bottom-right status card (user: no WC3 UI, just the control-scheme essentials). Reference MP4 watched (arena variants, KAMEHAMEHA, right-click-pass). Local: physics/gameplay/demo-hard/demo-cutoff/demo-intercept-easy all PASS, violations=0 everywhere |
| 2026-12-09 | **Batch v0.2.1.0 (physics polish)**: acceleration-limited contestant movement (ramp + coast, `MoveToward`), turn-rate-limited hound (arcs instead of snapping heading), wrap-safe smoothed facing (`AngleLerp`); physics check now samples speed caps + body interpenetration (>4 px) every frame and fails on any violation. Release notes: commit lines now tagged with the `#<PR>` that carried them (live v0.2.0.0 patched + `release.yml` fixed) |
| 2026-12-09 | **Batch v0.2.2.0 (polish)**: arena palette rotates per round (grass/ice/lava/dirt, like the reference footage; visual only), bite flash feedback on the victim, release-notes tformat fix (oldest commit line no longer dropped by the notes loop). Local: physics/gameplay/demo-hard/demo-procedural all PASS (speedViolations=0, overlapViolations=0) |
| 2026-12-09 | **Batch v0.2.3.0**: hound turn carve (TurnAccel 3200 — user-reported "runs on ice" feel fixed) + spike-tolerant speed-cap guard after reproducing a flaky CI failure 3/30 locally: instrumented proof that over-cap velocity arrives at tick start with dirLen=1 and decays under the cap (engine-level transient, self-heals ≤6 ticks); guard now fails only on sustained >8-tick overshoot. Build 0 errors before commit |
| 2026-12-09 | **Batch v0.2.4.0 (refactor for growth)**: Main.cs god-object split into CliOptions / MatchConfig / CheckRunner(+MatchStats) seams; behavior identical; PLAN gains an Architecture section documenting the growth roadmap (campaign = MatchConfig per level, new checks in CheckRunner, arena variants as data). Build 0 errors; suite re-verified before commit |
| 2026-12-09 | **Batch v0.3.0.0**: up to 8 contestants (`--players 1..8` via CliOptions→MatchConfig, ring spawn layout scales to any count, 8-entry player table); fixed TouchStick NullReference on game-over for non-touch devices (found in the user's live session log — knob never built there). The refactor seams made the player-count change a 3-file edit |
| 2026-12-09 | **Map forensics (user-provided w3x)**: the v3.02 copy is a repack/protected archive (invalid MPQ header at 512; tables unparseable). A standard epicwar v0.99 copy has valid headers but protected/obfuscated tables; wc3maps/w3reforged are bot-walled; archive.org has nothing; no WC3/storm.dll on this PC. Built a StormLib-faithful MPQ-V1 reader (encryption table, HashString, block cipher) in temp for the attempt. **Blocked**: need `war3map.j` extracted with a WC3-side tool, or go-ahead for feel-based hound tuning from video + description. Charge-dash preview stays uncommitted pending the user's gate |
| 2026-12-09 | **Hound run from frame-burst video analysis** (8 frames @ 0.3 s): constant speed ~250-300 u/s, straight segments, per-frame re-aim; KAMEHAMEHA = player skill (score pops on impact), NOT a hound dash → dash removed, constant-speed re-aim implemented + loop-around orbit bias (tangential swing inside 170 u, fade inside 55 u bite range). Menu `P` cycles players 4→8. All staged uncommitted pending the user's gate |
| 2026-12-09 | **Batch v0.3.1.0 shipped** (PR #14, tag on `1ede9dd`): video-faithful hound + orbit + tightened turns + menu P cycle. Then user feedback: hound must chase the **ball** (aim = FelStone position, held or mid-flight → passes interceptable) and the **body rotation** must be organic (rate-limited ~3 rad/s while movement tracks instantly) — batch v0.3.2.0 |
| 2026-12-09 | **Proper main menu + CLI demo flag**: replaced the text-only menu overlay with `MenuScreen.cs` — real buttons (PLAY / WATCH DEMO / CAMPAIGN / Difficulty / Players / QUIT) for mouse + touch, keyboard shortcuts kept as on-label aliases, live pick labels, PASS pad hidden while the menu is up. CLI: `--demo` now **launches** the all-AI demo (skips the menu); the headless check flag is renamed `--check-demo` (`--demo-check` kept as an alias); `--cli-help` prints usage (`--help`/`-h` are engine-reserved). Fixed a latent bug: menu difficulty pick now survives the player-count scene reload (stored +1 so index 0 is valid). Verified: build 0 errors; physics/gameplay/demo-hard checks all PASS; `--demo` launch + `--cli-help` + `--demo-check` alias all confirmed headless |
| 2026-12-09 | **Batch v0.4.0.0**: hound chases the **felstone itself** (aim = stone position, held or mid-flight → passes interceptable) + organic rate-limited body rotation; pass flight sped 800 → 2200 u/s (hot potato, not a lob); campaign ladder groundwork (`Campaign.cs`: seeded levels, C-key entry, pinned arena variant — WIP carried); **KAMEHAME-HAAA charge** (hound winds up while the stone is held) + regular-octagon arena + hound-only outer band + hound feel & AI batch |
| 2026-12-10 | **Batch v0.5.0.0**: mouse controls for gameplay (the contestant follows the cursor, left-click passes); contestants move **through** each other (no collision blocking); true-circle arena (48-segment) replaces the octagon; hound feel: 10° kite offset + ~12% bigger arena, turn-rate floor 1.7 → 1.25 rad/s (radius cap 200 → 250 px — kiting becomes possible), pass-recovery acceleration from a charge-scaled initial speed after the sling snap |
| 2026-12-10 | **Batch v0.5.1.0**: procedural sound effects (`Sfx.cs` — pass whoosh, distinct your-catch chime vs. others'-catch thud, KAMEHAME-HAAA charge hum + chant + blast; no audio assets); mouse pass aiming (the stone goes to the contestant closest to the cursor); 3-2-1 countdown before each round (pick a position, hound waits, carrier revealed at GO); KAMEHAME-HAAA charge experiments (50x → reverted to a modest ×1.60 cap); **last-man-standing**: the round timer is removed (timeout burn only when `--round-time` is set) |
| 2026-12-10 | **Batch v0.5.2.0**: arena is a true circle — no polygon anywhere (layered filled circles); optional smooth edges (lightweight AA for runtime-drawn circles: `CircleBlob` + `VisualOptions`, menu toggle, persisted `user://settings.json`); name tags (unique floating marker per contestant, quiet footprint + marquee for over-long names); players cycle no longer re-enters a CLI auto-launch after reload |
| 2026-12-10 | **Batch v0.5.3.0 (partial)**: demo-mode dotted arc preview of the hound's carve; `Esc` bails a live match back to the menu (manual play had no way out until this) |
| 2026-12-10 | **Hound arc "fidelity" retune + revert**: video-analysis retune (radius 110 / kite 2° / snap 0.8) shipped as `v0.5.3.0`, but the live demo showed the tightened carve was wrong → REVERTED to the drifting carve (`2d73919`); `v0.5.3.0` release+tag DELETED; revert released as `v0.5.4.0` (PR #21, main `cdc8d1e`). Before/after demo videos kept in `video-src` as the experiment record. |
| 2026-12-10 | **Release notes rewritten**: `release.yml` now describes the project as a WC3 *Hungry Hungry Felhounds* replication (identity wording fixed); version `0.5.5.0` (PR #22 → tag `v0.5.5.0`). |
| 2026-12-10 | **Docs sync**: README / PLAN / AGENTS brought up to date with the current gameplay standards (last-man-standing + 3-2-1 countdown + KAMEHAME-HAAA charge + kite-release AI + mouse controls + true-circle arena + procedural SFX + smooth edges + campaign groundwork); check budgets documented as 6/30/40 s game time; release-notes template updated (up to 8 players, countdown, charge, mouse controls); stale code comments fixed (TouchPads CHOMP→PASS, CliOptions demo budget, Main interpenetration note, Overlay scope); dead `PassThreshold` knob removed (the AI release is the charge/time-to-bite loop). |
| 2026-12-10 | **Docs-sync batch released as `v0.5.6.0`** (PR #23 merged `d314c52`, lightweight tag on main via API; CI green `48476975716`, release run `48477302500`, both zips attached): identity wording aligned everywhere ("replica of the WC3 *Hungry Hungry Felhounds* map — and nothing else": README / PLAN / AGENTS / release-notes template / repo description); live `v0.5.5.0` notes patched to the up-to-date version. |
| 2026-12-10 | **Feel/AI batch released as `v0.5.7.0`** (PR #24 merged `4d1cb9c`, lightweight tag on main via API; CI green `48481997631`, release run `48482313699`, both zips attached): softened the post-pass speed snap (`SnapStartMinFrac` 0.45→0.30, `SnapStartMaxFrac` 0.90→0.60 — the sling redirect starts slower) + human-like bot reactions (delayed sling on a reaction cadence + stale hound perception lag). |
| 2026-12-10 | **Reaction-time fix (dev, rides next batch `b5b798e`)**: the soft reaction delay was insta-killing the bots (gameplay passes dropped to 1–8, bites up) → the EMERGENCY sling (hound about to bite) now fires immediately as a fast reflex, and the planned (charge) sling delay is halved (`PlannedReactionScale 0.5`). Gameplay passes back to 9–14, bites down — insta-kill reversed. |
| 2026-12-10 | **Reaction-time fix released as `v0.5.8.0`** (PR #25 merged `b016100`, lightweight tag on main via API; CI green `48484885288`, both zips attached): emergency sling fires immediately as a fast reflex + planned sling delay halved (`PlannedReactionScale 0.5`) — insta-kill reversed, gameplay passes 23 with bites whittling lives. Version `0.5.7.0` → `0.5.8.0` (small batch, small bump). |
| 2026-12-10 | **Hound convergence fix released as `v0.5.9.0`** (PR #26 merged `13a61e4`, lightweight tag on main via API; CI green `48499937545`, both zips attached): the hound was orbiting kiters just OUTSIDE its 48 px bite range → tighter turn cap (`MaxTurnRadius` 250→200) + faster ice ramp (`IceAccel` 150→300) + tiny speed bump (`BaseSpeed` 290→310) so it BITES kiters; new `--check-catch` regression gate (force a holding/kiting carrier, assert a bite within 20 s) gated in CI (catch 5/5, physics + gameplay PASS). Version `0.5.8.0` → `0.5.9.0` (small batch, small bump). |
| 2026-12-10 | **Pass-cooldown batch released as `v0.5.10.0`** (PR #27 merged `e48411d`, lightweight tag on main via API; CI green `48616986006`; release run `48617593388` — the first attempt hung on the "Create release" step, ~5 min against a 5-9 s baseline (runner glitch), cancelled + full rerun, both zips attached): every throw starts a 2.2 s pass cooldown synced to the hound's charge reaching release strength — the carrier CANNOT pass again while the countdown ring runs (AI gated in `TryPass`, humans get a rate-limited dull "denied" blip — new procedural Sfx tone), reset at every round start; ring redraw fixed via `QueueRedraw` (engine caches draw output). Version `0.5.9.0` → `0.5.10.0` (small batch, small bump). |
| 2026-12-10 | **Docs-accuracy batch released as `v0.5.11.0`** (PR #28 merged `77cfe5f`, lightweight tag on main via API; CI green `48621510475`, release run `48622115586`, both zips attached): README synced with the shipped numbers (hound base 310, turn cap 200 in both spots, snap recovery 30/60% + charge-scaled ramp 300→500 px/s², AI-reaction wording corrected — stale last-seen perception + reflex/planned sling + hound reaction delay, catch check documented in CLI/checks/structure, pass cooldown added to How-to-play); release template fixed (cooldown line + "physics + gameplay + catch" footer); Hippos references swept from all 17 older release notes (v0.5.6.0 needed an ASCII-sanitized patch — the × character breaks the request encoding). Version `0.5.10.0` → `0.5.11.0` (docs batch, small bump). |
| 2026-12-10 | **Teleport blink batch released as `v0.5.12.0`** (PR #29 merged `33ec9b2`, lightweight tag on main via API; CI green `48627666298`, release run `48629873117`, both zips attached): teleport blink skill for every contestant — `E` key / right-click / BLINK touch pad (`teleport_p1` action), 10 s cooldown reset at every round start; mouse = jump straight to the cursor, touch = blink ~300 px along the steering direction; AI carriers blink ~320 px away from the hound's projected spot when time-to-bite ≤ 0.5 s (emergency reflex; disabled in headless checks via `TeleportEnabled` for determinism); violet countdown ring on every contestant + fading departure echo (redraw-gated like the pass ring — no stale circle); procedural warp-chirp SFX (`Sfx.Blink`) + rate-limited denied blip; README + PLAN controls synced. Version `0.5.11.0` → `0.5.12.0` (single-skill batch, small bump). |
| 2026-12-10 | **KAMEHAME ramp-down + pass-cooldown batch released as `v0.5.13.0`** (PR #30 merged `7aa67c4`, lightweight tag on main via API; CI green `48640060111`, release run `48640673849`, both zips attached): KAMEHAME-HAAA reworked to a two-stage spike — slight hold build (×1.15 cap), then the PASS UNLEASHES the real speed: a ×2.00 spike (fast snap at 85% + "HAAA" blast there) that RAMPS DOWN toward base over ~1.5 s on its own decay timer; a catch does NOT reset it (the stone is passed/caught immediately, so a catch-reset would kill it instantly) — each new pass re-spikes it; AI release threshold resynced ×1.25 → ×1.10 (reachable under the ×1.15 hold cap); pass-skill cooldown decoupled from the charge then HALVED 2.2 s → 1.1 s (faster hot potato — gameplay passes 23 → 36). Version `0.5.12.0` → `0.5.13.0` (mechanic batch, small bump). |
| 2026-12-11 | **v0.5.14.0** (PR #31): after a bite the game now shows who got bitten for ~2 s before the next round, and the hound's charge is reset at the start of every round. The HUD became a plate-based scoreboard — one dark panel with colored rows, right-aligned lives, an orange STONE marker and a dimmed OUT. |
| 2026-12-11 | **v0.6.0.0** (PR #32): migrated to Godot 4.8 (.NET 10) and re-gated CI on the 4.8 mono build. Check budgets are now counted in physics ticks (true game time) — 4.8's headless loop can run slower than real time, which had been flaking the catch check. Also a big cleanup: gameplay constants moved into Balance.cs, enums into Domain.cs, a seeded RNG, and the first slice of the simulation split (MatchSimulation / PlayerBrain) landed as scaffolding. |
| 2026-12-12 | **v0.6.1.0** (PR #33): the input scheme became a setting — keyboard, keyboard+mouse, mouse-only, or touch (forceable on any device) — chosen in a new Settings menu and persisted across restarts. The roadmap was renumbered: local multiplayer and the 3D conversion are the planned next phases. |
| 2026-12-12 | **v0.6.2.0** (PR #34/#35): the OG behavior-clone batch — hound/stone/player movement was re-measured from the full showcase video and the recovered map data. Added motion telemetry + a compare tool, resized the entities to the measured proportions, and introduced switchable OG-fidelity profiles (committed chase, instant pass) behind flags. |
| 2026-12-12 | **v0.6.3.0** (PR #36): the OG committed chase became the default hound movement; the older drifting carve moved behind `--drift-feel`. |
| 2026-12-12 | **v0.6.4.0** (PR #37): the thrown stone was re-tuned to a realistic speed (~375 px/s — a real throw rather than a zip) and given a tapered magical comet trail. |
| 2026-12-12 | **v0.6.4.1** (PR #38): bug-fix release — fixed the 3-2-1 countdown leaking when you exit mid-countdown, and fixed duplicated HUD plates/digits stacking on rebuild. |
| 2026-12-13 | **v0.6.5.0** (PR #39): the stone throw became a straight, constant-speed flight at one fixed speed set above the hound's charge peak (so the stone always outruns the hound), with a short human-reaction wind-up and a lead on the receiver. The comet trail was boldened into a bright violet glow. |
| 2026-12-13 | **v0.6.5.1** (PR #40): docs-sync release — the README was brought in line with the shipped behavior, and a new Status & roadmap section was added: the game is local-only for now, mechanics come first, and multiplayer/3D are planned later. |
| 2026-12-13 | **v0.6.5.2** (PR #41): the stone is now carried at the carrier's center (like the original) instead of riding ahead of it. Because pure center aim let the hound orbit circling runners without biting, the hound aims with a small lead as a convergence guard — the catch check is back to a solid pass. |
| 2026-12-13 | **v0.6.6.0** (PR #42): the main menu got an attract animation — the felstone flies around the screen trailing its comet tail with the felhound chasing it (like the real map). The hound body (blobs / elastic / gaze) and the committed-chase carve were extracted into shared pieces (HoundBody, MatchSimulation.CarveHeading) so the game, the demo arc, and the menu chase share one implementation (no double code). |
| 2026-12-13 | **v0.6.6.1** (PR #43): removed the menu idle auto-demo — the menu no longer starts the demo by itself after 25 s idle (WATCH DEMO / Enter still launch it); stale docs synced. |
| 2026-12-14 | **v0.6.7.0** (PR #44): per-match player stats + the game-over stats table — passes, catches, longest/total stone hold, survival time (live play only), blinks and sling kills (throws made while the hound was on top of you); the winner is lit on top and the rest sorted by survival time. The demo score screen now stays until input (no auto-restart). A victory beat: the game runs ~1 s after the match is decided (bites suppressed) so the winner's survival time is strictly the longest. |
| 2026-12-16 | **v0.7.1.3** (replay-system plan): input-log replay — finished matches record the HUMAN commands at the command seam (seeded by construction), auto-save (ON default, Settings > Replays; last 20 kept), and re-play from the menu's REPLAYS list (or `--replay=PATH`). The re-run re-runs the real seeded sim, so beats/SFX/stats work for free. A determinism gate in the gameplay check re-runs the recorded match in a fresh sim (in-memory AND file round-trip) and asserts identical stats. Also fixed an intermittent mono-shutdown crash (uncollected C# wrappers finalizing against a torn-down engine → non-zero exit): force GC before Quit. Beats moved to physics-tick timing so the re-run aligns at any headless pacing. |
| 2026-12-16 | **v0.7.2.3/v0.7.2.4** (replay batches): replay-viewer polish (min menu players 2, fix the replays list lingering when a replay is picked, replay duration bar top-centre) + demo matches record replays too (seeded all-AI re-runs) + fresh seed per match unless `--seed` pinned it; replays list cleanup (click/tap to play, Space = newest, Esc back). |
| 2026-12-16 | **v0.7.2.5** (CI, PR #52 → tag on main, release run 49697979791, both zips): action pins upgraded to the node24-targeting majors (checkout v7, setup-dotnet v6, cache v6, upload-artifact v7, download-artifact v8) — clears the "Node.js 20 is deprecated" warnings in both workflows; inputs used (`fetch-depth`, `dotnet-version`, `path/key/restore-keys`, `name/path`) unchanged across the majors. |
| 2026-12-16 | **v0.7.2.6** (docs-sync release, PR #53 → tag on main, release run 49700899546, both zips): release-notes template + README synced to shipped behavior — menu `P` cycles 2–8 players (default 4, `--players` 1–8) and the demo entry is ENTER / WATCH DEMO (the 25 s idle auto-demo was removed in v0.6.6.1); the live v0.7.2.5 notes were patched with the same fixes. |
| 2026-12-17 | **v0.7.3.0** (fleet review fixes Phase 3 tasks 1-5, PR #59 → tag on main, both zips, human-readable notes patched): replay rebuild + beat driver consolidated (ReplayMatchBuilder + ReplayBeatDriver), replay config snapshot (format v2 — every knob recorded; v1 saves stay playable), command dispatch dedup (foreign commands staged + tripwire), shared TimeToBite/BiteRange math, demo arc preview honesty (EffectiveKiteDegrees — straight committed chase previewed). **Versioning rule added** (user): each part is a single digit 0-9; overflow carries left (`0.7.2.9` +1 -> `0.7.3.0`) — AGENTS.md + this table updated; legacy `v0.7.2.10`/`.11` predate it. |