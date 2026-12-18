using System;

using Xunit;

namespace HungryHungryFellhounds.Tests;

/// Camera framing math (mobile aspect fix 2026-12-18): FitDistance must keep
/// the legacy desktop framing at the design 16:9 aspect and pull back on
/// narrow (portrait) viewports until the arena disc fits horizontally.
public sealed class CameraFitTests
{
	private const float R = 100f;
	private const float Vfov = 60f;

	private static double HorizontalFitRequired(float r, float vFovDeg, float aspect)
	{
		double hHalf = Math.Atan(Math.Tan(vFovDeg * Math.PI / 180 / 2) * aspect);
		return r / Math.Tan(hHalf);
	}

	[Fact]
	public void DesignAspectKeepsLegacyFraming()
	{
		Assert.Equal(1.75 * R, CameraRig.FitDistance(R, Vfov, 16f / 9f), 3);
	}

	[Fact]
	public void UltrawideNeverGetsCloserThanDesign()
	{
		Assert.Equal(1.75 * R, CameraRig.FitDistance(R, Vfov, 2.2f), 3);
	}

	[Fact]
	public void PortraitFitsHorizontally()
	{
		float aspect = 9f / 19.5f;
		Assert.True(CameraRig.FitDistance(R, Vfov, aspect) >= HorizontalFitRequired(R, Vfov, aspect));
	}
}
