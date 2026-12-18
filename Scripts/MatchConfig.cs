using System;
using System.IO;

namespace HungryHungryFellhounds;

/// Everything that defines one match. The (planned, see PLAN.md Phase 8)
/// campaign builds a MatchConfig per level — seeded difficulty, lives, round
/// time, player count — instead of Main hard-coding constants. Adding a
/// per-match knob means adding a property here, not touching game flow.
public sealed class MatchConfig
{
    /// Hard cap on contestants (HUD chips + ring layout are tuned for this).
    public const int MaxPlayers = 8;

    /// How this process runs (Normal / Demo / HeadlessCheck). Behavior sites
    /// read this instead of scattered CLI bool flags; set from the CLI at
    /// startup (FromCli).
    public RuntimeMode Mode { get; set; } = RuntimeMode.Normal;

    /// The match's RNG: every simulation randomness site (carrier pick, spawn
    /// sampling, hound-mode roll, AI jitter, reaction rolls) reads this instead
    /// of the global GD.RandRange. Seedable — a fixed seed makes a run
    /// reproducible (the campaign's per-level pattern); default = time-based.
    public Random Rng { get; set; } = new();

    public AiProfile Difficulty { get; set; } = AiProfile.Normal;
    public HoundMode HoundModeChoice { get; set; } = HoundMode.Mix;
    /// 0 = last-man-standing (user): no round timer — rounds end by bites
    /// alone. The headless checks pass --round-time to resolve rounds fast
    /// as a test accelerator.
    public float RoundTimeLimit { get; set; }
    public int PlayerCount { get; set; } = 4;

    /// OG-fidelity movement profile (Phase 8): the hound runs a COMMITTED chase
    /// (no kite offset, near-instant redirect commit) instead of the drifting
    /// carve. Default ON (CliOptions: `--drift-feel` opts back into the
    /// drifting feel).
    public bool OgFidelity { get; set; }
    /// OG-fidelity stone pass (Phase 8): the stone transfers INSTANTLY (the OG
    /// item swap) instead of flying as a straight-line zip. Default OFF — the
    /// current flight lerp stays the fallback. A/B against the charge layer.
    public bool InstantPass { get; set; }
    public int StartingLives { get; set; } = 3;
    /// The pre-round countdown (user): contestants pick a position while the
    /// hound waits; the carrier + stone are revealed at GO.
    public float RoundIntroDuration { get; set; } = 3f;

    /// Authority model (Phase 4 net seam): true = this process runs the match
    /// sim (solo play / the host); false = a client that predicts locally and
    /// reconciles against host snapshots. Solo play is ALWAYS authoritative —
    /// the flag is the knob the netcode flips, not a new code path.
    public bool Authority { get; set; } = true;

    /// The match RNG seed (--seed); null = time-based. Recorded matches capture
    /// it (the replay re-run reproduces every RNG site) — StartGame assigns one
    /// when a replay recorder attaches and none was given.
    public int? Seed { get; set; }

    /// Default match from the command line (menu play, headless checks).
    public static MatchConfig FromCli(CliOptions cli) => new()
    {
        Mode = cli.AnyCheck ? RuntimeMode.HeadlessCheck
            : cli.DemoLaunch ? RuntimeMode.Demo
            : RuntimeMode.Normal,
        Difficulty = cli.Difficulty,
        HoundModeChoice = cli.HoundModeChoice,
        RoundTimeLimit = cli.RoundTimeLimit,
        PlayerCount = cli.PlayerCount,
        OgFidelity = cli.OgFidelity,
        InstantPass = cli.InstantPass,
        // Seeded RNG (--seed N) for reproducible runs; default time-based.
        Rng = cli.Seed is int seed ? new Random(seed) : new Random(),
        Seed = cli.Seed,
    };

    // ---------- Binary snapshot (replay config embedding — task 42ee2a) ----------
    // Same pattern as PlayerCommand: every knob flows into the replay file
    // automatically — adding a knob here needs NO recorder/file/builder change.
    // The Rng is NOT serialized: it is rebuilt from Seed on read.

    public void WriteTo(BinaryWriter w)
    {
        w.Write((int)Mode);
        w.Write(Difficulty.Name);
        w.Write(Difficulty.SpeedMult);
        w.Write(Difficulty.ReactionTime);
        w.Write(Difficulty.TargetSmarts);
        w.Write(Difficulty.Jitter);
        w.Write(Difficulty.PanicChance);
        w.Write(Difficulty.HoundSpeedMult);
        w.Write((int)HoundModeChoice);
        w.Write(RoundTimeLimit);
        w.Write(PlayerCount);
        w.Write(OgFidelity);
        w.Write(InstantPass);
        w.Write(StartingLives);
        w.Write(RoundIntroDuration);
        w.Write(Authority);
        if (Seed.HasValue)
        {
            w.Write(true);
            w.Write(Seed.Value);
        }
        else
        {
            w.Write(false);
        }
    }

    public static MatchConfig ReadFrom(BinaryReader r)
    {
        var config = new MatchConfig
        {
            Mode = (RuntimeMode)r.ReadInt32(),
            Difficulty = new AiProfile
            {
                Name = r.ReadString(),
                SpeedMult = r.ReadSingle(),
                ReactionTime = r.ReadSingle(),
                TargetSmarts = r.ReadSingle(),
                Jitter = r.ReadSingle(),
                PanicChance = r.ReadSingle(),
                HoundSpeedMult = r.ReadSingle(),
            },
            HoundModeChoice = (HoundMode)r.ReadInt32(),
            RoundTimeLimit = r.ReadSingle(),
            PlayerCount = r.ReadInt32(),
            OgFidelity = r.ReadBoolean(),
            InstantPass = r.ReadBoolean(),
            StartingLives = r.ReadInt32(),
            RoundIntroDuration = r.ReadSingle(),
            Authority = r.ReadBoolean(),
        };
        if (r.ReadBoolean())
        {
            config.Seed = r.ReadInt32();
        }
        config.Rng = new Random(config.Seed ?? 0);
        return config;
    }
}