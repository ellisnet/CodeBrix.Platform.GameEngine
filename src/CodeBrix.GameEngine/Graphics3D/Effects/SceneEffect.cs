using System.Collections.Generic;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// An effect in a 3D scene, such as fire or rain. The scene it was added to calls its methods, on the thread that
/// draws; a game only creates the effect, adds it and changes its settings.
/// </summary>
/// <remarks>
/// The settings of an effect belong to the effect, and what it made with the graphics device belongs to the device. When
/// the device is lost, the scene unloads the effect and loads it again with the new device, and the settings are still
/// there.
/// </remarks>
public abstract class SceneEffect
{
    private static readonly IReadOnlyList<LocalLight> NoLights = [];

    /// <summary>Gets or sets whether the effect is updated and drawn. Its lights are off while it is not.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Gets whether the effect has a graphics device now.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>Gets the lights of the effect. The scene adds them to its own, after each <see cref="Update"/>.</summary>
    public virtual IReadOnlyList<LocalLight> Lights => NoLights;

    internal void Load(GraphicsContext graphics)
    {
        OnLoad(graphics);
        IsLoaded = true;
    }

    internal void Unload()
    {
        IsLoaded = false;
        OnUnload();
    }

    /// <summary>Makes what the effect needs of the graphics device.</summary>
    /// <param name="graphics">The context of the device.</param>
    protected abstract void OnLoad(GraphicsContext graphics);

    /// <summary>Releases what <see cref="OnLoad"/> made.</summary>
    protected abstract void OnUnload();

    /// <summary>Moves the effect on. It is called once for each picture, before the first pass.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="camera">The camera of the picture.</param>
    /// <param name="seconds">The time since the last picture; 0 while the game stands still.</param>
    public abstract void Update(GraphicsFrame frame, Camera camera, float seconds);

    /// <summary>Draws the effect, over the models and the sky.</summary>
    /// <param name="pass">The pass of the scene.</param>
    /// <param name="camera">The camera of the picture.</param>
    /// <param name="lighting">The light of the scene.</param>
    public abstract void Draw(RenderPass pass, Camera camera, SceneLighting lighting);
}
