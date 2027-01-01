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
using CodeBrix.GameEngine.Drawing.Direct.Particles;
using CodeBrix.GameEngine.Drawing.Sprites;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Host.Hosting;
using CodeBrix.GameEngine.Host.Rendering;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GameEngine.Timers;
using StarSiege.Brix.Art;
using StarSiege.Brix.Game;
using Windows.System;
using SpriteHorizontalAlignment = CodeBrix.GameEngine.Drawing.Sprites.HorizontalAlignment;
using SpriteVerticalAlignment = CodeBrix.GameEngine.Drawing.Sprites.VerticalAlignment;

namespace StarSiege.Brix; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// Game host for the StarSiege.Brix sample: one arcade mission from the first wave of enemy ships to the
/// Dreadnought, on a playfield that scrolls upwards.
/// </summary>
/// <remarks>
/// <para>
/// The mission runs in the engine's fixed-step hook: the engine calls <see cref="OnFixedUpdate"/> the same
/// number of times for every second on every machine, on the engine thread, and not at all while it is
/// paused. The rules that need no screen are in <see cref="WaveSchedule"/>, <see cref="Enemy"/> and
/// <see cref="Dreadnought"/>; this class moves the sprites after them, reads the keys and shows the hits.
/// </para>
/// <para>
/// The render resolution is the size of the <see cref="Playfield"/>, so one unit of the game is one pixel of
/// the picture, whatever size the window has.
/// </para>
/// </remarks>
public sealed partial class StarSiegeGameHost : CodeBrixGameHost
{
    private const int TileSize = 20;
    private const int StepsPerSecond = 120;
    private const float PlayerRadius = 15;
    private const int StartingLives = 3;

    //After a longer stall than this many steps the mission goes on where it was.
    private const int MaximumStepsAtOnce = StepsPerSecond / 10;

    private static readonly VirtualKey[] _monitoredKeys =
    [
        VirtualKey.Left, VirtualKey.Right, VirtualKey.Up, VirtualKey.Down,
        VirtualKey.A, VirtualKey.D, VirtualKey.W, VirtualKey.S,
        VirtualKey.Space, VirtualKey.P, VirtualKey.R, VirtualKey.Escape
    ];

    private readonly GfxTypeface _font;
    private readonly HashSet<VirtualKey> _keysDown = [];
    private readonly WaveSchedule _waves = new();
    private readonly List<Enemy> _enemies = [];
    private readonly List<Shot> _shots = [];
    private Tilesheet _sheet = null!;
    private SceneLayer _layer = null!;
    private Sprite _player = null!;
    private ParticleSurface _effects = null!;
    private TextBlock _hud = null!;
    private TextBlock _message = null!;
    private Dreadnought? _boss;
    private CompositeSprite? _bossSprites;
    private Vector2 _playerPosition;
    private MissionPhase _phase = MissionPhase.Ready;
    private float _fireTimer;
    private bool _firePressed;
    private float _invulnerable;
    private float _trailTimer;
    private int _score;
    private int _lives = StartingLives;
    private int _spriteNumber;
    private string _lastHud = "";
    private string _lastMessage = "";

