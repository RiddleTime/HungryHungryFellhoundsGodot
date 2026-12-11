using Godot;
using System.Collections.Generic;

namespace HungryHungryFellhounds;

/// AI difficulty model: one profile = one "how well does the AI play" setting.
/// A record: value equality makes profile comparisons cheap and deterministic
/// (the campaign's per-level assertions can compare profiles by value).
/// The same profile model drives every contestant's brain (movement speed,
/// reaction time, pass-target smarts, steering jitter, panic-fumble chance,
/// and the hound's speed multiplier). The carrier's release timing is shared
/// across profiles (charge / time-to-bite loop — see Player.TryPass); the
/// profile's PanicChance is what makes weak AI fumble it.
public sealed record AiProfile
{
	public string Name { get; init; } = "Normal";

	/// Movement speed relative to the base contestant speed.
	public float SpeedMult { get; init; } = 1f;

	/// Seconds between AI decisions (reaction time).
	public float ReactionTime { get; init; } = 0.2f;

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
		TargetSmarts = 0.85f,
		Jitter = 0f,
		PanicChance = 0.02f,
		HoundSpeedMult = 1.15f,
	};

	/// Menu slot: selecting it re-rolls a fresh random profile (see
	/// MakeProcedural) so every pick is a different flavor of challenge.
	public static readonly AiProfile ProceduralSlot = new() { Name = "Procedural" };

	public static readonly IReadOnlyList<AiProfile> All = new[] { Easy, Normal, Hard, ProceduralSlot };

	/// Procedural difficulty: every parameter is randomized between the Easy
	/// and Hard bounds, so no two rolls play the same. Seeded (the seed is in
	/// the name) so a run can be reproduced — the campaign ladder builds on
	/// this: one seed per level -> one difficulty per level.
	public static AiProfile MakeProcedural() => MakeProcedural((int)GD.RandRange(0, 999999));

	/// Seeded overload: the campaign's per-level determinism lives here.
	public static AiProfile MakeProcedural(int seed)
	{
		var rng = new System.Random(seed);

		float Between(float easyValue, float hardValue) =>
			easyValue + (float)rng.NextDouble() * (hardValue - easyValue);

		return new AiProfile
		{
			Name = $"Procedural #{seed % 100000:D5}",
			SpeedMult = Between(Easy.SpeedMult, Hard.SpeedMult),
			ReactionTime = Between(Easy.ReactionTime, Hard.ReactionTime),
			TargetSmarts = Between(Easy.TargetSmarts, Hard.TargetSmarts),
			Jitter = Between(Easy.Jitter, Hard.Jitter),
			PanicChance = Between(Easy.PanicChance, Hard.PanicChance),
			HoundSpeedMult = Between(Easy.HoundSpeedMult, Hard.HoundSpeedMult),
		};
	}

	/// Swap the procedural menu slot for an actual rolled profile.
	public static AiProfile Materialize(AiProfile profile) =>
		ReferenceEquals(profile, ProceduralSlot) ? MakeProcedural() : profile;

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
