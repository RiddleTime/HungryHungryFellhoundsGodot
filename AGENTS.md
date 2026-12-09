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
- RigidBody CCD is `ContinuousCd = RigidBody2D.CcdMode.CastShape` (no `CcdEnabled`).
- YAML gotcha: in workflow `run: |` blocks, multi-line strings must be indented
  to the block base indentation or they break the YAML document.

## Credentials (absolute rule)

- **NEVER write tokens/credentials to disk.** Fetch per command in-memory only:
  `"protocol=https`nhost=github.com`n`n" | git credential fill` (user RiddleTime).
- `gh` CLI is not installed locally — use the GitHub REST API via
  `Invoke-RestMethod` with the in-memory token.

## Misc

- Small, focused commits with clear messages.
- Keep the game lightweight: Compatibility (GL) renderer, no heavy assets,
  custom shaders only if needed.
- Touch-playable is a goal (Chromebook ARM + Android): keyboard AND touch
  paths must both work; the CHOMP/pad action is bound to the same input action
  as the Space key.
