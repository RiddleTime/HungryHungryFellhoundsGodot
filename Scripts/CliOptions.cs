using Godot;
using System;

/// Typed view of the command line. New flags (future: --seed, --level, ...)
/// parse here so Main stays free of arg-spelunking and every consumer reads
/// one consistent, validated options object.
public sealed class CliOptions
{
    public bool CheckPhysics { get; private set; }
    public bool CheckGameplay { get; private set; }
    public bool DemoCheck { get; private set; }

    public AiProfile Difficulty { get; private set; } = AiProfile.Normal;
    /// Index into AiProfile.All (so the menu can cycle away from the CLI pick).
    public int DifficultyIndex { get; private set; } = 1;
    public float RoundTimeLimit { get; private set; } = 45f;
    public HoundMode HoundModeChoice { get; private set; } = HoundMode.Mix;
    /// Contestant count (--players, clamped to MatchConfig.MaxPlayers).
    public int PlayerCount { get; private set; } = 4;

    /// Any headless self-check mode active (checks run the sim all-AI).
    public bool AnyCheck => CheckPhysics || CheckGameplay || DemoCheck;

    public static CliOptions Parse(string[] args)
    {
        var options = new CliOptions
        {
            CheckPhysics = Array.IndexOf(args, "--check-physics") >= 0,
            CheckGameplay = Array.IndexOf(args, "--check-gameplay") >= 0,
            DemoCheck = Array.IndexOf(args, "--demo") >= 0,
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

        return options;
    }
}