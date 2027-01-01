using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.UI.Graphics;

namespace CodeBrix.GameEngine.Host.Graphics3D;

/// <summary>Hands the device and the frames of a <see cref="WebGpuRenderView"/> to a <see cref="GameScene3D"/>, which may change.</summary>
internal sealed class SceneRenderer : GraphicsSceneRenderer
{
    private volatile GameScene3D? _scene;

    /// <summary>Gets or sets the scene. A view that has its device already gives it to the new scene at once.</summary>
    public GameScene3D? Scene
    {
        get => _scene;
        set
        {
            if (ReferenceEquals(_scene, value))
                return;

            GameScene3D? before = _scene;
            _scene = null;
            if (Graphics is not null)
            {
                before?.Unload(Graphics);
                value?.Load(Graphics);
            }

            _scene = value;
        }
    }

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics) => _scene?.Load(graphics);

    /// <inheritdoc />
    protected override void OnDraw(GraphicsFrame frame, float deltaSeconds)
    {
        if (_scene is { } scene)
            scene.Render(frame, frame.Target, deltaSeconds);
    }

    /// <inheritdoc />
    protected override void OnOverlay(GfxCanvas canvas, GfxSize size) => _scene?.DrawOverlays(canvas, size);

    /// <inheritdoc />
    protected override void OnUnload(string reason)
    {
        // There is no context when the machine has no graphics device at all.
        if (Graphics is not null)
            _scene?.Unload(Graphics);
    }
}