    /// <summary>
    /// Initializes a new instance of the <see cref="StarSiegeGameHost"/> class.
    /// </summary>
    /// <param name="renderSurface">
    /// The canvas the game renders into. Its render resolution must be the size of the
    /// <see cref="Playfield"/>, and its <see cref="GameSurfaceCanvas.UseGpuRendering"/> flag must already be
    /// set, because the render tier cannot change once the scene pipeline exists.
    /// </param>
    /// <param name="fontFile">The font file for everything the game writes, by its name in <see cref="GameFiles"/>.</param>
    public StarSiegeGameHost(GameSurfaceCanvas renderSurface, string fontFile)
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
        _sheet = Engine.Managers.Tilesheets.LoadFromBitmap("star-siege-art", StarSiegeArt.CreateBitmap());
        _sheet.DefaultRegion.TileSize = new Size(StarSiegeArt.FrameSize, StarSiegeArt.FrameSize);
    }

    /// <inheritdoc />
    protected override Scene CreateInitialScene()
    {
        var scene = new Scene();
        _layer = scene.AddLayer(
            Playfield.Width / TileSize,
            Playfield.Height / TileSize,
            TileSize,
            TileSize,
            10,
            1f,
            CoordinateSystemTypes.Orthogonal);
        return scene;
    }

    /// <inheritdoc />
    protected override void OnSceneBound()
    {
        RenderSurface.Host.Backbuffer.ClearColor = new GfxColor(5, 9, 25);
        var camera = RenderSurface.Host.ViewManager.Views[0].Camera;
        camera.WorldBoundsPx = Scene!.GetWorldBoundsPx();
        camera.SnapTo(PointF.Empty);
    }

    /// <inheritdoc />
    protected override void CreateSprites()
    {
        _playerPosition = PlayerStart;
        _player = CreateSprite(StarSiegeArt.PlayerFrame, _playerPosition, 52, 40);
    }

    /// <inheritdoc />
    protected override void CreateDirectDrawings()
    {
        var view = RenderSurface.Host.ViewManager.Views[0];
        var bounds = new Rectangle(0, 0, Playfield.Width, Playfield.Height);

        //Two star fields, a slow one far away and a fast one near by, make the playfield scroll.
        var stars = new ParticleSurface(RenderSurface.Host, _layer, bounds, "starfield", 600)
        {
            GravityY = 0,
            ZOrder = -10
        };
        AddStarEmitter(stars, 30, 80, new GfxColor(100, 139, 198), 1, 2);
        AddStarEmitter(stars, 18, 165, new GfxColor(190, 222, 255), 2, 4);

        _effects = new ParticleSurface(RenderSurface.Host, _layer, bounds, "combat-particles", 3500)
        {
            GravityY = 0,
            ZOrder = 80
        };

        _hud = new TextBlock(RenderSurface.Host, view, new Rectangle(8, 8, Playfield.Width - 16, 70), "star-siege-hud")
            .SetFont(_font, 20f, 15f)
            .SetColors(GfxColors.White, new GfxColor(8, 15, 36, 225))
            .SetAlignment(GfxTextAlign.Center, TextBlock.VerticalAlign.Center)
            .SetMaxLines(2);
        _hud.ZOrder = 1000;

        _message = new TextBlock(RenderSurface.Host, view, new Rectangle(45, 270, Playfield.Width - 90, 235), "star-siege-message")
            .SetFont(_font, 27f, 18f)
            .SetColors(new GfxColor(205, 240, 255), new GfxColor(8, 15, 36, 235))
            .SetAlignment(GfxTextAlign.Center, TextBlock.VerticalAlign.Center)
            .SetMaxLines(6);
        _message.ZOrder = 1001;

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
    protected override void OnEngineInitialized()
    {
        Engine.Configuration.TargetFPS = 60;
        Engine.Configuration.VSync = true;
        Engine.Configuration.MaxFixedUpdateSteps = MaximumStepsAtOnce;
        Engine.Configuration.FixedUpdateRate = StepsPerSecond;
    }

    /// <inheritdoc />
    protected override void OnFixedUpdate(FixedUpdateStep step)
    {
        if (_phase == MissionPhase.Playing)
            Step((float)step.DeltaSeconds);
    }

    /// <inheritdoc />
    protected override void OnAfterFixedUpdates(int stepCount) => UpdateHud();

    /// <inheritdoc />
    protected override void UnhookEvents()
    {
        if (Engine.Input.KeyboardEventPoller is { } keyboard)
            keyboard.KeyDown -= OnKey;

        _keysDown.Clear();
    }

    private static Vector2 PlayerStart => new(Playfield.Width / 2f, Playfield.Height - 90);

    private static void AddStarEmitter(
        ParticleSurface stars, float rate, float speed, GfxColor color, float minSize, float maxSize)
    {
        var emitter = new ParticleEmitter
        {
            Position = new PointF(Playfield.Width / 2f, 0),
            EmitRate = rate,
            JitterX = Playfield.Width / 2f,
            VelocityRangeX = (0, 0),
            VelocityRangeY = (speed, speed),
            LifeRange = (Playfield.Height / speed + 1, Playfield.Height / speed + 1),
            SizeRange = (minSize, maxSize),
            Color = color
        };
        stars.Emitters.Add(emitter);

        //The sky is full of stars from the start; later ones only come in at the upper edge.
        emitter.Position = new PointF(Playfield.Width / 2f, Playfield.Height / 2f);
        emitter.JitterY = Playfield.Height / 2f;
        stars.Burst(emitter, 120);

        emitter.Position = new PointF(Playfield.Width / 2f, 0);
        emitter.JitterY = 0;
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
            case VirtualKey.R:
            case VirtualKey.Space when _phase is MissionPhase.Ready or MissionPhase.Victory or MissionPhase.Defeat:
                Restart();
                break;
            case VirtualKey.Space when _phase == MissionPhase.Playing:
                //A short tap can be over before the next step looks at the keys, so the press is remembered.
                _firePressed = true;
                break;
            case VirtualKey.P when _phase == MissionPhase.Playing:
                _phase = MissionPhase.Paused;
                _firePressed = false;
                break;
            case VirtualKey.P when _phase == MissionPhase.Paused:
                _phase = MissionPhase.Playing;
                break;
        }
    }

    private bool IsHeld(VirtualKey a, VirtualKey b) => _keysDown.Contains(a) || _keysDown.Contains(b);

    private void Restart()
    {
        foreach (Enemy enemy in _enemies)
            RemoveSprite(enemy.Sprite);

        _enemies.Clear();
        RemoveShots();
        RemoveBoss();

        _waves.Restart();
        _score = 0;
        _lives = StartingLives;
        _fireTimer = 0;
        _firePressed = false;
        _invulnerable = 1.2f;
        _trailTimer = 0;
        _playerPosition = PlayerStart;
        Place(_player, _playerPosition);
        _player.Visible = true;
        _phase = MissionPhase.Playing;
    }

    private void Step(float dt)
    {
        MovePlayer(dt);
        UpdateWaves(dt);
        UpdateEnemies(dt);
        UpdateBoss(dt);
        UpdateShots(dt);

        if (_phase == MissionPhase.Playing && _boss is { IsDestroyed: true })
        {
            _score += 2500;
            _phase = MissionPhase.Victory;
            RemoveShots();
        }
    }

    private void MovePlayer(float dt)
    {
        var direction = new Vector2(
            (IsHeld(VirtualKey.Right, VirtualKey.D) ? 1 : 0) - (IsHeld(VirtualKey.Left, VirtualKey.A) ? 1 : 0),
            (IsHeld(VirtualKey.Down, VirtualKey.S) ? 1 : 0) - (IsHeld(VirtualKey.Up, VirtualKey.W) ? 1 : 0));

        if (direction.LengthSquared() > 1)
            direction = Vector2.Normalize(direction);

        _playerPosition = Vector2.Clamp(
            _playerPosition + direction * (320 * dt),
            new Vector2(27, 100),
            new Vector2(Playfield.Width - 27, Playfield.Height - 30));
        Place(_player, _playerPosition);

        //The ship blinks as long as nothing can hit it.
        _invulnerable = Math.Max(0, _invulnerable - dt);
        _player.Visible = _invulnerable <= 0 || (int)(_invulnerable * 12) % 2 == 0;
        _fireTimer -= dt;

        //A remembered press counts for this one step, so that it cannot fire later.
        bool fire = _firePressed || _keysDown.Contains(VirtualKey.Space);
        _firePressed = false;

        if (fire && _fireTimer <= 0)
        {
            _fireTimer = 0.14f;
            Fire(_playerPosition + new Vector2(-13, -24), new Vector2(0, -700), true);
            Fire(_playerPosition + new Vector2(13, -24), new Vector2(0, -700), true);
        }

        _trailTimer -= dt;

        if (_trailTimer <= 0)
        {
            _trailTimer = 0.035f;
            Burst(_playerPosition + new Vector2(0, 24), GfxColors.DeepSkyBlue, 4, 65, 0.28f, 4);
        }
    }

    private Sprite CreateSprite(int frame, Vector2 position, int size, int zOrder)
    {
        Sprite sprite = Engine.Managers.Sprites.CreateSprite(
            _layer, _sheet[frame, 0], $"star-siege-{++_spriteNumber}");
        sprite.RenderSize = new Size(size, size);
        sprite.HorizAlign = SpriteHorizontalAlignment.Center;
        sprite.VertAlign = SpriteVerticalAlignment.Middle;
        sprite.ZOrder = zOrder;
        sprite.Visible = true;
        Place(sprite, position);
        return sprite;
    }

    //A sprite is placed in tiles, and its middle lies in the middle of its tile.
    private static void Place(Sprite sprite, Vector2 center) =>
        sprite.SetPosition(center / TileSize - new Vector2(0.5f, 0.5f));

    private void RemoveSprite(Sprite sprite) => Engine.Managers.Sprites.Remove(sprite);

    private void RemoveShots()
    {
        foreach (Shot shot in _shots)
            RemoveSprite(shot.Sprite);

        _shots.Clear();
    }

    private void Burst(Vector2 position, GfxColor color, int count, float speed, float life, float size) =>
        _effects.Burst(new ParticleEmitter
        {
            Position = new PointF(position.X, position.Y),
            EmitRate = 0,
            LifeRange = (life * 0.4f, life),
            VelocityRangeX = (-speed, speed),
            VelocityRangeY = (-speed, speed),
            SizeRange = (1, size),
            Color = color
        }, count);

    private void Explode(Vector2 position, bool large)
    {
        Burst(position, GfxColors.OrangeRed, large ? 150 : 36, large ? 300 : 160, 0.9f, large ? 10 : 6);
        Burst(position, GfxColors.Gold, large ? 90 : 18, large ? 220 : 100, 0.55f, 5);
        Burst(position, GfxColors.White, large ? 35 : 8, 120, 0.25f, 4);
    }

    private void UpdateHud()
    {
        string stage = _waves.IsOver
            ? "BOSS: DREADNOUGHT"
            : $"WAVE {Math.Max(1, _waves.Wave)} / {WaveSchedule.WaveCount}";
        string bossStatus = _boss is { IsDestroyed: false } boss
            ? $"   BOSS HP {boss.Health}   MODULES {boss.Parts.Count - 1}"
            : "";
        string hud = $"STAR SIEGE     SCORE {_score:000000}     LIVES {_lives}\n{stage}{bossStatus}";

        if (hud != _lastHud)
        {
            _hud.SetText(hud);
            _lastHud = hud;
        }

        //Words for the keys, and nothing but plain ASCII, so that any font can draw it.
        string message = _phase switch
        {
            MissionPhase.Ready => "STAR SIEGE\nBreak the enemy fleet. Destroy the Dreadnought.\nSPACE to launch / fire\nWASD or arrow keys to move\nP pause   R restart   ESC exit",
            MissionPhase.Paused => "PAUSED\nP to resume   R to restart",
            MissionPhase.Victory => $"MISSION COMPLETE\nDREADNOUGHT DESTROYED\nSCORE {_score:000000}\nSPACE to fly again",
            MissionPhase.Defeat => $"MISSION FAILED\nSCORE {_score:000000}\nSPACE to try again",
            _ when _waves.IsIncoming => $"INCOMING\nWAVE {_waves.Wave} / {WaveSchedule.WaveCount}",
            _ when _boss is { Age: < 2.5f } => "WARNING\nDREADNOUGHT INBOUND\nDestroy all four modules to expose its core",
            _ => ""
        };

        if (message != _lastMessage)
        {
            _message.SetText(message);
            _message.Visible = message.Length > 0;
            _lastMessage = message;
        }
    }
}
