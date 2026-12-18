# AGENTS.md — instructions for AI agents working in this repo

Hungry Hungry Fellhounds: a Godot 4.8 (.NET/C#) **replica** of the Warcraft
III custom map **"Hungry Hungry Felhounds"** — and nothing else (hot-potato
chase: a felhound chases whoever carries the felstone; players run, pass the
stone to redirect the hound, and survive). See `PLAN.md` for the full plan and
`README.md` for the player-facing docs.

## Release cadence — IMPORTANT (user rule)

**GitHub Actions runner time is a limited resource.** The user wants regular but
restrained releases: **roughly once every 15-60 minutes of work** — not per fix.

- Cut a proper release (`v*` tag) when a batch of related work reaches a
  meaningful, verified milestone (finished feature/phase, playable build) —
  batch it into one release instead of tagging every fix.
- **NO release per tweak** (user rule 2026-12-09): feel fixes and small changes
  accumulate into the next milestone batch. A release is a snapshot of reached
  work, not a receipt for each commit. If a release pipeline is already in
  flight for a "little thing", abort it (kill the watcher before it merges) and
  let the commits ride the next batch.
- **Local-first, then batch**: test everything locally before pushing (build +
  all headless checks; for workflow changes also `bash -n` the run block via
  Git bash and preview notes lines with the same `git log --pretty` format).
  Workflow-only fixes (`.github/workflows/*`) get NO PR of their own — bundle
  them into the next batch PR. A PR is not a test machine; every extra push
  costs a CI run.
- **Keep the user's PC idle**: no lingering background loops or stray
  Godot/MSBuild processes. Run a check once, let it exit, keep its output as
  evidence; kill any loop you no longer need (including child processes).
  Never leave repeat-run loops parked on the machine.
- One PR → one CI run → merge → tag, at most, per batch. Never push multiple
  tags in a row; never re-tag the same version.
- PR CI runs (`build.yml`) are fine per-PR; don't spam pushes that each trigger
  a full run — batch related changes into fewer pushes.
- **ALWAYS ask the user before cutting a release** (user rule 2026-12-09):
  never tag/publish on your own initiative. When a batch is complete and
  verified, commit it and ASK whether to release now — proceed only on an
  explicit go-ahead. (No more "when in doubt" — always ask.)
- **Bump size follows batch size** (user rule 2026-12-09): small batches get
  small bumps (`0.5.0.0` -> `0.5.1.0`, NOT `0.6.0.0`); only big feature
  batches bump the minor. The game is far from finished — releases are
  frequent and incremental. When unsure, ask.
- **NO long silent waits** (user rule 2026-12-09): never sit on a polling
  loop without answering the user. CI/release checks are QUICK one-shot API
  calls — check, report the result immediately, act (merge when green). If
  the user says CI is green, trust them and merge — do not re-poll. If a
  build genuinely needs minutes, SAY SO ("building, ~2 min, I'll confirm
  when done") and let a background watcher report — the user must never be
  left hanging in silence.

## Branch model (convention-enforced)

- `dev` = development. `main` = shipping branch, **never pushed directly** —
  only via PR from `dev` (private repo on Free plan: GitHub can't enforce this,
  so the convention is the enforcement).
- Every PR targeting `main` must have green CI before merge.
- Proper releases: push a `v*` tag on `main` → `.github/workflows/release.yml`
  builds + cuts a real (non-prerelease) GitHub Release with commit-based notes.
- Release titles are the tag itself (no project full name). Keep it that way.

## Versioning

- Version lives in TWO places, always kept in sync:
  `HungryHungryFellhounds.csproj` (`<Version>`) and `project.godot`
  (`application/config/version`).
- Four-part `0.0.0.0` scheme; **each part is a single digit 0-9 — never go
  over 9** (user rule 2026-12-17). Incrementing a part that would exceed 9
  CARRIES left: reset that part to 0 and increment the neighbour to its left;
  the carry propagates through every part if needed. Examples:
  `0.7.2.9` +1 -> `0.7.3.0`; `0.7.9.9.9` +1 -> `0.8.0.0.0`;
  `0.9.9.9.9` +1 -> `1.0.0.0.0`. Legacy tags predate the rule
  (`v0.7.2.10`/`v0.7.2.11`) — do not imitate them; every NEW version follows
  the digit rule. **Guarded**: `VersionGuardTests.EveryVersionPartIsASingleDigit`
  asserts every part is 0-9 AND the two version sources stay in sync — it runs
  in CI (`dotnet test`), so a violating bump fails the build. **Pre-commit
  hook** (denies even earlier, at the commit keystroke): `tools/hooks/pre-commit`
  applies the same rule — wire once per clone: `git config core.hooksPath
  tools/hooks`.
- Tag format: `v<version>` (e.g. `v0.0.0.1`). Lightweight tags preferred.

## Verify before every commit/push

```powershell
dotnet build
$godot = "C:\Users\Reinier\Documents\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
& $godot --headless --path . --check-physics --quit-after 5000   # expect PHYSICS CHECK: PASS
& $godot --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # expect GAMEPLAY CHECK: PASS
# The checks quit themselves after their game-time budget (6 s physics /
# 30 s gameplay / 40 s demo) measured in PHYSICS TICKS (true game time,
# robust to headless pacing); --quit-after is only a safety net — keep it
# FAR above the budget, since headless idle fps varies wildly per machine
# (~130-300+) and a too-small net kills the app before the check ever completes.
```

CI runs the same self-checks on fresh checkouts (it must `dotnet build` first —
`.godot/` is not committed). Keep the checks passing; they gate every build.

## Showing the demo to the user (user rule 2026-12-11)

- **Console window too**: when showing the demo/game to the user, they want to
  SEE the log output, not just the game window. Launch with the CONSOLE binary
  via `Start-Process` so a visible console window opens alongside the game
  window: `Start-Process $godot -ArgumentList '--path','.','--demo'`
  (the `_console.exe` binary streams the logs; a new-window launch keeps that
  console visible to the user).
- **Do NOT auto-kill the demo**: no self-initiated `--quit-after` net that
  ends it while showing it — let it run until the user closes it or plays it
  out. The "keep the PC idle" rule still applies AFTER they are done: confirm
  no stray Godot process lingers (kill it only when the user says they are
  finished, or when they ask you to stop).
- **Never run two instances at the same time** (demo or game). The only
  exception: when it is genuinely needed to compare two versions side by side
  (e.g. old vs new feel) — and even then, say so first and keep both visible.

## Godot 4.8 C# specifics (hard-won lessons)

- The **mono** editor binary is mandatory for C# (the plain build cannot load
  C# scripts). Linux zip binary name differs — CI discovers it with `find`.
- Mono export templates install under `~/.local/share/godot/export_templates/4.8.stable.mono`
  (the `.mono` suffix!), not `4.8.stable`. On Windows they live under
  `%APPDATA%\Godot\export_templates\4.8.stable.mono`.
- Godot 4.8 requires **.NET 10** (min TFM): `Godot.NET.Sdk/4.8.0` + `<TargetFramework>net10.0</TargetFramework>`.
  The local .NET SDK is 11.x (fine). CI uses `setup-dotnet` `10.0.x`.
- 4.8 headless pacing: the main loop can tick physics SLOWER than real time
  (~54 ticks/s observed vs 60), so wall-clock check budgets under-advance the
  sim and flake (the catch check failed ~50% on 4.7.2→4.8 wall-clock budgets).
  FIX (settled): check budgets are counted in PHYSICS TICKS (`CheckRunner._tickCount`,
  budget = seconds × `physics/2d/default_steps_per_second`) — true game time on
  every engine. Don't revert to wall-clock budgets.
- C# exports produce `binary + .pck + data_*` (keep the data folder; it bundles
  the .NET runtime — no prerequisite for players, Steam-friendly).
- Headless export does not build the project itself; use
  `DOTNET_CLI_USE_MSBUILD_SERVER=false` to avoid the known build-server hang.
- `TouchScreenButton` texture properties are `TextureNormal`/`TexturePressed`
  (not `NormalTexture`/`PressedTexture`).
- GodotSharp `Vector2` has NO single-float constructor — always
  `new Vector2(x, y)` (Godot 3's implicit float conversion is gone).
- `InputEventScreenTouch` has `Pressed` (true=press, false=release) and
  `Canceled` — there is no `Released` property.
- RigidBody CCD is `ContinuousCd = RigidBody2D.CcdMode.CastShape` (no `CcdEnabled`).
- YAML gotcha: in workflow `run: |` blocks, multi-line strings must be indented
  to the block base indentation or they break the YAML document.

## Credentials (absolute rule)

- **NEVER write tokens/credentials to disk.** Fetch per command in-memory only:
  `"protocol=https`nhost=github.com`n`n" | git credential fill` (user RiddleTime).
- `gh` CLI is not installed locally — use the GitHub REST API via
  `Invoke-RestMethod` with the in-memory token.

## Fast-run playbook (copy-paste; do NOT re-derive)

One-liners for the repeated operations. All GitHub calls use an in-memory token
(see Credentials); `$h` below is the auth header hashtable.

**Current state snapshot (update when it changes):** version `0.7.7.0`
(released via PR #64 dev→main -> tag `v0.7.7.0` — touch scaling batch).
Batch: touch scaling (PR #64): Ui.TouchUiScale = clamp(visibleY/720*0.5, 1..2) scales pad/stick
radii, margins, gaps + label fonts (portrait ~2x vs the old ~1.1x canvas stretch); EdgeMargin
10->24, PadGap 12->20; rebuilt on scale change; 15/15 tests. Earlier: camera fit (PR #63): CameraRig.FitDistance aspect-aware (portrait pulls back until
the arena disc fits horizontally; 16:9/ultrawide keep the legacy 1.75R framing), re-fit on
window SizeChanged; +3 unit tests (12/12). Earlier: Android release (PR #62): release.yml gains an android leg (setup-java v6 + cached Android
SDK trio platform-tools/build-tools 36.1.0/platforms android-36 + keytool debug keystore;
debug-signed dual-arch APK attached to releases; PR CI stays Windows+Linux per the releases-only
decision); export presets exclude tools/* (the gitignored video-analysis frame cache was bundling
into local builds: 1.73 GB -> 83.7 MB) + Android preset (ETC2/ASTC import flag in project.godot);
local toolchain installed (JDK 17 + Android SDK); sideload-test APK: build/android/.
Earlier: fleet-review-fixes plan
Phases 3+4 complete — constants home (0c6ddb: stone constants + BiteFlashSeconds ->
Balance.cs; tick rate single-sourced — CheckRunner.TicksPerSecond for engine code,
ReplayHarness.TickDt for the engine-free harness/test path), stale doc-comment
fixes (47ae8a), small cleanups (80db2c: Hud.Update `detailLabel`, ReportOverCap,
MouseButton enums), performance hot paths (beb373 HUD change-gated writes,
2e1907 comet-trail mesh reuse + ring-buffered trail, bc0a32 ghost-tick break at
4x replay end). Earlier: versioning digit/carry rule — every part
stays 0-9, overflow carries left (0.7.2.9 +1 -> 0.7.3.0); guarded three ways:
pre-commit hook (tools/hooks/pre-commit; wire per clone via
`git config core.hooksPath tools/hooks`), VersionGuardTests (`dotnet test`)
and the CI gate. Earlier: fleet review fixes plan Phase 3 tasks 1-5 —
replay rebuild + beat driver consolidated (ReplayMatchBuilder + ReplayBeatDriver;
harness/tests share one contract), replay config snapshot (format v2 — every
MatchConfig knob recorded incl. RoundIntroDuration; v1 saves stay playable via
the legacy read), command dispatch dedup (one Dispatch point; foreign commands
staged non-destructively + assert tripwire), shared TimeToBite/BiteRange math,
demo arc preview honesty (EffectiveKiteDegrees — the preview shows the real
straight committed chase under default OgFidelity). Earlier: fleet review fixes
plan Phases 1+2 (determinism/data integrity hardening + KAMEHAME charge audio
wired, user-verified). Earlier: replay check finishes at the TRUE end
(ReplayMatchEnded) + end-vs-recorded tick telemetry (faithful re-runs print
a verdict; retest confirmed exact reproduction, no timer overrun). Earlier:
replays list per-row X delete +
scrollable row area; re-run steers exactly the recorded humans (IsHuman
from HumanIndices — no AI double-steer divergence). Earlier: replay playback
controls — pause (Space),
seek +/-10s (A/D), speed 1x/2x/4x (F), restart (R) + on-screen button bar
(mouse/touch); fixes: FastForward advances the beat (seeks land mid-match),
per-frame HUD update restored in the replay state (GO! auto-clear +
scoreboard rows), restart/seek-back work from the replay score screen
(ReplayActive gate). Earlier: docs +
release-notes sync (menu `P` cycles 2-8 players, default 4; demo entry ENTER/WATCH DEMO — the
25 s idle auto-demo was removed in v0.6.6.1). Earlier: CI actions upgraded to
node24-targeting majors (checkout v7, setup-dotnet v6, cache v6,
upload-artifact v7, download-artifact v8) — clears the Node 20 deprecation
warnings in both workflows; don't revert pins to v4. Earlier still: demo
matches record replays too (seeded all-AI re-runs) + fresh seed per match
unless `--seed` pinned it; replays list dropped the ▶ marker/W-S pick
(click/tap to play, Space = newest, Esc back). Earlier: replay-viewer polish — min menu players 2
(cycle wraps 8→2), fix replays list lingering when a replay is picked
(`HideMenu` hides the list layer), replay duration bar (top-centre plate,
elapsed/total m:ss per tick). Earlier: input-log replay system (`plans/replay-system.plan`,
all phases done except the live playtest) — finished matches record HUMAN commands
at the command seam (`ReplayRecorder` on `EnqueueCommand`/`ApplyInput`, IsHuman only),
seeded BY CONSTRUCTION, auto-save ON default (`user://replays/`, last 20), re-watch
from the menu REPLAYS list (`R`) or `--replay=PATH`; re-run = real seeded sim so
beats/SFX/stats work free. Determinism gate in the gameplay check (in-memory AND
file round-trip, fresh sim, identical stats) + 7 unit tests. Also fixed an
intermittent mono-shutdown crash (exit -1073741795, ~1/6 of exits): force
`GC.Collect()` before `Quit` (`Main.QuitClean`). Beats moved to physics-tick
timing (`AppFlow.ProcessBeat`). Earlier batches still in effect: every
contestant has per-match stats (passes / catches / longest+total stone hold /
survival time / blinks / sling kills) shown as a table on the game-over screen
(winner lit on top, the rest sorted by survival time = the order they fell);
sling kill = a throw made while the hound was within Balance.SlingKillRange
(90 px) of the thrower. The demo score screen stays until input (no
auto-restart; SPACE restarts the demo, Esc -> menu). Victory beat: once the
match is decided (one survivor left) the game keeps running ~1 s
(VictoryBeatSeconds) with bites suppressed (MatchSimulation.BitesEnabled) so the
winner's AliveSeconds ends up strictly the longest; survival time excludes the
3-2-1 countdown + frozen bite-message beat (gated on Hound.SimEnabled). Earlier batches still
in effect: OG committed
chase (`--og-fidelity`) is the DEFAULT hound movement; `--drift-feel` opts
back into the legacy drifting carve; `--instant-pass` (OG instant swap) stays
default OFF; entity resize to measured OG proportions ×0.73 (player 16 /
hound 19 / stone 10; the stone is held at the carrier's CENTER with a
0.09 s hound aim-lead convergence guard); telemetry harness (`MotionTelemetry`,
`--telemetry[=path]`, off-by-default) + `tools/compare/compare.py`;
video-analysis tooling under `tools/video-analysis/`. Notes: the
v0.5.10.0 release-run first attempt
hung on the "Create release" step (runner glitch — baseline is 5-9 s), cancelled
+ full rerun published cleanly; patching a release body containing the ×
character fails (PS request-encoding mangles it → 400) — sanitize to ASCII. Current gameplay
standards — do not re-derive:
last-man-standing (no round timer; `--round-time` is only a check/campaign
accelerator); 3-2-1 round countdown (pick a position, carrier revealed at GO);
KAMEHAME-HAAA charge — two stages: slight build to ×1.15 while held (1.2 s
calm, +0.25/s), then ×2.00 SPIKE on the pass (fast snap + "HAAA" blast there)
that RAMPS DOWN toward base over ~1.5 s; a catch does NOT reset it (the stone
is passed/caught immediately, so a catch-reset would kill it instantly) — the
burst decays on its own timer, each new pass re-spikes it;
stone flight (OG-faithful, settled v0.6.4.0->v0.6.5.0): ONE fixed constant
throw speed 800 px/s (`MatchSimulation.StoneFlySpeed`) deliberately ABOVE the
hound's Kamehameha peak so the stone always outruns even the ×2 burst;
human-reaction wind-up (stone waits at the thrower for the difficulty's
ReactionTime before flying); straight constant-speed flight toward the
receiver's CURRENT position (leads a running player); luminous violet comet
trail + bright head while flying; `--instant-pass` (instant item swap) stays
default OFF;
pass-skill cooldown (fixed 1.1 s skill cooldown — halved by user request, decoupled from the charge;
the carrier cannot re-pass while the countdown ring runs, reset at round
start); AI release threshold resynced to ×1.10; teleport blink (E key /
right-click / BLINK touch pad, `teleport_p1` action; 10 s cooldown reset at
round start; mouse modes = jump straight to the cursor, touch / keyboard-only
= blink along the steering direction (touch ~300 px); AI carriers blink ~320 px
away from the hound's
projected spot when time-to-bite ≤ 0.5 s — disabled in headless checks via
`TeleportEnabled` for determinism; violet countdown ring on every contestant +
fading departure echo, redraw-gated like the pass ring); hound = committed chase (OG default: kite 0, near-instant redirect); the
legacy drifting carve (`MaxTurnRadius 200`, `MinTurnRate 1.25`, kite 10°)
stays behind `--drift-feel`; gaze tracks the ball
instantly, BaseSpeed 310 (+22/round, +3.5/s), snap recovery 30–60% with a charge-scaled ramp 300->500 px/s²); true-circle arena + hound-only
outer band; mouse controls (cursor-follow + left-click pass aiming at the
cursor-nearest contestant); procedural SFX (no audio assets); smooth-edges AA
option (persisted); name tags; AI reactions are human-like (emergency sling
fires immediately as a reflex, planned sling after a short scaled delay,
carrier flees from a stale hound spot; the hound commits to redirects with a difficulty-scaled delay); campaign = groundwork only (`Campaign.cs`
seeded levels — per-level match params not yet applied); check budgets
6 s / 30 s / 20 s / 40 s game time (physics / gameplay / catch / demo). Hound-arc history: the mistaken `v0.5.3.0`
(tight "video-fidelity" arc) was DELETED (release + tag); `v0.5.4.0` REVERTED
to the drifting carve (main `cdc8d1e`) after live play showed the retune
wrong. Next: commit small steps as they land, then **ask the user** before
cutting the next release — keep bump sizes small for small batches. Bump both
version fields BEFORE opening the PR so the release carries the new version.
Known quirk: rare engine-level velocity transients (over-cap at tick start,
self-healing) — the physics check tolerates them via the sustained-overshoot
guard; don't "fix" by loosening containment.

**1. Verify locally (run before every push):**

```powershell
dotnet build
$godot = "C:\Users\Reinier\Documents\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
& $godot --headless --path . --check-physics --quit-after 5000                    # PHYSICS CHECK: PASS
& $godot --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # GAMEPLAY CHECK: PASS
```

**2. GitHub state (tags / releases / open PRs / recent CI runs):**

```powershell
$cred = "protocol=https`nhost=github.com`n`n" | git credential fill
$tok = ($cred | Select-String '^password=').ToString().Substring(9)
$h = @{ Authorization = "Bearer $tok"; Accept = 'application/vnd.github+json' }
$repo = 'https://api.github.com/repos/RiddleTime/HungryHungryFellhoundsGodot'
(Invoke-RestMethod "$repo/pulls?state=open" -Headers $h) | ForEach-Object { "#$($_.number) $($_.title)" }
(Invoke-RestMethod "$repo/actions/runs?per_page=8" -Headers $h).workflow_runs |
  ForEach-Object { "$($_.id) $($_.status)/$($_.conclusion) $($_.head_branch) $($_.event)" }
```

**3. Merge a green PR + cut the release (one batch = one tag):**

```powershell
$pr = Invoke-RestMethod "$repo/pulls/N" -Headers $h            # check mergeable + head sha == local dev HEAD
git rev-parse HEAD                                              # must equal $pr.head.sha, CI green on that sha
Invoke-RestMethod "$repo/pulls/N/merge" -Method Put -Headers $h -Body (@{merge_method='merge'} | ConvertTo-Json)
$main = Invoke-RestMethod "$repo/git/ref/heads/main" -Headers $h   # merge commit sha
Invoke-RestMethod "$repo/git/refs" -Method Post -Headers $h -Body (@{ref='refs/tags/vX.Y.Z.W'; sha=$main.object.sha} | ConvertTo-Json)
git fetch origin; git merge --ff-only origin/main               # sync local dev with main
```

Creating the tag via the API on `main`'s head is the lightweight-tag path —
no local tag push needed, and it respects the no-direct-push-to-main rule.

**4. Confirm the release — quickly, no silent waits:** one-shot check
`"$repo/releases/tags/vX.Y.Z.W"` → `prerelease=False`, both zips attached.
If it isn't published yet (the build takes a couple of minutes), TELL the
user it is building and set a background watcher that reports when done —
never block silently. Same rule for PR CI: one-shot status check, report,
merge when green — and if the user says it is green, merge immediately.

**Don't redo:** CI workflow fixes (quit-after nets are 5000/60000 — settled);
check budgets are settled at 6 s / 30 s / 20 s / 40 s game time, counted in
PHYSICS TICKS (true game time — settled 2026-12-11 during the 4.8 migration;
don't revert to wall-clock budgets or the old 3/22/30 numbers); export template
paths (`4.8.stable.mono`); mono binary discovery; release-notes generation (all
working since v0.0.0.0/v0.0.0.1); CI action pins are node24 majors (checkout v7,
setup-dotnet v6, cache v6, upload-artifact v7, download-artifact v8 — verified
`runs.using: node24` on 2026-12-16); don't revert to v4 pins. Patching release
bodies: send ASCII-only (the ×
character breaks the PS request encoding → 400). Don't push tags from `dev`; don't
open a PR whose head isn't CI-verified; don't run more than one full CI round per batch.

## Misc

- **Commit small steps** (user rule 2026-12-09): small, focused commits with
  clear messages — and commit each verified feature/fix IMMEDIATELY as its own
  commit; never let a session's work pile up uncommitted in the working tree.
  Local commits are free — pushes still follow the CI-batching rule above.
- Keep the game lightweight: Compatibility (GL) renderer, no heavy assets,
  custom shaders only if needed.
- Touch-playable is a goal (Chromebook ARM + Android): keyboard, mouse AND
  touch paths must all work; the PASS pad is bound to the same input action
  as the Space key.
