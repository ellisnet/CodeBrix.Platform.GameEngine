using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Numerics;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Drawing.Coordinates;
using CodeBrix.GameEngine.Drawing.Direct;
using CodeBrix.GameEngine.Drawing.Sprites;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Host.Hosting;
using CodeBrix.GameEngine.Host.Rendering;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GameEngine.Timers;
using Torchlight.Brix.Art;
using Torchlight.Brix.Game;
using Windows.System;
using SpriteHorizontalAlignment = CodeBrix.GameEngine.Drawing.Sprites.HorizontalAlignment;
using SpriteVerticalAlignment = CodeBrix.GameEngine.Drawing.Sprites.VerticalAlignment;

namespace Torchlight.Brix; //was previously: Gondwana.Torchlight;

/// <summary>
/// Game host for the Torchlight.Brix sample: a walk through a dark dungeon with a torch in hand.
/// </summary>
/// <remarks>
/// <para>
/// All the lights belong to one <see cref="DirectLightLayer"/>, and <see cref="DirectLightBlockers"/> tell it
/// which tiles are walls, so that no light shines through them. Two darkness overlays follow that light layer:
/// a <see cref="DirectDarknessOverlay"/>, which covers the view, and a
/// <see cref="DirectSceneLayerDarknessOverlay"/>, which covers the dungeon. Only one of them is shown at a time,
/// so that they can be compared. They lift the darkness only where the light really gets to.
/// </para>
/// <para>
/// The explorer walks in the engine's fixed-step hook, on the engine thread. The plan of the dungeon and the
/// rule that walls stop the explorer are in <see cref="DungeonMap"/>.
/// </para>
/// </remarks>
public sealed class TorchlightGameHost : CodeBrixGameHost
{
    private const int StepsPerSecond = 120;

    //After a longer stall than this many steps the explorer goes on from the same place.
    private const int MaximumStepsAtOnce = StepsPerSecond / 20;

    private const float WalkSpeedTilesPerSecond = 4.2f;
    private const float DefaultTorchRadius = 155f;
    private const float SmallestTorchRadius = 60f;
    private const float LargestTorchRadius = 270f;
    private const float TorchRadiusStep = 15f;
    private const float FlameRadius = 4f;       //how soft the edges of the shadows are
    private const float TorchIntensity = 0.95f;
    private const float SconceIntensity = 0.82f;
    private const float SmallestZoom = 0.5f;
    private const float LargestZoom = 3f;
    private const float ZoomStep = 1.2f;

    //One notch of a mouse wheel.
    private const float WheelNotch = 120f;

    //VirtualKey has no names for the plus and the minus key of the main keyboard.
    private const VirtualKey PlusKey = (VirtualKey)187;
    private const VirtualKey MinusKey = (VirtualKey)189;

    /// <summary>
    /// The size the game is drawn in. The canvas fits the finished picture into the window.
    /// </summary>
    public static readonly Size PictureSize = new(960, 640);

    private static readonly Rectangle HudBounds = new(14, 10, PictureSize.Width - 30, 102);

    private static readonly VirtualKey[] _monitoredKeys =
    [
        VirtualKey.W, VirtualKey.A, VirtualKey.S, VirtualKey.D,
        VirtualKey.Up, VirtualKey.Left, VirtualKey.Down, VirtualKey.Right,
        VirtualKey.V, VirtualKey.B, VirtualKey.F, VirtualKey.T, VirtualKey.L, VirtualKey.R,
        VirtualKey.Z, VirtualKey.X, VirtualKey.C,
        PlusKey, VirtualKey.Add, MinusKey, VirtualKey.Subtract,
        VirtualKey.Escape
    ];

    private readonly GfxTypeface _font;
    private readonly DungeonMap _map = new();
    private readonly HashSet<VirtualKey> _keysDown = [];
    private readonly List<DirectRadialLight> _sconceLights = [];

    private Tilesheet _sheet = null!;
    private SceneLayer _actorLayer = null!;
    private Sprite _player = null!;
    private DirectLightLayer _lights = null!;
    private DirectRadialLight _playerTorch = null!;
    private DirectDarknessOverlay _viewDarkness = null!;
    private DirectSceneLayerDarknessOverlay _layerDarkness = null!;
    private TextBlock _hud = null!;

