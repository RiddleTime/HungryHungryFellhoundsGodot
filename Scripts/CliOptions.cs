using Godot;
using System;

namespace HungryHungryFellhounds;

/// Typed view of the command line. New flags (future: --seed, --level, ...)
/// parse here so Main stays free of arg-spelunking and every consumer reads
/// one consistent, validated options object.
public sealed class CliOptions
{
    /// Usage text printed by --cli-help (kept here so the flag list lives in
    /// one place, next to the parser).
    public const string Usage = """
        Hungry Hungry Fellhounds - command line options

        Modes:
          --demo               start straight in the all-AI demo (attract) mode,
                               skipping the menu
          --replay=PATH        headless re-run of a saved replay file (the
                               determinism-gate tool; also verifiable from the
                               menu's REPLAYS list)
          --check-physics      headless physics self-check (6 s game-time budget)
          --check-gameplay     headless all-AI gameplay self-check (30 s budget)
          --check-catch        headless convergence check: forces a carrier to
                               HOLD + kite and asserts the hound bites within
                               the budget (anti-loop regression gate)
          --check-demo         headless demo self-check with containment watchdog
                               (40 s budget); aliases: --demo-check
          --cli-help           show this help (NOT --help/-h: the engine grabs
                               those first, so they never reach the game)

        Match options:
          --difficulty NAME    easy | normal | hard | procedural (default: normal)
          --players N          contestant count 1..8 (default: 4)
          --round-time SECS    round time limit (0 = last-man-standing, the
                               default; the headless checks set it to resolve
                               rounds fast)
          --hound-mode MODE    seek | intercept | cutoff | mix (default: mix)
          --seed N             seed the match RNG (reproducible runs — the
                               headless checks and the netcode determinism
                               gate use it; default: time-based)

        Analysis:
          --telemetry[=PATH]   record motion telemetry to a CSV (or .jsonl)
                               and write it on exit. DEFAULT OFF (headless
                               checks stay quiet); bare --telemetry writes
                               telemetry.csv.

        OG-fidelity profiles (OG committed chase is now the DEFAULT):
          --drift-feel         restore the legacy drifting hound carve
                               (kite offset + scaled reaction delay)
          --og-fidelity        no-op alias (committed chase is the default)
          --instant-pass       stone transfers instantly (OG item swap)
                               instead of the flight zip (default OFF)
        """;

    public bool CheckPhysics { get; private set; }
    public bool CheckGameplay { get; private set; }
    /// Headless CATCH CHECK (--check-catch): forces a carrier to HOLD (never
    /// pass) and kites, asserting the hound CONVERGES and bites within the
    /// budget — the anti-loop regression gate (CI).
    public bool CheckCatch { get; private set; }
    /// Headless DEMO CHECK (--check-demo): the all-AI demo with the containment
    /// watchdog, a 40 s game-time budget and a PASS/FAIL exit code (CI gate).
    public bool DemoCheck { get; private set; }
    /// Launch straight into demo (attract) mode, skipping the menu (--demo).
    public bool DemoLaunch { get; private set; }
    /// Print the usage text and quit (--cli-help; --help/-h are engine-reserved).
    public bool Help { get; private set; }

    public AiProfile Difficulty { get; private set; } = AiProfile.Normal;
    /// Index into AiProfile.All (so the menu can cycle away from the CLI pick).
    public int DifficultyIndex { get; private set; } = 1;
    /// 0 = last-man-standing (the default); the headless checks pass
    /// --round-time to resolve rounds fast.
    public float RoundTimeLimit { get; private set; }
    public HoundMode HoundModeChoice { get; private set; } = HoundMode.Mix;
    /// Contestant count (--players, clamped to MatchConfig.MaxPlayers).
    public int PlayerCount { get; private set; } = 4;
    /// Match-RNG seed (--seed N); null = time-based (the default). Seeded runs
    /// are reproducible — the determinism verification gate and the future
    /// campaign / netcode replay both rely on this.
    public int? Seed { get; private set; }

    /// Motion-telemetry export path (--telemetry[=PATH]); null = OFF (default,
    /// so headless checks stay quiet). Bare --telemetry -> telemetry.csv.
    public string? TelemetryPath { get; private set; }

    /// Replay re-run path (--replay=PATH): headless re-run of a saved replay
    /// file — the determinism-gate tool (null = OFF).
    public string? ReplayPath { get; private set; }

