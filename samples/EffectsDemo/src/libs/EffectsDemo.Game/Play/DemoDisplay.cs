using EffectsDemo.Game.Settings;

namespace EffectsDemo.Game.Play;

/// <summary>What the page shows over the picture. Two of them are equal when they look the same.</summary>
/// <param name="Settings">The values of the panel.</param>
/// <param name="Selected">The marked line of the panel.</param>
/// <param name="IsPanelVisible">Whether the panel is on the screen.</param>
/// <param name="TourStep">The number of the picture the tour shows, from 0; -1 without the tour.</param>
/// <param name="FrameRate">How many pictures are drawn in a second.</param>
/// <param name="Help">What it says about keys and buttons.</param>
public sealed record DemoDisplay(DemoSettings Settings, int Selected, bool IsPanelVisible, int TourStep, int FrameRate, DemoHelp Help)
{
    /// <summary>Gets whether the tour runs.</summary>
    public bool IsTour => TourStep >= 0;
}
