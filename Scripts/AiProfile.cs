using Godot;
using System.Collections.Generic;

/// AI difficulty model: one profile = one "how well does the AI play" setting.
/// The same profile model drives every contestant's brain (movement speed,
/// reaction time, when the carrier decides to pass, how well it predicts the
/// hound, and how smart its pass-target choice is).
public sealed class AiProfile
{
	public string Name { get; init; } = "Normal";

	/// Movement speed relative to the base contestant speed.
	public float SpeedMult { get; init; } = 1f;

	/// Seconds between AI decisions (reaction time).
	public float ReactionTime { get; init; } = 0.2f;

	/// Carrier considers passing when the hound is within this many pixels.
	public float PassThreshold { get; init; } = 220f;

	/// 0..1 blend for pass-target choice: 0 = always the nearest contestant,
	/// 1 = always the one farthest from the hound (best "sling" geometry).
	public float TargetSmarts { get; init; } = 0.5f;

	/// Random steering noise (0..1) — makes weaker AI look/human-fallible.
	public float Jitter { get; init; } = 0f;

	/// Chance (0..1) to SKIP a pass opportunity when the hound is close —
	/// this fumble is how AI contestants actually get bitten. Weak AI panics.
	public float PanicChance { get; init; } = 0f;

	/// Hound speed multiplier for this difficulty (levels scale on top).
	public float HoundSpeedMult { get; init; } = 1f;

	public static readonly AiProfile Easy = new()
	{
		Name = "Easy",
		SpeedMult = 0.82f,
		ReactionTime = 0.45f,
		PassThreshold = 150f,
		TargetSmarts = 0.2f,
		Jitter = 0.55f,
		PanicChance = 0.35f,
		HoundSpeedMult = 0.8f,
	};

	public static readonly AiProfile Normal = new()
	{
		Name = "Normal",
		SpeedMult = 1f,
		ReactionTime = 0.22f,
		PassThreshold = 220f,
		TargetSmarts = 0.55f,
		Jitter = 0.2f,
		PanicChance = 0.12f,
		HoundSpeedMult = 1f,
	};

	public static readonly AiProfile Hard = new()
	{
		Name = "Hard",
		SpeedMult = 1.08f,
		ReactionTime = 0.1f,
		PassThreshold = 300f,
		TargetSmarts = 0.85f,
		Jitter = 0f,
		PanicChance = 0.02f,
		HoundSpeedMult = 1.15f,
	};

	public static readonly IReadOnlyList<AiProfile> All = new[] { Easy, Normal, Hard };

	public static AiProfile FromName(string name)
	{
		foreach (AiProfile profile in All)
		{
			if (profile.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
			{
				return profile;
			}
		}
		return Normal;
	}
}
