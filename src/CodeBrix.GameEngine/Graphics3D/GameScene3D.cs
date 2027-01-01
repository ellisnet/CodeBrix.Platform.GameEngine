using System;
using System.Collections.Generic;
using System.Threading;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GraphicsCore.WebGpu.Native;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The base of a 3D game's picture: a game derives from it, adds its things and effects, and moves them in
/// <see cref="OnUpdate"/>. The scene draws them in high dynamic range at a size of its own, adds the bloom, and tone maps the
/// result into the view. A Host shows it, on the desktop with the Game3DView.
/// </summary>
/// <remarks>
/// <para>
/// WHAT COMES BACK BY ITSELF when the graphics device was lost: everything the scene was told. <see cref="Objects"/>,
/// effects, overlays, <see cref="Lighting"/>, <see cref="Sky"/>, <see cref="Camera"/> and all settings stay, and the models
/// are loaded again. So add them one time, in the constructor or while the game goes on, and not in <see cref="OnLoad"/>.
/// WHAT DOES NOT: what the game itself made with the graphics context. Make that in <see cref="OnLoad"/>, which is called
/// for each new device, and forget it in <see cref="OnUnload"/>.
/// </para>
/// <para>
/// THREADS: once a Host shows the scene, everything here belongs to the thread that draws, which is not the engine thread.
/// The rules of the game run on the engine thread and hand their finished steps over with a <see cref="StepFeed{T}"/>.
/// </para>
/// <para>
/// ORDER OF A PICTURE: <see cref="OnUpdate"/>, the camera, <see cref="OnPrepare"/>, the effects move on; then, in one pass,
/// <see cref="OnDrawFirst"/>, the solid things from near to far with those of <see cref="OnDrawModels"/>, the background,
/// the sky, <see cref="OnDrawBlended"/>, the effects, and the transparent things.
/// </para>
/// </remarks>
public abstract class GameScene3D
{
    // A game that stood still for a while goes on slowly rather than far away.
    private const float LongestStep = 0.1f;

    private readonly List<SceneEffect> _effects = [];
    private readonly SceneQueue _queue = new();
    private ISceneOverlay[] _overlays = [];
    private FollowCamera? _followCamera;
    private ProceduralSkyOptions? _sky;
    private EnvironmentMap? _skyMap;
    private bool _isSkyChanged;
    private MoodSky? _moodSky;
    private int _samples = 4;

    private ModelRenderer? _renderer;
    private SkyboxRenderer? _skybox;
    private BloomRenderer? _bloomRenderer;
    private ToneMapper? _toneMapper;
    private HeadlessRenderTarget? _picture;

    /// <summary>Creates the scene. Nothing touches the graphics device before a Host loads it.</summary>
    protected GameScene3D()
    {
        Models = new ModelStore(model => _renderer?.Forget(model));
    }

    /// <summary>Gets the camera. A <see cref="FollowCamera"/> moves it; without one the game does.</summary>
    public Camera Camera { get; } = new() { FieldOfView = 0.95f, NearPlane = 0.2f, FarPlane = 320f };

    /// <summary>
    /// Gets the light of the scene: the main light, the light of the sky and the game's own lamps. The lights of the effects
    /// are in it only while a picture is drawn.
    /// </summary>
    public SceneLighting Lighting { get; } = new();

    /// <summary>Gets the things in the scene. Their order does not matter.</summary>
    public List<SceneObject> Objects { get; } = [];

    /// <summary>Gets the models of the scene, to load some of them early or to release them.</summary>
    public ModelStore Models { get; }

    /// <summary>Gets the effects in the scene, in the order they are drawn.</summary>
    public IReadOnlyList<SceneEffect> Effects => _effects;

    /// <summary>Gets what is drawn over the finished picture, in that order.</summary>
    public IReadOnlyList<ISceneOverlay> Overlays => Volatile.Read(ref _overlays);

    /// <summary>Gets how many pixels the picture is drawn with; it adapts to the speed of the machine.</summary>
    public PictureScale PictureScale { get; } = new();

