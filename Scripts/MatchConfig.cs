/// Everything that defines one match. The (planned, see PLAN.md Phase 8)
/// campaign builds a MatchConfig per level — seeded difficulty, lives, round
/// time, player count — instead of Main hard-coding constants. Adding a
/// per-match knob means adding a property here, not touching game flow.
public sealed class MatchConfig
{
    /// Hard cap on contestants (HUD chips + ring layout are tuned for this).
    public const int MaxPlayers = 8;

    public AiProfile Difficulty { get; set; } = AiProfile.Normal;
    public HoundMode HoundModeChoice { get; set; } = HoundMode.Mix;
    public float RoundTimeLimit { get; set; } = 45f;
    public int PlayerCount { get; set; } = 4;
    public int StartingLives { get; set; } = 3;
    /// The pre-round countdown (user): contestants pick a position while the
    /// hound waits; the carrier + stone are revealed at GO.
    public float RoundIntroDuration { get; set; } = 3f;

    /// Default match from the command line (menu play, headless checks).
    public static MatchConfig FromCli(CliOptions cli) => new()
    {
        Difficulty = cli.Difficulty,
        HoundModeChoice = cli.HoundModeChoice,
        RoundTimeLimit = cli.RoundTimeLimit,
        PlayerCount = cli.PlayerCount,
    };
}