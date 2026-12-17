using System;
using System.IO;
using System.Text.RegularExpressions;

using Xunit;

namespace HungryHungryFellhounds.Tests;

/// Version GUARD (user rule 2026-12-17): every part of the four-part version
/// is a single digit 0-9 (never over 9 — overflow carries left when bumping,
/// e.g. 0.7.2.9 +1 -> 0.7.3.0), and the TWO version sources (csproj <Version>
/// + project.godot config/version) stay in sync. CI runs `dotnet test`, so a
/// violating bump fails the build. Legacy tags (v0.7.2.10/.11) predate the
/// rule — this guards every NEW version.
public sealed class VersionGuardTests
{
	/// Walk up from the test output dir to the repo root (the first directory
	/// containing project.godot).
	private static string RepoRoot()
	{
		string? dir = AppContext.BaseDirectory;
		for (int i = 0; i < 8 && dir is not null; i++)
		{
			if (File.Exists(Path.Combine(dir, "project.godot")))
			{
				return dir;
			}
			dir = Directory.GetParent(dir)?.FullName;
		}
		throw new InvalidOperationException("repo root not found from the test output dir");
	}

	private static string[] VersionParts()
	{
		string root = RepoRoot();
		Match godotMatch = Regex.Match(
			File.ReadAllText(Path.Combine(root, "project.godot")),
			"config/version=\"([0-9.]+)\"");
		Assert.True(godotMatch.Success, "project.godot has no config/version");
		Match csprojMatch = Regex.Match(
			File.ReadAllText(Path.Combine(root, "HungryHungryFellhounds.csproj")),
			"<Version>([0-9.]+)</Version>");
		Assert.True(csprojMatch.Success, "HungryHungryFellhounds.csproj has no <Version>");
		// The two sources must stay in sync (AGENTS.md versioning rule).
		Assert.Equal(godotMatch.Groups[1].Value, csprojMatch.Groups[1].Value);
		return godotMatch.Groups[1].Value.Split('.');
	}

	[Fact]
	public void EveryVersionPartIsASingleDigit()
	{
		string[] parts = VersionParts();
		Assert.Equal(4, parts.Length);
		foreach (string part in parts)
		{
			// A single digit 0-9 — "10" or higher fails here (the guard).
			Assert.Matches("^[0-9]$", part);
		}
	}
}