    private bool _flickers = true;
    private bool _isDark = true;
    private bool _usesLayerDarkness;
    private bool _sconcesBurn = true;
    private bool _torchBurns = true;
    private float _torchRadius = DefaultTorchRadius;
    private int _playerFrame = DungeonArt.HeroDown;
    private string _frameRate = "FPS: --";

    /// <summary>
    /// Initializes a new instance of the <see cref="TorchlightGameHost"/> class.
    /// </summary>
    /// <param name="renderSurface">
    /// The canvas the game renders into. Its render resolution must be <see cref="PictureSize"/>, and its
    /// <see cref="GameSurfaceCanvas.UseGpuRendering"/> flag must already be set, because the render tier cannot
    /// change once the scene pipeline exists.
    /// </param>
    /// <param name="fontFile">The font file for everything the game writes, by its name in <see cref="GameFiles"/>.</param>
    public TorchlightGameHost(GameSurfaceCanvas renderSurface, string fontFile)
        : base(renderSurface)
    {
        _font = GfxTypeface.FromData(GfxData.CreateCopy(GameFiles.ReadAllBytes(fontFile)))
            ?? throw new InvalidDataException($"The font of the game cannot be read: {fontFile}");
    }

    /// <summary>
    /// Raised when the player wants to leave the game. It is raised on the engine thread.
    /// </summary>
    public event EventHandler? ExitRequested;

    /// <inheritdoc />
    protected override void LoadTilesheets()
    {
        _sheet = Engine.Managers.Tilesheets.LoadFromBitmap("torchlight-art", DungeonArt.CreateBitmap());
        _sheet.DefaultRegion.TileSize = new Size(DungeonArt.TileSize, DungeonArt.TileSize);
    }

    /// <inheritdoc />
    protected override Scene CreateInitialScene()
    {
        var scene = new Scene();
        SceneLayer floorLayer = AddLayer(scene, 0);
        _actorLayer = AddLayer(scene, 10);

        for (int row = 0; row < DungeonMap.Rows; row++)
        {
            for (int column = 0; column < DungeonMap.Columns; column++)
            {
                floorLayer[column, row]!.CurrentFrame = _sheet[DungeonMap.GetFloor(column, row), 0];

                int frame = _map.GetObject(column, row);

                if (frame != DungeonMap.NoObject)
                    _actorLayer[column, row]!.CurrentFrame = _sheet[frame, 0];
            }
        }

        return scene;
    }

    /// <inheritdoc />
    protected override void OnSceneBound()
    {
        RenderSurface.Host.Backbuffer.ClearColor = new GfxColor(20, 22, 30);
        LimitCamera();
    }

    /// <inheritdoc />
    protected override void CreateSprites()
    {
        _player = Engine.Managers.Sprites.CreateSprite(_actorLayer, _sheet[_playerFrame, 0], "explorer");
        _player.RenderSize = new Size(30, 32);
        _player.HorizAlign = SpriteHorizontalAlignment.Center;
        _player.VertAlign = SpriteVerticalAlignment.Middle;
        _player.SetPosition(DungeonMap.Spawn);
        _player.Visible = true;
        _player.ZOrder = 100;

        var camera = RenderSurface.Host.ViewManager.Views[0].Camera;
        camera.FollowCentered(_player, speed: 12f, hard: true);
        camera.CenterOnGrid(_actorLayer, (int)DungeonMap.Spawn.X, (int)DungeonMap.Spawn.Y);
    }