    /// OG-fidelity movement profile: committed hound chase (no kite offset /
    /// reaction delay) — DEFAULT ON (measured from the showcase video + the
    /// recovered map JASS). --drift-feel restores the legacy drifting carve;
    /// --og-fidelity remains a harmless no-op alias.
    public bool OgFidelity { get; private set; } = true;
    /// OG-fidelity stone pass (--instant-pass): instant item swap, no flight.
    /// Default OFF (flight-lerp fallback).
    public bool InstantPass { get; private set; }

    /// Any headless self-check mode active (checks run the sim all-AI).
    public bool AnyCheck => CheckPhysics || CheckGameplay || CheckCatch || DemoCheck;

    public static CliOptions Parse(string[] args)
    {
        var options = new CliOptions
        {
            CheckPhysics = HasFlag(args, "--check-physics"),
            CheckGameplay = HasFlag(args, "--check-gameplay"),
            CheckCatch = HasFlag(args, "--check-catch"),
            // The demo check keeps its historical alias; --demo itself now
            // means "launch demo mode" (DemoLaunch below).
            DemoCheck = HasFlag(args, "--check-demo") || HasFlag(args, "--demo-check"),
            DemoLaunch = HasFlag(args, "--demo"),
            // --cli-help, NOT --help/-h: the engine consumes those before the
            // game starts, so they would never reach OS.GetCmdlineArgs().
            Help = HasFlag(args, "--cli-help"),
            // OG committed chase is the DEFAULT; --drift-feel opts back into
            // the legacy drifting carve (--og-fidelity is accepted as a no-op
            // alias — the default already matches it).
            OgFidelity = !HasFlag(args, "--drift-feel"),
            InstantPass = HasFlag(args, "--instant-pass"),
        };

        int idx = Array.IndexOf(args, "--difficulty");
        if (idx >= 0 && idx + 1 < args.Length)
        {
            AiProfile parsed = AiProfile.FromName(args[idx + 1]);
            options.Difficulty = AiProfile.Materialize(parsed);
            for (int i = 0; i < AiProfile.All.Count; i++)
            {
                if (ReferenceEquals(AiProfile.All[i], parsed))
                {
                    options.DifficultyIndex = i;
                }
            }
        }

        idx = Array.IndexOf(args, "--round-time");
        if (idx >= 0 && idx + 1 < args.Length && float.TryParse(args[idx + 1], out float limit))
        {
            options.RoundTimeLimit = limit;
        }

        idx = Array.IndexOf(args, "--seed");
        if (idx >= 0 && idx + 1 < args.Length && int.TryParse(args[idx + 1], out int seed))
        {
            options.Seed = seed;
        }

        idx = Array.IndexOf(args, "--players");
        if (idx >= 0 && idx + 1 < args.Length && int.TryParse(args[idx + 1], out int players))
        {
            options.PlayerCount = Mathf.Clamp(players, 1, MatchConfig.MaxPlayers);
        }

        idx = Array.IndexOf(args, "--hound-mode");
        if (idx >= 0 && idx + 1 < args.Length)
        {
            options.HoundModeChoice = args[idx + 1].Trim().ToLowerInvariant() switch
            {
                "seek" => HoundMode.Seek,
                "intercept" => HoundMode.Intercept,
                "cutoff" => HoundMode.CutOff,
                _ => HoundMode.Mix,
            };
        }

        // --telemetry[=PATH]: bare flag -> telemetry.csv; --telemetry=PATH -> PATH.
        foreach (string arg in args)
        {
            if (arg == "--telemetry")
            {
                options.TelemetryPath = "telemetry.csv";
                break;
            }
            if (arg.StartsWith("--telemetry=", StringComparison.Ordinal))
            {
                // Empty/whitespace path = invalid: leave telemetry OFF (a flush
                // to "" throws on every exit — task 68340b).
                string path = arg.Substring("--telemetry=".Length);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    options.TelemetryPath = path;
                }
                break;
            }
            if (arg.StartsWith("--replay=", StringComparison.Ordinal))
            {
                options.ReplayPath = arg.Substring("--replay=".Length);
                break;
            }
        }

        return options;
    }

    private static bool HasFlag(string[] args, string flag) =>
        Array.IndexOf(args, flag) >= 0;
}