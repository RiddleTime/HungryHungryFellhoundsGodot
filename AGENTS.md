# AGENTS.md — instructions for AI agents working in this repo

Hungry Hungry Fellhounds: a Godot 4.7.2 (.NET/C#) clone of the Warcraft III custom
map **"Hungry Hungry Felhounds"** (hot-potato chase: a felhound chases whoever
carries the felstone; players run, pass the stone to redirect the hound, and
survive). See `PLAN.md` for the full plan and `README.md` for the player-facing docs.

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
- When in doubt, ask the user before cutting a release.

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
- Four-part `0.0.0.0` scheme; each part is an Int32 (max 2,147,483,647).
- Tag format: `v<version>` (e.g. `v0.0.0.1`). Lightweight tags preferred.

## Verify before every commit/push

```powershell
dotnet build
$godot = "C:\Users\Reinier\Documents\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
& $godot --headless --path . --check-physics --quit-after 5000   # expect PHYSICS CHECK: PASS
& $godot --headless --path . --check-gameplay --round-time 8 --quit-after 60000   # expect GAMEPLAY CHECK: PASS
# The checks quit themselves after their game-time budget (3 s / 22 s);
# --quit-after is only a safety net — keep it FAR above the budget, since
# headless idle fps varies wildly per machine (~130-300+) and a too-small net
# kills the app before the check ever completes.
```

CI runs the same self-checks on fresh checkouts (it must `dotnet build` first —
`.godot/` is not committed). Keep the checks passing; they gate every build.

## Godot 4.7 C# specifics (hard-won lessons)

- The **mono** editor binary is mandatory for C# (the plain build cannot load
  C# scripts). Linux zip binary name differs — CI discovers it with `find`.
- Mono export templates install under `~/.local/share/godot/export_templates/4.7.2.stable.mono`
  (the `.mono` suffix!), not `4.7.2.stable`.
- C# exports produce `binary + .pck + data_*` (keep the data folder; it bundles
  the .NET runtime — no prerequisite for players, Steam-friendly).
- Headless export does not build the project itself; use
  `DOTNET_CLI_USE_MSBUILD_SERVER=false` to avoid the known build-server hang.
- `TouchScreenButton` texture properties are `TextureNormal`/`TexturePressed`
  (not `NormalTexture`/`PressedTexture`).
- GodotSharp 4.7 `Vector2` has NO single-float constructor — always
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

**Current state snapshot (update when it changes):** version `0.3.2.0`
(**unreleased** — latest tag is `v0.3.1.0`). The in-flight batch on `dev` on top
of that = **proper interactive main menu** (`MenuScreen.cs`: PLAY / WATCH DEMO /
CAMPAIGN / Difficulty / Players / QUIT buttons, mouse + touch, keyboard aliases)
+ **CLI demo flag** (`--demo` launches the all-AI attract mode, skipping the
menu; the headless check flag is renamed `--check-demo`, `--demo-check` kept as
an alias; `--cli-help` prints usage — `--help`/`-h` are engine-reserved) + the
campaign-ladder groundwork. This is a **feature** batch.
Next version to cut: bump both version fields to `0.3.3.0` (or `0.4.0.0` for a
feature batch — which this is) BEFORE opening the PR, so the release carries the
new version.
Known quirk: rare engine-level velocity transients (over-cap at tick start,
self-healing) — the physics check tolerates them via the sustained-overshoot
guard; don't "fix" by loosening containment.

**1. Verify locally (run before every push):**

```powershell
dotnet build
$godot = "C:\Users\Reinier\Documents\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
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

**4. Watch the release run:** poll `"$repo/actions/runs?per_page=5"` until the
`release.yml` run on the new tag is `completed/success`, then confirm the
release: `"$repo/releases"` → `prerelease=False`, both zips attached.

**Don't redo:** CI workflow fixes (quit-after nets are 5000/60000 — settled);
export template paths; mono binary discovery; release-notes generation (all
working since v0.0.0.0/v0.0.0.1). Don't push tags from `dev`; don't open a PR
whose head isn't CI-verified; don't run more than one full CI round per batch.

## Misc

- Small, focused commits with clear messages.
- Keep the game lightweight: Compatibility (GL) renderer, no heavy assets,
  custom shaders only if needed.
- Touch-playable is a goal (Chromebook ARM + Android): keyboard AND touch
  paths must both work; the CHOMP/pad action is bound to the same input action
  as the Space key.