    /// <summary>Gets the part of the scene in which the main light casts shadows.</summary>
    public SunShadowBox SunShadows { get; } = new();

    /// <summary>Gets or sets the shine around what is very bright; <see langword="null"/> for none.</summary>
    public BloomSettings? Bloom { get; set; } = new() { Threshold = 1.1f, Intensity = 0.7f, Radius = 5 };

    /// <summary>Gets or sets how the bright colours of the scene are brought into the range of a display.</summary>
    public ToneMapOperator ToneMapping { get; set; } = ToneMapOperator.AcesFitted;

    /// <summary>Gets or sets how bright the picture is; 1 by default.</summary>
    public float Exposure { get; set; } = 1f;

    /// <summary>Gets or sets whether the sky is drawn; <see langword="true"/> by default. It lights the scene either way.</summary>
    public bool ShowsSky { get; set; } = true;

    /// <summary>Gets or sets the colour behind everything while no sky is drawn.</summary>
    public Color4 BackColor { get; set; } = Color4.Black;

    /// <summary>
    /// Gets or sets the light of the hour: a ready-made one such as <see cref="LightMood.Night"/>, one of the game's own, or a
    /// blend of two. <see langword="null"/>, the default, leaves all light to the game.
    /// </summary>
    /// <remarks>
    /// For each picture it sets the sky (instead of <see cref="Sky"/>), the main light and the light from all sides in
    /// <see cref="Lighting"/>, <see cref="Exposure"/>, and the threshold and the intensity of <see cref="Bloom"/>; change them
    /// in the mood. A <see cref="SkyLightsEffect"/> of the scene follows it too. Its values may change at any time, on the
    /// thread that draws: <see cref="LightMood.SetBetween"/> in <see cref="OnUpdate"/> lets the evening come.
    /// </remarks>
    public LightMood? Mood { get; set; }

    /// <summary>
    /// Gets or sets the sky. The scene makes it, puts it into <see cref="Lighting"/> and makes it again for a new device. Set
    /// it again after a change in the options. <see langword="null"/>, the default, leaves
    /// <see cref="SceneLighting.Environment"/> to the game.
    /// </summary>
    public ProceduralSkyOptions? Sky
    {
        get => _sky;
        set
        {
            _sky = value;
            _isSkyChanged = true;
        }
    }

    /// <summary>Gets or sets how many samples each pixel is made of: 4, the default, for smooth edges, or 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not 1 or 4.</exception>
    public int Samples
    {
        get => _samples;
        set => _samples = value is 1 or 4 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A pixel has 1 or 4 samples.");
    }

    /// <summary>Gets or sets the camera that follows somebody; <see langword="null"/>, the default, when the game moves the camera.</summary>
    public FollowCamera? FollowCamera
    {
        get => _followCamera;
        set
        {
            _followCamera = value;
            if (value is null)
            {
                foreach (SceneObject thing in Objects)
                    thing.ClearanceAlpha = 1f;
            }
        }
    }

    /// <summary>
    /// Gets or sets whether time stands still: nothing moves, and the picture is still drawn. It may be set in
    /// <see cref="OnUpdate"/> and then counts for the same picture.
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>Gets the time the scene has seen, in seconds, without the pauses. It goes on when the device is lost.</summary>
    public float Time { get; private set; }

    /// <summary>Gets whether the scene has a graphics device now.</summary>
    public bool IsLoaded => Graphics is not null;

    /// <summary>Gets the graphics context; <see langword="null"/> while the scene is not loaded. The Host owns it.</summary>
    protected GraphicsContext? Graphics { get; private set; }

    /// <summary>Adds an effect. One that is in the scene already stays where it is.</summary>
    /// <param name="effect">The effect.</param>
    public void AddEffect(SceneEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (_effects.Contains(effect))
            return;
        if (Graphics is not null)
            effect.Load(Graphics);
        _effects.Add(effect);
    }

    /// <summary>Takes an effect out of the scene.</summary>
    /// <param name="effect">The effect.</param>
    /// <returns><see langword="true"/> if it was there.</returns>
    public bool RemoveEffect(SceneEffect effect)
    {
        if (!_effects.Remove(effect))
            return false;
        if (effect.IsLoaded)
            effect.Unload();
        return true;
    }

