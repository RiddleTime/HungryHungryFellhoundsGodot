using Godot;

using Xunit;

namespace HungryHungryFellhounds.Tests;

/// Touch-UI scale (2026-12-18 phone feedback): landscape/desktop (visible
/// height 720) stays at 1 = legacy sizing; portrait scales up; extreme
/// aspect clamps at 2.
public sealed class TouchUiScaleTests
{
	[Fact]
	public void LandscapeAndDesktopStayAtOne()
	{
		Assert.Equal(1f, Ui.TouchUiScale(new Vector2(1280f, 720f)));
		Assert.Equal(1f, Ui.TouchUiScale(new Vector2(2816f, 720f)));
	}

	[Fact]
	public void PortraitScalesUp()
	{
		Assert.Equal(2816f / 720f * 0.5f, Ui.TouchUiScale(new Vector2(1440f, 2816f)), 3);
	}

	[Fact]
	public void VeryTallClampsAtTwo()
	{
		Assert.Equal(2f, Ui.TouchUiScale(new Vector2(1440f, 4000f)));
	}
}