    /// <inheritdoc />
    protected override void CreateDirectDrawings()
    {
        var host = RenderSurface.Host;
        var view = host.ViewManager.Views[0];

        //The overlays need no blockers of their own: they take over those of the lights they track.
        _lights = new DirectLightLayer(host, _actorLayer)
        {
            Blockers = new DirectLightBlockers(
                _actorLayer, tile => _map.IsWall(tile.GridCoordinatesAbs.X, tile.GridCoordinatesAbs.Y))
            {
                SourceSizePx = FlameRadius
            }
        };

        //An overlay that tracks a light layer also tracks the lights that are added to it later.
        _viewDarkness = new DirectDarknessOverlay(host, view, _actorLayer, "view-darkness")
            .SetDarknessColor(Color.Black)
            .SetDarknessOpacity(214)
            .SetInnerClearRadiusRatio(0.18f)
            .SetMidpointRadiusRatio(0.62f)
            .SetMidpointStrength(0.48f);
        _viewDarkness.TrackLightLayer(_lights, radiusScale: 1.16f);

        var dungeon = new Rectangle(
            0, 0, DungeonMap.Columns * DungeonArt.TileSize, DungeonMap.Rows * DungeonArt.TileSize);
        _layerDarkness = new DirectSceneLayerDarknessOverlay(host, _actorLayer, dungeon, "layer-darkness")
            .SetDarknessColor(Color.Black)
            .SetDarknessOpacity(214)
            .SetInnerClearRadiusRatio(0.18f)
            .SetMidpointRadiusRatio(0.62f)
            .SetMidpointStrength(0.48f);
        _layerDarkness.TrackLightLayer(_lights, radiusScale: 1.16f);
        ShowDarkness();

        _playerTorch = _lights.AddTorchLight(
            TileCenter(DungeonMap.Spawn), _torchRadius, Color.FromArgb(210, 255, 178, 68), "explorer-torch");
        _playerTorch.Intensity = TorchIntensity;
        _playerTorch.FlickerEnabled = true;
        _playerTorch.FlickerAmount = 0.12f;
        _playerTorch.FlickerRefreshHz = 12;

        //Every torch flickers at a rate of its own.
        for (int i = 0; i < DungeonMap.Sconces.Count; i++)
        {
            DirectRadialLight light = _lights.AddTorchLight(
                SconceLightCenter(DungeonMap.Sconces[i]), 112f, Color.FromArgb(170, 255, 146, 50), $"sconce-{i + 1}");
            light.Intensity = SconceIntensity;
            light.FlickerEnabled = true;
            light.FlickerAmount = 0.15f;
            light.FlickerRefreshHz = 7 + i;
            _sconceLights.Add(light);
        }

        //The HUD belongs to the view like the first overlay, so it needs a higher Z-order to stay readable.
        _hud = new TextBlock(host, view, HudBounds, "torchlight-hud")
            .SetFont(_font, 16f, 12f)
            .SetColors(new GfxColor(255, 227, 185), new GfxColor(21, 23, 30, 222))
            .SetAlignment(GfxTextAlign.Left, TextBlock.VerticalAlign.Center)
            .SetMaxLines(3)
            .UseShadow();
        _hud.HorizontalPadding = 12;
        _hud.ZOrder = 30_000;
        UpdateHud();
    }

    /// <inheritdoc />
    protected override void OnKeyboardAdapterInitialized()
    {
        if (Engine.Input.KeyboardEventPoller is not { } keyboard)
            return;

        keyboard.KeyDown += OnKey;

        foreach (VirtualKey key in _monitoredKeys)
            keyboard.StartMonitoringKey((int)key, key.ToString());
    }

    /// <inheritdoc />
    protected override void OnMouseAdapterInitialized()
    {
        if (Engine.Input.MouseEventPoller is not { } mouse)
            return;

        mouse.MouseEvent += OnMouse;
        mouse.StartMonitoringMouse(trackMouseMovement: false, timeBetweenEvents: 0);
    }

    /// <inheritdoc />
    protected override void OnEngineInitialized()
    {
        Engine.Configuration.VSync = true;
        Engine.Configuration.MaxFixedUpdateSteps = MaximumStepsAtOnce;
        Engine.Configuration.FixedUpdateRate = StepsPerSecond;
        Engine.CPSCalculated += OnCpsCalculated;
    }

