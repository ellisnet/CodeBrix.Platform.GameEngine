namespace EffectsDemo.Game.Play;

/// <summary>What the page says about keys and buttons. The names come from the bindings and fit the connected controller.</summary>
/// <param name="Camera">How the camera is moved.</param>
/// <param name="Lines">How the lines of the panel are used.</param>
/// <param name="Actions">What else there is to press.</param>
/// <param name="PanelKey">The key that hides the panel and brings it back.</param>
public sealed record DemoHelp(string Camera, string Lines, string Actions, string PanelKey);
