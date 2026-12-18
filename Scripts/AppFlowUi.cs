namespace HungryHungryFellhounds;

/// The UI adapters AppFlow drives (Main constructs them). Grouped into one
/// parameter object so the AppFlow constructor signature stays small (task
/// 1ba088) — eight screens/pads/overlay, pure wiring, no sim state.
public sealed record AppFlowUi(
	Hud Hud,
	MenuScreen Menu,
	SettingsScreen Settings,
	ReplayListScreen ReplayList,
	ReplayControls ReplayControls,
	Overlay GameOverOverlay,
	TouchPads TouchPads,
	TouchStick TouchStick,
	TouchMenuButton TouchMenuButton);