    /// <inheritdoc />
    protected override void OnFixedUpdate(FixedUpdateStep step)
    {
        var direction = new Vector2(
            (IsHeld(VirtualKey.D, VirtualKey.Right) ? 1 : 0) - (IsHeld(VirtualKey.A, VirtualKey.Left) ? 1 : 0),
            (IsHeld(VirtualKey.S, VirtualKey.Down) ? 1 : 0) - (IsHeld(VirtualKey.W, VirtualKey.Up) ? 1 : 0));

        if (direction == Vector2.Zero)
            return;

        if (direction.LengthSquared() > 1)
            direction = Vector2.Normalize(direction);

        Face(direction);
        MovePlayer(_map.Walk(_player.GetPosition(), direction * (WalkSpeedTilesPerSecond * (float)step.DeltaSeconds)));
    }

    /// <inheritdoc />
    protected override void UnhookEvents()
    {
        if (Engine.Input.KeyboardEventPoller is { } keyboard)
            keyboard.KeyDown -= OnKey;

        if (Engine.Input.MouseEventPoller is { } mouse)
            mouse.MouseEvent -= OnMouse;

        Engine.CPSCalculated -= OnCpsCalculated;
        _keysDown.Clear();
    }

    /// <inheritdoc />
    protected override void OnDisposing()
    {
        _viewDarkness?.Dispose();
        _layerDarkness?.Dispose();
        _lights?.Dispose();
        _font.Dispose();
    }

    private static SceneLayer AddLayer(Scene scene, int zOrder) => scene.AddLayer(
        DungeonMap.Columns,
        DungeonMap.Rows,
        DungeonArt.TileSize,
        DungeonArt.TileSize,
        zOrder,
        1f,
        CoordinateSystemTypes.Orthogonal);

    //A sprite is placed in tiles, a light in pixels of the dungeon.
    private static PointF TileCenter(Vector2 position) => new(
        (position.X + 0.5f) * DungeonArt.TileSize,
        (position.Y + 0.5f) * DungeonArt.TileSize);

    //A light inside a wall would shine into the rooms on both sides of it. The light of a torch on a wall is
    //therefore one pixel in front of the wall, in the room below.
    private PointF SconceLightCenter(Point place)
    {
        PointF center = TileCenter(new Vector2(place.X, place.Y));

        return _map.IsWall(place.X, place.Y)
            ? center with { Y = (place.Y + 1) * DungeonArt.TileSize + 1 }
            : center;
    }

    private void MovePlayer(Vector2 position)
    {
        _player.SetPosition(position);
        _playerTorch.MoveTo(TileCenter(position));
    }

    private void Face(Vector2 direction)
    {
        int frame = MathF.Abs(direction.X) > MathF.Abs(direction.Y)
            ? direction.X < 0 ? DungeonArt.HeroLeft : DungeonArt.HeroRight
            : direction.Y < 0 ? DungeonArt.HeroUp : DungeonArt.HeroDown;

        if (_playerFrame == frame)
            return;

        _playerFrame = frame;
        _player.CurrentFrame = _sheet[frame, 0];
    }

    private void OnMouse(MouseEventArgs args)
    {
        if (args.ScrollDelta != 0)
            ZoomBy(MathF.Pow(ZoomStep, args.ScrollDelta / WheelNotch));
    }

    private void OnKey(KeyDownEventArgs args)
    {
        var key = (VirtualKey)args.KeyCode;

        if (args.KeyAction == KeyAction.Released)
        {
            _keysDown.Remove(key);
            return;
        }

        if (args.KeyAction != KeyAction.Pressed || !_keysDown.Add(key))
            return;

        switch (key)
        {
            case VirtualKey.Escape:
                ExitRequested?.Invoke(this, EventArgs.Empty);
                break;
            case VirtualKey.Z:
                ZoomBy(1 / ZoomStep);
                break;
            case VirtualKey.X:
                ZoomBy(ZoomStep);
                break;
            case VirtualKey.C:
                SetZoom(1);
                break;
            case VirtualKey.V:
                _isDark = !_isDark;
                ShowDarkness();
                break;
            case VirtualKey.B:
                _usesLayerDarkness = !_usesLayerDarkness;
                ShowDarkness();
                break;
            case VirtualKey.F:
                _flickers = !_flickers;

                foreach (DirectRadialLight light in _lights.Lights)
                    light.FlickerEnabled = _flickers;

                break;
            case VirtualKey.T:
                //A light without intensity neither glows nor lifts the darkness.
                _torchBurns = !_torchBurns;
                _playerTorch.Intensity = _torchBurns ? TorchIntensity : 0;
                break;
            case VirtualKey.L:
                _sconcesBurn = !_sconcesBurn;

                foreach (DirectRadialLight light in _sconceLights)
                    light.Intensity = _sconcesBurn ? SconceIntensity : 0;

                break;
            case PlusKey or VirtualKey.Add:
                SetTorchRadius(_torchRadius + TorchRadiusStep);
                break;
            case MinusKey or VirtualKey.Subtract:
                SetTorchRadius(_torchRadius - TorchRadiusStep);
                break;
            case VirtualKey.R:
                Face(Vector2.UnitY);
                MovePlayer(DungeonMap.Spawn);
                break;
        }

        UpdateHud();
    }