    /// <summary>Adds something that is drawn over the picture, such as the sticks on a touch screen. Any thread.</summary>
    /// <param name="overlay">The overlay. One that is there already stays where it is.</param>
    public void AddOverlay(ISceneOverlay overlay)
    {
        ArgumentNullException.ThrowIfNull(overlay);

        // The overlays are drawn on another thread: a list that was handed out is never changed.
        ISceneOverlay[] before;
        do
        {
            before = Volatile.Read(ref _overlays);
            if (Array.IndexOf(before, overlay) >= 0)
                return;
        }
        while (Interlocked.CompareExchange(ref _overlays, [.. before, overlay], before) != before);
    }

    /// <summary>Takes away what was drawn over the picture. Any thread.</summary>
    /// <param name="overlay">The overlay.</param>
    /// <returns><see langword="true"/> if it was there.</returns>
    public bool RemoveOverlay(ISceneOverlay overlay)
    {
        ISceneOverlay[] before;
        do
        {
            before = Volatile.Read(ref _overlays);
            if (Array.IndexOf(before, overlay) < 0)
                return false;
        }
        while (Interlocked.CompareExchange(ref _overlays, Array.FindAll(before, one => !ReferenceEquals(one, overlay)), before) != before);

        return true;
    }

    /// <summary>
    /// Gives the scene a graphics device. A Host calls it when the device is there, and again after a loss; a game does not
    /// call it. A scene that is still loaded leaves its old device first.
    /// </summary>
    /// <param name="graphics">The context. The Host keeps it and disposes it after <see cref="Unload"/>.</param>
    public void Load(GraphicsContext graphics)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        if (Graphics is not null)
            Unload(Graphics);

        Graphics = graphics;
        try
        {
            Models.Load(graphics);
            _renderer = graphics.CreateModelRenderer();
            _renderer.FrustumCulling = true;
            _skybox = graphics.CreateSkyboxRenderer();
            _bloomRenderer = graphics.CreateBloomRenderer();
            _toneMapper = graphics.CreateToneMapper();
            _isSkyChanged = _sky is not null;
            OnLoad(graphics);
            foreach (SceneEffect effect in _effects)
            {
                if (!effect.IsLoaded)
                    effect.Load(graphics);
            }

            // Now, and not with the first picture, which would come late.
            foreach (SceneObject thing in Objects)
                thing.Load(Models);
        }
        catch
        {
            Unload(graphics);
            throw;
        }
    }

    /// <summary>Takes the graphics device from the scene. A Host calls it when the device is lost or the view is gone.</summary>
    /// <param name="graphics">The context the scene was loaded with. With another one nothing happens: the scene is in another view by now.</param>
    public void Unload(GraphicsContext graphics)
    {
        if (Graphics is null || !ReferenceEquals(Graphics, graphics))
            return;

        try
        {
            OnUnload();
        }
        finally
        {
            try
            {
                foreach (SceneEffect effect in _effects)
                {
                    if (effect.IsLoaded)
                        effect.Unload();
                }
            }
            finally
            {
                ReleaseAll();
            }
        }
    }

    /// <summary>Draws a picture. A Host calls it for each frame; a scene without a device draws nothing.</summary>
    /// <param name="frame">The frame. The Host submits it.</param>
    /// <param name="target">Where the finished picture goes.</param>
    /// <param name="deltaSeconds">The time since the last picture.</param>
    public void Render(GraphicsFrame frame, RenderTargetView target, float deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (Graphics is null || !ReferenceEquals(frame.Context, Graphics) || target.Width <= 0 || target.Height <= 0)
            return;

        PictureScale.UseSize(target.Width, target.Height);
        PictureScale.Count(deltaSeconds);

        float seconds = IsPaused || !(deltaSeconds > 0f) ? 0f : MathF.Min(deltaSeconds, LongestStep);
        float before = Time;
        Time += seconds;
        OnUpdate(seconds);
        if (IsPaused)
        {
            seconds = 0f;
            Time = before;
        }

        PrepareSky(IsPaused ? deltaSeconds : seconds);
        if (_followCamera is not null)
        {
            _followCamera.Update(Camera, seconds);
            _followCamera.ClearView(Camera, Objects, seconds);
        }

        OnPrepare(frame, seconds);
        _queue.Begin(Camera.Position);
        foreach (SceneObject thing in Objects)
        {
            thing.Advance(seconds);
            thing.Collect(_queue, Models);
        }

        SunShadows.Apply(Lighting, Camera.Target);
        foreach (SceneEffect effect in _effects)
        {
            if (effect.IsEnabled)
                effect.Update(frame, Camera, seconds);
        }

        DrawScene(frame, PreparePicture(target.Width, target.Height));
        Finish(frame, target);
    }

    /// <summary>Draws what belongs over the picture. A Host calls it while the window is painted, on whatever thread that is.</summary>
    /// <param name="canvas">The canvas over the picture.</param>
    /// <param name="size">The size of the picture, in the units of the canvas.</param>
    public void DrawOverlays(GfxCanvas canvas, GfxSize size)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        foreach (ISceneOverlay overlay in Volatile.Read(ref _overlays))
        {
            int state = canvas.Save();
            try
            {
                overlay.Draw(canvas, size);
            }
            finally
            {
                canvas.RestoreToCount(state);
            }
        }
    }

    /// <summary>
    /// Makes what the game itself needs of the graphics device. It is called for each new device; the models and effects of
    /// the scene need nothing here.
    /// </summary>
    /// <param name="graphics">The context, the same as <see cref="Graphics"/>.</param>
    protected virtual void OnLoad(GraphicsContext graphics)
    {
    }

    /// <summary>Forgets what <see cref="OnLoad"/> made. The context is still there, and releases it by itself later.</summary>
    protected virtual void OnUnload()
    {
    }

    /// <summary>Moves the things of the scene to where they are in the next picture. It is called once for each picture.</summary>
    /// <param name="seconds">The time since the last picture; 0 while the game stands still.</param>
    protected abstract void OnUpdate(float seconds);

    /// <summary>
    /// Called when the camera is in its place and before anything is drawn: for lights that go with the camera, and for
    /// what has to be done before a pass.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="seconds">The time since the last picture; 0 while the game stands still.</param>
    protected virtual void OnPrepare(GraphicsFrame frame, float seconds)
    {
    }

    /// <summary>Draws into the pass of the scene before everything else.</summary>
    /// <param name="pass">The pass: 16-bit float colours, with depth.</param>
    protected virtual void OnDrawFirst(RenderPass pass)
    {
    }

    /// <summary>Adds models of the game's own to those of the scene.</summary>
    /// <param name="models">The renderer, which takes models with its Draw methods now.</param>
    protected virtual void OnDrawModels(ModelRenderer models)
    {
    }

    /// <summary>Draws what shines or lets light through, after the solid things and the sky and before the effects.</summary>
    /// <param name="pass">The pass: 16-bit float colours, with depth.</param>
    protected virtual void OnDrawBlended(RenderPass pass)
    {
    }

    private void DrawScene(GraphicsFrame frame, HeadlessRenderTarget picture)
    {
        List<LocalLight> lights = Lighting.LocalLights;
        int own = lights.Count;
        try
        {
            foreach (SceneEffect effect in _effects)
            {
                if (effect.IsEnabled)
                    AddLights(lights, effect.Lights);
            }

            using RenderPass pass = frame.BeginRenderPass(picture.View, BackColor);
            OnDrawFirst(pass);
            _renderer!.Begin(pass, Camera, Lighting);
            try
            {
                OnDrawModels(_renderer);
                _queue.Draw(_renderer);
                _renderer.EndOpaque();
                if (ShowsSky)
                    _skybox!.Draw(pass, Camera, Lighting);
                OnDrawBlended(pass);
                foreach (SceneEffect effect in _effects)
                {
                    if (effect.IsEnabled)
                        effect.Draw(pass, Camera, Lighting);
                }
            }
            finally
            {
                // Also after an error: a renderer that was left open could not draw the next picture.
                if (_renderer.IsDrawing)
                    _renderer.End();
            }
        }
        finally
        {
            lights.RemoveRange(own, lights.Count - own);
        }
    }

    private static void AddLights(List<LocalLight> lights, IReadOnlyList<LocalLight> more)
    {
        for (int index = 0; index < more.Count; index++)
        {
            if (!lights.Contains(more[index]))
                lights.Add(more[index]);
        }
    }

    private void Finish(GraphicsFrame frame, RenderTargetView target)
    {
        if (Bloom is not null)
        {
            _bloomRenderer!.Settings = Bloom;
            _bloomRenderer.Apply(frame, _picture!.Color);
        }

        _toneMapper!.Operator = ToneMapping;
        _toneMapper.Exposure = Exposure;
        using RenderPass pass = frame.BeginRenderPass(target, Color4.Black);
        _toneMapper.Apply(pass, _picture!.Color);
    }

    private HeadlessRenderTarget PreparePicture(int width, int height)
    {
        width = Math.Max(1, (int)(width * PictureScale.Scale));
        height = Math.Max(1, (int)(height * PictureScale.Scale));
        if (_picture is not null && _picture.Width == width && _picture.Height == height && _picture.SampleCount == _samples)
            return _picture;

        _picture?.Dispose();
        _picture = null;
        _picture = _samples == 1
            ? Graphics!.CreateHeadlessTarget(width, height, TextureFormat.RGBA16Float)
            : Graphics!.CreateHeadlessTargetWithSamples(width, height, _samples, TextureFormat.RGBA16Float);
        return _picture;
    }

    private void PrepareSky(float seconds)
    {
        if (Mood is { } mood)
        {
            UseMood(mood, seconds);
            return;
        }

        if (_moodSky is not null)
        {
            ReleaseMoodSky();
            _isSkyChanged = _sky is not null;
        }

        if (!_isSkyChanged)
            return;

        _isSkyChanged = false;
        ReleaseSky();
        if (_sky is not null)
        {
            _skyMap = Graphics!.CreateProceduralSky(_sky);
            Lighting.Environment = _skyMap;
        }
    }

    private void UseMood(LightMood mood, float seconds)
    {
        ReleaseSky();
        _moodSky ??= new MoodSky(Graphics!);
        _moodSky.Update(mood, seconds);
        mood.ApplyTo(Lighting);
        Lighting.Environment = _moodSky.Environment;
        Exposure = mood.Exposure;
        if (Bloom is not null)
        {
            Bloom.Threshold = mood.BloomThreshold;
            Bloom.Intensity = mood.BloomIntensity;
        }

        foreach (SceneEffect effect in _effects)
        {
            if (effect is SkyLightsEffect lights)
                lights.Use(mood);
        }
    }

    private void ReleaseMoodSky()
    {
        if (_moodSky is null)
            return;
        if (ReferenceEquals(Lighting.Environment, _moodSky.Environment))
            Lighting.Environment = null;
        _moodSky.Dispose();
        _moodSky = null;
    }

    private void ReleaseSky()
    {
        if (_skyMap is null)
            return;
        if (ReferenceEquals(Lighting.Environment, _skyMap))
            Lighting.Environment = null;
        _skyMap.Dispose();
        _skyMap = null;
    }

    private void ReleaseAll()
    {
        foreach (SceneObject thing in Objects)
            thing.Forget();
        _queue.Clear();
        ReleaseSky();
        ReleaseMoodSky();

        // Whatever sky the game made itself belonged to the device too.
        Lighting.Environment = null;
        Models.Unload();
        _picture?.Dispose();
        _toneMapper?.Dispose();
        _bloomRenderer?.Dispose();
        _skybox?.Dispose();
        _renderer?.Dispose();
        _picture = null;
        _toneMapper = null;
        _bloomRenderer = null;
        _skybox = null;
        _renderer = null;
        Graphics = null;
    }
}