    private bool IsHeld(VirtualKey a, VirtualKey b) => _keysDown.Contains(a) || _keysDown.Contains(b);

    private void SetTorchRadius(float radius)
    {
        _torchRadius = Math.Clamp(radius, SmallestTorchRadius, LargestTorchRadius);
        _playerTorch.RadiusWorldPx = _torchRadius;
    }

    private void ZoomBy(float factor) => SetZoom(RenderSurface.Host.ViewManager.Views[0].Viewport.Zoom * factor);

    private void SetZoom(float zoom)
    {
        var view = RenderSurface.Host.ViewManager.Views[0];
        float next = Math.Clamp(zoom, SmallestZoom, LargestZoom);

        if (MathF.Abs(view.Viewport.Zoom - next) < 0.001f)
            return;

        view.Viewport.SnapZoom(next);
        LimitCamera();

        //The camera follows the explorer when the explorer moves; a zoom has to put it right at once.
        view.Camera.CenterOn(TileCenter(_player.GetPosition()));
        UpdateHud();
    }

    //The camera stays inside the dungeon, but it can go up far enough for the top rows to come out from under the
    //HUD. A view that is larger than the dungeon has it in the middle.
    private void LimitCamera()
    {
        var view = RenderSurface.Host.ViewManager.Views[0];
        SizeF visible = view.Viewport.VisibleWorldSizePx;
        RectangleF bounds = Scene!.GetWorldBoundsPx();
        float hudHeight = HudBounds.Bottom / view.Viewport.Zoom;
        bounds.Y -= hudHeight;
        bounds.Height += hudHeight;
        bounds.Inflate(
            Math.Max(0, (visible.Width - bounds.Width) / 2),
            Math.Max(0, (visible.Height - bounds.Height) / 2));
        view.Camera.WorldBoundsPx = bounds;
    }

    private void ShowDarkness()
    {
        _viewDarkness.Visible = _isDark && !_usesLayerDarkness;
        _layerDarkness.Visible = _isDark && _usesLayerDarkness;
    }

    //The engine raises this on the UI thread; the HUD belongs to the engine thread.
    private void OnCpsCalculated(CyclesPerSecondCalculatedEventArgs args)
    {
        string frameRate = args.GpuFps is { } gpuFps ? $"GPU FPS: {gpuFps:0.0}" : $"FPS: {args.NetCPS:0.0}";

        Engine.EngineDispatcher.Post(() =>
        {
            _frameRate = frameRate;
            UpdateHud();
        });
    }

    //Words for the keys, and nothing but plain ASCII, so that any font can draw it.
    private void UpdateHud()
    {
        float zoom = RenderSurface.Host.ViewManager.Views[0].Viewport.Zoom;

        _hud.SetText(
            "TORCHLIGHT   WASD or arrow keys move   Wheel or Z/X zoom   C reset zoom   ESC exit\n" +
            "B overlay mode   V darkness   F flicker   T torch   L sconces   R respawn\n" +
            $"+/- torch radius ({_torchRadius:0} px)   {_frameRate}   Zoom: {zoom:0.00}x   " +
            $"{(_usesLayerDarkness ? "Scene layer" : "View")} darkness: {(_isDark ? "ON" : "OFF")}");
    }
}
