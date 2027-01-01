================================================================================
AGENT-README: CodeBrix.Platform.GameEngine
A Guide for AI Coding Agents — CONSUMING the CodeBrix.Platform.GameEngine.MitLicenseForever NuGet package
================================================================================

OVERVIEW
========
CodeBrix.Platform.GameEngine is a fully managed, cross-platform game engine for
.NET for 2D, 2.5D and 3D games. It draws through CodeBrix.GraphicsCore. It
provides tile maps, tilesheets, sprites, layered scenes, camera/view systems,
animation, physics/collision, 3D scenes with characters and effects, input,
audio, a save/load system, and a global pause system. Target: .NET 10 or later.

The engine is split into TWO packages:

  * CodeBrix.GameEngine.Core.MitLicenseForever  -- the platform-agnostic engine
        CORE (CodeBrix.GameEngine.dll). No UI-framework dependency and no native
        library; headless-usable. Its rendering seam is a
        GfxImage plus the RenderSurfaceAdapterBase abstraction.

  * CodeBrix.Platform.GameEngine.MitLicenseForever -- the HOST layer
        (CodeBrix.Platform.GameEngine.Host.dll) that runs the engine
        on CodeBrix.Platform (every head: Linux, Windows, macOS and the Linux
        frame buffer). Contains the CpuRendering (CPU) and GpuRendering (GPU)
        render-surface adapters, keyboard/mouse/touch input adapters, the
        gamepad support (SDL), a UI dispatcher, and the game-host base classes
        games derive from.

The engine core is a vendored port of an open-source, MIT-licensed game engine
(MIT, (c) 2025 Michael Adkins). Its namespaces are
CodeBrix.GameEngine[.*]; do not use the upstream namespaces. See
THIRD-PARTY-NOTICES.txt (shipped in the package) for the notices, the upstream
project name and the exact revision this port tracks.

OTHER PACKAGES FROM THE SAME REPOSITORY
---------------------------------------
  CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever — Kenney asset
  bundle support (optional add-on); see
  src/CodeBrix.Platform.GameEngine.KenneyAssets/AGENT-README.txt. This engine
  package defines the asset-PROVIDER seam (IGameAssetProvider, the capability
  interfaces and Engine.Managers.AssetProviders — see ASSET PROVIDERS) and that
  package fills it for Kenney's CC0 bundles: images, sprite atlases, audio,
  fonts, SVG, Tiled maps and glTF models, read straight out of the .zip.

  CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever — generated
  in-game music (optional add-on); see
  src/CodeBrix.Platform.GameEngine.GeneratedMusic/AGENT-README.txt. This engine
  package defines the STREAMING MUSIC PROVIDER seam (IStreamingMusicProvider,
  StreamingMusicTrack and Engine.Managers.StreamingMusic — see STREAMING MUSIC
  PROVIDERS) and that package fills it with CodeBrix.Audio.MusicGeneration's
  endless, model-generated music: one engine.UseGeneratedMusic(options) call
  after registering an instrument library and a model.

  CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever — cards, decks,
  piles and dice (optional add-on); see
  src/CodeBrix.Platform.GameEngine.CardsAndDice/AGENT-README.txt. It builds on
  this engine package and adds an animated tabletop plus embedded card, dice
  and symbol artwork (one package carrying two assemblies) for card, dice and
  board-style games.

INSTALLATION
============
NuGet package ID (note the license suffix):

    CodeBrix.Platform.GameEngine.MitLicenseForever

    dotnet add package CodeBrix.Platform.GameEngine.MitLicenseForever

This one reference gives you everything: the host layer, and the engine core
(CodeBrix.GameEngine.Core.MitLicenseForever) as its dependency. A library that
holds only game code, with no page and no window in it, can reference the core
package by itself.

THE NAMESPACES HAVE NO "Platform" IN THEM. They are CodeBrix.GameEngine[.*], and
CodeBrix.GameEngine.Host[.*] for the host layer, although that package and the
add-on packages are called CodeBrix.Platform.GameEngine.*:

    package CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever
    using CodeBrix.GameEngine.KenneyAssets;

The reason: a game is written once, and the same code is meant to run on every
system that has a host layer. MOVING FROM AN OLDER VERSION: replace
"CodeBrix.Platform.GameEngine" by "CodeBrix.GameEngine" in using lines and in
xmlns:...="using:..." of the pages; leave package names as they are.

License: MIT.

NuGet dependencies (pulled in automatically, listed by id):
    CodeBrix.GameEngine.Core.MitLicenseForever             -- the engine core
    CodeBrix.Platform.ApacheLicenseForever                 -- the UI platform
    CodeBrix.Platform.Svg.ApacheLicenseForever
    CodeBrix.Platform.Graphics.ApacheLicenseForever        -- the 3D view
    CodeBrix.GraphicsCore.ApacheLicenseForever             -- all drawing (Gfx* types)
    CodeBrix.GraphicsCore.Svg.ApacheLicenseForever
    CodeBrix.GraphicsCore.Graphics3D.ApacheLicenseForever  -- 3D drawing
    CodeBrix.Sdl3.ZlibLicenseForever                       -- gamepads
    CodeBrix.Compression.MitLicenseForever
    CodeBrix.Audio.MitLicenseForever                       -- device audio I/O
    CodeBrix.Json.Extensions.MitLicenseForever             -- save/load refs
    Microsoft.Extensions.Configuration (+ .Binder, .Json)
    Microsoft.Extensions.Logging.Console, Microsoft.Extensions.Logging.Debug

Requirements:
  * A CodeBrix.Platform application with exactly ONE head package per
    executable project: CodeBrix.Platform.Runtime.Linux.ApacheLicenseForever,
    CodeBrix.Platform.Runtime.Windows.ApacheLicenseForever,
    CodeBrix.Platform.Runtime.MacOS.ApacheLicenseForever or
    CodeBrix.Platform.Runtime.FrameBuffer.ApacheLicenseForever. The engine
    renders into a XAML control.
  * The head package brings the native graphics library. A HEADLESS consumer (a
    test project driving the core directly) references the
    CodeBrix.GraphicsCore.<platform> packages it needs itself, for
    example CodeBrix.GraphicsCore.LinuxX64.ApacheLicenseForever.
  * No package that depends on SkiaSharp fits with this one. SkiaSharp's types
    are not the Gfx* types of this API, and there is no conversion.
  * Optional: CodeBrix.Audio.Opus.BsdLicenseForever for .opus assets (see
    AUDIO / FORMATS).

KEY NAMESPACES / USINGS
=======================
    using CodeBrix.GraphicsCore.Skia;                   // GfxCanvas, GfxPaint, GfxImage,
                                                        //   GfxColor, GfxTypeface, ...
    using CodeBrix.GameEngine;                 // Engine, EngineState, dispatchers,
                                                        //   TypedValueBag, ValueKey<T>
    using CodeBrix.GameEngine.Assets;          // AssetsFile
    using CodeBrix.GameEngine.Assets.Tiled;    // TiledMap, TiledTileset, TiledProperties
    using CodeBrix.GameEngine.Audio;           // AudioSystem, SoundChannel, streams,
                                                        //   MusicManager, SfxVoicePool,
                                                        //   IStreamingMusicProvider,
                                                        //   SoundStage, PlacedSound
    using CodeBrix.GameEngine.Configuration;   // EngineConfiguration[File]
    using CodeBrix.GameEngine.Drawing;         // Tile, ImageFilterQuality, SvgResource
    using CodeBrix.GameEngine.Drawing.Sprites; // Sprite, CompositeSprite, SpriteManager
    using CodeBrix.GameEngine.Drawing.Direct;  // DirectImage, TextBlock, particles,
                                                        //   lighting, SplashOverlay, HealthBar
    using CodeBrix.GameEngine.Drawing.Direct.DrawLists; // DrawList, DrawListDrawing,
                                                        //   DrawCommand, DrawImageLibrary,
                                                        //   RenderTarget, TextBoxLayout
    using CodeBrix.GameEngine.Drawing.Tilesheets;     // Tilesheet, TilesheetRegistry,
                                                        //   TextureAtlas
    using CodeBrix.GameEngine.Drawing.Tilesheets.GTS; // TilesheetDefinition (.gts)
    using CodeBrix.GameEngine.Drawing.Animation;      // Cycle, FrameSequence, Animator
    using CodeBrix.GameEngine.Drawing.Collisions;     // TileCollider
    using CodeBrix.GameEngine.Rendering;       // render-surface hosts, backbuffers,
                                                        //   PixelFramePresenter
    using CodeBrix.GameEngine.Rendering.Views; // ViewManager, View, Camera, Viewport
    using CodeBrix.GameEngine.Rendering.Text;  // FontManager
    using CodeBrix.GameEngine.Scenes;          // Scene, SceneLayer, SceneLayerTile
    using CodeBrix.GameEngine.Physics.Movement;       // MovementController, easing
    using CodeBrix.GameEngine.Physics.Movement.Easing; // EasingFunctions, EasingKind
    using CodeBrix.GameEngine.Navigation;      // NavigationGrid, NavigationSettings,
                                                        //   NavigationProfile, DistanceField
    using CodeBrix.GameEngine.Physics.Collisions;     // ICollider, Aabb, registries,
                                                        //   CollisionAdjust, TileCollisionType,
                                                        //   CollisionProfile[Names|Registry]
    using CodeBrix.GameEngine.Effects;         // EffectsManager, DisplayEffect, fades,
                                                        //   wipes, slides, zooms, earthquake
    using CodeBrix.GameEngine.Files;           // GameFiles, IGameStorage,
                                                        //   LocalFolderGameStorage
    using CodeBrix.GameEngine.Screens;         // GameScreens, GameScreen
    using CodeBrix.GameEngine.Host.Screens;    // GameScreenView
    using CodeBrix.GameEngine.Graphics3D;      // GameScene3D, SceneObject, Character3D,
                                                        //   FollowCamera, GroundWorld
    using CodeBrix.GameEngine.Graphics3D.Effects; // FireEffect, SmokeEffect, LightMood, ...
    using CodeBrix.GameEngine.Host.Graphics3D; // Game3DView
    using CodeBrix.GameEngine.Input;           // InputPump, InputEventConfigurationBase
    using CodeBrix.GameEngine.Input.Keyboard;  // KeyboardEventPoller, KeyAction
    using CodeBrix.GameEngine.Input.Mouse;     // MouseEventPoller, MouseButton
    using CodeBrix.GameEngine.Input.Touch;     // TouchEventPoller, TouchPoint,
                                                        //   VirtualControls
    using CodeBrix.GameEngine.Input.Touch.Gestures;   // Tap/Swipe/Pinch recognizers
    using CodeBrix.GameEngine.Input.Gamepad;   // IGamepadAdapter, GamepadStickState,
                                                        //   GamepadButtons, GamepadLabels,
                                                        //   SimulatedGamepad
    using CodeBrix.GameEngine.Host.Input.Gamepad; // InitializeSdlGamepadManager,
                                                        //   SdlGamepadManager, SdlGamepadButtons
    using CodeBrix.GameEngine.Input.Actions;   // InputActionMap, InputBindingProfile,
                                                        //   InputBinding, InputRepeat,
                                                        //   StandardActions,
                                                        //   InputProfileFormat
    using CodeBrix.GameEngine.Timers;          // Timer, HighResTimer, FixedRateGameLoop
    using CodeBrix.GameEngine.Extensibility;   // IEnginePlugin, EnginePluginRegistry
    using CodeBrix.GameEngine.Logging;         // EngineLogger, EngineLoggingMode
    using CodeBrix.GameEngine.Serialization;   // EngineSaveContractResolver
    using CodeBrix.GameEngine.Host;            // EngineExtensions (adapter wiring)
    using CodeBrix.GameEngine.Host.Hosting;    // CodeBrixGameHost,
                                                        //   SoftwareRenderedGameHostBase
    using CodeBrix.GameEngine.Host.Rendering;  // GameSurfaceCanvas
    using CodeBrix.GameEngine.Host.Input.Keyboard; // CodeBrixKeyboardAdapter
    using CodeBrix.GameEngine.Host.Input.Mouse;    // CodeBrixMouseAdapter,
                                                            //   RelativeMouseSession
    using CodeBrix.GameEngine.Host.Input.Touch;    // CodeBrixTouchInputAdapter
    using CodeBrix.GameEngine.Host.Threading;      // CodeBrixPlatformUiDispatcher

CORE API REFERENCE
==================
The sub-sections below walk the engine subsystem by subsystem, in the order a
game meets them. Member names and signatures are inline; the QUICK REFERENCE
CARD at the end collects the most-used signatures in one place.

THE TWO HOSTING MODES (choose one — they are mutually exclusive)
--------------------------------------------------------------------------------
Every game runs in exactly ONE of two modes, per GameSurfaceCanvas:

MODE A: THE ENGINE-CYCLE (SCENE PIPELINE) MODE
  The engine owns the loop. Engine.Start() spins a dedicated background thread
  that repeatedly runs one "cycle": input polling, timers, animation, sprite
  movement, collision resolution, camera updates, then (throttled to TargetFPS)
  rendering every registered render surface and presenting it. The game
  describes WHAT exists (scenes, layers, tiles, sprites, direct drawings) and
  reacts to events; the engine decides WHEN everything runs.
  Choose this for tile/sprite games: it gives you the scene graph, cameras,
  collision, animation cycles, and save/load for free.

MODE B: THE SOFTWARE-RENDERED (FRAMEBUFFER POLLING) MODE
  The game owns the loop. A FixedRateGameLoop thread ticks at a fixed rate
  (35 Hz, 70 Hz, ...); each tic the game polls input (InputPump.PollNow),
  advances its own game state, renders a whole CPU frame into a byte buffer,
  and hands it to a PixelFramePresenter (latest-frame-wins presentation).
  The engine cycle NEVER runs; the scene/sprite pipeline is never created.
  Choose this for retro-style games that render whole frames themselves
  (DOS-era ports, demoscene-style effects, emulators).

The mode split is enforced per canvas: GameSurfaceCanvas.Host (scene pipeline)
and GameSurfaceCanvas.UsePixelFramePresenter() are mutually exclusive — touching
one after the other throws. Likewise InputPump.PollNow() throws while the
engine loop is running (double-pumping would corrupt poller state).

ENGINE LIFECYCLE AND THE CYCLE, IN DETAIL (Mode A)
--------------------------------------------------------------------------------
The Engine is a thread-safe singleton: Engine.Instance. Lifecycle:

    Engine.Instance.Initialize(...);   // optional; Start() calls it if needed
    Engine.Instance.Start(syncContext); // spins the cycle thread
    Engine.Instance.Pause();            // global pause (see PAUSE section)
    Engine.Instance.Resume();
    Engine.Instance.Stop();             // halts the loop; engine reusable
    Engine.Instance.StopAndWait();      // stops AND joins the cycle thread
    Engine.Instance.Dispose();          // full teardown; engine NOT reusable

    void Initialize(string? configFileName = null, bool? autoSaveConfig = null,
                    IKeyboardAdapter? keyboardAdapter = null,
                    IMouseAdapter? mouseAdapter = null,
                    ITouchAdapter? touchAdapter = null,
                    IGamepadManager<IGamepadAdapter>? gamepadManager = null)
    void Start()                                   // captures SynchronizationContext.Current
    void Start(SynchronizationContext uiContext)
    void StartTimerDriven(SynchronizationContext uiContext)   // + Tick() per timer tick
    void Tick()
    void Stop();  void StopAndWait();  void Pause();  void Resume()
    void Dispose()

Start() must receive the UI thread's SynchronizationContext (the parameterless
overload captures SynchronizationContext.Current, so call it ON the UI thread).
For single-threaded runtimes, StartTimerDriven(uiContext) + a platform timer
calling Engine.Instance.Tick() replaces the background thread.

STARTING IS BOUNDED AND RETRYABLE. Initialize() signals completion even when it
throws, so a failed attempt leaves the engine reporting IsInitializing == false
and can simply be retried. Start(uiContext) waits at most
Configuration.StartInitializationWaitTimeout seconds (default 30) for an
initialization running on ANOTHER thread, then throws InvalidOperationException
— on timeout, on a failure that happened on that other thread, or when its own
Initialize() call did not succeed. StartTimerDriven throws the same
"Engine failed to initialize." for its own failed Initialize().

TIMER-DRIVEN MODE IS FIXED-STEP. In that mode one Tick() is "one presentation
opportunity": it runs zero or more FIXED simulation steps and then at most one
foreground render.
    Configuration.TimerDrivenSimulationRate      -- fixed updates/second (120)
    Configuration.MaxTimerDrivenSimulationSteps  -- most steps per Tick() (8)
Excess accumulated time beyond that cap is discarded, so a stalled or delayed
timer cannot enter an unbounded catch-up burst. The render cadence still
follows TargetFPS. Update-side clocks (pre-cycle timers, sprite movement, tile
animation) read the fixed SIMULATION clock in this mode instead of wall time;
the simulation clock is frozen while the engine is paused, so nothing replays
the paused interval on the first resumed tick. Start(uiContext) (the background
thread) is unchanged: it stays wall-clock driven.

THE FIXED-STEP UPDATE HOOK (opt-in, both loop modes). The engine cycle runs as
often as its thread spins, so its per-cycle events have variable deltas. For
deterministic game logic (rules, movement, reading input into the simulation)
set a fixed rate and handle the fixed steps instead:
    Configuration.FixedUpdateRate      -- fixed steps/second; 0 = OFF (default)
    Configuration.MaxFixedUpdateSteps  -- most steps per cycle (5); the rest of
                                          a stall is discarded, never replayed
    event Action<FixedUpdateStep> FixedUpdate      -- once per step
    event Action<int> AfterFixedUpdates            -- once per cycle that ran
                                                      steps (build the frame here)
    readonly record struct FixedUpdateStep(long StepNumber, double DeltaSeconds,
        long Tick, int IndexInCycle, int StepsInCycle); bool IsLastInCycle
  * Both events run on the engine thread, after the background tasks (input
    pollers included, so a step sees this cycle's input) and before the render.
  * Set the rate in OnEngineInitialized (the configuration is replaced before
    that). A rate change, or switching the hook on, restarts the step clock from
    the current cycle: no backlog is carried over.
  * Frozen across Engine.Pause(): no steps while paused, the paused interval is
    not replayed after Resume(). A handler that pauses or stops the engine ends
    the cycle's remaining steps (AfterFixedUpdates reports how many ran).
  * StepNumber counts every step ever raised, from 1, and never resets.
  * In timer-driven mode the steps ride the fixed SIMULATION clock, so the same
    FixedUpdateRate gives the same steps per simulated second.
  * With the rate at 0 nothing is raised and the cycle is exactly what it was
    before the hook existed. The hook does not change how often the engine
    cycles or renders.
  * GameHostBase surfaces both events as overridables: OnFixedUpdate(step) and
    OnAfterFixedUpdates(stepCount):

    protected override void OnEngineInitialized() => Engine.Configuration.FixedUpdateRate = 60;
    protected override void OnFixedUpdate(FixedUpdateStep step) => _game.Step(step.DeltaSeconds);
    protected override void OnAfterFixedUpdates(int stepCount) => _renderer.Publish(_game);

SMOOTH 2D MOVEMENT BETWEEN THE FIXED STEPS. A sprite that is moved in
FixedUpdate moves in jerks when the display draws more often than the rules run.
StepFeed<T> (namespace ...Graphics3D, usable without a 3D scene) keeps the last
two states; show the sprite between them:

    private sealed record BallState(Vector2 Position, Vector2 Velocity)
    {
        public BallState Step(float seconds) =>
            this with { Position = Position + (Velocity * seconds) };
    }
    private readonly StepFeed<BallState> _feed = new();
    private BallState _state = new(new Vector2(2, 3), new Vector2(4, 0));

    private void OnFixedUpdate(FixedUpdateStep step)         // Engine.FixedUpdate
    {
        _state = _state.Step((float)step.DeltaSeconds);
        _feed.Publish(_state, step);
    }

    private void OnBeforeFrameRender()                  // Engine.BeforeFrameRender
    {
        if (_feed.Newest is { } steps)
            _ball.SetPosition(Vector2.Lerp(steps.Previous.Position,
                steps.Current.Position, steps.AmountNow()));
    }

  * The picture is one step behind the rules. The rules read _state, never the
    position of the sprite, which is only a picture of it.
  * So do not let anything else move that sprite: no Movement, and no automatic
    push-out (CollisionType None, or layer.CollisionResolutionEnabled = false).
    The rules can ask layer.ColliderRegistry.QueryAabb themselves.
  * A camera that follows by itself has moved before BeforeFrameRender. Move it in
    the same handler instead, with Camera.CenterOn.
  * After a respawn: Publish(state, step, isJump: true). See MOVEMENT BETWEEN THE
    FIXED STEPS for the other rules of StepFeed.
  * This is for the normal loop. In timer-driven mode the steps follow the
    simulation clock, so AmountNow() does not fit.

SHUTDOWN CONTRACT. Stop() halts the loop and returns; StopAndWait() stops the
engine and BLOCKS until the background cycle has actually finished, so a host
can release native drawing resources without racing a frame in flight. It
throws InvalidOperationException when called from the active engine thread, and
it releases a cycle loop that is parked by the global pause. GameHostBase.Dispose
now does StopEngine() -> Engine.StopAndWait() FIRST, before any cleanup hook
(OnDisposing / UnhookEvents) and before the engine is disposed. Disposing the
engine FROM the engine thread (or from inside a cycle) no longer self-deadlocks:
the managed cleanup is deferred to a continuation that runs when the cycle task
completes, and Dispose() is re-entrancy safe.

State and metrics on Engine.Instance: IsInitialized, IsInitializing, IsRunning,
IsPaused, IsDisposed, IsDisposing, CyclesPerSecond, FramesPerSecond,
TotalTicksEngineRunning, TotalSecondsEngineRunning, Configuration, State,
Managers, Input, UiDispatcher, EngineDispatcher, LastFrameBeforePause; static
Engine.Logger (an ILogger<Engine>).

Engine events (all Action unless noted): PreInitialization, PostInitialization,
InitializationComplete, SimulationUpdating (Action<double>: seconds),
BeforeBackgroundTasksExecute, AfterBackgroundTasksExecute,
BeforeFrameRender, AfterFrameRender, CPSCalculated
(Action<CyclesPerSecondCalculatedEventArgs>), FixedUpdate
(Action<FixedUpdateStep>), AfterFixedUpdates (Action<int>), Paused, Resumed,
Disposing, Disposed.

One cycle executes, in order (engine plugins get OnPreCycle / OnPreFrameRender /
OnPostFrameRender / OnPostCycle hooks around the same points — see PLUGINS):
   1. EngineDispatcher.Drain()          -- runs actions posted to the engine thread
  1a. SimulationUpdating event          -- with the simulated seconds since the
      cycle before; then the plugins' OnPreCycle
   2. BeforeBackgroundTasksExecute event
   3. PreCycle Timer events
   4. Gamepad state refresh (throttled) then input pollers -- keyboard, mouse,
      touch, gamepad events fire HERE, against state read moments earlier
   5. Animator frame advancement        -- for every Tile in Tile.TilesAnimating
   6. Sprite movement                   -- SpriteManager.MoveSprites (paths, easing)
   7. Collision resolution              -- per scene layer
   8. Camera updates                    -- per render surface ViewManager
   9. AfterBackgroundTasksExecute event
  9a. Fixed steps -- ONLY while Configuration.FixedUpdateRate > 0: zero or more
      FixedUpdate events, then AfterFixedUpdates once if any ran (see THE
      FIXED-STEP UPDATE HOOK below)
  10. THROTTLE CHECK: if TargetFPS interval has not elapsed, skip 11-15
  11. BeforeFrameRender event
  12. DirectDrawingManager.UpdateAll    -- immediate-mode drawable state updates
  13. Render each render surface: a CPU surface is drawn and presented, the frame
      of a GPU surface is recorded and drawn later, when its window is painted
  14. AfterFrameRender event
  15. PostCycle Timer events
  16. CPS/FPS sampling (CPSCalculated event, posted to the UI thread)

Steps 1-9 run EVERY cycle (unthrottled — cycles run as fast as the thread
spins, yielding between cycles); steps 11-15 run at most TargetFPS times per
second. TargetFPS <= 0 renders unbounded. This split is why input feels
responsive even at low frame rates — and why per-cycle event handlers must be
CHEAP (they run thousands of times per second).

THE THREADING MODEL — WHAT RUNS WHERE
--------------------------------------------------------------------------------
There are exactly three thread contexts a Mode-A game touches:

  ENGINE THREAD (the cycle thread)
    Runs: every step of the cycle above, including ALL engine events
    (Before/AfterBackgroundTasksExecute, Before/AfterFrameRender, Timer.Tick,
    input poller events, sprite/collision callbacks) and the Paused event.
    Game-state mutation belongs here. To get onto it from elsewhere:
        Engine.Instance.EngineDispatcher.Post(() => { ...game state... });
    Posted actions run at the top of the next cycle (step 1). Posting FROM the
    engine thread executes inline. PostAsync(Func<Task>) is the awaitable form —
    it returns a Task that completes when the posted work does (and faults with
    whatever it threw). Only the START is marshalled onto the engine thread:
    continuations after the action's first await resume on whatever context that
    await captured, so engine state is NOT automatically safe to touch after one.
    Never await it FROM the engine thread — that blocks the very cycle that has
    to drain the queue.
    IEngineDispatcher: IsOnEngineThread, Post(Action), PostAsync(Func<Task>),
    Drain(), BindToCurrentThread().

  UI THREAD
    Runs: XAML layout/input, GameSurfaceCanvas painting, CPSCalculated,
    PreInitialization/PostInitialization/InitializationComplete, Disposing/
    Disposed (all posted via the UiDispatcher captured at Start). To get onto
    it from the engine thread:
        Engine.Instance.UiDispatcher?.Post(() => { ...UI... });
    NEVER touch XAML elements from the engine thread directly.
    IUiDispatcher: IsOnUIThread, Post(Action) (async, preferred), Send(Action)
    (synchronous). The Host implementation is CodeBrixPlatformUiDispatcher
    (DispatcherQueue) with static ForCurrentThread() (null when the calling
    thread has no dispatcher queue).

  AUDIO CALLBACK THREAD (only if the game uses streaming audio)
    Runs: StreamingAudioSource fill callbacks and IStreamingMusicProvider.Render
    (streaming music). Must be fast, allocation-free, and never block. Do not touch game state or UI from it; hand it data
    through lock-free fields.

Mode B is simpler: the GAME-LOOP THREAD (FixedRateGameLoop's dedicated thread)
replaces the engine thread — OnTic/OnRenderFrame and all poller events raised
by InputPump.PollNow run there — and the same UI-thread and audio-thread rules
apply. IKeyboardAdapter.IsDown(keyCode) is the one deliberate exception: it is
lock-free and valid from ANY thread at any time.

WHERE A FRAME IS DRAWN — ONE RULE FOR BOTH TIERS
  All drawing code of the engine and of the game runs ON THE ENGINE THREAD, as a
  step of the cycle: sprites, tiles, layers, every DirectDrawingBase.OnDraw,
  RenderBackbufferBegin / PostScene / End and IEnginePlugin.OnPostRenderCanvas.
  Whatever the engine thread changed before that step is in the frame, whole, and
  no lock is needed.

  On CpuRendering that code draws into the backbuffer. On GpuRendering it RECORDS
  the frame, and the UI thread plays the newest finished recording on the GPU when
  the window is painted. From that follows, on GpuRendering:
    * What a drawing used may be changed, moved or disposed as soon as the frame
      is recorded: a recording keeps its own copy of paints and paths and its own
      reference to images and fonts. The one exception is memory the game lent to
      an image or bitmap without copying it, and pixels written into a bitmap
      that was marked immutable: leave those alone while a frame may show them.
    * The canvas has no surface and no pixels (GfxCanvas.Surface is null; nothing
      can be read back), and it is another object in every frame. Do not keep it.
    * An image that exists only on the GPU (made with a graphics context) cannot
      be drawn in a frame. Use ordinary images.
    * XAML elements must not be touched in drawing code, as on CpuRendering.
    * Not every engine frame is shown, and with TargetFPS 0 not every one is
      recorded (see RENDER MODES), so drawing code must not advance the game.
  A game that changes sprites, layers or drawings from the UI thread races with the
  drawing on both tiers: use EngineDispatcher.Post.
  A draw list (DRAW LISTS below) may be built on any one thread: the drawing only
  reads published copies.

THE GLOBAL PAUSE SYSTEM
--------------------------------------------------------------------------------
One call pauses everything, in both modes; a matching call resumes:

    Engine.Instance.Pause();     // idempotent, thread-safe
    Engine.Instance.Resume();
    Engine.Instance.IsPaused     // logical pause state
    Engine.Instance.Paused       // event: the "do this when paused" hook
    Engine.Instance.Resumed      // event: the "do this when resumed" hook

What Pause() guarantees:
  * The cycle (Mode A) or tic (Mode B) in progress completes — never torn.
  * At most one further frame is rendered (Mode A renders one final frame
    AFTER the Paused event, ignoring the TargetFPS throttle, so a pause
    overlay added by the handler reaches the screen).
  * Then the loop PARKS at ~zero CPU: no input polling, no timers, no
    movement, no collisions, no rendering. A minimized game costs nothing.
  * Pause() blocks until the engine is quiescent (bounded by ~one cycle/tic),
    EXCEPT when called from the engine/game-loop thread itself — then it
    returns immediately and the park happens as the current cycle/tic ends.
  * Playing audio is suspended (Configuration.PauseSuspendsAudio, default
    true), EXCEPT short fire-and-forget sound effects — a playing voice whose
    clip is no longer than Configuration.PauseShortSoundEffectSeconds
    (default 1.0 s) rings out naturally and is not resumed later. Endless and
    looping material always suspends. Per-voice override:
    SuspendOnEnginePause on SoundChannel / StreamingAudioSource /
    AudioResource (true = always suspend, false = never, null = automatic).
  * Voices the game paused itself stay paused across Resume() — the engine
    resumes exactly the set it suspended.

The last-frame-before-pause snapshot:
  Pause() captures what the player was seeing BEFORE raising Paused:
    Engine.Instance.LastFrameBeforePause            (GfxImage, global)
    RenderSurfaceHostBase.LastFrameBeforePause      (per scene surface)
    PixelFramePresenter.LastFrameBeforePause        (per presenter)
  Both the hosting application and the game can read it while paused — e.g. a
  Paused handler can build a dimmed "GAME PAUSED" screen from it. The image is
  owned by the engine/surface and stays valid through the resume, until the
  NEXT Pause() replaces it; copy it to keep it longer. GPU (GpuRendering)
  surfaces are captured too: the pixels stay on the GPU, so the newest recorded
  frame is drawn once more on the CPU for it (null only if none was recorded
  yet). Edges can differ from the screen by their anti-aliasing.

  Skia-free access — LastFrameBeforePauseAsRgba(out int width, out int height)
  on all three (Engine, RenderSurfaceHostBase, PixelFramePresenter) returns the
  snapshot as a raw RGBA8888 byte[] (4 bytes/pixel in R,G,B,A memory order,
  row-major, unpremultiplied, width*height*4 bytes), or null when nothing was
  captured. That layout loads straight into imaging libraries — saving the
  screenshot as a PNG with CodeBrix.Imaging (NuGet package ID:
  CodeBrix.Imaging.ApacheLicenseForever) takes no translation code:

      var rgba = Engine.Instance.LastFrameBeforePauseAsRgba(out var w, out var h);
      if (rgba is not null)
          Image.LoadPixelData<Rgba32>(rgba, w, h).SaveAsPng("pause.png");

  Each call converts and copies afresh — hold the result, don't re-call per
  frame.

The Paused event contract (the "do-this-if-Pause()-is-issued" hook):
  * Raised once per pause episode, AFTER game execution is quiescent (loops
    parked / between cycles on the engine thread) and AFTER the snapshot and
    audio suspend. Safe place for a save-game routine — nothing races you.
  * Mode A: mutate the scene here (add a "PAUSED" TextBlock, a dimmed
    DirectImage of LastFrameBeforePause, hide sprites, ...) and the final
    frame renders it. Tear the overlay down in Resumed.
  * Mode B: present a pause frame directly — Presenter.PresentFrame stays
    available while the loop is parked (presentation is passive).
  * Both host base classes surface the events as overridables instead:
    OnEnginePaused() / OnEngineResumed() on GameHostBase and
    SoftwareRenderedGameHostBase.

Resume() and time:
  Every time baseline in the engine (repeating Timers, sprite movement,
  animators, direct drawings, particles, display effects, radial-light flicker,
  the cycle clocks) is shifted past the paused interval BEFORE the loops wake —
  the pause is invisible to game time. No sprite teleports, no timer bursts, no
  animation churn, no effect that bursts to completion on the first resumed frame.
  TotalTicksEngineRunning / TotalSecondsEngineRunning EXCLUDE paused time (the
  value holds still while paused). FixedRateGameLoop re-baselines its schedule
  on resume: no catch-up burst, nothing counted in DroppedTics.

The one rule games must respect:
  Engine input pollers DO NOT RUN while paused, so a game cannot un-pause
  itself through engine input. Wire the resume trigger at the hosting
  application's UI layer — the window's restore/visibility event, a UI-level
  KeyDown, or a UI-level PointerPressed (the ParticleTest sample's campfire
  toggle, OnCanvasPointerPressed, is the worked example — see WORKING EXAMPLES
  ON GITHUB; that sample wires no mouse adapter, so += is enough there - with
  one, subscribe through AddHandler(..., handledEventsToo: true), see INPUT).
  The obvious application wiring: minimize ->
  Engine.Instance.Pause(), restore -> Engine.Instance.Resume() - which is what
  GameWindowLifecycle.Attach(window) does in one call (see WINDOW LIFECYCLE).

Also of note:
  * Pausing BEFORE Start() is valid: the loop starts parked (minimized-at-
    launch). FixedRateGameLoop with PauseWithEngine likewise starts parked.
  * Pause is orthogonal to Stop: a paused engine still reports IsRunning.
    Stop()/Dispose() while paused work (the park is woken to observe the stop).
  * A game-owned FixedRateGameLoop opts into the global pause with
    loop.PauseWithEngine = true (SoftwareRenderedGameHostBase does this for
    its loop automatically). loop.Pause()/Resume() remain independent: a loop
    the game paused itself stays paused across a global Resume().

WINDOW LIFECYCLE: GameWindowLifecycle (Host, opt-in, both modes)
--------------------------------------------------------------------------------
One call where the application creates its window wires the window to the game:
pause while minimized, resume when shown, and keyboard focus back to the game
canvas whenever the window is activated.

    // App.OnLaunched, after creating MainWindow and navigating to the game page:
    GameWindowLifecycle.Attach(MainWindow);   // namespace ...Host.Hosting
    MainWindow.Activate();

    static GameWindowLifecycle Attach(Window window, bool pauseWhenHidden = true,
                                      bool refocusOnActivate = true)
    Window; PauseWhenHidden; RefocusOnActivate; IsWindowHidden; Dispose() (detach)

  * The game host need not exist yet. Every live CodeBrixGameHost and
    SoftwareRenderedGameHostBase whose canvas is in that window (a canvas not
    yet in a window counts as in every window) hears about the window through
    protected virtual hooks, all on the UI thread:
        OnWindowHidden()      -- runs BEFORE the engine pauses, while the game
                                 is live: latch the game's own pause menu here
                                 so it is up when the player returns
        OnWindowShown()       -- after the engine resumed
        OnWindowActivated()   -- after the canvas got keyboard focus back
        OnWindowDeactivated() -- another window has input focus
  * Hidden -> Engine.Pause() unless the engine is already paused; shown ->
    Engine.Resume() ONLY if this helper made the pause (a pause the game made
    itself stays). pauseWhenHidden: false keeps the hooks but never pauses.
    Workspace switches are not visibility changes and do not pause.
  * Activated -> the canvas takes focus through its dispatcher (after whatever
    moved focus finishes). Without this, alt-tab away and back leaves the
    keyboard silently dead until the canvas is clicked.
  * Deactivated -> every held key is released (its KeyUp goes to the other
    window). Without this, a key held during alt-tab stays down for the game.
  * Replaces the hand-wired Window.VisibilityChanged / Window.Activated
    handlers, and the page and view-model plumbing that carried them to the
    host.

OPENING LINKS: ExternalLinks (Host)
--------------------------------------------------------------------------------
    static Task<bool> ExternalLinks.OpenAsync(Uri uri)     // ...Host.Links
    static Task<bool> ExternalLinks.OpenAsync(string url)

Opens a web page (or a mailto: address, ...) through the CodeBrix.Platform
launcher, from ANY thread: on the UI thread it launches directly; elsewhere (the
engine thread, say) it posts the launch through Engine.Instance.UiDispatcher. The
task completes with false - it never faults - when the URI is relative (or the
string is not an absolute URI), there is no UI dispatcher, or the launcher
refuses or fails; show a "No browser was available." line on false. A null Uri
throws ArgumentNullException. Never block the UI thread waiting on the task.

GETTING ON SCREEN: GameSurfaceCanvas (both modes)
--------------------------------------------------------------------------------
The one control games render into is GameSurfaceCanvas (in the Host assembly; it
draws straight on the window, a GfxCanvasElement subclass), placed in a XAML
page:

    xmlns:game="using:CodeBrix.GameEngine.Host.Rendering"
    <game:GameSurfaceCanvas x:Name="GameCanvas" />

Key members:
    FirstStarted            -- FirstStartedEventHandler(object sender,
                               FirstStartedEventArgs e); e.NewSize is the
                               first non-zero layout size. Fires ONCE.
                               START YOUR GAME FROM THIS EVENT; before it, the
                               surface has no real size.
    SetRenderResolution(int width, int height)
                            -- pins the engine render resolution; frames are
                               aspect-fit letterboxed into the control. Safe to
                               call BEFORE the first access to Host (and it no
                               longer forces the render tier when you do). Pass
                               0/0 to leave the resolution to RenderScale.
                               See RENDER RESOLUTION AND PRESENTATION.
    TrackWindowSize         -- bool, default false. true makes the render
                               resolution follow the control's size, so a bigger
                               window shows MORE world instead of the same image
                               larger. Use this OR SetRenderResolution, not both.
    UseGpuRendering         -- opt-in to GpuRendering (GPU); set BEFORE
                               first access to Host, like SetRenderResolution.
                               Default false = CpuRendering (CPU). See RENDER MODES.
    Host                    -- the RenderSurfaceHost<BackbufferBase> the engine
                               renders into (Mode A); its backbuffer is a
                               BitmapBackbuffer (CpuRendering) or GpuBackbuffer
                               (GpuRendering). Host.Bind(Scene newScene, bool
                               limitCameraToWorldBoundPx = true) connects a scene.
                               ONE HOST PER SCENE: Bind throws
                               InvalidOperationException if that scene is already
                               bound to a different host (see VIEWS AND CAMERAS).
    RenderSurfaceAdapter    -- the RenderSurfaceAdapterBase in use (CPU or GPU).
    UsePixelFramePresenter()-- switches the canvas to presenter mode (Mode B);
                               returns the PixelFramePresenter.
    EnsureFocus()           -- makes the canvas reliably keyboard-focusable:
                               tab stop + focus-on-load + refocus-on-press.
    WindowToBuffer(Point) / BufferToWindow(Point) -- pointer coordinate mapping
                               across the letterbox (presenter mode); both
                               return a nullable Windows.Foundation.Point.
    SetPointerCursorHidden(bool hidden) -- hide/restore the cursor over the canvas.

During a live window resize the canvas suppresses engine presents and re-blits
the last frame at the new size; live presenting resumes ~500 ms after the size
settles. Do not fight this by forcing refreshes from resize handlers.

The canvas does not compute its own aspect fit: it presents through
RenderSurfaceAdapterBase.DrawImage, the same transform pointer input is
normalized with, so what is painted and what is clicked can never disagree.

RENDER MODES: CpuRendering (CPU, default) vs GpuRendering (GPU, opt-in) — Mode A only
--------------------------------------------------------------------------------
    GameCanvas.UseGpuRendering = true;      // BEFORE first access to Host
    GameCanvas.SetRenderResolution(1280, 720);   // optional, works either way

  CpuRendering (default): the engine rasterises the scene on the CPU into a
  BitmapBackbuffer on the engine thread; the adapter
  (CodeBrixPlatformBitmapRenderSurfaceAdapter) blits it to the canvas.
  Dirty-rectangle present optimisation applies. Right for most 2D tile games.

  GpuRendering (opt-in): the scene is drawn BY THE GPU into a GpuBackbuffer, on
  the same graphics device the window is drawn with, and the backbuffer is then
  drawn on the window. The pixels never leave the GPU. Letterboxing, resize
  behaviour, SetRenderResolution, and input mapping are identical either way. The
  engine thread records each frame (TargetFPS cadence); the adapter
  (CodeBrixPlatformGpuRenderSurfaceAdapter) then asks for a paint of the canvas,
  and the paint, on the UI thread, plays the newest recording on the GPU. Neither
  thread waits for the other, and a frame no paint has taken is replaced by the
  next one. The full surface is drawn every frame (no dirty-rectangle path on
  GPU).
  * THE WINDOW SETS THE UPPER LIMIT. A window is painted at most once per
    picture of its display, so GpuFps never exceeds the display's refresh rate,
    whatever TargetFPS says - TargetFPS 0 included.
  * TARGETFPS 0 RECORDS ONLY WHAT IS SHOWN: the next frame is recorded when the
    window has taken the last one, and the engine spends the rest of its time on
    cycles. BeforeFrameRender and AfterFrameRender still come every cycle, the
    drawing hooks only with a recorded frame. With a TargetFPS every frame is
    recorded, also above the refresh rate of the display, so set it no higher
    than the display needs. For a window that is not painted, frames are recorded
    a few times per second in both cases.
  * A MINIMIZED WINDOW IS NOT A REASON TO STOP: its frames may go on being drawn,
    although nobody sees them. GameWindowLifecycle.Attach pauses the engine while
    the window is hidden, and with it the rendering.
  * Worth it when GPU raster beats CPU raster for the scene: heavy blending,
    scaling/rotation, full-surface shader effects (GfxRuntimeEffect/SkSL runs
    ON the GPU — the GpuRender sample's plasma runs ~60 FPS on GpuRendering vs
    single-digit FPS on CpuRendering at 1024x640), and maps that show many tiles.
  * THE TILES OF A LAYER ARE DRAWN IN BATCHES, so a view full of tiles, also a
    zoomed-out one, costs little more than a few tiles. What to know about it:
      - A tilesheet region that shows more than a few tiles gets one extra image
        with all its frames, about as large as the region (width x height x 4
        bytes). It is made again when the sheet changes, and goes with the sheet.
        So do not change a sheet in every frame.
      - Grid tiles have hard edges at every zoom and camera position: nothing
        shines through between two of them. Sprites keep their smooth edges.
      - A sprite or drawing that belongs between two tiles needs tiles with a
        ZOrder of their own; such a layer keeps a sorted list of its tiles, which
        is made again when the camera moves. The same goes for wrapped layers and
        for layouts other than Orthogonal.
  * VSync has no effect on this adapter: the platform presents the window.
    CPSCalculated reports the rate of the frames really drawn on the GPU
    (GpuFps), which can differ from NetCPS, the engine's own frame cadence.
  * Dirty-region rendering is OFF for a scene bound to a GPU host: binding
    clears every layer's refresh queue and closes it, so nothing accumulates,
    and DirectDrawingBase.ForceRefresh() (protected internal — call it from
    your DirectDrawingBase subclass) is a no-op there (correct — the GPU path
    repaints the whole viewport every frame anyway). Games that call
    ForceRefresh() every frame in a view-mode drawable are safe under either
    backbuffer.
  * RenderBackbufferPostScene and custom DirectDrawingBase.OnDraw run on the
    engine thread, and the canvas they get RECORDS the frame. See "WHERE A FRAME
    IS DRAWN" under THE THREADING MODEL for what that allows and what not.
  * IMAGES are uploaded to the GPU the first time a frame draws them and stay
    there while they are used; a memory budget drops the ones that are not. An
    image is known by its identity: to change a picture, draw another GfxImage
    instead of writing new pixels into one that was drawn already.
  * Pause: fully supported — rendering parks, LastFrameBeforePause is captured
    (the newest frame, drawn once more on the CPU), and one paused-overlay frame
    is recorded and shown after the Paused handlers run, same as CpuRendering.
  * A window that is drawn by the platform's software renderer (no usable
    graphics device, or an application that asked for software rendering) has no
    graphics context: the adapter logs one warning and draws the GpuBackbuffer
    on the CPU, so the game still runs. IsGpuInitialized on the adapter (bool?,
    null until the first paint) reports the outcome, and the log records the
    success ("GPU rendering initialized (backend: ...)").
  * Unload/reload aware: when the canvas leaves the visual tree (window close or
    page navigation) the adapter stops driving frames and gives up its GPU
    surface; when it returns, the next paint makes the surface again and shows the
    newest frame, also during a pause. A lost graphics device is handled the same
    way. The CpuRendering adapter and the
    Mode-B presenter likewise stop scheduling canvas paints while unloaded, so
    an engine still cycling after the last window closed does not keep the
    process alive (stopping the engine on close remains the application's job).
  * The mode is fixed once Host is created; presenter mode (Mode B) draws the
    game's own CPU pixels in both cases.

RENDER RESOLUTION AND PRESENTATION (Mode A)
--------------------------------------------------------------------------------
THE RESOLUTION THE GAME RENDERS AT AND THE SIZE IT IS SHOWN AT ARE TWO
DIFFERENT THINGS. A render surface establishes its logical Backbuffer
resolution ONCE — from the first valid surface size times
EngineConfiguration.RenderScale — and every later window resize changes
PRESENTATION only: the finished image is fitted into the control, centred, and
the remaining area is cleared with Backbuffer.ClearColor (letterbox /
pillarbox). Resizing no longer resizes the Backbuffer, no longer rescales Views
and no longer shows more of the world.

  Three ways to choose the resolution — pick ONE per surface:
    Engine.Configuration.RenderScale = 0.5f;     // derived: surface size x scale
    canvas.SetRenderResolution(1280, 720);       // pinned: an exact size
    canvas.TrackWindowSize = true;               // follow the window (opt-in)

    EngineConfiguration.RenderScale           float, finite and > 0, default 1
                                              (> 1 supersamples). Changing it
                                              re-establishes every registered
                                              surface from its CURRENT size.
    EngineConfiguration.RenderScalingFilter   RenderScalingFilter.Linear
                                              (default) or NearestNeighbor for
                                              pixel art. PRESENTATION filtering
                                              only — independent of
                                              Viewport.Zoom and of per-tile /
                                              per-image filter quality. A pixel-
                                              art game wants both set
                                              (Platformer.Brix shows this).
    EngineConfiguration.IntegerScaling        bool, default false. true shows the
                                              picture at a whole number of pixels
                                              of the display for each of its own,
                                              with bars around it. See below.
    RenderSurfaceHostBase.RequestRenderResolution(int width, int height)
                                              the pinned form; GameSurfaceCanvas
                                              .SetRenderResolution forwards to it.
                                              Throws ArgumentOutOfRangeException
                                              below 1x1; a request made before
                                              the first layout is applied when
                                              the surface gets one.
    RenderSurfaceHostBase.TrackAdapterSize    bool, default false; the canvas
                                              exposes it as TrackWindowSize. true
                                              re-establishes the resolution on
                                              EVERY surface resize (the old
                                              behaviour), superseding a pinned
                                              size on the next resize.
    RenderSurfaceHostBase.LogicalWidth / LogicalHeight
                                              the resolution this surface renders
                                              at, INCLUDING a requested change the
                                              rendering thread has not applied
                                              yet. Views are sized from it, so a
                                              pinned resolution is visible to game
                                              code in the same breath as the
                                              request.
    RenderSurfaceHostBase.PresentationScale   the live fitted scale (read-only).
    RenderSurfaceAdapterBase.Presentation     PresentationTransform (Scale,
                                              DestinationRect; Fit,
                                              TryAdapterPxToScreenPx,
                                              ScreenRectToAdapterRect).
    RenderSurfaceAdapterBase.AdapterPxToScreenPx(PointF)
                                              control pixels -> logical ScreenPx.
    RenderSurfaceAdapterBase.DrawImage(GfxCanvas, GfxImage, GfxColor)
                                              present an image through that same
                                              transform (bars cleared, filter
                                              honoured).

WHOLE-NUMBER SCALING for pixel art: every pixel of the game gets the same size.

    Engine.Configuration.IntegerScaling = true;
    Engine.Configuration.RenderScalingFilter = RenderScalingFilter.NearestNeighbor;
    canvas.SetRenderResolution(320, 180);

  * Pin a small resolution with it. With the usual derived resolution the picture
    starts as large as the window, and there is nothing to enlarge.
  * It can be changed at any time, works the same with GPU and CPU rendering, and
    mouse and touch positions follow. Bars may appear on all four sides.
  * A window smaller than the picture shows all of it, made smaller as usual.
  * The number counts PIXELS OF THE DISPLAY: at a display scale of 150 percent,
    PresentationScale is 2.667 where each pixel of the game covers four. An adapter
    of your own tells its base class about them with SetDevicePixels(
    devicePixelsPerUnit, deviceWidth, deviceHeight); without that its own units
    count as pixels.

  * LAY CONTENT OUT FROM Host.Backbuffer.Width/Height (or LogicalWidth/Height),
    never from the canvas or adapter size. ViewManager sizes every view from the
    logical resolution.
  * ScreenPx MEANS LOGICAL BACKBUFFER PIXELS EVERYWHERE — View.ScreenPxToWorldPx
    / ScreenPxToGrid, Viewport.TargetRectPx, TouchPoint.Position, direct-drawing
    ScreenBounds. Mouse and touch positions from this host are normalized before
    they reach the pollers, so engine input is already in that space. A pointer
    over the letterbox bars keeps its outside coordinates (negative, or past the
    logical size) instead of being clamped, so drags and capture still work.
  * A game doing its OWN UI-level hit testing on the canvas (ParticleTest's
    campfire) should call canvas.RenderSurfaceAdapter.AdapterPxToScreenPx(point)
    rather than re-deriving the fit. Do not feed an already-normalized ScreenPx
    value through the transform twice.
  * OnRenderSurfaceResized(width, height) still fires, but the size it reports is
    the SURFACE's, not ScreenPx, and a resize no longer changes the Backbuffer.
    Overlays that used to be re-anchored there should be anchored from the
    Backbuffer size once (Spot.Brix, SpaceDuel.Brix and GpuRender show the shape).
  * GPU surfaces allocate their render target once and again only when the first
    frame of another resolution is drawn, so a drag-resize costs nothing. A frame
    is always shown in its own size: until the new resolution has reached the
    screen, the old picture keeps its place.
  * RenderSurfaceHostBase has four presentation helpers for an adapter of your
    own that draws on a GPU. GpuRenderToCanvas(GfxCanvas) plays the newest recorded
    frame on the backbuffer and draws the backbuffer straight onto the window's
    canvas without copying it; GpuDrawCurrentFrameToCanvas(GfxCanvas) draws the
    frame that was drawn last, even when there is a newer one.
    GpuRenderAndSnapshot() and GpuSnapshotCurrentFrame() do the same but return a
    GfxImage, which is a COPY of the surface on the GPU. None of them runs game
    code or advances the scene, paused or not. They return false/null on a surface
    that is not GPU rendered, and must be called from the paint callback of the
    window whose graphics context the backbuffer uses (GpuBackbuffer.
    EnsureInitialized(context) first). The adapter gets its cue from
    Engine.AfterFrameRender, and PresentPausedFrame asks it for one paint.

MODE A WALKTHROUGH 1: DERIVING FROM CodeBrixGameHost (recommended)
--------------------------------------------------------------------------------
CodeBrixGameHost (Host assembly) wires the canvas, input adapters, scene
binding, and engine start; the game overrides content hooks.
Initialize(string? configPath = null, bool? autoSaveConfig = null,
LogLevel logLevel = LogLevel.Warning) runs this fixed sequence — override what
you need, in the order it fires:

    OnInitializing
    ConfigurePlatform  -> OnConfigurePlatform
    ConfigureInput     -> keyboard/mouse/touch adapters wired to the canvas,
                          OnKeyboardAdapterInitialized / OnMouseAdapterInitialized /
                          OnConfigureGamepads / OnTouchAdapterInitialized
    LoadAssets                       } "load content"
    LoadTilesheets                   }
    LoadAnimationCycles              }
    CreateInitialScene (return your Scene)
    CreateInitialViews
    OnSceneGraphCreated
    BindScene (canvas.Host.Bind(Scene)) -> OnSceneBound
    CreateSprites
    CreateDirectDrawings
    InitializeEngine   -> OnEngineInitialized   (engine initialized, not started)
    StartEngine        -> OnEngineStarted       (cycle thread now running)
    OnInitialized

Each hook in that sequence fires EXACTLY ONCE per host, OnSceneBound included:
build the game object graph there without a re-entry guard.

PITFALL — Engine.Configuration belongs in OnEngineInitialized, NOT EARLIER.
Engine.Initialize REPLACES Engine.Configuration with the configuration it loads,
and every hook above InitializeEngine runs before it. A value assigned to
Engine.Configuration in OnSceneBound, CreateSprites or any other earlier hook
(RenderScalingFilter, TargetFPS, RenderScale, ...) is silently thrown away and
the engine runs with the loaded/default value. OnEngineInitialized is the first
hook that runs after the replacement; settings on the backbuffer, the views and
the scene are unaffected and stay where they are.

Members you get: Engine (=> Engine.Instance), Scene, RenderSurface (the
GameSurfaceCanvas), OnRenderSurfaceResized(int width, int height),
OnEnginePaused() / OnEngineResumed(), OnFixedUpdate(FixedUpdateStep) /
OnAfterFixedUpdates(int) (see THE FIXED-STEP UPDATE HOOK), OnWindowHidden() /
OnWindowShown() / OnWindowActivated() / OnWindowDeactivated() (see WINDOW
LIFECYCLE), OnDisposing() / OnDisposed(), Dispose().

ConfigureTouch is sealed. To make desktop mouse input ALSO arrive as touch
contact 0 (it does not by default), override the protected virtual property:

    protected override bool EmulateMouseAsTouch => true;

SoftwareRenderedGameHostBase carries the same override (see INPUT).

Minimal game skeleton (the Spot.Brix sample is the full worked example):

    public sealed class MyGameHost : CodeBrixGameHost
    {
        public MyGameHost(GameSurfaceCanvas canvas) : base(canvas) { }

        protected override void LoadAssets() { /* AudioResourceManager, AssetsFile... */ }
        protected override void LoadTilesheets() { /* TilesheetRegistry... */ }
        protected override void LoadAnimationCycles() { /* Cycle definitions */ }
        protected override Scene CreateInitialScene() { /* build + return scene */ }
        protected override void CreateInitialViews()
            => RenderSurface.Host.ViewManager.ConfigureSingleFullView();
        protected override void CreateSprites() { /* Sprite instances */ }
        protected override void OnEngineStarted()
            => Engine.Configuration.TargetFPS = 60;
        protected override void OnEnginePaused() { /* save game / pause screen */ }
        protected override void OnEngineResumed() { /* tear down pause screen */ }
        protected override void OnRenderSurfaceResized(int w, int h)
            { /* the SURFACE resized; the game area did not. Anchor HUD
                 overlays from Host.Backbuffer.Width/Height, not from w/h. */ }
    }

Page wiring (identical in every sample):

    GameCanvas.FirstStarted += (_, _) =>
    {
        GameCanvas.SetRenderResolution(1280, 720);   // optional
        _host = new MyGameHost(GameCanvas);
        _host.Initialize(logLevel: LogLevel.Warning);
    };

Dispose() the host when the page closes: it unhooks events, stops the engine,
and disposes it (after Dispose the engine singleton cannot be restarted —
one game host per process lifetime).

MODE A WALKTHROUGH 2: DRIVING Engine DIRECTLY (no host base)
--------------------------------------------------------------------------------
For demos/tools it is equally valid to skip the host base (ParticleTest,
Slider, and CoordinateTest do this). The essential order, on the UI thread,
from FirstStarted:

    var host = canvas.Host;                          // creates the render host
    host.ViewManager.ConfigureSingleFullView();      // views BEFORE Start
    Engine.Instance.Start(SynchronizationContext.Current);
    Engine.Instance.Configuration.TargetFPS = 90;

    // input adapters are opt-in on this path:
    Engine.Instance.InitializeCodeBrixMouseAdapter(canvas);
    Engine.Instance.Input.MouseEventPoller.MouseEvent += OnMouseEvent;
    Engine.Instance.Input.MouseEventPoller.StartMonitoringMouse();

    // then build scene content (or DirectDrawings, which need no scene)

Slider shows the important pattern for building content AFTER the engine is
already cycling: post the scene mutation to the engine thread —

    Engine.Instance.EngineDispatcher.Post(() => RebuildPuzzle(...));

MODE B WALKTHROUGH: SoftwareRenderedGameHostBase
--------------------------------------------------------------------------------
Derive, implement the abstract members, construct with the canvas and tic
rate, call Initialize(LogLevel logLevel = LogLevel.Warning) from FirstStarted
(the SoftRender sample is the full worked example — 320x200 plasma+starfield
at 70 Hz with raw-PCM audio):

    public sealed class MyRetroHost : SoftwareRenderedGameHostBase
    {
        public MyRetroHost(GameSurfaceCanvas canvas)
            : base(canvas, ticsPerSecond: 70) { }

        protected override void OnLoadContent()
        {
            // REQUIRED: configure the presenter or Initialize() throws
            Presenter.Configure(320, 200, PixelBufferFormat.Rgba8888,
                FrameOrientation.Identity, PixelFrameScaleMode.Fit,
                ImageFilterQuality.None);
        }

        protected override void ConfigureAudio()      // opt-in
            => AudioSystem.Initialize(44100, 2);

        protected override void ConfigureGamepads()   // opt-in; see GAMEPADS
            => _gamepads = Engine.Instance.InitializeSdlGamepadManager();

        protected override void OnTic() { /* one tic of game logic */ }

        protected override void OnRenderFrame(Span<byte> frame)
            { /* fill 320*200*4 bytes; presented when this returns */ }

        protected override void OnShutdown() { /* teardown */ }
        protected override void OnEnginePaused() { /* pause frame / save */ }
        protected override void OnEngineResumed() { }
    }

Members you get: RenderSurface (GameSurfaceCanvas), Presenter
(PixelFramePresenter), GameLoop (FixedRateGameLoop), ConfigureInput() (virtual;
wires the keyboard adapter), OnWindowHidden() / OnWindowShown() /
OnWindowActivated() / OnWindowDeactivated() (see WINDOW LIFECYCLE), Dispose()
(stops and disposes the loop, calls OnShutdown, disposes the keyboard adapter and presenter — it does NOT dispose
the Engine singleton).

Per tic, on the dedicated game-loop thread, the base runs:
    InputPump.PollNow() -> OnTic() -> OnRenderFrame(buffer) -> present.
PollNow refreshes gamepad state and then runs every poller, so a Mode-B game
gets the same gamepad behavior — hotplug included — as a Mode-A one.

FixedRateGameLoop(int ticsPerSecond, Action onTic) semantics the game can rely
on:
  * Non-drifting fixed timestep: each tic's target advances by exactly one
    period; scheduling lag does not accumulate.
  * Bounded catch-up: at most MaxCatchUpTics (default 5) back-to-back tics;
    a longer stall re-baselines and counts DroppedTics instead of bursting.
  * Sleep+yield hybrid pacing — an idle loop does not burn a core.
  * Start()/Stop(), Pause()/Resume(), WaitUntilPaused() (and the global engine
    pause via PauseWithEngine, which the host base enables) park after the tic
    in progress and resume with a re-baselined schedule: no burst, nothing
    dropped. IsRunning / IsPaused / TargetTicsPerSecond report state.
  * ActualTicsPerSecond / TicCount / DroppedTics for health monitoring.
  * A callback exception stops the loop, lands in LastException, and raises
    UnhandledException (Action<Exception>) — a Mode-B game should log it (the
    SoftRender host shows the pattern).

PixelFramePresenter details:
  * Configure(width, height, format {Rgba8888,Bgra8888}, orientation
    {Identity,Rotate90}, scaleMode {Fit,Stretch,PixelPerfect,Center},
    filterQuality). Reconfigurable at any time from the game thread (e.g.
    320x200 <-> 640x400). IsConfigured, FrameWidth, FrameHeight, Format,
    Orientation, ScaleMode, FilterQuality read back the current setup.
  * PresentFrame(ReadOnlySpan<byte> | uint[] | ReadOnlyMemory<byte>): any
    thread, once per tic, exactly width*height*4 bytes; one full-frame copy,
    zero per-frame managed allocations, latest-frame-wins triple buffering.
  * Rotate90 displays column-major (transposed) buffers with NO CPU transpose
    — for column-major renderers.
  * WindowToBuffer(GfxPoint) / BufferToWindow(GfxPoint) map pointer coordinates
    across the letterbox (exposed on the canvas too, in XAML points).

TIMERS AND THE PER-CYCLE EVENTS (Mode A)
--------------------------------------------------------------------------------
Timers (CodeBrix.GameEngine.Timers.Timer) fire on the engine thread
inside the cycle:

    var t = Timer.Add("spawner", TimerType.PreCycle, TimerCycles.Repeating, 2.5);
    t.Tick += () => SpawnWave();          // every 2.5 s of engine time
    Timer.Remove("spawner");              // or t.Dispose()

    static Timer Add(string timerID, TimerType type, TimerCycles cycles, double length)
    static Timer Add(TimerType type, TimerCycles cycles, double length)
    static void Remove(string timerID);  static void ClearAll();  static bool PausedAll

  * TimerType.PreCycle fires at step 3 (before input/movement); PostCycle at
    step 15 (after rendering). TimerCycles.Once auto-removes after firing, and
    fires EXACTLY ONCE even when the engine was stalled long enough for several
    of its intervals to elapse. Its handler may add a timer under the same ID
    to run it once more; the new timer stays.
  * A timer ID belongs to one timer: adding another under it replaces the
    first, which raises no further events. Disposing the replaced one leaves
    the new one alone.
  * Repeating timers are schedule-preserving: a late cycle does not shift the
    next due time (no drift), and a missed interval fires as soon as possible.
  * After a delay of several intervals a repeating timer ticks once for each of
    them, one right after the other. SkipMissedTicks = true makes that one tick,
    and MissedTicks says in its handler how many were left out (0 when on time):
        t.SkipMissedTicks = true;
        t.Tick += () => Grow(1 + t.MissedTicks);
    TickCount counts the ticks that were raised.
  * `length` is VALIDATED: both Timer.Add overloads throw
    ArgumentOutOfRangeException when it is not finite (NaN, +/-Infinity), is
    zero or negative, is shorter than one high-resolution tick, or is so large
    it does not fit a positive Int64 of ticks. (Timer.Add(..., 0) used to spin
    the engine thread.)
  * Per-timer Paused property and static Timer.PausedAll pause timer events
    while the engine keeps running (distinct from the global engine pause,
    which parks everything and shifts timer schedules on resume).
  * HighResTimer wraps the Stopwatch clock: GetCurrentTick(),
    GetDuration(start, stop) in seconds, TicksPerSecond.

Choosing an event hook:
    SimulationUpdating           -- per-cycle logic that needs the elapsed time
                                    (position += speed * seconds); runs before
                                    the cycle's input is read; no time passes
                                    while the engine is paused (CHEAP ONLY)
    BeforeBackgroundTasksExecute -- per-cycle pre-input logic (CHEAP ONLY)
    AfterBackgroundTasksExecute  -- per-cycle post-movement logic (CHEAP ONLY)
    FixedUpdate / AfterFixedUpdates -- deterministic logic at a fixed rate
                                    (opt-in: Configuration.FixedUpdateRate)
    BeforeFrameRender            -- per-FRAME setup (throttled to TargetFPS)
    AfterFrameRender             -- per-FRAME post-render (profiling, etc.)
    CPSCalculated                -- periodic metrics snapshot, ON THE UI THREAD
    Timer.Tick                   -- anything on a time schedule
    Paused / Resumed             -- the global pause hooks
Prefer Timers and the frame events; the per-cycle pair runs thousands of times
per second and is the easiest place to destroy performance.

INPUT
--------------------------------------------------------------------------------
Two complementary paths — EVENTS (edge-triggered) and POLLING (level):

  EVENTS: the pollers raise KeyDown/MouseEvent/Touch*/ButtonDown on the
  engine thread (Mode A, during step 4) or the game-loop thread (Mode B, from
  InputPump.PollNow). Keys must be registered first:
      var kb = Engine.Instance.Input.KeyboardEventPoller;
      kb.KeyDown += e => { if (e.KeyAction == KeyAction.Pressed
                               && e.KeyCode == (int)VirtualKey.W) ... };
      kb.StartMonitoringKey((int)VirtualKey.W, "W");
      // or StartMonitoringKeys(codes) / StartMonitoringAllKeys()
  KeyboardEventPoller signatures:
      StartMonitoringKey(int keyCode, string? displayName = null,
                         double timeBetweenEvents = -1, bool isPaused = false)
      StartMonitoringKeys(IEnumerable<int> keyCodes, double timeBetweenEvents = -1)
      StartMonitoringAllKeys(double timeBetweenEvents = -1)
      StopMonitoringKey(int keyCode) / StopMonitoringKey(string key)
      StopMonitoringAllKeys();  AllKeyConfigs;  PauseAllKeyEvents;  Adapter
  Key codes are Windows VirtualKey values (Windows.System.VirtualKey) cast to
  int. KeyDownEventArgs carries KeyConfig (KeyEventConfiguration), KeyCode,
  KeyAction (Pressed/Released/Repeated), Modifiers (KeyboardModifierState) and
  IsShift/IsCtrl/IsAlt.
  MouseEventPoller: StartMonitoringMouse(bool trackMouseMovement = true,
  double timeBetweenEvents = -1, bool isPaused = false), StopMonitoringMouse(),
  event MouseEvent (Action<MouseEventArgs>), plus polled properties
  CurrentPosition, ButtonStates (IReadOnlyDictionary<MouseButton,
  MouseButtonState>), ScrollDelta, CurrentKeyboardModifiers. MouseEventArgs
  has edge helpers (LeftButtonJustPressed, ...). MouseButton is Left, Right,
  Middle, and Back and Forward for the side buttons.
  MouseEventArgs.Tick / TouchEventArgs.Tick carry the HighResTimer tick of the
  poll that raised the event, for input timing that cannot be reconstructed
  afterwards (0 when the raiser did not supply one).
  Event pacing: Configuration.TimeBetweenKeyboardEvents /
  ...Mouse/Touch/GamepadEvents (default 0.03 — SECONDS, despite a few older
  doc comments saying milliseconds) throttle repeat delivery; per-key
  overrides via the StartMonitoring* timeBetweenEvents parameter.
  Start/StopMonitoring* registrations are queued and applied at the next
  poll — not instantaneous. KeyboardEventPoller.IsMonitoringKey(keyCode) is
  the exception: it reflects a Start/Stop call at once and is safe from any
  thread.

  KEYS THE GAME USES ARE MARKED HANDLED. While the game surface has keyboard
  focus, CodeBrixKeyboardAdapter sets KeyRoutedEventArgs.Handled on KeyDown
  and KeyUp for every key the game uses, so those keys stay with the game:
  they do not also fire an application keyboard accelerator (a menu item's
  Ctrl+S, say) or Tab focus navigation, which would move focus off the
  surface. A key is "used" when it is registered with the KeyboardEventPoller
  (StartMonitoringKey / StartMonitoringKeys / StartMonitoringAllKeys) or
  claimed on the adapter. Every other key is left unhandled and reaches the
  application as before. A game that only POLLS IsDown and registers nothing
  declares its keys by claiming them, typically in OnKeyboardAdapterInitialized:
      if (Engine.Instance.Input.KeyboardEventPoller?.Adapter is CodeBrixKeyboardAdapter kbd)
          kbd.ClaimKeys([(int)VirtualKey.Left, (int)VirtualKey.Right,
                         (int)VirtualKey.Space]);
  CodeBrixKeyboardAdapter: ClaimKey(int) / ClaimKeys(IEnumerable<int>) /
  UnclaimKey(int) / UnclaimAllKeys() / IsKeyUsed(int) (any thread), and
  MarkUsedKeysHandled (bool, default true; false leaves every key unhandled,
  the behaviour before this feature). StartMonitoringAllKeys therefore keeps
  EVERY key (1-255) with a focused game, Tab and F-keys included.
  When the game surface loses keyboard focus the adapter releases every held
  key (a KeyUp that happens while focus is elsewhere never reaches it), so
  IsDown never reports a key stuck down after a menu or a dialog. For alt-tab
  the window needs GameWindowLifecycle.Attach: the canvas keeps the focus inside
  its page then, so the adapter alone does not notice.

  THE MOUSE THROTTLE IS REAL (it silently did nothing in earlier versions).
  With the 0.03 s default, at most one mouse event per 30 ms reaches the game.
  Set Configuration.TimeBetweenMouseEvents = 0 for an event on every cycle
  (mouse-look, drawing tools, anything sampling the pointer path).

  SHORT PRESSES ARE NOT LOST. A mouse button or key that goes down and comes up
  between two polls still gives its press and its release, one poll after the
  other: two MouseEvents (JustPressed, then JustReleased, each with the position
  where it happened), KeyDown with Pressed and then Released, and one WasPressed
  of an InputActionMap. The CodeBrix adapters keep what happened for the engine.
  Dropped on purpose: presses made while the engine or the poller was paused or
  while nothing polled for half a second, and a mouse press the system took away
  before the game was told of it (a cancelled pointer, a lost capture).
  Still level only: IsDown and PressedButtons show the present moment, so a game
  that polls them itself can miss a short press.
  An adapter of your own keeps working as before and gets this by overriding
  IMouseAdapter.ConsumeButtonChanges() (IReadOnlyList<MouseButtonChange>;
  MouseButtonChange is Button, Kind, Position, Modifiers; Kind is Pressed,
  Released or Canceled) for mouse events, and IKeyboardAdapter.GetPressCount(int
  keyCode) and IMouseAdapter.GetPressCount(MouseButton) for actions.
  A scroll event is raised for every poll that reads a delta other than zero, so
  two wheel steps of the same size are two events; no "scroll delta 0" event
  follows. An IMouseAdapter of your own must therefore start again at zero each
  time ScrollDelta is read (CodeBrixMouseAdapter does).

  POLLING: IKeyboardAdapter.IsDown(int keyCode) (reach it via
  Engine.Instance.Input.KeyboardEventPoller?.Adapter — an instance property;
  there is no static Adapter — or your own adapter reference) is lock-free and
  valid from any thread at any time — the per-tic gameplay path for held keys
  (movement). IMouseAdapter exposes CurrentPosition, PressedButtons
  (HashSet<MouseButton>), CurrentKeyboardModifiers, ScrollDelta. Gamepads: read
  IGamepadAdapter (LeftStick/RightStick as GamepadStickState?, LeftTrigger/
  RightTrigger, PressedButtons, GamepadId) straight off
  Engine.Instance.Input.GamepadManager.ConnectedAdapters. NEVER call
  IGamepadManager.Update() yourself — the engine refreshes gamepad state in
  BOTH modes (engine cycle step 4, or InputPump.PollNow in Mode B), throttled
  by Configuration.TimeBetweenGamepadStateUpdates. A game that calls it too gets
  unthrottled native device polling on top of the engine's. Starting gamepad
  support and everything specific to it: GAMEPADS below.

  INPUT ACTIONS (the layer most games want over the raw paths above):
  InputActionMap in CodeBrix.GameEngine.Input.Actions turns keys, buttons of the
  mouse, gamepad buttons, D-pad and stick directions, buttons on the screen, taps
  and swipes into NAMED ACTIONS, for menu games and action games alike. It reads
  any IGamepadAdapter and leaves the raw pollers untouched.
      var classic = new InputBindingProfile("Classic")
          .Bind("Left",  InputBinding.Key((int)VirtualKey.Left),
                         InputBinding.DPad(StickDirection.Left))
          .Bind("Right", InputBinding.Key((int)VirtualKey.Right),
                         InputBinding.DPad(StickDirection.Right))
          .Bind("Fire",  InputBinding.Key((int)VirtualKey.Space, "Space"),
                         InputBinding.GamepadButton(SdlGamepadButtons.A))
          .Bind("MenuUp", InputBinding.Key((int)VirtualKey.Up),
                         InputBinding.DPad(StickDirection.Up),
                         InputBinding.StickPush(GamepadStick.Left, StickDirection.Up))
          .Bind("Confirm", InputBinding.Key((int)VirtualKey.Enter, "Enter"),
                         InputBinding.GamepadButton(SdlGamepadButtons.A));
      var shoulder = classic.Copy("Shoulder")
          .Rebind("Fire", InputBinding.Key((int)VirtualKey.Space),
                          InputBinding.GamepadButton(SdlGamepadButtons.RightShoulder));
      var input = new InputActionMap(classic);          // reads the engine's devices
      input.SetRepeat("MenuUp", new InputRepeat(0.35, 0.1));
      input.Attach(Engine.Instance);                    // polled every engine cycle
      Engine.Instance.Configuration.FixedUpdateRate = 60;
      Engine.Instance.FixedUpdate += step =>
      {
          input.Update(step.DeltaSeconds);              // FIRST, once per step
          var move = input.GetAxis("Left", "Right", GamepadStick.Left);
          if (input.WasPressed("Fire")) Shoot();
          if (input.IsTriggered("MenuUp")) MoveCursorUp(); // press + repeats
      };
      input.Profile = shoulder;                         // swap the controls
  Reads (all per STEP, i.e. since the previous Update): IsHeld, WasPressed,
  WasReleased, IsTriggered (press, or a hold-to-repeat step when the action has
  SetRepeat timing; otherwise the same as WasPressed), AnyPressed,
  PressedBindings (for an input log: "key Enter", "button A", "stick Left Up",
  "mouse Left", "touch bomb", "gesture Swipe Left"),
  GetAxis(negative, positive, stick?, vertical) and GetStick(stick). An action
  name the profile does not bind reads as idle.
  The bindings (InputBinding):
      Key(code, displayName?)       a key
      MouseButton(button)           a button of the mouse; a finger is not one
      GamepadButton(name)           a button of any gamepad, and of the screen
      DPad(direction)               one direction, or a diagonal
      StickPush(stick, direction)   the same for a stick
      VirtualButton(name)           a button on the screen only, by its Name
      Tap() / Swipe(direction)      a gesture beside the controls on the screen
  A diagonal is StickDirection.Up | StickDirection.Left. It is held while both
  ways are; bindings for the single directions are on then too.
  What it guarantees:
  * EDGES ARE LATCHED. Attach makes the engine Poll the map on every cycle
    (after the engine's own input polling, before the fixed steps); presses and
    releases are kept until the next Update. A key or button tap shorter than
    one fixed step is never lost: the step after it sees WasPressed AND IsHeld.
    Gamepads are sampled at most once per TimeBetweenGamepadStateUpdates (their
    refresh rate). Without an engine loop (Mode B, tests) call Update alone (it
    polls first), or Poll(elapsedSeconds) as often as you can plus Update.
  * One press per action, however many bindings drive it: holding Left on the
    keyboard and then on the D-pad is still one press (LastDevice does follow
    the second device).
  * HELD AT START DOES NOT COUNT until released: whatever is held at the map's
    first poll gives no press, no hold and no repeat. SuppressHeld() does the
    same when a screen starts; ClearLatched() drops pending edges. After a
    profile swap, inputs the new profile newly binds that are already held wait
    for their release too.
  * HOLD-TO-REPEAT: SetRepeat(action, new InputRepeat(delay, interval)) - the
    press acts at once, the first repeat after delay, then one per interval at a
    constant rate (a long stall gives one repeat, never a burst); releasing
    resets it. Change it any time (a slower interval on a name-entry screen).
  * A TAP OR A SWIPE HAS NO LENGTH: the action is pressed and held for one step
    and released in the next. Several in one step are one press. The limits are
    those of TouchEventPoller.TapRecognizer and SwipeRecognizer. A finger on a
    stick or a button of VirtualControls is never a gesture.
  * STICK AS A DIRECTION: a StickPush binding turns on past
    StickPressThreshold (0.5), off only inside StickReleaseThreshold (0.3), and
    after turning off that axis cannot turn on again, either way, for
    StickSettleSeconds (0.08) - a released stick springs back PAST centre and
    the overshoot would otherwise read as a push the other way. GetAxis applies
    StickDeadZone (0.15) per axis to the analog value; do not also bind the same
    stick's directions to the two actions you pass it.
  * ALL GAMEPADS: buttons count on ANY connected pad; each stick reads the pad
    pushed furthest. Plugging and unplugging is safe (an unplugged pad releases
    what it held; a list that changes while read keeps the last state).
  * LAST DEVICE: LastDevice (InputDeviceKind.KeyboardMouse / Gamepad / Touch)
    follows the most recent press, for on-screen prompts; settable (restore a
    saved value); NoteDeviceUsed(kind) records a click or a touch that no binding
    reads.
  * KEY CLAIMS: the map claims the keys of its ACTIVE profile on a keyboard
    adapter that implements IKeyClaimingAdapter (CodeBrixKeyboardAdapter does),
    through ClaimKeys - so they are marked handled while the surface has focus.
    Keys already claimed or monitored by the game are left alone; the map
    withdraws only its own claims (profile swap, ClaimKeys = false, Detach).
  * SimulatePress(action) latches a press that no binding made (the window
    being hidden asking for a pause, a scripted demo).
  Thread-safe; normally used on the engine thread only (Attach polls there,
  and FixedUpdate runs there). The constructor with (profile, keyboard func,
  gamepads func) reads your own adapters instead of the engine's, for a game
  that owns its loop and for tests with fake adapters. A longer one also takes
  funcs for the mouse adapter and the touch source; without them the map reads no
  mouse, and gestures only beside its VirtualControls.

  CONTROL PROFILES AS TEXT: InputProfileFormat writes an InputBindingProfile as
  JSON and reads it back. The engine for the web has the same format, so one file
  serves both. The engine stores nothing: the game puts the text where it keeps
  its options.
      string json = InputProfileFormat.ToJson(input.Profile);
      try { input.Profile = InputProfileFormat.FromJson(json); }
      catch (FormatException e) { Report(e.Message); }   // keep the old profile
  Also ToJson(profiles) / AllFromJson(text) for several in one document, and
  Write(profile or profiles, stream) / Read(stream) / ReadAll(stream).
      { "format": "codebrix-input-profile", "version": 1, "name": "Classic",
        "actions": {
          "Left": [ { "key": "Left" }, { "key": "A" }, { "dpad": "Left" } ],
          "Fire": [ { "key": "Space", "display": "Space" }, { "button": "A" } ],
          "Up":   [ { "stick": "Left", "direction": "Up" } ],
          "Shot": [ { "mouse": "Left" } ],
          "Bomb": [ { "touch": "bomb" } ],
          "Dash": [ { "gesture": "Swipe", "direction": "Right" } ],
          "Jump": [ { "gesture": "Tap" } ] } }
  * Directions are Up, Down, Left, Right; a diagonal is "Up|Left" (not for a
    swipe).
  * Keys have the names of VirtualKey, and those of browsers where that has none
    ("Minus", "BracketLeft"). Both are read ("A" and "KeyA"). "Shift", "Control"
    and "Menu" read as the left and the right key.
    KeyNames.GetProfileName(code) and KeyNames.GetKeyCodes(name) are the table.
  * Members a reader does not know are skipped. An unknown key, button or gesture
    is a FormatException that names the action.
  * Writing throws InvalidOperationException for a key without a name (F13, media
    keys) and for a GamepadButton with a name of the game's own: bind that one
    with VirtualButton.
  * A name follows the key code. With another keyboard layout a code can be at
    another place, while the web engine goes by the place.
  * The Enter of the number pad has the same code as the other one, so
    "NumpadEnter" reads as Enter.

  TOUCH AND GESTURES: Engine.Instance.Input.TouchEventPoller (TouchEventPoller,
  which implements ITouchInput):
      ActiveTouches : IReadOnlyList<TouchPoint>
      events TouchBegan / TouchMoved / TouchEnded : EventHandler<TouchEventArgs>
      event TouchEvent : Action<GestureEventArgs>     -- every recognized gesture
      TapRecognizer / SwipeRecognizer / PinchRecognizer (built in, always wired)
      StartMonitoringTouch(double timeBetweenEvents = -1, bool isPaused = false)
      StopMonitoringTouch();  Adapter;  Configuration
  TouchPoint(int Id, Point Position, TouchPhase Phase) is a readonly record
  struct; TouchPhase = Began, Moved, Stationary, Ended, Cancelled.
  TouchEventArgs: Touch (TouchPoint), Tick (long).

  TOUCH LIFECYCLE EVENTS ARE NEVER THROTTLED. TimeBetweenTouchEvents paces
  TouchMoved only; Began, Ended and Cancelled always get through, so a tap that
  starts and finishes between two polls is no longer lost. A contact the poller
  first sees mid-gesture is normalized to Began before anything else sees it.
  Pausing or stopping the poller CLEARS contact and recognizer state, so a
  finger held across Pause/Resume cannot complete into a phantom tap or swipe.

  Recognizers (each is constructed over an ITouchInput and is IDisposable;
  the poller owns its three, so a game normally just subscribes). All timing is
  engine-tick based, so paused time never counts toward a gesture, and a second
  contact CANCELS a pending tap or swipe candidate:
      TapGestureRecognizer   -- MaxTapDurationSeconds (0.3), MaxTapMovementPixels
                                (20); event Tapped : EventHandler<TappedEventArgs>
                                (Position, TouchId). The movement test is applied
                                at the END position too, so a drag that produced
                                no TouchMoved event is still rejected; a swipe
                                that qualifies wins the arbitration.
      SwipeGestureRecognizer -- MinimumSwipeSpeedPixelsPerSecond (200) AND
                                MinimumSwipeDistancePixels (30) must both be met,
                                so a short fast tap is no longer also reported as
                                a swipe; event Swiped : EventHandler<SwipedEventArgs>
                                (Direction : SwipeDirection Right/Left/Up/Down,
                                StartPosition, EndPosition, SpeedPixelsPerSecond)
      PinchGestureRecognizer -- a full lifecycle: PinchStarted, PinchUpdated and
                                PinchEnded, all EventHandler<PinchedEventArgs>.
                                PinchedEventArgs carries Phase (PinchPhase
                                Began/Updated/Ended), TouchIds, Center,
                                StartingDistance, PreviousDistance, CurrentDistance,
                                ScaleDelta and TotalScale (current / starting
                                distance). The old two-argument constructor
                                (scaleDelta, currentDistance) is still there.
  GestureEventArgs wraps one of them: GestureType (Tap/Swipe/Pinch), IsTap/
  IsSwipe/IsPinch, and the Tap/Swipe/Pinch payload (the others null).
  The engine-side seam is ITouchAdapter — ActiveTouches, ConsumeEndedTouches()
  and ConsumeBeganTouches() (a default-interface method, so existing custom
  adapters still compile; implement it to report begins that ended before the
  next poll). The Host's CodeBrixTouchInputAdapter implements all three over a
  UIElement.

  DESKTOP MOUSE IS NOT TOUCH by default. CodeBrixTouchInputAdapter(UIElement
  element, bool emulateMouse = false) ignores mouse pointers unless emulateMouse
  is true; a desktop click raises mouse events only. To opt back in, pass
  emulateMouse: true to the adapter or to
  Engine.InitializeCodeBrixTouchAdapter(element, emulateMouse), or override
  EmulateMouseAsTouch on CodeBrixGameHost / SoftwareRenderedGameHostBase.

  POLLER TEARDOWN: MouseEventPoller and TouchEventPoller are both IDisposable
  and both expose a static Reset() that disposes the current instance (and its
  adapter) and clears the singleton. Engine.Dispose() calls both, so the
  platform adapters really unsubscribe from the canvas; assigning
  Engine.Instance.Input.TouchAdapter = null tears the touch poller down on its
  own. Initialize(...) on either poller disposes whatever was there before.

  INPUT EVENT CONFIGURATION: every registration is an
  InputEventConfigurationBase (TimeBetweenEvents in seconds; IsPaused):
      KeyEventConfiguration(string key, double secondsBetweenEvents = 0,
                            bool isPaused = false)             -- Key
      MouseEventConfiguration(bool trackMouseMovement,
                            double secondsBetweenEvents = 0,
                            bool isPaused = false)             -- TrackMouseMovement
      TouchEventConfiguration(double secondsBetweenEvents = 0, bool isPaused = false)
      GamepadButtonEventConfiguration(string button, double secondsBetweenEvents = 0,
                            bool isPaused = false)             -- Button
  Set IsPaused on one configuration to mute that registration without
  unregistering it; PauseAllKeyEvents (keyboard) and PauseAllInput (gamepad
  poller) mute a whole poller. The live registrations are readable:
  KeyboardEventPoller.AllKeyConfigs, MouseEventPoller.Configuration,
  TouchEventPoller.Configuration, GamepadEventPoller.AllButtonConfigsByGamepadId.

  Wiring adapters (Host extension methods in CodeBrix.GameEngine.Host.
  EngineExtensions, canvas-based):
      Engine.Instance.InitializeCodeBrixKeyboardAdapter(UIElement element);
      Engine.Instance.InitializeCodeBrixMouseAdapter(UIElement element,
                                  MouseEventConfiguration? mouseEventConfiguration = null);
      Engine.Instance.InitializeCodeBrixTouchAdapter(UIElement element,
                                  bool emulateMouse = false);
  CodeBrixGameHost and SoftwareRenderedGameHostBase do this for you. The
  adapter classes themselves are public if you need them directly:
      CodeBrixKeyboardAdapter(UIElement element) : IKeyboardAdapter,
                                  IKeyClaimingAdapter, IDisposable
          IsDown(int keyCode); CurrentKeyboardModifiers;
          static int? GetKeyCodeFromString(string keyName)
      CodeBrixMouseAdapter(UIElement element) : IMouseAdapter, IDisposable
          CurrentPosition; PressedButtons; CurrentKeyboardModifiers;
          ScrollDelta (reading it returns the accumulated delta and resets it);
          GetPressCount(MouseButton); IsTouch (the "button" is a finger)
      CodeBrixTouchInputAdapter(UIElement element, bool emulateMouse = false)
          : ITouchAdapter, IDisposable
          ActiveTouches; ConsumeEndedTouches(); ConsumeBeganTouches()
  Or pass your own adapters to Engine.Initialize(...) (see LIFECYCLE).

  FOCUS: keyboard input reaches the canvas only while it HAS focus. The keyboard
  adapter takes it when the canvas is loaded; made for a canvas that is loaded
  already, it takes it at once, but not from a text control or from an open popup
  or dialog. Call
  canvas.EnsureFocus() (host bases apply it) — and remember that clicking any
  other control (a toolbar button) steals focus; hand it back (see the
  Spot.Brix MainPage for the toolbar refocus recipe). KeyDown bubbles from the
  FOCUSED element: a handler attached to the canvas never sees keys while a
  sibling control is focused.

  POINTER EVENTS ON THE SURFACE ARE THE GAME'S: every pointer event the mouse
  adapter reads on the canvas (press, release, wheel, cancel, capture loss, and
  a DRAG - a move while a button it tracks is held), and every event of a
  contact the touch adapter tracks, is marked Handled. A HOVER move (no button
  held) is read but left unhandled, so hover tracking above the canvas keeps
  working. So an ancestor of the canvas (a ScrollViewer, a page-level click
  handler) does not act on a game click as well, a wheel over the game does not
  scroll the page, and a click on the focused canvas keeps its keyboard focus.
  The refocus-on-press (keyboard adapter, EnsureFocus) still runs on every
  press. The mouse adapter captures the pointer on the canvas for the duration
  of a press (released on button-up or cancel), so the release still reaches
  it when the press opens a pane over the canvas, and a lost capture clears
  every held button. The rule's edges:
    - Only the canvas's own events: a click on a link or button OUTSIDE the
      canvas is untouched and moves focus to whatever handles it, as usual.
    - An event something INSIDE the canvas handled first (a Button placed over
      the game) is left alone; the adapters do not read it, as before.
    - The touch adapter leaves what it ignores unhandled (mouse input without
      emulateMouse; moves/releases of contacts it is not tracking). The
      keyboard adapter reads no pointer input and marks none handled.
    - GOTCHA: Handled also hides an event from handlers on the SAME canvas that
      were attached with += AFTER the mouse adapter (the host bases attach it
      during initialization). Attach your own canvas pointer handlers with
          canvas.AddHandler(UIElement.PointerPressedEvent,
              new PointerEventHandler(OnCanvasPointerPressed),
              handledEventsToo: true);
      (handlers attached BEFORE the adapters, e.g. in XAML, still run). The
      adapters themselves subscribe that way, so they all see every event
      whichever of them marked it first.

  RELATIVE MOUSE (FPS mouse look): RelativeMouseSession(GameSurfaceCanvas
  renderSurface) over MouseDevice.MouseMoved — Begin() (hide + confine +
  accumulate), per-tic ConsumeDelta() -> (int DeltaX, int DeltaY), End(),
  IsActive; Dispose() ends it. Inactive (logged) on platform versions without
  relative mouse support.

  WHILE PAUSED: engine/game-loop input stops entirely. UI-level input
  (canvas.KeyDown, canvas.PointerPressed at the XAML layer) keeps flowing —
  that is where pause-toggle input belongs. With the mouse adapter on the
  canvas, subscribe a pointer pause toggle with handledEventsToo: true (see
  POINTER EVENTS ON THE SURFACE ARE THE GAME'S above).

GAMEPADS (both modes)
--------------------------------------------------------------------------------
Gamepad support is built in. It uses SDL, the library the CodeBrix.Platform
heads have their windows from, so there is nothing to install on any platform.
One call starts it; from then on the engine refreshes the state every cycle
(Mode A) or every tic (Mode B) and raises its gamepad events:

    using CodeBrix.GameEngine.Host.Input.Gamepad;

    // Mode A (CodeBrixGameHost)
    protected override void OnConfigureGamepads()
        => _gamepads = Engine.Instance.InitializeSdlGamepadManager();

    // Mode B (SoftwareRenderedGameHostBase)
    protected override void ConfigureGamepads()
        => _gamepads = Engine.Instance.InitializeSdlGamepadManager();

Without a host base class, call it once on the UI thread after the input
adapters exist. It assigns the manager to Engine.Instance.Input.GamepadManager,
never throws and always returns a manager.

    public static SdlGamepadManager InitializeSdlGamepadManager(
        this Engine engine, bool logStatus = true)

    logStatus writes the outcome to the engine log once: a warning with the
    reason when support could not start, a hint when no controller is connected,
    or one line per controller with its name, id and SDL mapping string (the
    first thing to look at when a controller behaves oddly).

SdlGamepadManager : IGamepadManager<SdlGamepadAdapter>, IDisposable
    static bool TryStart(out SdlGamepadManager manager)
                              -- what InitializeSdlGamepadManager calls; the
                                 manager is usable even when it returns false
    bool IsAvailable          -- support WORKS; not "a controller is connected"
    string? UnavailableReason -- text for the player; null when available
    SdlGamepadUnavailableCause UnavailableCause
                              -- None, NativeLibraryMissing (a packaging bug),
                                 SubsystemInitializationFailed
    IReadOnlyCollection<SdlGamepadAdapter> ConnectedAdapters
                              -- a LIVE view, always the same object
    string? GetNoControllersHint()
                              -- advice when support works and nothing is
                                 connected; on Linux it notices a controller this
                                 account may not read (add the account to the
                                 'input' group), a likely case on a kiosk
    void Update()             -- the ENGINE calls it, never the game
    void Dispose()            -- the ENGINE does not call it; see below

SdlGamepadAdapter : IGamepadAdapter (made and owned by the manager)
    string GamepadId ("sdl:<n>"), int InstanceId, string Name, bool IsConnected,
    string GetMappingString(), IReadOnlyCollection<string> PressedButtons,
    GamepadStickState? LeftStick / RightStick, float LeftTrigger / RightTrigger
    (0 to 1). All of it is a snapshot of the last refresh, so reading it is free.

SdlGamepadButtons (and GamepadButtons in the core, with the same strings) holds
the button names: A (bottom), B (right), X (left), Y
(top), Back, Guide, Start, LeftStick, RightStick, LeftShoulder, RightShoulder,
DPadUp, DPadDown, DPadLeft, DPadRight, and All. They mean POSITIONS in the Xbox
layout, whatever is printed on the pad. Use the constants: a misspelled name
registers happily and never fires.

    foreach (SdlGamepadAdapter pad in _gamepads.ConnectedAdapters)
    {
        GamepadStickState move = pad.LeftStick?.WithDeadzone() ?? default;
        float speed = MathF.Min(move.Magnitude, 1f) * MaxSpeed;   // clamp, see below
        _x += move.X * speed * deltaSeconds;
        _y -= move.Y * speed * deltaSeconds;                      // +Y of a stick is UP
        bool fire = pad.PressedButtons.Contains(SdlGamepadButtons.A)
                    || pad.RightTrigger > 0.5f;
    }

Event driven, through the engine's poller (nullable, so ?.):

    var poller = Engine.Instance.Input.GamepadEventPoller;
    poller?.StartMonitoringButton(pad.GamepadId, SdlGamepadButtons.Start);
    if (poller is not null)
        poller.ButtonDown += args => { /* args.Config.Button, args.Adapter */ };

Most games are better served by the input actions above, which read every
connected pad.

  GAMEPADS AND THE KEYBOARD FOCUS. BY DEFAULT A GAMEPAD DOES NOTHING WHILE NO
  WINDOW OF THE GAME HAS THE KEYBOARD FOCUS. It stays in ConnectedAdapters and
  reports that nothing is pressed or pushed. (THIS IS A CHANGE from the former
  CodeBrix.Platform.GameEngine.Sdl2 package, where gamepads always worked.) A
  game that wants them to keep working, for example on a second screen, opts in,
  in code or in the configuration file:

      Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = true;
      "AllowGamepadInputWithoutFocus": true

    * It can be changed at any time and applies from the next refresh. Setting it
      in code before Engine.Initialize is lost, like every configuration value
      (see the pitfall under MODE A WALKTHROUGH 1).
    * A button that is held when the focus goes away is reported as RELEASED at
      once, and a pushed stick or trigger as centred. When the focus comes back
      and the player never let go, the button is reported as pressed again.
    * What is newly pressed without focus is ignored, also later: after the focus
      comes back it counts once it was released and pressed again.
    * Where the game has no windows, as on the Linux frame buffer, there is no
      focus, and gamepads always work.
    * An environment variable SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS (0 or 1), which
      SDL reads itself, has priority over the setting.

  What goes wrong most often:
    * A CONTROLLER THAT RECONNECTS GETS A NEW GamepadId. Wireless controllers
      switch themselves off, so this is normal use. Register button monitoring
      again for the new adapter.
    * GamepadStickState.Magnitude CAN EXCEED 1 (up to the square root of 2 in a
      corner), because X and Y are clamped one by one. Clamp it before using it as
      a speed, or diagonals are faster.
    * A RESTING STICK DOES NOT READ ZERO. Use WithDeadzone() / IsEngaged() /
      Direction() instead of != 0.
    * A stick or trigger of a new controller that is at its end counts as centred
      until it has moved, on purpose: wireless controllers read full deflection
      until the player touches them for the first time.
    * Do not keep PressedButtons or a copy of ConnectedAdapters.
    * Engine.Dispose() does not dispose the manager. When the process goes on
      without the engine, call Dispose() on it after Engine.Dispose().
    * Check gamepad changes in both hosting modes. tools/padcheck in the
      repository does that with a real controller, and it has a window to try the
      focus rule with.

MOVING FROM CodeBrix.Platform.GameEngine.Sdl2: remove that package, replace
"using CodeBrix.Platform.GameEngine.Sdl2" and "...Sdl2.Gamepad" by "using
CodeBrix.GameEngine.Host.Input.Gamepad", and drop the SDL2 installation
from your Linux instructions. The type and member names are the same. The raw
SDL2 functions of its Native namespace have no counterpart here.

GAMEPADS: NAMES, LABELS, RUMBLE
--------------------------------------------------------------------------------
GamepadButtons (CodeBrix.GameEngine.Input.Gamepad) holds the button names for
every system. SdlGamepadButtons has the same strings. They mean POSITIONS; what
the player reads on the pad is a label:

    GamepadLabels.GetLabel(pad, GamepadButtons.A)
                              -- "A", "Cross" or, on a Nintendo pad, "B"
    KeyNames.GetName(0x20)    -- "Space bar"
    input.GetActionLabel("Jump")
                              -- for the device used last: key, pad or screen

    hint.Text = $"{input.GetActionLabel("Jump")}: jump";

Set input.CountStickAsUse = true when sticks are read with GetAxis, GetStick or
GetMove and the hints should change as soon as the player walks with the pad.

The usual controls are ready to use, and a game changes what it wants:

    var input = new InputActionMap(StandardActions.CreateProfile()
        .Bind("Run", InputBinding.Key(0xA0), InputBinding.Key(0xA1), // both Shift keys
              InputBinding.GamepadButton(GamepadButtons.RightShoulder)));
    Vector2 walk = input.GetMove();   // WASD, D-pad, left stick; Y is ahead
    Vector2 look = input.GetLook();   // arrows, right stick
    if (input.WasPressed(StandardActions.Confirm)) ...

Rumble, on the pad used last or on one by its id:

    if (options.Rumble && input.LastDevice == InputDeviceKind.Gamepad)
        Engine.Instance.Input.Rumble(low: 0.6f, high: 0.2f, seconds: 0.3);

The strengths are 0 to 1 (low = the heavy motor, high = the light one) and the
time is at most RumbleEffect.MaximumSeconds; values out of range are brought
into it. No time, or both strengths 0, stops it. The result is Accepted,
NotSupported, NoSuchPad or NotStarted, and a game can ignore it. A rumble stops
when the engine pauses or ends and when the game loses the keyboard focus
(unless AllowGamepadInputWithoutFocus is set); none starts while the engine is
paused. Offer the player an option to switch it off: that is the game's part.

An IGamepadAdapter of your own compiles without these members. Implement Style,
GetButtonLabel, HasRumble and Rumble when the device has them.

Without a gamepad, in tests and demos, use a simulated one. It can be used from
any thread:

    var pad = new SimulatedGamepad("one") { Style = GamepadStyle.PlayStation };
    var pads = new SimulatedGamepadManager(pad);
    Engine.Instance.Input.GamepadManager = pads;   // or () => pads.ConnectedAdapters
    pad.Press(GamepadButtons.A);                   // Release, ReleaseAll
    pad.LeftStick = new GamepadStickState(0f, 1f); // RightStick, LeftTrigger, ...
    pads.Disconnect(pad);                          // Connect
    pad.RumbleRequests                             // what the game asked for

A gamepad SDL does not know needs a mapping for SDL, not code in the game: then
its buttons have their names here too.

STICKS AND BUTTONS ON THE SCREEN
--------------------------------------------------------------------------------
VirtualControls (CodeBrix.GameEngine.Input.Touch) act like a gamepad for the
same InputActionMap. The game reads its actions as before.

    _controls = VirtualControls.CreateStandard();  // stick, A B X Y, Start
    _controls.Look = _controls.Look with { FontKey = "menu" };
    input.VirtualControls = _controls;

    // one of your own, for an action bound to GamepadButtons.RightShoulder
    _controls.Add(new VirtualButton(GamepadButtons.RightShoulder, "Run",
        ScreenCorner.BottomRight, new Vector2(0.45f, 0.1f)));

    // one that no gamepad has, for an action bound to InputBinding.VirtualButton("bomb")
    _controls.Add(new VirtualButton("bomb", "Bomb",
        ScreenCorner.BottomRight, new Vector2(0.45f, 0.3f)));

A button acts as the gamepad button it is made with. Its Name, by which a
VirtualButton binding finds it, is the same unless it is set.

Offsets and radii are shares of the shorter side of the screen, measured from
the corner. SmallestSide and LargestSide limit the sizes, Margin keeps the
edges free.

Showing them: over a 3D view they are an ISceneOverlay. Over the 2D surface:

    new VirtualControlsDrawing(renderSurfaceHost, view, _controls)
        { ZOrder = 1000 };

  LABELS NEED A FONT. Load one into FontManager and give its key as FontKey.
  Without it the buttons are drawn without text; system fonts are never used.

Visibility is Auto (shown while the player used the screen last), Always or
Never. In Auto the first touch only shows them. A game for phones sets
input.LastDevice = InputDeviceKind.Touch at its start, so that they are there
from the beginning. They do not react before they were drawn once or SetSize was
called.

Every finger has its own control, so stick and buttons work together. A button
stays pressed when the finger slides off it, unless ReleasesWhenLeft is set. All
of them are let go when the map is attached to the engine and the engine pauses,
or when the window loses the focus (GameWindowLifecycle.Attach).

The fingers come from the engine's touch adapter. It can listen to any element,
a 3D view too. To try the controls with a mouse:

    Engine.Instance.InitializeCodeBrixTouchAdapter(element, emulateMouse: true);

AUDIO
--------------------------------------------------------------------------------
Two paths, matching the two modes (both from CodeBrix.GameEngine.Audio,
device I/O via CodeBrix.Audio; every voice mixes into ONE shared native output
device, so overlapping sounds are cheap):

  RESOURCE PATH (typical for Mode A): AudioResourceManager.Instance loads
  clips (LoadFromFile / LoadFromStream / LoadFromPcm /
  LoadFromEngineAssetsFile); each AudioResource owns a voice: Play(fromStart),
  Pause(), Resume(), Stop(), Seek(), IsLooping, Volume, Pan, PlaybackSpeed,
  Duration, PlaybackCompleted. AudioResourceManager.Instance.Clone(key,
  newKey = null, volume = null, pan = null) gives an independent voice of the
  same clip (AudioResource itself has no Clone method; it returns null when
  the key is missing or newKey is taken).

    PLAYBACK SPEED. AudioResource.PlaybackSpeed is a playback-rate multiplier,
    1.0 by default and clamped to AudioResource.MinimumPlaybackSpeed (0.25) —
    AudioResource.MaximumPlaybackSpeed (4.0); NaN throws
    ArgumentOutOfRangeException. PITCH FOLLOWS SPEED: this is resampling, not
    time-stretching, so a slower speed also sounds lower. It applies to EVERY
    loaded resource, can be changed while the clip is playing, is carried over
    by AudioResourceManager.Clone, and is saved and restored with the engine
    state. ONE EXCEPTION:
    a TryPlaySfx trigger plays through the shared voice pool rather than the
    resource's own graph, so it keeps the recorded speed. Music tracks keep
    their own Speed, and SoundChannel keeps its own live Pitch.

    A FAILED LOAD LEAVES NOTHING BEHIND. When LoadFromFile / LoadFromStream /
    LoadFromPcm / asset-pack loading fails part way through, the reader, the
    stream under it, the temporary file the load wrote and any partially built
    resource are all released, no key is left registered, no voice is stranded
    on the shared output — and the ORIGINAL load exception still reaches the
    caller.

  SHORT-EFFECT PRELOAD (automatic): container-format sounds (.wav/.mp3/.ogg/
  .flac) no longer than AudioResourceManager.PreloadShortSoundEffectMaxSeconds
  (default 10 s; 0 disables) are decoded ONCE to raw float PCM in memory at
  load time (AudioResource.IsPreloaded == true; the CachedSound type). Plays,
  clones, SoundChannel clips, and SfxVoicePool voices over a preloaded
  resource share that single decoded buffer — no decode, file, or MP3 work
  ever happens on the real-time audio thread. Ogg Vorbis and FLAC decode
  through the same managed path as WAV and MP3, which matters because free
  asset packs ship .ogg almost exclusively. When the app pinned the device
  format (AudioSystem.Initialize) the decode also rate-converts up front.
  Longer material (music, ambience) keeps its streaming reader — leave it that
  way; preloading minutes of PCM would waste memory for a single voice.

  RAPID-FIRE SFX — SfxVoicePool: route sound-effect TRIGGERS (shots, pickups,
  impacts) through a fixed-size voice pool instead of playing the
  AudioResource itself per trigger:
      AudioResourceManager.Instance.TryPlaySfx("laser", volume, pan, priority);
  That one call plays the preloaded clip on the shared pool
  (AudioResourceManager.Instance.SfxPool, 32 pre-allocated voices) — no
  per-play player allocation (no GC stutter), and a POLYPHONY CAP: when every
  voice is busy, SfxVoicePool.CullPolicy decides —
      CullOldest         (default) steal the longest-playing voice
      CullLowestPriority steal the lowest-priority voice (oldest on a tie),
                         unless every playing voice outranks the new trigger;
                         map camera distance / gameplay importance onto the
                         priority argument (higher wins)
      RejectNew          drop the new trigger
  Culls/drops log at Debug. Games with special needs construct their own
  SfxVoicePool(size) instances (several pools, different sizes) and call
  TryPlay(CachedSound|AudioResource|key, volume, pan, priority). The pool
  refuses non-preloaded resources rather than decode on trigger. Pool voices
  participate in the global engine pause like all engine audio (pool-wide
  override: SfxVoicePool.SuspendOnEnginePause). A voice returns to the pool
  when its clip ends (~25 ms sweep lag) or on StopAll()/cull.

  PINNED-DEVICE PATH (typical for Mode B, opt-in):
      AudioSystem.Initialize(44100, 2);      // pins the device rate — REQUIRED
                                             // before SoundChannel/streams
    * SoundChannel — a fixed classic game-audio channel: SetClip(key) (swap
      constantly), Play(volume, pan, pitch), live Volume/Pan/Pitch, State.
      Odd-rate raw-PCM clips are rate-converted automatically; Pitch is a live
      multiplier (0.05-20). NOTE: Stopped-state detection lags ~25 ms (the
      shared output's sweep timer).
    * StreamingAudioSource — endless pull-model stream (synth music, emulated
      sound chips): FillAudioBuffer(Span<float>) callback or ISampleProvider,
      pulled on the AUDIO CALLBACK THREAD (fast, allocation-free, never
      block); Start/Stop + Volume.
    * AudioResourceManager.LoadFromPcm(key, data, rate, bits {8u,16s},
      channels) — headerless raw-PCM lumps, no container needed. (Raw-PCM
      resources are not preloaded — they are already uncompressed in memory.)

  PAUSE INTERACTION (both paths): the global engine pause suspends playing
  voices and resumes exactly that set; short fire-and-forget clips ring out
  (see THE GLOBAL PAUSE SYSTEM). Per-voice override: SuspendOnEnginePause.

  SHUTDOWN: Engine.Dispose() shuts the shared audio output down (stopping any
  remaining voices and releasing the native device). Mode-B games that never
  dispose the engine call AudioSystem.Shutdown() themselves on exit (the
  SoftRender sample shows the pattern). The shared output restarts
  automatically if something plays later in the process.

  FORMATS: .wav, .mp3, .ogg (Vorbis) and .flac are built in, all fully
  managed, so assets never need converting for a particular target. ANY OTHER
  format registered with CodeBrix.Audio works too, with no engine change:
  PlatformAudioFactory resolves an extension against its OWN table first and
  then CodeBrix.Audio's AudioFileReaderRegistry. That is how .opus works —
  Opus is BSD-3-Clause and this engine is MIT, so it ships as the separate
  CodeBrix.Audio.Opus.BsdLicenseForever package; the APPLICATION references it
  and calls CodeBrixAudioOpus.Register() once at start-up, BEFORE anything
  loads a .opus asset, and from then on .opus is first-class on every path a
  built-in format reaches (including CachedSound preload and the SFX pool).
  Miss the call and the load throws a NotSupportedException that names the
  package and the method. PlatformAudioFactory.Register(ext, factory,
  requiresFile) adds an engine-only reader, or overrides a built-in one.

  THE MIXER AND ITS BUSES — AudioMixer (static): MasterVolume, MusicVolume and
  SfxVolume, the three sliders a settings screen expects. A voice's audible
  gain is its own Volume x its bus x MasterVolume. Changing a bus reaches
  everything already playing on it — there is no walking of live voices, and
  nothing to re-apply after a slider moves. A change that is made while a sound
  plays - of its Volume or Pan, a slider, a mute - is reached within about ten
  milliseconds instead of in one step, so it does not click; a sound that starts
  or resumes has its volume at once. All three sliders default to 1.0, so a
  game that never touches AudioMixer sounds exactly as it did before buses
  existed. Bus defaults: AudioResource, SoundChannel and pool voices are Sfx;
  StreamingAudioSource is Music (it is the endless-material path); everything
  MusicManager plays is Music. Each exposes a Bus property (AudioBus) to
  override. MusicDuckMultiplier is read-only here and owned by MusicManager's
  ducking — duck through that, never by writing MusicVolume, so the player's
  own setting survives and can be restored.

  BUSES OF THE GAME'S OWN — AudioMixer.GetBus(name) gives a bus by name and
  makes it on first use. It is an AudioBus like the others, for everything that
  takes one:
      AudioBus voices = AudioMixer.GetBus("voices");
      AudioBus ambience = AudioMixer.GetBus("ambience");
      AudioMixer.SetBusVolume(voices, settings.Voices);       // its slider
      channel.Bus = voices;                                   // also StreamingAudioSource
      AudioResourceManager.Instance.Get("hello")!.Bus = voices;
      AudioResourceManager.Instance.TryPlaySfxOnBus("hm", voices, 0.8f);
      stage.TryPlayOnBus("hey", voices, place);
      PlacedSound wind = stage.Start("wind", place); wind.Bus = ambience;
      forestTrack.Bus = ambience;                             // a MusicTrack
  The rule is the same: volume of the sound x its bus x MasterVolume. No other
  slider and no ducking reaches such a bus; that goes for a MusicTrack on it too.
  - An AudioResource on an own bus plays there on EVERY way: by itself, through
    TryPlaySfx, TryPlay and Start of a SoundStage, as a clone and after a saved
    state is loaded. One on a built-in bus plays on the bus of the pool (Sfx at
    first) when the pool plays it. Music and stingers say their bus themselves: a
    FileMusicTrack takes its sound to Music until track.Bus is set.
  - Save settings by NAME (GetBusName; Buses lists them), never the number of an
    AudioBus: it is good for one run. Case counts. "music", "effects" and
    "master" name Music, Sfx and None, as in the web engine.
  - None has no volume of its own: SetBusVolume, FadeBus and SetBusMuted throw an
    ArgumentException for it; use MasterVolume, FadeMaster and MasterMuted.

  MUTE — SetBusMuted(bus, true), IsBusMuted(bus), MasterMuted. The volume is
  kept, can be changed meanwhile, and counts again afterwards. Sounds play on
  unheard.

  FADES OF A BUS — FadeBus(ambience, 0.2f, TimeSpan.FromSeconds(2)) and
  FadeMaster(volume, duration) move a volume evenly.
  - A new fade goes on from where the running one stands. Setting the volume ends
    a fade. Muting ends it at its goal, and on a muted bus a fade is done at once.
  - The goal is the SETTING from the first moment: MusicVolume, SfxVolume,
    MasterVolume and GetBusVolumeSetting(bus) give it, so a settings screen shows
    the right value. GetBusVolume(bus) is what is heard now: fade, mute and
    ducking count.
  - Bus fades go on during the pause of the engine; fades and ducks of
    MusicManager wait. To fade one piece of music use MusicManager, to lower the
    music under a voice use PushDuck. A fade of a bus changes the player's slider.

A COMPUTER WITHOUT A SOUND DEVICE needs no code in the game. The engine writes
one line to the log and goes on in silence: loading and playing never throw for
this reason, IsPlaying is true while a sound would be heard, music keeps its
Position, and sounds come to their end as usual. So a game may wait for the end
of a sound. A device that is connected later is used when the game is started
again, or after AudioSystem.Shutdown().


SOUND WITH A PLACE (both modes)
--------------------------------------------------------------------------------
SoundStage (CodeBrix.GameEngine.Audio) plays sounds at a place in the world.
They become quieter with the distance from the listener and are heard from the
side they are on. The units are those of the game.

    _stage = new SoundStage { Falloff = SoundFalloff.Linear(near: 2, far: 40) };
    _stage.Attach(Engine.Instance);      // or call _stage.Update() every step

    AudioResourceManager.Instance.LoadFromGameFile("fire", "sounds/fire.ogg");
    PlacedSound fire = _stage.Start("fire", new Vector3(0, 0, -5), 0.8f);

    // every step
    _stage.Listener.Position = player.Position;
    _stage.Listener.Forward = camera.Forward;
    fire.Place = torch.Position;         // follows smoothly, without clicks

    _stage.TryPlay("step", friend.Position, 0.6f);   // short, stays in place

A flat game passes Vector2: X is to the right and Y down the screen. The
listener faces up the screen until Listener.Face is called.

    SoundFalloff.Linear(near, far, rolloff, smallestVolume)
                              -- full up to near, smallestVolume from far on
    SoundFalloff.Inverse(rolloff, near, far, smallestVolume)
                              -- as in nature: 1 / (1 + rolloff * distance)
    SoundFalloff.Everywhere   -- the distance does not matter
    smallestVolume keeps a voice audible that the player has to find.

TryPlay uses the voices of SfxVoicePool and returns false when the sound is too
far away to be heard. Start returns a PlacedSound that loops until Stop().
MaximumVoices limits how many of them are heard at once: first by Priority, then
by loudness. The others wait and come back by themselves. A sound nearer than
PanSoftDistance moves to the middle. The buses of AudioMixer and the pause of
the engine work as for every other sound. Dispose the stage with the scene.
A sound that cannot be played is written to the log and has IsPlaying false;
Start and Update do not throw.

3D SOUND (opt-in). With one switch the same stage plays its sounds as ears hear
them: in front, behind and above too, and not only left and right.

    _stage.Use3DSound = true;

Nothing else changes: the same Start, TryPlay, Listener and Falloff, the same
volumes, limits, sliders and pause. It is off at first.

OFFER IT TO THE PLAYER. 3D sound is meant for HEADPHONES; on loudspeakers the
simple way is usually better. So give the player a choice, as for "Rumble", and
keep it with the other settings of the game. The switch can be used at any time,
also while sounds play and in the pause of the engine:

    // in the settings or on the pause screen: "Use 3D sound: on / off"
    _settings.Use3DSound = !_settings.Use3DSound;
    _stage.Use3DSound = _settings.Use3DSound;    // heard at once, without a click
    SaveSettings();                              // the game's own, with Engine.Storage

Started sounds go over from the same point. Short sounds that play already end as
they began.

WHAT IS DIFFERENT WITH IT ON
  - Set Listener.Forward (and Up, if the head tilts) as well as Position: front
    and back are heard now. In a flat game up on the screen is ahead, until
    Listener.Face is called.
  - A short sound keeps its loudness, but also its place when the listener turns
    (if the stage is updated or attached).
  - Every sound is one point. A sound with two sides loses its width, so keep
    music and wide background sounds out of it.
  - PanSoftDistance is not used: a sound nearer than a metre moves to the front.
  - PanWidth counts only when it is 0: such a stage plays in the middle, with both
    sides of its sounds and without 3D and echo. Use one for the sounds that
    belong to no place.
  - The loudness comes from Falloff as before. A sound straight behind is a little
    quieter and one at the side a little louder, as for real ears.

THE SETTINGS, SoundStage.Spatial. None of them is needed, and all can be changed
while sounds play:

    Location             -- the place around the listener, for its echo, such as
                            AcousticLocations.Forest or Cathedral; null is none.
                            Set it while a level loads: it is built at once.
    Echo                 -- how strong that echo is: 1 as the place has it
    Output               -- Headphones; Speakers for two loudspeakers;
                            AmbisonicHeadphones for a great many sounds at once
    MaximumShortSounds   -- of TryPlay; further ones play the simple way
    MetresPerUnit        -- for Doppler, Air and very near sounds: a flat game
                            that measures in pixels sets it, for example 0.03
    Air, Perspective, HeadModel
                         -- objects of CodeBrix.Audio, see its guide

    using CodeBrix.Audio.Engine.Acoustics;       // AcousticLocations
    _stage.Spatial.Location = AcousticLocations.Forest;
    _stage.Spatial.Echo = 0.6f;

ON A PlacedSound:

    sound.Occlusion = wallBetween ? 1f : 0f;     // the game finds it out
    sound.Transmission = new ThreeBandGains(0.3f, 0.08f, 0.02f);   // low, mid, high
    car.Doppler = true;                          // higher when it comes nearer

Occlusion works without 3D too, but then only makes the sound quieter. Doppler
works only in 3D. Do not use it for something that jumps from place to place.

COST. The echo of a Location costs the most, and it costs for each sound. Without
one, 3D is cheap. AmbisonicHeadphones has a high price for the first sound and a
low one for each further sound, so it pays only with very many.

The pause of the engine stops the echo too, as soon as the short sounds that ring
out are over. Without the pause an echo rings out after its sound has ended.

MUSIC (MusicManager)
--------------------------------------------------------------------------------
MusicManager.Instance is to music what SfxVoicePool is to sound effects: the
place the policy lives, so a game does not reimplement fade timing and
"which track is current" bookkeeping. Everything it plays is on AudioBus.Music.

  WHAT DRIVES THE FADES: ONE background thread (a 20 ms fade ticker). A
  thread rather than engine Timers because fades must behave identically in
  both hosting modes and MODE B NEVER RUNS THE ENGINE CYCLE. It is not started
  until the first fade, parks on a wait handle when idle rather than spinning,
  and allocates nothing per tick. It FREEZES with the global engine pause, so a
  two-second crossfade spanning a ten-minute pause is still two seconds.

  TRACKS — a track is a HANDLE, not a transport. Read its state and set its
  Volume; play/stop/crossfade/seek through the manager, which owns the fades.
  Four kinds:
    * FileMusicTrack   — wraps an AudioResource, so it STREAMS from the loaded
                         data. The right choice for long linear music.
    * MidiMusicTrack   — a MIDI sequence rendered live through a SoundFont
                         (.sf2), an SFZ instrument (.sfz) or a Decent Sampler
                         instrument (.dspreset, .dslibrary, .dsbundle, or a
                         FOLDER holding a preset). Kilobytes on disk instead of
                         megabytes, and the arrangement can change while it
                         plays. SHARE THE INSTRUMENT via SoundFontCache,
                         SfzInstrumentCache or DecentSamplerInstrumentCache.
                         The (key, instrumentPath, midiFilePath) overload
                         resolves a Decent Sampler path through the
                         process-wide MidiMusicPlayer.SharedDecentSamplerCache,
                         so two tracks naming one library decode it once AND
                         SHARE ITS KNOBS; a SoundFont or SFZ named there is
                         loaded fresh each time. Pass the instrument in instead
                         for a part that must move its own knobs.
                         track.Problems lists what the instrument and the MIDI
                         file objected to, logged once at load and empty for a
                         clean pair; the PATH form reports the FILE's only,
                         because the player keeps the instrument it built and
                         does not hand it back — pass the instrument in when
                         both lists matter. A file that breaks a rule still
                         LOADS: the MIDI reader is lenient by default, so what
                         it had to work around (a note left sounding when its
                         track ended, say) is reported there rather than
                         thrown, and what it can simply ignore (a key signature
                         outside the range the specification allows, which
                         machine-generated files do write) is not reported at
                         all. MPE settings live on track.Player.
                         AN INSTRUMENT FROM AN ASSET PACK MUST REACH THE DISK,
                         EXCEPT .sf2: a .sf2 is one file and loads from a
                         Stream, a .sfz and a .dspreset REFERENCE sample files
                         beside them, and a .dslibrary or .dsbundle is one file
                         but is read IN PLACE BY PATH. Extract all but the .sf2
                         from an AssetsFile before loading.
    * MusicStemSet     — several recordings of one piece playing in lock, with
                         the game fading layers in and out. See ADAPTIVE STEMS.
    * StreamingMusicTrack — endless music PULLED from an
                         IStreamingMusicProvider (generated music, a procedural
                         score). See STREAMING MUSIC PROVIDERS.

  TRANSPORT: Play(track, fadeIn), CrossfadeTo(track, duration), Stop(fadeOut),
  Pause(), Resume(), Seek(), NowPlaying, IsPlaying, ActiveFadeCount.
  A CROSSFADE USES ONE FADE FOR BOTH SIDES — two independent fades could drift
  a tick apart and leave a hole or a bump in the middle; complementary values
  from a single progress cannot. CrossfadeCurve is EqualPower by default
  (a linear crossfade sits at 0.5/0.5 halfway, ~6 dB down, and audibly dips);
  choose Linear (MusicFadeCurve) for CORRELATED material (a stem swap, a loop
  splice), where it is the correct law.

  DUCKING: PushDuck(depth, attack, release) returns a handle; dispose it to
  release. Overlapping ducks are reference-counted and the DEEPEST wins, so two
  dialogue lines that overlap do not fight and the music returns only when the
  last one ends. Duck(depth, attack, hold, release) is the fire-and-forget
  form, and its hold runs on the same ticker, so a duck cannot outlive its cue
  just because the game was paused. Ducking is a SEPARATE multiplier from
  MusicVolume, so the player's slider survives. ClearDucks() is the escape
  hatch for a leaked handle — without it, a lost handle quietens the music for
  the rest of the process with nothing to point at. A scene change is a
  reasonable place to call it.

  STINGERS: PlayStinger(key, volume, duckMusic) plays a one-shot musical hit on
  its OWN voice on the music bus. Deliberately NOT through SfxVoicePool: the
  pool has a polyphony cap, and a level-complete fanfare culled by a busy
  combat scene is exactly the wrong outcome.
  Because PlayStinger rides the MUSIC bus, the player's music slider turns it
  down with the music, and a duck (its own included) attenuates it too. For a
  cue that must be heard whatever the music slider says - a boss warning, a
  game-over sting - pick the bus:
      MusicManager.Instance.PlayStingerOnBus("sfx.warning", AudioBus.Sfx,
          volume: 1f, duckMusic: true, duckDepth: 0.3f);   // duck ends with it
  or hold the duck until YOU release it (the music stays down on the game-over
  screen until the player leaves it):
      _gameOverDuck = MusicManager.Instance.PlayStingerWithHeldDuck(
          "sfx.game-over", duckDepth: 0.2f,
          attack: TimeSpan.FromSeconds(2), release: TimeSpan.FromSeconds(1.5));
      ...
      _gameOverDuck.Dispose();                     // on leaving the screen
  PlayStingerWithHeldDuck plays on AudioBus.Sfx by default and returns a
  PushDuck handle (reference-counted with every other duck, deepest wins). The
  duck is held even when the key is not loaded (a warning is logged), because
  the moment still wants the music quiet. PlayStinger itself is unchanged.

  TESTING A MUSIC POLICY: IMusicManager is the duck/stinger/volume surface of
  MusicManager (MusicVolume - the player's slider, AudioMixer.MusicVolume -
  DuckMultiplier, PushDuck, Duck, ClearDucks, PlayStinger, PlayStingerOnBus,
  PlayStingerWithHeldDuck). MusicManager implements it; write the game's music
  code against IMusicManager, hand it MusicManager.Instance in the game and a
  recording fake in tests - no audio device, no adapter class of your own.
  Transport (Play, CrossfadeTo, playlists) is deliberately not on it. For
  generated music the GeneratedMusic add-in adds the matching session seams
  (IGeneratedMusicSession, IGeneratedMusicStarter) - see its AGENT-README.

  PLAYLISTS: MusicPlaylist with MusicRepeatMode None/One/All, seeded shuffle,
  Add/Remove/Clear/Reset/MoveNext/MovePrevious. MusicManager.Play(playlist,
  crossfade) advances on each track's Ended; Next(crossfade) skips. Shuffle
  avoids replaying the track that just finished when it reshuffles at the wrap.

  THREADING: every method is safe to call from any thread. Track Ended events
  and playlist advances arrive on a BACKGROUND OR AUDIO THREAD — marshal to the
  engine thread with Engine.Instance.EngineDispatcher.Post before touching game
  state.

  SHUTDOWN: Engine.Dispose() tears the music system down with the rest of the
  audio. A Mode-B game that never disposes the engine calls
  MusicManager.Instance.Dispose() alongside AudioSystem.Shutdown().

  NOT PERSISTED: music is deliberately absent from EngineState. A saved "now
  playing at 1:23.4" is a promise the engine cannot keep across a soundfont
  reload, and audio playback position does not round-trip anyway. A game that
  wants it saves the track key itself. This is a decision, not an oversight.

  ADAPTIVE STEMS — THREE ROUTES, PICK DELIBERATELY:

    (a) MIDI, via per-channel volume. The cheap one, and the default answer for
        synthesized music:
            track.SetLayerVolume(channel, 0f);          // 0-15
            track.FadeLayerTo(channel, 1f, TimeSpan.FromSeconds(2));
        No second copy of anything, no shared-format requirement, and the
        layers CANNOT drift because there is only one sequence. Also
        SetLayerPan and Speed (a tempo multiplier that does not change pitch —
        slow-motion music, which a mixed-down file cannot do).
        CAVEAT: it is sent as MIDI control change 7, so a track that automates
        its own volume will overwrite the game's value the next time it does.
        Reserve the channels the game means to drive and leave their CC7 alone
        in the arrangement.

    (b) Audio files, via MusicStemSet. For recorded stems:
            var stems = new MusicStemSet("battle", "explore.ogg", "combat.ogg");
            MusicManager.Instance.Play(stems);
            stems["combat"].FadeTo(1.0f, TimeSpan.FromSeconds(2));
        A MusicStemSet IS a MusicTrack, so the manager plays, crossfades, ducks
        and stops it like any other music. Layers are summed into ONE voice, not
        N — independent voices start at slightly different times and drift, and
        layers that drift phase against each other. One voice, one clock, exact
        lock by construction.
        REQUIREMENTS AND COSTS:
          - Every stem must share a SAMPLE RATE and CHANNEL COUNT. A mismatch
            throws, naming the stem and both formats; it is not mixed anyway,
            because that would play a layer at the wrong speed. Calling
            AudioSystem.Initialize(...) makes this a non-issue — stems then
            rate-convert to the pinned device rate as they decode.
          - Stems SHOULD share a length. If they do not, the set loops as one at
            the LONGEST, a shorter stem is silent until then, and the mismatch
            is logged once.
          - Stems are DECODED TO MEMORY (~10 MB per stereo minute at 44.1 kHz,
            per layer). That buys exact lock and an audio thread that never
            decodes. Layered music is normally a short loop, which is what this
            suits; a long linear piece is a FileMusicTrack, which streams.
          - Only the FIRST stem starts audible; the rest start at 0 and are
            brought in deliberately.
        Gain changes RAMP across an audio block rather than stepping, because a
        step change in gain is a click. Summing is NOT limited: N stems at full
        sum to N, and stems are expected to be mixed so the combinations the
        game actually uses do not clip.

    (c) A Suno stems download, via MusicStemSet.FromSunoStems. Such a download
        is a set of files named "<Title> (<Stem>).wav" with the song's MIDI
        beside them, as a zip or as a folder — both load:
            var stems = MusicStemSet.FromSunoStems("battle", zipOrFolder,
                                                   "Drums", "Bass", "Guitar");
            MusicManager.Instance.Play(stems);
        Name the layers the game will actually cross-fade; pass none for every
        stem that carries audio. A name the export does not have throws,
        LISTING THE ONES IT DOES. From there it is an ordinary MusicStemSet,
        except that its Timeline is already filled in from the MIDI that ships
        beside the recordings — so bar-locked layer changes and bar-quantised
        transitions work with nothing else set up, and they follow the tempo
        exactly (a generated arrangement writes one tempo event per beat).
        MusicStemSet.Problems carries whatever the export could not account for
        — an unrecognised stem name, a stem of the wrong length, MIDI that
        would not read. It is logged once and never thrown.
        COST: every stem is decoded to memory, about 23 MB per stereo minute at
        48 kHz — so a four-minute song is about 92 MB PER STEM, and taking all
        ten of a full export is most of a gigabyte. Three or four named layers
        is the difference between a feature and a memory problem. Call
        AudioSystem.Initialize first so the decode converts to the device rate
        once (a download is 48 kHz whatever the game is running at).
        A ZIP IS UNPACKED ON DEMAND into a cache folder keyed by the download,
        so it is unpacked once and reused; SunoLoadOptions.CacheFolder chooses
        where, and a game that ships a download should point it at its own
        writable folder. A folder is read where it lies.
        THE FULL MIX IS NOT A STEM. When the download includes one it is a long
        linear piece: load it with AudioResourceManager and play it as a
        FileMusicTrack, which streams.
        ALIGNMENT MEASUREMENT IS FORCED OFF here. It lines a recording up with
        its MIDI, which is a MIDI concern, and it costs a decode of every stem;
        the recordings are already locked to each other.
        GETTING THE DOWNLOAD RIGHT: choose "Extract Stems and MIDI", Auto split,
        Full Song, and tick WAV and MIDI; set Tempo to "Follow tempo changes",
        which keeps the map that a fixed tempo would flatten. TAKE THE WAVs —
        they line up exactly with each other, where an MP3 carries an encoder
        delay. An export with only MP3s loads and plays; it is simply worse.

  QUANTISED TRANSITIONS (bar / beat) — the difference between music that
  changes when the game says so and music that changes when the MUSIC says so:
      MusicManager.Instance.CrossfadeTo(combat, TimeSpan.FromSeconds(2),
                                        MusicTransitionQuantize.Bar);
  Play, CrossfadeTo and Stop all take a MusicTransitionQuantize
  (Immediate / Beat / Bar). The wait rides on the fade ticker, so it freezes
  with the global pause: a transition queued for the next bar cannot fire while
  the game is paused. HasPendingTransition reports one in flight;
  CancelPendingTransition() drops it (the enemy died before the bar arrived),
  and starting any transition outright cancels a queued one so a stale change
  cannot land after the game changed its mind.

  WHERE THE GRID COMES FROM — MusicTrack.Timeline (a MusicTimeline):
    * MIDI loaded FROM A PATH fills it in completely. The MidiMusicTrack
      (key, instrumentPath, midiFilePath) overload parses the file a SECOND
      time as CodeBrix.Audio.Midi.MidiFile to read the tempo MAP, the time
      signature and the markers. That second parse is necessary, not lazy:
      MidiSequence — the thing that PLAYS — bakes the tempo map into absolute
      times and keeps no meta events, so the markers and the meter genuinely
      are not in it any more. A MIDI file is kilobytes and this happens once at
      load.
    * MIDI loaded from a MidiSequence fills it in from the sequence's OWN tempo
      map (MusicTimeline.FromMidiSequence), so the grid is exact there too —
      but FOUR BEATS TO THE BAR IS ASSUMED and there are no markers, because a
      sequence keeps its tempo map and not its meta events' timing. Set
      Timeline yourself for another meter, or read the FILE for markers.
    * A SUNO STEMS DOWNLOAD fills it in from the MIDI in the export
      (MusicStemSet.FromSunoStems, above): four beats to the bar, no markers.
    * DECODED AUDIO: the game supplies it —
          track.Timeline = new MusicTimeline(beatsPerMinute: 128, beatsPerBar: 4);
      There is NO inference from a decoded stream on offer. Beat detection is a
      guess, and a guess here produces transitions that are subtly and
      unfixably late. The composer knows the tempo.
    * No timeline + a Beat/Bar request = it happens immediately and says so in
      the log. It is never silently dropped.
  A beat is the tempo's own unit (a quarter note, for MIDI), so BeatsPerBar is
  fractional where the time signature's beat unit differs: 6/8 read from a MIDI
  file is 3 quarter-note beats to the bar, not 6.
  THE GRID FOLLOWS THE TEMPO. A timeline given a tempo in its constructor is a
  CONSTANT grid. A timeline built from MIDI carries the source's whole tempo map
  (MusicTimeline.TempoMap, a CodeBrix.Audio.Synth.MidiTempoMap) and quantises
  THROUGH it, so a beat or bar boundary is exactly where the file puts it
  however often the tempo moves. That matters because a machine-generated arrangement
  routinely carries ONE TEMPO EVENT PER BEAT, and quantising such a file against
  its first tempo alone would be off the beat within a few bars.
  HasTempoChanges says whether the source's tempo varies at all; SecondsPerBeat
  and SecondsPerBar describe the tempo the piece STARTS at, so ask
  TimeToNextBoundary rather than doing that arithmetic. Markers come through the
  same map, so a jump point and the bar line it sits on agree. A game can build
  the same thing itself: new MusicTimeline(tempoMap, beatsPerBar).

  JUMP POINTS: a MIDI file's markers (and cue points) become
  MusicTimeline.Markers (MusicMarker(string Name, TimeSpan Time)), and
  MusicManager.JumpToMarker("chorus") seeks the current track to one
  (case-insensitive; returns false rather than seeking somewhere arbitrary if
  there is no such marker).

  STREAMING MUSIC PROVIDERS — endless music the engine pulls as it plays.
  An IStreamingMusicProvider is a source that produces music AS IT GOES
  (generated music, a procedural score) rather than from a finished file. A
  library that supplies one registers it, and the game plays it with ONE call:

      Engine.Instance.Managers.StreamingMusic.Register(provider); // usually done
                                                   // for you by the supplying
                                                   // library's start-up method
      AudioSystem.Initialize(48000, 2);            // pin the format (see below)
      MusicManager.Instance.PlayStreaming(TimeSpan.FromSeconds(2));

  PlayStreaming(fadeIn) is Play(new StreamingMusicTrack(provider), fadeIn), so
  the result is an ordinary music track: fades, CrossfadeTo, Stop(fadeOut),
  Pause/Resume, PushDuck/Duck, PlayStinger over it, the music slider and the
  global engine pause all work unchanged. It is IDEMPOTENT while streaming —
  calling it again while that provider is playing returns the same track and
  does not restart the stream, so it is safe on every screen change. It throws
  InvalidOperationException when no provider is registered.

  THE CONTRACT (what a provider must do — read this before writing one):
    Name, Description           short name for logs; one opaque line saying
                                what is playing (the engine only logs it).
    State, Fault, StateChanged  StreamingMusicState Stopped / Starting /
                                Playing / Starved / Faulted. StateChanged may
                                be raised on any thread, including the audio
                                fill thread from inside Render.
    Start(sampleRate, channels) MUST RETURN PROMPTLY. Slow work (a model load)
                                continues in the background while the state is
                                Starting. Render at exactly sampleRate.
    Stop()                      prompt, and safe when already stopped. A later
                                Start begins a fresh timeline.
    Render(left, right) -> n    called on the AUDIO FILL THREAD: fast, no
                                allocations, never blocking. Fill up to
                                left.Length frames of two planes and return how
                                many were written.
  The engine's side: Render is never called concurrently, never before Start
  returns and never after Stop returns; a stream is always stopped before it is
  started again; the engine NEVER disposes a provider.

  GAP TOLERANCE IS THE CONTRACT. Starting and Starved are ORDINARY states.
  Returning fewer frames than asked (0 included) is always allowed: the engine
  fills the rest with silence and keeps pulling. The track never stops because
  the music went quiet, and never throws on the fill thread. A provider that
  fails sets State = Faulted and Fault, and never throws into the engine (an
  exception escaping Render is caught and treated as a fault, but that is a
  safety net). Each state change is logged once at Information; Starved/Playing
  flapping is limited to one line every few seconds, with a count of what was
  skipped.

  THE SAMPLE-RATE RULE: the provider is started at the output's REAL format —
  AudioSystem.DeviceSampleRate / DeviceChannels when the game called
  AudioSystem.Initialize, else the rate the shared output is running at or was
  configured for, and only when nothing has claimed the output yet
  StreamingMusicTrack.UnclaimedOutputSampleRate (48 kHz), which the output
  then ADOPTS (the log says so). Call AudioSystem.Initialize at start-up to
  choose the rate. Render always produces TWO planes; for a mono output the
  engine down-mixes them.

  THE TRACK: StreamingMusicTrack(provider) or (key, provider); Provider; State
  (Stopped while not playing, else the provider's); Fault; SampleRate /
  Channels it last started at; SuspendOnEnginePause (null = suspend, like all
  music). Position = time pulled since the last start, SILENCE INCLUDED — the
  stream's own clock; it holds still while paused. Duration = TimeSpan.Zero
  (the MusicTrack "not known" convention, read as endless). IsLooping is always
  true (setting it does nothing); Seek does nothing; Timeline is null, so a
  Beat/Bar-quantised transition away from it runs immediately (and says so).

  ENDED is raised (at most once per start) when the PROVIDER ends the stream
  by itself — it reports Stopped or Faulted, or someone other than the track
  calls its Stop(), as Register does to a provider it replaces. Stopping the
  track through MusicManager does NOT raise it, as for every track (a playlist
  would otherwise advance on its own stop). After the provider ends, the track
  plays silence until the game stops or restarts it.

  THE REGISTRY — Engine.Instance.Managers.StreamingMusic (also
  StreamingMusicRegistry.Instance): Provider, HasProvider, Register(provider),
  Unregister() -> the removed provider, CreateTrack(). ONE provider at a time:
  registering a different one STOPS the old one (a track playing it raises
  Ended) and replaces it; registering the same one again does nothing.
  Unregister stops and removes. NOTHING here disposes a provider — whoever
  created it owns it. Engine.Dispose() unregisters (stops) the active provider.

  PITFALLS:
    * ONE STREAM PER PROVIDER. Starting a second track over the SAME provider
      takes the stream over: the provider is stopped and started afresh and the
      first track goes silent. So CrossfadeTo between two tracks over one
      provider RESTARTS it — to change what a provider plays, use the
      provider's own controls. Crossfading between a streaming track and a file
      or MIDI track works as usual.
    * Do not guess the rate inside a provider; use the one Start hands you. A
      provider rendering 44.1 kHz into a 48 kHz output plays sharp and fast.
    * Ended arrives on a background or audio thread — marshal with
      Engine.Instance.EngineDispatcher.Post before touching game state.
    * A stopped track holds no audio resources, so keeping or dropping the
      reference PlayStreaming returns are both fine; disposing it is tidy but
      optional. Dispose the PROVIDER yourself when the game is done with it,
      after unregistering it.

  THE FIRST PROVIDER is the separate
  CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever package:
  CodeBrix.Audio.MusicGeneration's generated music, registered and started with
  one call — engine.UseGeneratedMusic(options) — and
  src/CodeBrix.Platform.GameEngine.GeneratedMusic/AGENT-README.txt documents its
  options, follow-ups and degraded paths. Read it as the worked example of this
  contract before writing a provider of your own.

SCENES, LAYERS, AND TILES (Mode A)
--------------------------------------------------------------------------------
The scene graph is Scene -> SceneLayer (a 2D tile grid) -> SceneLayerTile:

    var scene = new Scene();
    var layer = scene.AddLayer(columnCount: 8, rowCount: 8,
                               width: 64, height: 64,          // tile size px
                               zOrder: 0, parallax: 1f,
                               coordinateSystem: CoordinateSystemTypes.Orthogonal);
    layer[0, 0].CurrentFrame = tilesheet[4, 4];   // place a graphic on a cell

    SceneLayer AddLayer(int columnCount, int rowCount, int width = 32,
                        int height = 32, int zOrder = 0, float parallax = 1f,
                        CoordinateSystemTypes coordinateSystem = Orthogonal)
    SceneLayer AddLayer(SceneLayer sceneLayer);   void RemoveAllLayers()

PIXEL LAYERS — a layer with NO tile grid, for a game that has no tile map:

    var world = scene.AddPixelLayer(1280, 720);   // world-pixel size
    SceneLayer AddPixelLayer(int widthPx, int heightPx, int zOrder = 0,
                             float parallax = 1f)
    bool SceneLayer.IsPixelLayer

  * It carries scene-layer direct drawings (a game's own DirectDrawingBase
    subclasses, ParticleSurface, HealthBar, DirectRectangle, ...), sprites and
    colliders like any layer, with the same ZOrder, Parallax, Visible, camera
    and effects behavior, but draws no tiles. GetLayerBoundsPx() is its size.
  * Internally it is one grid cell the size of the layer, so grid APIs keep
    working and TileWidth/TileHeight report the size. Direct drawings take
    world pixels already. A sprite's position is in grid units and it aligns
    inside its cell (bottom-centre by default) - on a pixel layer the cell is
    the whole layer, so give a sprite HorizAlign Left + VertAlign Top and
    position it with layer.WorldPxToGrid(worldPx) to place it by pixel.
  * Survives save/load as a pixel layer. Replaces the "empty tile map as a
    carrier" workaround (a grid of blank cells just to host drawings).

  * Layers: ZOrder (lower renders behind), Parallax (1 = moves with camera,
    <1 background, >1 foreground), Visible, WrapHorizontally/WrapVertically
    (make the layer periodic — see LAYER WRAPPING),
    OriginPx (world origin of tile (0,0)), ShowGridLines/ShowCollisionBoxes
    (debug overlays). Prefer SetTileSize(w,h) over setting TileWidth and
    TileHeight separately (one refresh instead of two). Nearly every change of
    a layer property forces a full scene refresh — batch changes. Setting the
    value a layer, tile or sprite has already does nothing and raises no event.
  * THE ORDER IN WHICH THINGS ARE DRAWN. Within a layer the lower ZOrder is drawn
    first, whatever the thing is: a tile has 0, a new sprite 1 (its minimum), a
    direct drawing 0 until you set it. With the SAME ZOrder: tiles and sprites
    first (by the bottom edge on the layer, then from left to right), then the
    direct drawings. What is still equal is drawn in the order of creation, the
    newer one on top. So create overlapping drawings from back to front, or give
    them a ZOrder; the parts of a DirectComposite follow the same rule (Add does
    not change it, SetZOrder gives all parts one ZOrder). Drawings in View mode
    lie on all layers, ordered by ZOrder and then by creation, and views with the
    same ZOrder keep the order in which they were added. Neither Id nor Nickname
    plays a part, and a saved state loads its sprites in the order of creation.
  * Coordinate systems per layer (CoordinateSystemTypes): Orthogonal (0),
    IsometricRhombic (1), IsometricAxial (2), HexAxialFlatTop (3),
    HexAxialPointedTop (4), ObliqueRight (5), ObliqueLeft (6). The two oblique
    systems are sheared square lattices — columns stay horizontal while rows
    advance down and to the RIGHT (ObliqueRight) or down and to the LEFT
    (ObliqueLeft), giving a parallelogram tile footprint rather than an
    isometric diamond; tile art fits that footprint with transparent
    bounding-box corners. The CoordinateTest sample exercises the first five.
    Conversions: layer.GridToWorldPx / WorldPxToGrid / GetAdjacentTile(tile,
    CardinalDirections); tile indexers stay bounds-checked and return null out
    of bounds — they NEVER wrap. On a periodic layer use ResolveWrappedTile, or
    WrapGrid before indexing (see LAYER WRAPPING). Adjacency does follow the
    enabled wrapping axes. On hexagon layers GetAdjacentTile answers the six
    directions that share an edge: N, S, NE, SE, NW, SW for HexAxialFlatTop and
    E, W, NE, SE, NW, SW for HexAxialPointedTop; the other two give null.
    NAMING NOTE: the member formerly called `Oblique` is now `ObliqueRight`.
    Its numeric value is still 5 and the enum serializes as an int, so saved
    layers are unaffected — only source has to be retargeted.
    ISOMETRICAXIAL PACKING FIXED. IsometricAxial now uses a true affine basis
    (px = gx*W + gy*W/2, py = gy*H/2), so its rows pack edge to edge as real
    diamonds. It previously stepped anchors by the full tile size, laying the
    layer out like an orthogonal grid — so TILE ANCHORS MOVE, and hand-placed
    content on an IsometricAxial layer shifts. Re-check any such layer.
    HEX layers map FRACTIONAL grid positions to interpolated pixel anchors
    (including a half stagger) instead of snapping to the nearest cell, so a
    sprite tweening across a hex layer moves smoothly. Integer positions are
    unchanged.
  * Scene.CollisionProfiles is the scene's CollisionProfileRegistry and
    SceneLayer.DefaultTileCollisionProfile ("World") the profile applied to a
    layer's fixed tiles — see MOVEMENT, EASING, AND COLLISIONS.
  * SceneLayerTile: cells are created with the layer; assigning CurrentFrame
    places a tilesheet frame. Set EnableAnimator = true only on tiles that
    animate (it allocates an Animator per tile).
  * Scenes self-register globally (Scene.GetSceneByID / GetAllScenes) and
    must be Dispose()d (or Scene.ClearAllScenes()) or they linger there.
  * Scene.FullRefreshNeeded flags a full redraw; structural changes set it
    automatically. The engine takes the flag when it begins a frame, so setting
    it during a frame, from any thread, redraws the next one. Change the scene
    first and set the flag afterwards.
  * Scene, SceneLayer and every Tile carry a TypedValueBag (ValueBag) for the
    game's own per-object data (see VALUE BAGS; not serialized).

LAYER WRAPPING (Mode A)
--------------------------------------------------------------------------------
Two flags make a layer PERIODIC — an endlessly repeating world with no seam:

    // 'world' here is a 100-column, 80-row layer
    world.WrapHorizontally = true;    // the COLUMN axis repeats
    world.WrapVertically   = true;    // the ROW axis repeats

    SceneLayerTile? t = world.ResolveWrappedTile(-1, 80);      // canonical [99, 0]
    PointF canonical  = world.WrapGrid(new PointF(101, -1));   // (1, 79)

Nothing is cloned. The grid owns ONE canonical tile per cell, and the engine
draws, picks and collides with TRANSLATED IMAGES of that content. Both flags
default to false; they keep their serialized names, so a scene saved with a
flag already true becomes periodic when it is loaded.

  * "Horizontal" means the COLUMN axis and "vertical" means the ROW axis. On a
    projected grid those axes need not be horizontal or vertical on screen: an
    isometric or oblique layer repeats along DIAGONAL period vectors.
  * PERIOD RULES. One world-space period vector per grid axis, derived through
    the layer's coordinate strategy from its own dimensions. A whole period must
    produce the same world displacement everywhere on the layer, including
    negative positions and both stagger parities. HEX PARITY: a flat-top hex
    layer needs an EVEN column count to wrap columns, a pointed-top hex layer an
    EVEN row count to wrap rows. Pixel-rounded projections (odd tile dimensions
    against an odd isometric period, for instance) need a consistent integral
    period. The period vectors must also be nonzero and independent.
    Validation happens on the first OPERATIONAL use, not in the property setter
    or at load, so ordinary construction and JSON property order stay free; a
    bad configuration throws InvalidOperationException at use.
  * ResolveWrappedTile(column, row) vs the indexer: layer[col, row] is
    bounds-checked and never wraps; ResolveWrappedTile floor-mods the ENABLED
    axes only and still returns null for an out-of-range disabled axis.
    WrapGrid(PointF) follows the same enabled-axes-only rule, preserves
    fractions, returns its input unchanged when neither axis wraps, and rejects
    a non-finite value with ArgumentOutOfRangeException.
    GetWrappedOffsets(contentBounds, queryBounds) returns the world-space
    translations whose copies intersect the query.
  * COLLISIONS AT SEAMS. Static tiles and dynamic colliders are queried as a
    canonical collider PLUS a translated bounds pair:
        void ColliderRegistry.QueryInstances(in Aabb area, int layerMask,
                                             int collidesWithMask,
                                             List<ColliderInstance> results,
                                             ICollider? ignore = null)
        readonly record struct ColliderInstance(ICollider Collider,
                                                Aabb BoundsWorldPx)
    Use QueryInstances (and each instance's BoundsWorldPx) for seam-accurate
    custom queries. QueryAabb still exists and now returns UNIQUE CANONICAL
    identities: a collider whose images overlap the query several times is
    reported ONCE, and its ordinary bounds do not describe a seam instance.
    Masks and the `ignore` collider apply to canonical identities in both, so an
    object never collides with its own repeated copies. Collision adjustments
    and per-frame collision regions are applied BEFORE the translation; the
    automatic resolver pushes out against the overlapping image while the
    trigger/solid events still carry the canonical colliders.
  * CAMERAS. A camera moves continuously along a wrapped axis — it is never
    teleported — and clamping to WorldBoundsPx happens in the PERIOD-VECTOR
    BASIS, so wrapped axes are unconstrained and non-wrapped ones still clamp.
    Topology comes from the followed object's layer (FollowCentered / FollowAt
    and their X / Y forms set it; PanTo / PanToOverDuration / Follow
    / ClearFollow clear it), otherwise from the first VISIBLE layer in scene
    insertion order, independent of Z-order. Following picks the equivalent
    target image nearest the place it is kept at in the view (the centre,
    unless a FollowAt method was given another), so a sprite normalized
    across a seam does not scroll the camera backwards through the map.
  * SPRITES AND MOVEMENT. Layer wrapping does NOT enable Movement.WrapX /
    WrapY: whether a sprite's own position is normalized at a boundary stays an
    independent, per-sprite opt-in, and movement-only wrapping still works on a
    non-periodic layer. Sprites (and their artwork straddling an edge) render at
    every equivalent position; each image is the same canonical sprite with the
    same gameplay state.
  * DIRECT DRAWINGS. A DirectDrawingMode.SceneLayer drawing repeats with its
    layer, on the same period vectors, so a health bar and its sprite stay
    together. VIEW-BOUND DRAWINGS, HUDs and view-space UI NEVER repeat.
  * RENDERING AND COST. Every intersecting repetition is drawn, corners
    included, selected from actual artwork bounds with overhang honoured and
    sorted on translated positions; fog, grid lines and collision outlines
    follow each image. A bitmap (CPU) host composes the FULL view while any
    visible layer wraps, so every copy refreshes; the GPU path already renders
    full frames. Selection scans canonical content, so very large layers and
    heavily zoomed-out views cost more than a non-periodic layer. Candidate and
    visible instance ranges are capped at one million and throw
    InvalidOperationException rather than generating unbounded work.
  * SAVE / LOAD. Both flags round-trip, tiles are restored in place, and the
    rebuilt ColliderRegistry is re-attached to its layer, so periodic queries
    work immediately after a load.

VIEWS AND CAMERAS (Mode A)
--------------------------------------------------------------------------------
Each render surface has a ViewManager; each View pairs a Viewport (screen
rectangle + zoom) with a Camera (world position):

    host.ViewManager.ConfigureSingleFullView();          // the usual case
    host.ViewManager.ConfigureVerticalSplit(1f, 1f);     // split screen
    host.ViewManager.AddView(targetRectPx, zoom, zOrder); // custom

    void ConfigureSingleFullView(float zoom = 1f, int zOrder = 0)
    void ConfigureVerticalSplit(float leftZoom = 1f, float rightZoom = 1f)
    void AddView(Rectangle targetRectPx, float zoom = 1f, int zOrder = 0,
                 RectangleF? worldBoundsPx = null)
    void ClearViews();   ReadOnlyCollection<View> Views

  * view.ZOrder can be changed at any time and from every thread: the views are
    sorted again at once and the next frame shows the new order. Views is the
    list as it is now; read it again after adding a view or changing a ZOrder.
  * Camera movement (every move clamps to WorldBoundsPx unless it is Empty):
    instant — SnapTo, CenterOn, CenterOnGrid, PanBy; smooth — PanTo/
    PanCenterTo(speed), PanToOverDuration/PanCenterToOverDuration(seconds),
    PanToGridOverDuration; following — FollowCentered(movable, speed, hard),
    FollowCenteredX/Y (axis lock), Follow(func), ClearFollow().
    FollowAt(movable, anchor, speed, hard), FollowAt(func, anchor, hard) and
    FollowAtX/Y(movable, anchor, ...) keep the target at another place of the
    view than its centre. The anchor is a fraction of the view: (0, 0) is the
    upper-left corner, (1, 1) the lower-right one, so a runner with free sight
    ahead is FollowAtX(player, 0.2f). A value outside 0..1 throws. With a
    DeadZonePx set, the dead zone decides when the camera moves, not the anchor.
    FollowLerpPerSecond (default 8) sets follow snappiness; DeadZonePx gives
    the target wiggle room. Camera.PositionPx is read-only — move via methods.
  * Viewport zoom: Zoom > 1 magnifies (zooms IN), < 1 zooms out — the world
    rectangle a view shows is TargetRectPx / Zoom (VisibleWorldSizePx).
    All four View conversions, TextBlock's scene-layer text scale and
    ZoomAroundScreenPoint follow that sense. (Earlier versions applied the
    factor the other way round, against their own documentation; a game that
    compensated for the old direction must drop the compensation.)
        void SnapZoom(float zoom)                       -- immediate
        void ZoomTo(float targetZoom, float lerpPerSecond)      -- ease-to
        void ZoomToOverDuration(float targetZoom, float durationSeconds)
    ZoomToOverDuration is a true fixed-duration eased tween: it takes exactly
    that many seconds and LANDS EXACTLY on the target (no asymptotic crawl and
    no end-of-tween snap).
    View.ZoomAroundScreenPoint(layer, screenPoint, targetZoom, durationSeconds)
    gives map-style wheel zoom: the View owns the anchor and re-derives the
    camera every update, so the world point under the cursor stays under the
    cursor for the whole animation. It cancels an explicit camera pan but
    leaves camera FOLLOW intact. MinZoom 0.1, MaxZoom 8 per view.
  * Picking: view.ScreenPxToGrid(layer, screenPoint) turns a pointer position
    into a grid cell (Spot.Brix does exactly this for click handling); plus
    ScreenPxToWorldPx / WorldPxToScreenPx / WorldRectToScreenRect /
    ScreenRectToWorldRect, all parallax-aware.
    Called from INSIDE a render pass for that view (a custom
    DirectDrawingBase.OnDraw, RenderBackbufferPostScene), the conversions read
    the render pass's SNAPSHOT of camera position, viewport rect, screen offset
    and zoom, so one frame is never drawn with two different transforms. Game
    code on the engine thread keeps seeing live values.
  * host.Bind(scene, limitCameraToWorldBoundPx) auto-creates one full-surface
    view if none exist; ConfigureSingleFullView throws before the adapter
    exists — bind/configure from FirstStarted onward, on the UI thread.
  * ONE RENDER-SURFACE HOST PER SCENE. Bind throws InvalidOperationException if
    the scene is already bound to a different host, and a failed bind leaves
    both hosts on the scenes they already had. For several camera perspectives
    into one scene, add VIEWS to the one host (ViewManager.AddView), not a
    second host. Disposing a host — or the scene bound to it — releases the
    binding and unsubscribes the host from the scene's SceneDisposing event; a
    disposed host's Scene reverts to Scene.Empty.
  * host.RedrawDirtyRectangleOnly (default true) presents only dirty regions;
    host.Backbuffer.ClearColor sets the letterbox/background color.
  * host.RenderBackbufferPostScene (event Action<GfxCanvas>) is a post-scene
    overlay hook — it runs on the engine thread, for GPU surfaces on a recording
    canvas; never marshal that canvas elsewhere.

TILESHEETS, SPRITES, AND ANIMATION (Mode A)
--------------------------------------------------------------------------------
TILESHEETS: TilesheetRegistry.Instance is the named store —
    Tilesheet LoadFromImageFile(string name, string imageFilePath)
    Tilesheet LoadFromBitmap(string name, GfxBitmap bitmap)
    Tilesheet LoadFromStream(string name, Stream stream)
    Tilesheet LoadFromAssetsFile(AssetsFile assetsFile, string entryName)
    Tilesheet LoadFromDefinitionFile(string gtsPath)
    Tilesheet LoadFromDefinition(TilesheetDefinition definition,
                                 string? baseDirectory = null)
    Tilesheet LoadFromDefinitionAsset(AssetsFile assetsFile, string gtsEntryName)
    bool TryGet(string name, out Tilesheet? sheet);  Tilesheet? GetOrNull(name)
    this[string name];  Remove(string name, bool dispose = false);  Names;
    Count;  GetAll();  Clear()
A .gts file is a JSON TilesheetDefinition (image source, regions, mask);
relative image paths resolve against the .gts directory.

    var sheet = TilesheetRegistry.Instance.LoadFromImageFile("spots", path);
    sheet.DefaultRegion.TileSize = new Size(93, 96);
    sheet.ApplyMask(Color.Black.ToGfxColor());   // optional color-key transparency
    Frame frame = sheet[0, 0];                  // or sheet[regionName, x, y]

Sheets can carry multiple named Regions (AddRegion with area, tile size,
padding, margin, overhang, and the two collision defaults below; GetRegion(name);
RemoveRegion(name, dispose); this[regionName]); Frame is the (sheet, cell)
handle everything else consumes (GetFrame(x, y) / GetFrame(regionName, x, y)).
ApplyMask(GfxColor? maskColor = null, byte tolerance = 5) sets
MaskColor/MaskTolerance; GetImage/GetBitmap(regionName, x, y) hand back one cell.

    TilesheetRegion AddRegion(string name, Rectangle area, Size tileSize,
                              Spacing? tilePadding = null, Spacing? regionMargin = null,
                              CollisionAdjust? collisionAdjust = null,
                              TileCollisionType collisionType = TileCollisionType.None)

COLLISION METADATA ON A TILESHEET. A region carries defaults that every tile
drawn from it inherits, and any individual cell may override them:
    region.CollisionAdjust   (CollisionAdjust, default None) region default inset
    region.CollisionType     (TileCollisionType, default None) region default type
    region.CollisionArea                              -- the region default applied
    CollisionAdjust GetFrameCollisionAdjust(int x, int y)
    bool TryGetFrameCollisionAdjustOverride(int x, int y, out CollisionAdjust value)
    void SetFrameCollisionAdjust(int x, int y, CollisionAdjust value)
    bool ClearFrameCollisionAdjustOverride(int x, int y)
    Rectangle GetFrameCollisionArea(int x, int y)
    TileCollisionType GetFrameCollisionType(int x, int y)
    bool TryGetFrameCollisionTypeOverride(int x, int y, out TileCollisionType value)
    void SetFrameCollisionType(int x, int y, TileCollisionType value)
    bool ClearFrameCollisionTypeOverride(int x, int y)
  * Assigning a FRAME value ALWAYS records an override, even when it equals the
    region default. Changing the region default re-applies only to frames that
    have no override — so hand-tuned cells survive a region-wide edit.
  * Frame mirrors the same view of one cell: Frame.CollisionAdjust,
    Frame.CollisionArea, Frame.HasCollisionAdjustOverride,
    Frame.ClearCollisionAdjustOverride(), Frame.CollisionType,
    Frame.HasCollisionTypeOverride, Frame.ClearCollisionTypeOverride().
  * Tilesheet's copy constructor copies both region defaults and every
    per-frame override.
    void PersistImageToFile(string imageFilePath,
                            GfxEncodedImageFormat format = GfxEncodedImageFormat.Png,
                            int quality = 100)
    promotes a bitmap-only (runtime-generated) tilesheet to a file-backed one:
    it writes the sheet's source bitmap and clears the asset identifier.

THE TILESHEET DEFINITION MODEL (.gts) — namespace ...Drawing.Tilesheets.GTS:
    TilesheetDefinition          Name, Image (TilesheetImageDefinition),
                                 Regions (List<TilesheetRegionDefinition>),
                                 Mask (TilesheetMaskDefinition?),
                                 PremultiplyAlpha, Source (TilesheetDefinitionSource)
    TilesheetImageDefinition     FilePath, or AssetsFilePath + AssetEntryName
    TilesheetRegionDefinition    Name (default region name), Area (Rectangle),
                                 TileSize (Size), TilePadding / RegionMargin /
                                 Overhang (Spacing), CollisionAdjust
                                 (CollisionAdjust, default None), CollisionType
                                 (TileCollisionType, default None),
                                 Frames (List<TilesheetFrameDefinition>)
    TilesheetFrameDefinition     XTile, YTile, CollisionAdjust? (null = inherit
                                 the region default), CollisionType? (same rule)
    TilesheetMaskDefinition      Red, Green, Blue, Alpha (255), Tolerance (5)
    TilesheetDefinitionSource    Kind (TilesheetDefinitionSourceKind: None,
                                 LooseDefinitionFile, PackedDefinitionFile,
                                 Generated), GtsFilePath, AssetsFilePath,
                                 AssetEntryName; factories LooseDefinitionFile(
                                 gtsFilePath), PackedDefinitionFile(assetsFilePath,
                                 assetEntryName), Generated(), None()
    TilesheetDefinitionSerializer (static)
        TilesheetDefinition Load(string filePath) / Load(Stream stream)
        void Save(string filePath, TilesheetDefinition definition)
        TilesheetDefinition FromJson(string json);  string ToJson(TilesheetDefinition)
        TilesheetDefinition FromTilesheet(Tilesheet tilesheet,
                                          string? baseDirectory = null,
                                          bool makePathsRelative = false)
        void Save(string filePath, Tilesheet tilesheet, bool makePathsRelative = true)
        string ToJson(Tilesheet tilesheet, string? baseDirectory = null,
                      bool makePathsRelative = false)
    TilesheetDefinitionValidator (static) — AUTHORING diagnostics, no runtime cost
        IReadOnlyList<string> Validate(TilesheetDefinition definition,
                                       int? imageWidth = null,
                                       int? imageHeight = null)
        (long Columns, long Rows) GridSize(TilesheetRegionDefinition region)
Round trip: build a Tilesheet in code, Save(path, sheet) writes the .gts; the
save system's separateGtsFiles option and LoadFromDefinitionFile use the same
format.

  * The .gts collision members are ADDITIVE and backward compatible: a file
    written before they existed loads with CollisionAdjust.None,
    TileCollisionType.None and an empty Frames list. TileCollisionType is
    written as a STRING ("None" / "Blocking" / "Trigger") in both .gts files
    and engine save files.
  * Save(filePath, Tilesheet, ...) MUTATES a bitmap-only tilesheet: a sheet with
    neither an image file path nor an asset identifier gets its bitmap
    auto-persisted as a sibling .png next to the .gts (same base name), and the
    sheet's ImageFilePath is re-pointed at that file, so the definition is
    loadable. File-backed and asset-backed sheets are left untouched. Pass a
    path you are happy to have a .png appear beside.
  * FromTilesheet writes one Frames record per frame coordinate, so a large
    region produces a large .gts (a 100x100 region = 10,000 records).
  * Load / FromJson throw InvalidDataException ("GTS Regions cannot contain null
    entries.") for a Regions array carrying a null entry, instead of failing
    later with a NullReferenceException.
  * VALIDATING A DEFINITION BEFORE USING IT. TilesheetDefinitionValidator.Validate
    returns a list of human-readable problems — duplicate or empty region names,
    a non-positive area or tile size, an area outside the image (pass
    imageWidth/imageHeight to check that), negative padding/margin/overhang,
    inverted collision geometry on a region or a frame, frames outside the
    region's grid, duplicate frame coordinates, an undefined collision type,
    null region or frame entries. An empty list means "no problems found". It
    creates no runtime tiles and decodes no image, so an authoring tool can
    check a .gts without loading its artwork. NEGATIVE collision adjustments
    stay legal (they EXPAND the collision area); only inverted geometry is
    reported. GridSize exposes the frame-grid arithmetic the loader uses (tile
    size plus tile padding per frame, region margin removed from the area
    first), so a tool can show the cell count a region will produce.

SPRITES: create ONLY via the manager (the constructor is not public):

    var sprite = SpriteManager.Instance.CreateSprite(sceneLayer, new Frame(sheet, 0, 0), "hero");
    sprite.Visible = true;
    sprite.SetPosition(new Vector2(5, 0));      // GRID cells, not pixels

    Sprite CreateSprite(SceneLayer sceneLayer, Frame frame, string? id = null,
                        string? collisionProfileName = null)
    Sprite CreateSprite(SpriteTemplate template, SceneLayer sceneLayer, Vector2 position,
                        string? id = null)
    Sprite CloneSprite(Sprite sprite) / CloneSprite(Sprite sprite, SceneLayer sceneLayer)
    Sprite? CloneSprite(string id, SceneLayer sceneLayer);  Sprite? GetSpriteByID(string ID)
    List<Sprite> GetSpritesAtViewPixel(...);  bool SizeNewSpritesToSceneLayer
    string DefaultCollisionProfile      -- "Actor"; see COLLISIONS below

  * MANY SPRITES OF ONE KIND: keep what they begin with in a SpriteTemplate.
        var goblin = new SpriteTemplate
        {
            Frame = new Frame(sheet, 0, 0), RenderSize = new Size(48, 48), Visible = true,
            AnimationKey = "goblin.walk", CollisionType = TileCollisionType.Blocking
        };
        var chief = goblin with { RenderSize = new Size(96, 96) };
        var guard = SpriteManager.Instance.CreateSprite(goblin, layer, new Vector2(5, 3), "guard");
    The values are copied: changing the template later changes no sprite. What is
    not set is as with every new sprite. Instead of AnimationKey a template can
    have a StateMachine and an InitialState; StartAnimation = false only selects
    the animation. A sprite that cannot be made (unknown cycle, state or
    profile) throws and leaves nothing behind. To copy a sprite as it is NOW,
    use CloneSprite. Templates are not registered or saved; sprites made
    from them are saved like any other.
  * Sprite positions are GRID coordinates on their scene layer; RenderSize,
    NudgeX/NudgeY, and CollisionArea are pixels.
  * ROTATION: Sprite.Rotation (float degrees, clockwise about the centre of the
    sprite's render rectangle, normalised to 0 <= r < 360; a non-finite value
    throws ArgumentOutOfRangeException). It is a RENDERING property — the
    collision rectangle stays axis-aligned — and it round-trips through save
    files. Sprite.VisualBoundsWorld and Sprite.GetVisualBoundsScreen(View) are
    the axis-aligned bounds that ENCLOSE the rotated sprite; dirty-region
    invalidation, SpriteManager's hit tests
    (GetSpritesInWorldRectRange / GetSpritesInViewRectRange /
    GetSpritesAtViewPixel) and the SceneLayer sprite query all use them, so a
    rotated sprite is picked and repainted correctly.
    THE ROTATION IS APPLIED IN Sprite.Draw, not inside each backbuffer, so every
    rendering backend produces the same transformed output. A custom
    BackbufferBase no longer has to implement sprite rotation (and no longer
    gets it for free), and a custom drawable that overrides Draw is responsible
    for its own visual transforms.
  * Sprite.VisualBoundsChanged (Action<Sprite>?) is raised whenever a sprite's
    rotated VISUAL bounds change — rotation, alignment, offset, frame size —
    after the affected region has been queued for refresh. Use SpriteMoved for
    coordinate changes. Subscribers are released on disposal, alongside
    SpriteMoved and Disposing.
  * CompositeSprite.GetPosition() returns GRID coordinates, matching
    SetPosition and AddChildWithOffset (it used to return world pixels).
  * CloneSprite(sprite, layer) binds the clone's MovementController and collider
    to the DESTINATION layer (so wrapping and bounds use the right grid), copies
    the source's rotation and collision settings, and registers the clone with
    SpriteManager only once it is fully built.
  * TranslateWorldPx applies a GRID-SPACE delta, so a collision push-out no
    longer snaps a sprite to whole pixels on both axes.
  * SpriteManager.SizeNewSpritesToSceneLayer (default true) sizes new sprites
    to the layer's tile size, not the frame's native size — set RenderSize
    (or the flag) for native-size sprites.
  * CloneSprite, GetSpriteByID, GetSpritesAtViewPixel(view, point) for
    picking. Sprite.Dispose() is deferred to the next cycle — safe mid-frame.
  * Resize/pulse: ResizeTo(size, seconds), ScaleBy(factor, seconds),
    PulseTo/PulseBy(grow, shrink, loop), StopPulse(snapBack), CancelResize;
    the collision area follows the drawn size;
    ResizeComplete fires at the end of EVERY pulse leg and on cancel —
    unhook one-shot handlers inside the handler.
  * Jiggle (visual-only shake; never affects collision or RenderSize):
    StartJiggle(intensityX, intensityY, speed, duration, loop, ...),
    JiggleOnce, StopJiggle.
  * CompositeSprite groups sprites (CompositeAnchorMode) and is itself an
    IMovableOnSceneLayer.

ANIMATION CYCLES:

    var seq = new FrameSequence();
    seq.AddFrame(sheet, 0, 0); seq.AddFrame(sheet, 1, 0);
    seq.AddFrame(sheet, 2, 0); seq.AddFrame(sheet, 3, 0);
    seq.SequenceCycleType = CycleType.PingPong;    // Simple | Repeating | PingPong
    sprite.TileAnimator.CurrentCycle = new Cycle(seq, 0.5, "walk"); // 0.5 s/frame
    sprite.TileAnimator.StartAnimation();

  * Cycle keys are a GLOBAL registry; constructing a Cycle with an existing
    key replaces it, and SetCurrentCycle/StartAnimation(key) fetch a CLONE.
    Disposing a clone leaves the registered cycle alone.
  * StartAnimation ALWAYS begins at the first frame, shows it at once and
    measures time from now - however long ago the sprite was made, after a
    one-shot cycle has ended, and also while the animation plays. So do not
    call it every update to "keep walking": call it when the animation has to
    change, or test IsCycling first. IsCycling = true starts only what is not
    playing.
  * Setting CurrentCycle while an animation plays goes on with the first frame
    of the new cycle; null ends playback.
  * When a cycle ends or is stopped, its NextCycle becomes the CurrentCycle,
    ready for the next StartAnimation; it does not start by itself. A new Cycle
    is its own NextCycle. hideTileOnCycleEnd hides the tile when the cycle ENDS
    BY ITSELF and has no other NextCycle; StopAnimation() hides it only when
    NextCycle is null. A throttle of 0 or below auto-stops the animation.
    e.StopReason in the Stopped event tells whether it ended or was stopped.
  * tile.PauseAnimation = true holds the frame; the time of the pause does not
    count. An update that is far behind advances a limited number of frames
    and goes on from the present.
  * PER-FRAME DURATIONS (optional): a frame may carry its own display time,
    for art whose frames hold for different lengths (exported sprite-sheet
    animations, animated map tiles):
        seq.AddFrame(frame, 0.08);            // this frame shows for 0.08 s
        seq.SetDurationSeconds(3, 0.4);       // frame 3 holds 0.4 s
        seq.SetDurationSeconds(3, null);      // back to the cycle's throttle
        seq.GetDurationSeconds(i); seq.HasFrameDurations; seq.ClearFrameDurations()
    A frame without one shows for the Cycle's ThrottleTime, so a sequence
    with no durations behaves exactly as before. Durations must be positive
    and finite (ArgumentOutOfRangeException otherwise); RemoveFrame keeps the
    other frames' durations on their frames. Cycle.CurrentFrameDurationSeconds
    reads the showing frame's time; TotalCycleTime sums each frame's own time
    in the same pattern as the uniform total (simple: all but the last frame;
    repeating: every frame; ping-pong: end frames once, middle frames twice).

ANIMATIONS THAT FOLLOW EACH OTHER BY RULES (optional). Instead of choosing a
cycle at every place where something happens, describe once what a kind of
sprite can be doing, and tell the sprite only what is the case:

    var rules = AnimationStateMachine.Register(new AnimationStateMachine(new()
    {
        Key = "knight", DefaultState = "idle",
        States =
        [
            new() { Name = "idle",   AnimationKey = "knight.idle" },
            new() { Name = "run",    AnimationKey = "knight.run" },
            new() { Name = "attack", AnimationKey = "knight.strike" }  // Simple
        ],
        Parameters =
        [
            new() { Name = "speed", Kind = AnimationParameterKind.Number },
            new() { Name = "strike", Kind = AnimationParameterKind.Trigger }
        ],
        Transitions =
        [
            new() { From = "idle", To = "run", AnimationKeys = ["knight.rise"],
                Conditions = [new() { Parameter = "speed",
                    Comparison = AnimationComparison.Greater, Value = 0 }] },
            new() { From = "run", To = "idle",
                Conditions = [new() { Parameter = "speed",
                    Comparison = AnimationComparison.Equal, Value = 0 }] },
            new() { From = "idle", To = "attack", Priority = 1,
                Conditions = [new() { Parameter = "strike",
                    Comparison = AnimationComparison.Triggered }] },
            new() { From = "attack", To = "idle",
                Timing = AnimationTransitionTiming.OnCycleEnd }
        ]
    }));
    sprite.BindStateMachine(rules);                 // begins with "idle"
    sprite.StateMachine.SetNumber("speed", 3);      // plays rise, then run
    sprite.StateMachine.Trigger("strike");
    sprite.SetState("idle");                        // or directly
    sprite.StateChanged += e => ...;                // PreviousState, CurrentState

  * Register the cycles first: the constructor checks all names and throws an
    ArgumentException that lists what is wrong. One state machine serves any
    number of sprites; state and inputs belong to the sprite.
  * The inputs are looked at once per engine cycle, also while the animation is
    paused or the one of a transition is playing. They may be set from any
    thread; SetState and BindStateMachine belong on the engine thread.
  * Of several transitions that could be taken, the highest Priority wins, then
    the order in the list. A transition with neither conditions nor a Timing is
    never taken by itself: it only names what plays before the new state when
    SetState asks for it. SetState needs no transition and no conditions.
  * A Trigger stands until a transition has used it, also much later and in
    another state. For "only now" use SetState or a Boolean.
  * AnimationKeys of a transition play once each, so their cycles are Simple. A
    state without an AnimationKey keeps the last frame.
  * CurrentState is the new state from the beginning of the transition. A
    StateChanged handler may set another state; that one counts.
  * While a state machine is bound, NextCycle and hideTileOnCycleEnd have no
    effect. TileAnimator.StartAnimation() begins the animation of the state
    again, StopAnimation() stops it and keeps the state; StartAnimation(key) and
    a new CurrentCycle take the state machine off, like UnbindStateMachine().
  * Clones and saves keep the state and the inputs, see SAVE / LOAD.
    FrameSequence is a struct: edit the one inside the cycle
    (cycle.Sequence.SetDurationSeconds(...)), or set durations before
    constructing the Cycle. A cloned cycle (StartAnimation(key) fetches a
    clone) keeps its own timing: retiming the clone leaves the registered
    cycle alone. Durations are saved with the cycle (see SAVE / LOAD).
  * SpriteManager.SpriteCreated: if a handler throws, CreateSprite/CloneSprite
    remove and dispose the new sprite before the exception reaches the caller,
    so no half-announced sprite stays registered.
  * Animator events: Started, Stopped, Cycled (per frame advance;
    AnimatorEventArgs). A handler may start another animation, stop it, or
    dispose the sprite; the update that raised the event then ends there. Never call Animator.Dispose directly — the owning Tile
    does.
  * Static scene tiles animate too: set tile.EnableAnimator = true first.

MOVEMENT, EASING, AND COLLISIONS (Mode A)
--------------------------------------------------------------------------------
Every Sprite (and DirectComposite / movable direct drawing) has a .Movement
MovementController. Units are the mover's space — GRID cells for sprites,
PIXELS for direct drawings (MovementSpace.Grid / MovementSpace.Pixel); all
durations are seconds. Per-frame priority: Follow > Scripted > Integrated
physics.

DIRECT-DRAWING MOVEMENT RUNS IN REAL TIME. It advances once per engine update
by the real elapsed delta; there is no fixed-step accumulator and no per-update
cap, so MoveTo/MoveBy/Follow on a direct drawing keep the wall-clock duration
they were given at any update rate (they used to slow down below ~30 Hz). The
flip side: a non-pause stall — a debugger break, a very long GC — advances
movement by the real elapsed time rather than slowing it down. Engine.Pause()
is unaffected: paused time is shifted out on resume, as always.

  SCRIPTED (tweens):
    sprite.Movement.MoveTo(target, 0.4f, EasingKind.SmootherStep);
    sprite.Movement.MoveBy(delta, 10f, EasingFunctions.EaseInOutQuad);
    sprite.Movement.MoveToward(target, speedPerSec);   // constant speed
    sprite.Movement.CancelScript(); / StopAllMovement();
    PER-MOVE CALLBACKS (preferred over the events below): the Move* methods
    return the MovementController, so one move's hooks chain onto it —
        sprite.Movement.MoveTo(target, 0.4f, EasingKind.SmootherStep)
                       .OnBeginning(() => PlayASound())
                       .OnComplete(() => ArrivedAt(target));
    OnComplete fires when THAT move ends; OnBeginning fires SYNCHRONOUSLY as it
    is chained (the move has already started by then) and THROWS if no scripted
    move is active — do not chain it onto a move that may have snapped to the
    target instantly. The Spot.Brix sample is the worked example.
    events: ScriptedMovementStarted / ScriptedMovementStopped fire for EVERY
    move on the controller, so a handler has to work out which move it is
    hearing about and detach itself; prefer the per-move callbacks.
    PITFALL: MoveBy(delta, float, ...) has two meanings — with an easing
    argument the float is a DURATION (tween); without, it is a SPEED
    (constant velocity). Pass EasingKind/Func explicitly to get the tween.
    Read-only introspection: Movement.MovementState (MovementState: Velocity,
    Acceleration, MaxSpeed, LinearDamping, HasMotion, MovementSpace),
    Movement.IsScripted, Movement.IsIntegratedActive. The active script is a
    ScriptedMovement (Type: MovementScriptType None/TweenTo/Toward/FollowPath, Origin,
    Target, DurationSec, ElapsedSec, SpeedPerSec, SnapEpsilon, Easing).
  INTEGRATED (physics): SetVelocity, SetAcceleration, SetMaxSpeed,
    SetLinearDamping. Setting velocity/acceleration cancels a script;
    starting a script zeroes velocity/acceleration.
  FOLLOW: FollowPixelSoft/Hard(getPos, speed, offset),
    FollowTileSoft/Hard(target), Unfollow(). StopAllMovement() also clears
    follow state (its doc comment always said so; now it does).
    WrapX / WrapY have public setters.
  ALONG A WAY AROUND OBSTACLES: NavigateTo(...) and FollowPath(...), see FINDING
    WAYS.
  EASING: EasingFunctions.Linear, EaseIn/Out/InOutQuad|Cubic|Quart|Quint,
    SmoothStep, SmootherStep — or the EasingKind enum.

COLLISIONS:
  * A tile collides when its Tile.CollisionType is not None. CollisionsEnabled
    is a PROJECTION of that type: enabling collisions on a None tile promotes it
    to Blocking (or Trigger, if its collider already responds as a trigger);
    disabling resets the type to None. Both directions keep the collider's
    response type in step.
        TileCollisionType : None, Blocking, Trigger
        (serialized as a STRING in .gts files and engine save files)
  * COLLISION PROFILES name a group/mask pair so games do not hand-assemble
    bitmasks. Scene.CollisionProfiles is a CollisionProfileRegistry carrying
    four standard profiles (CollisionProfileNames.World / Actor / Projectile /
    Sensor):
        "World"       group WorldStatic  collides with Actors, Projectiles
        "Actor"       group Actors       collides with WorldStatic, Actors,
                                         Projectiles, Triggers
        "Projectile"  group Projectiles  collides with WorldStatic, Actors
        "Sensor"      group Triggers     collides with Actors
    CollisionProfileRegistry: CollisionProfile Define(string name,
    string collisionGroup, IEnumerable<string>? collidesWith = null,
    bool collidesWithAll = false); Get(name); TryGet(name, out profile);
    GetProfileNames(). CollisionProfile exposes Name, CollisionGroup,
    CollidesWith, CollidesWithAll and resolves through the scene's group
    registry (ResolveCollisionGroup / ResolveCollidesWith). The registry is
    persisted with the scene; a save file written before profiles existed loads
    with the four standard profiles installed.
  * DEFAULTS CHANGED. New sprites take SpriteManager.Instance.DefaultCollisionProfile
    ("Actor") instead of the old all-groups/all-masks collider, and a layer's
    fixed tiles take SceneLayer.DefaultTileCollisionProfile ("World") instead of
    none/none. Override per object with Tile.SetCollisionProfile(string
    profileName) or per creation with
    SpriteManager.CreateSprite(..., collisionProfileName: "Projectile").
    UPSTREAM-PARITY QUIRK: adding a layer to a scene — which also happens during
    a load — re-applies that layer's DefaultTileCollisionProfile to every fixed
    tile, so a per-tile SetCollisionProfile on a LAYER TILE does not survive a
    save/load or a re-add. Sprites are unaffected.
  * Groups are still bitmasks underneath — allocate named bits via the scene's
    CollisionGroups registry (CollisionGroupRegistry: int Define(string name),
    int Get(string name), int GetMask(IEnumerable<string> names),
    GetGroupNames(); preset bits WorldStatic, Actors, Projectiles, Triggers).
    CollisionMasks.None (0) and CollisionMasks.All (~0) are the two constants.
    TileCollider(Tile tile, int collisionGroup, int collidesWith,
    CollisionResponseType responseType = CollisionResponseType.Solid) is still
    the way to build one by hand.
  * Resolution is AUTOMATIC, once per cycle, per layer: Solid vs Solid gets
    a minimum-axis push-out with velocity canceled on the hit axis (slide);
    Trigger reports without push-out. What touched can be read, see COLLISION
    CONTACTS; for other questions query SceneLayer.ColliderRegistry.QueryAabb.
  * SceneLayer.ShowCollisionBoxes = true overlays collision bounds for
    debugging — for tiles whose collisions are actually enabled, only.

  COLLISION AREA ADJUSTMENT — Tile.AdjustCollisionArea is a CollisionAdjust
  (namespace ...Physics.Collisions; Top, Bottom, Left, Right in pixels;
  CollisionAdjust.None; ApplyTo(Rectangle), IEquatable, == / !=), and
  Tile.CollisionArea is AdjustCollisionArea, scaled to the drawn size of the
  tile, applied to DrawLocationWorld.

      INSETS ARE PIXELS OF THE PICTURE, NOT OF THE SCREEN. When a tile or sprite
      is drawn larger or smaller than its frame, its insets grow or shrink in the
      same proportion, width and height each on their own, rounded to the nearest
      pixel. A 10 pixel inset on a frame 50 pixels wide is 20 for a sprite drawn
      100 pixels wide. This also holds while RenderSize changes and during
      ResizeTo, ScaleBy, PulseTo and PulseBy; the values of AdjustCollisionArea
      themselves never change. At the size of the frame nothing is scaled.
      A GAME THAT WORKED THE SCALE INTO ITS INSETS ITSELF MUST TAKE IT OUT AGAIN,
      or they are scaled twice: write what you measure in the picture. To turn a
      value for the drawn size into one for the picture, multiply it by frame
      size / drawn size. The same goes for insets in games saved before.
      CollisionAdjust.Scale(Size sourceSize, Size destinationSize) is the
      calculation the engine uses. A frame's own insets, a region's default
      insets and those of TilesheetMaterializeOptions work in the same way.

      THE CONVENTION IS INSET ON EVERY EDGE. A POSITIVE value on ANY of the four
      edges moves that edge INWARD and shrinks the collision box; a NEGATIVE
      value moves it outward and grows the box. Positive Bottom raises the
      bottom edge, positive Right moves the right edge left. Concretely:
          Rectangle.FromLTRB(L + Left, T + Top, R - Right, B - Bottom)
      Insets that use up the whole width or height leave an EMPTY collision area
      (size zero, never negative), and such a tile takes no part in collisions.
      (This differs from the earlier CollisionDetectionAdjustment type, where
      positive Bottom/Right pushed the far edges OUTWARD. Saved files are
      unaffected — the member names Top/Bottom/Left/Right did not change — but
      any hand-written value must be re-read under the inset rule.)

      var feet = new CollisionAdjust(top: 40, bottom: 0, left: 6, right: 6);
      hero.AdjustCollisionArea = feet;   // only the boots collide

  BY-FRAME COLLISION. The FIRST frame assigned to a tile SEEDS its collision
  adjustment and collision type from that frame's tilesheet metadata, unless
  the tile set one explicitly first. Later frame changes move them only when
  the matching by-frame flag is on:
      Tile.AdjustCollisionAreaByFrame  (bool, default false, persisted)
      Tile.CollisionTypeByFrame        (bool, default false, persisted)
  Turn one on for an animation whose collision shape genuinely changes between
  frames (a crouch, a sword swing); leave it off — the default — to keep one
  stable collision box across a walk cycle.
  Tile.SetCollisionProfile(name), the protected Tile.AttachCollider(ICollider)
  and the protected Tile.CopyCollisionSettingsFrom(Tile) round the API out;
  a sprite clone carries the source's adjustment, type and profile.

THE COLLISION MODEL TYPES (namespace ...Physics.Collisions):
    ICollisionEntity            Rectangle CollisionArea
    ICollisionMovableEntity     : ICollisionEntity — TranslateWorldPx(int dx, int dy),
                                CancelVelocityComponent(bool cancelX, bool cancelY)
                                (Sprite implements this; the resolver pushes
                                through it)
    ICollider                   Aabb BoundsWorldPx; ICollisionEntity Owner;
                                bool IsStatic; int CollisionGroup {get;set;};
                                int CollidesWith {get;set;};
                                CollisionResponseType ResponseType {get;set;}
    CollisionResponseType       Solid, Trigger
    Aabb(float minX, float minY, float maxX, float maxY)
                                MinX/MinY/MaxX/MaxY, Width, Height, Center (PointF),
                                Intersects(in Aabb other), ToRectangle(),
                                static FromRectangle(Rectangle) / FromRectangleF(RectangleF)
    TileCollisionType           None, Blocking, Trigger
    CollisionAdjust             Top, Bottom, Left, Right (INSETS in pixels of the
                                picture), None, ApplyTo(Rectangle),
                                Scale(Size sourceSize, Size destinationSize)
    CollisionProfile            Name, CollisionGroup, CollidesWith, CollidesWithAll,
                                ResolveCollisionGroup(CollisionGroupRegistry),
                                ResolveCollidesWith(CollisionGroupRegistry)
    CollisionProfileNames       World, Actor, Projectile, Sensor (string constants)
    CollisionProfileRegistry    Define(name, collisionGroup, collidesWith,
                                collidesWithAll), Get(name), TryGet(name, out),
                                GetProfileNames()
    ColliderInstance            readonly record struct (ICollider Collider,
                                Aabb BoundsWorldPx) — one overlapping IMAGE of a
                                canonical collider on a periodic layer
    ColliderRegistry            (one per SceneLayer) StaticColliders, DynamicColliders,
                                Register(ICollider), Unregister(ICollider),
                                void QueryAabb(in Aabb area, int layerMask,
                                               int collidesWithMask,
                                               List<ICollider> results,
                                               ICollider? ignore = null),
                                void QueryInstances(in Aabb area, int layerMask,
                                               int collidesWithMask,
                                               List<ColliderInstance> results,
                                               ICollider? ignore = null)
  A typical game-logic query: build an Aabb around the player, call QueryAabb
  with CollisionMasks.All for both masks and a reusable List<ICollider>, then
  inspect each result's Owner (the Tile) and ResponseType. QueryAabb returns
  UNIQUE CANONICAL identities, so on a periodic layer a collider overlapping the
  query through several of its images is reported once; use QueryInstances when
  the translated per-image bounds matter (see LAYER WRAPPING).

  Queries of a small area stay fast on a large map: the registry looks up the
  fixed tiles near the area instead of walking all of them. Results and their
  order are the same as those of a full walk. Changing collidable tiles (frame of
  another region, insets, CollisionsEnabled) in every cycle takes that gain away;
  playing an animation within one region does not. Own static colliders
  (ICollider with IsStatic true) may move at any time, they are always tested.

  SceneLayer.CollisionResolutionEnabled (default true) = false stops the automatic
  step for one layer: no push-out, no overlap callbacks. The colliders stay
  registered for queries. It is independent of Visible (a hidden layer still
  collides) and is not saved.

COLLISION CONTACTS. The automatic step can list what touched. Switch it on once
and take the list in the game's own step:

    var collisions = Engine.Managers.Collisions;       // CollisionManager
    collisions.CollectContacts = true;                 // default false: no cost
    ...
    foreach (var contact in collisions.TakeContacts())  // and empties the list
        if (contact.Kind == ContactKind.Trigger && contact.Second == coin)
            Collect(coin);

    CollisionContact  Layer, First, Second (ICollisionEntity: the Sprite or
                      SceneLayerTile), FirstCollider, SecondCollider,
                      Kind (ContactKind.Solid | Trigger), Push (Vector2: how far
                      First was moved, zero for a trigger)

  * First is the one that moves. When both move, either may be First: test both.
  * The engine resolves collisions in every cycle, which is far more often than a
    fixed step. So two colliders are listed ONCE until the list is taken, with the
    first push. While they still touch they are listed again after that.
  * There are no begin and end events. Keep the pairs of the last step in a set and
    compare when a game needs them.
  * A body that rests exactly against a wall does not touch it. Gravity pushes it
    in again and again, so a standing body is listed.
  * Take the contacts regularly. Beyond MaxPendingContacts the oldest are dropped
    (DroppedContacts counts them, and a warning is logged once).
    TakeContacts(list) adds to a list of yours without an allocation; PendingContacts
    looks without taking.
  * Use the list on the engine thread.

FAST MOVERS. Normally only the place where a body ends counts, so a fast bullet
can pass through a thin wall. Sweeping looks at the way too:

    layer.SweepFastMovers = true;          // every mover of the layer
    bullet.SweepFastMovement = true;       // one sprite; false = not this one;
                                           // null (default) = as the layer

  * A swept mover stops at the first solid on its way, slides on along it, and is
    pushed back out of the side it came in by. This also differs from the normal
    push-out for slow movers, so try a finished game again after switching it on.
  * Triggers on the way, up to the place where it stopped, are reported as contacts.
  * The way is from where the mover was after the last collision step. Call
    sprite.ForgetMotion() after putting a sprite somewhere else. A move of more than
    layer.ColliderRegistry.TeleportDistancePx (512) counts as that by itself.
  * A move is divided into short steps of half the size of the mover, at most
    64 of them: a mover of 2 pixels can still miss a thin wall when it moves more than
    64 pixels in one cycle.
  * Both settings are saved with the game; SpriteTemplate has SweepFastMovement too.

FINDING WAYS (Mode A; namespace ...Navigation)
--------------------------------------------------------------------------------
Finds the cheapest way over the tiles of a layer and moves a sprite along it.

    var map = new NavigationGrid(layer) { AllowDiagonals = true };
    layer[4, 2]!.Navigation = new NavigationSettings { Walkable = false };
    sprite.Movement.NavigateTo(map, new Point(9, 3), speed: 4f)   // cells/second
                   .OnComplete(() => Arrived());
    sprite.Movement.PathBlocked += goal => LookForAnotherGoal(goal);

Cells are Points of column and row. The neighbors come from the coordinate system
of the layer (hexagonal layers have six) and wrap where the layer wraps. new
NavigationGrid(width, height) and new NavigationGrid(bool[,] walkable) give a plain
square map without a layer. Use a grid on the engine thread.

WHAT THE SEARCH KNOWS ABOUT A TILE is its NavigationSettings and NOTHING ELSE:
COLLISION SETTINGS ARE NOT USED. A wall that blocks sprites but is open for the
search leads units into the wall. Close it in both.
    NavigationSettings : Walkable, TraversalCost (cost of ENTERING, 1 or more),
        Terrain (a name for profiles), Entry / Exit (NavigationDirections: the
        sides through which the cell may be entered / left; moving east LEAVES
        through E and ENTERS through W)
Each value may be set at four places, the first one that has it counts: the grid
(NavigationGrid.SetSettings / SetWalkable / SetTraversalCost / SetTerrain), the
tile (SceneLayerTile.Navigation), the frame (Frame.Navigation), the tilesheet
region (TilesheetRegion.Navigation). So one line can make all water tiles of a
sheet expensive. Without any setting a tile is open and costs 1. Changes are used
by the next search, no new grid is needed. The settings of tiles are saved with
the game, those of frames and regions with the tilesheet (.gts too), those of the
grid not at all: use them for what is there for a moment, such as another unit.

QUESTIONS WITHOUT MOVEMENT
    NavigationPath p = map.FindPath(from, to, profile);  // Found, Waypoints, TotalCost
    map.GetReachableTiles(from, budget: 6, profile)      // cell -> cost: a turn's moves
    map.CreateDistanceField(goal, profile)               // MANY units, one goal:
        .GetNextStep(cell) / .GetDistance(cell)          //   one lookup per unit
    map.CreateStepField(goal, profile)                   // the same, counting steps
    map.CanStep(a, b, profile); map.IsWalkable(cell, profile)
A distance field is a snapshot: make a new one after the map has changed
(map.Version counts the changes made through the grid, not those of the tiles).
A search runs at once on the calling thread. Across a very large map it can take
longer than one frame: do not start many of them in the same update.

KINDS OF UNITS: a NavigationProfile says what a terrain costs one kind of unit.
    scene.NavigationProfiles.Define("Boat",
        new NavigationProfile().Allow("Water", 1).Block("Grass"));
    sprite.SetNavigationProfile("Boat");       // used by NavigateTo
A profile cannot open a tile that is not Walkable. AdjustCost (from, to, cost)
decides about single steps. The profiles are NOT saved, because they may contain
functions; the sprite's profile NAME is. After loading a game define the profiles
again, before the first NavigateTo: until then it throws KeyNotFoundException.
CloneSprite takes the name along without checking that the other scene knows it.

MOVING
  * NavigateTo looks for another way when the next step has become impossible. A
    unit between two cells first goes back to the last one. FollowPath(path, speed)
    walks a way found before and never looks for another.
  * A shorter way that opens during the movement is not noticed: call NavigateTo
    again.
  * WaypointReached fires at each cell, PathCompleted at the goal, PathBlocked when
    the movement ends before it: there is no way, or something else has moved the
    sprite (SetPosition, a push out of a collision). OnComplete fires only on
    arrival. CancelScript or another movement command ends it without one of these.
  * It is a scripted movement, so Follow comes before it, and a movement under way
    is not saved: a loaded sprite stands still.
  * Only for movers in GRID space: sprites, not direct drawings.

DIRECT DRAWINGS AND PARTICLES (Mode A, immediate-mode)
--------------------------------------------------------------------------------
Direct drawings bypass the tile grid: construct with the render host and
either a SceneLayer (world-space, scrolls with the camera) or a View
(screen-fixed HUD), then chain fluent Set*() calls. They need no scene cell
and self-register with DirectDrawingManager (dispose to remove). A View drawing
keeps the bounds it is given, also outside the view or before the first layout;
only the picture is clipped to the view.

    DirectImage(image, host, layerOrView, bounds)   .SetScaleMode(...)
    DirectSvg(svgResource, host, layerOrView, bounds)
    DirectRectangle(color, host, layerOrView, bounds)
        .SetFilled(true).SetCornerRadius(6f).SetBorderColor(...)
        .SetStrokeWidth(6f).SetStrokeAlign(...).SetAlpha(128)
        .SetBlendMode(GfxBlendMode.Screen).PulseFill(a, b, seconds)
        .PulseBorder(a, b, seconds)
        .SetFillPattern(bitmap, scale, ...) / .ClearFillPattern()
        .SetFillImage(bitmap|image, mode, scale, offsetPx, filterQuality)
        .ClearFillImage()
    DirectLine(color, host, layerOrView, bounds).SetEndpoints(start, end)
    DirectPolyline(color, host, layerOrView, bounds, points).SetPoints(points)
    DirectPolygon(color, host, layerOrView, bounds, points).SetPoints(points)
    DirectEllipse(color, host, layerOrView, bounds)
    DirectPath(color, host, layerOrView, bounds, svgPathData).SetPathData(data)
        // all five: .SetColor(...).SetStrokeWidth(px); the last three also
        // .SetFillColor(colorOrNull) -- see GEOMETRIC SHAPES below
    TextBlock(host, viewOrLayer, bounds)
        .SetFont(GfxTypeface.FromFamilyName("..."), 16f, minSize: 14f)
        .SetColors(fore, back).SetAlignment(GfxTextAlign.Center, VerticalAlign.Center)
        .EnableWrapping().SetMaxLines(6).UseShadow().SetShadow(...)
        .UseOutline().PulseColor(...).StartTypewriter(...)/.StartWordReveal(...)
        .SetPadding(horizontal, vertical).SetSize(new Size(w, h))
        .SetText("...")   // updatable every frame (score/FPS readouts)
    DirectComposite(host, DirectDrawingMode.View)
        .Add(child1).Add(child2)      // group; has .Movement (pixel space)
        .SetOpacity/FadeTo/FadeIn/FadeOut
    ImageInstanceLayer                // many ImageInstance copies of one image;
                                      //   View mode OR SceneLayer mode
    ParticleSurface(host, layerOrView, bounds, nickname, maxParticles)
        .Emitters.Add(new ParticleEmitter {
            Position, EmitRate, LifeRange, VelocityRangeX/Y, SizeRange,
            GravityY, JitterX/Y, Color, BlendMode, ParticleSprite,
            OnSpawn = (ref Particle p) => { /* per-particle custom */ } });
        // plus Burst(emitter, count), ActiveParticleCount, GlobalEmitScale,
        // CullingMarginX for off-surface emitters

PARTICLES THAT REPEAT, for replays and tests. The same seed and the same steps
give the same particles:

    sparks.UpdatesItself = false;      // the engine no longer moves them per frame
    sparks.Restart(seed: 1234);        // empty, with Random = new SeededRandom(1234)
    sparks.Advance((float)step.DeltaSeconds);         // in each fixed step

  * Without UpdatesItself = false the seed alone is not enough: the time between
    two frames is never the same twice.
  * Use sparks.Random in OnSpawn, and change the emitters only in the fixed steps.
  * Particles is a view of the live ones; Clear() removes them.
  * SeededRandom(ulong seed) is useful for the rules of a game too: NextSingle(),
    Range(min, max), Below(count), Gaussian(). Its numbers never change, unlike those
    of System.Random, and State can be saved and set again.

TextBlock.SetPadding(float horizontal, float vertical) and
TextBlock.SetSize(Size size) are fluent setters that validate their arguments
(ArgumentOutOfRangeException for negative or non-finite padding, or a
non-positive size), invalidate the cached line layout and refresh. SetSize keeps
the drawing's current location and writes ScreenBounds in View mode,
WorldBounds otherwise.

SCROLLING A LONG TEXT. The text moves up by VerticalScrollOffsetPx pixels inside
its bounds; there is no scroll bar and no input, that is the game's part:
    float end = text.MeasureMaximumVerticalScrollOffsetPx();   // 0 = it fits
    text.VerticalScrollOffsetPx = Math.Clamp(offset + 40f, 0f, end);
A value beyond the end shows the end, so float.MaxValue keeps the newest lines of
a log or of a typewriter text in view. Give SetFont no minSize for this, or the
text shrinks to fit first. With SetMaxLines only those lines scroll. Once the
property has been set, also to 0, a text that is too tall starts with its first
line, whatever the vertical alignment is.

DirectDrawingBase.CancelReveal() stops an in-flight RevealTo animation at its
current progress and returns the drawing for chaining — the reveal counterpart
to CancelFade().

Fonts for TextBlock come from GfxTypeface or from FontManager (see FONTS AND
SVG). Custom drawables derive from DirectDrawingBase (or
DirectDrawingMovableBase for a .Movement) and override OnDraw — the GpuRender
sample's PlasmaBackdrop is the worked example.

The ParticleTest sample is the reference for particles + composites +
TextBlock; the glowing pulsing text box it animates upward is a
DirectComposite of a DirectRectangle and a TextBlock moved with
Movement.MoveBy(new Vector2(0, -500), 10f, EasingFunctions.EaseInOutQuad).
For overlapping drawings see THE ORDER IN WHICH THINGS ARE DRAWN in SCENES,
LAYERS, AND TILES.

GEOMETRIC SHAPES. DirectLine, DirectPolyline, DirectPolygon, DirectEllipse and
DirectPath draw an outline of one colour and, where they have an interior, an
optional fill. They need no artwork and are drawn at the resolution of the view:

    var range = new DirectEllipse(Color.Yellow, host, layer, new Rectangle(x, y, 192, 192))
        .SetStrokeWidth(2f).SetFillColor(Color.FromArgb(48, Color.Yellow));
    var arrow = new DirectPath(Color.White, host, view, new Rectangle(20, 20, 32, 32),
        "M 0 5 L 6 5 L 6 0 L 14 8 L 6 16 L 6 11 L 0 11 Z").SetFillColor(Color.White);

  * POINTS ARE FRACTIONS OF THE BOUNDS, from (0, 0) = upper-left to (1, 1) =
    lower-right corner, NOT pixels; a value outside 0..1 throws
    ArgumentException. Moving or resizing the bounds moves and resizes the shape.
  * Every shape stays INSIDE its bounds, the outline included. The outline width
    is in screen pixels, does not grow with the zoom, and is limited to the
    smaller side of the bounds: a level line of 4 pixels needs bounds that are at
    least 4 pixels high. The default is 1 pixel, in the colour given to the
    constructor; 0 draws no outline.
  * DirectPath takes the text of the `d` attribute of an SVG path and stretches
    it to the bounds. Use bounds of the same proportions to keep its shape.
  * They are DirectDrawingMovableBase drawings: Movement, ZOrder, Visible,
    Opacity / FadeTo and RevealTo work as for a DirectRectangle.

DIRECTRECTANGLE IMAGE FILLS. A rectangle can be filled with a bitmap or an
GfxImage instead of (or after) a solid colour:

    DirectRectangle SetFillImage(GfxBitmap bitmap, ImageFillMode mode = Stretch,
                                 float scale = 1f, GfxPoint? offsetPx = null,
                                 ImageFilterQuality filterQuality = Medium)
    DirectRectangle SetFillImage(GfxImage image, ...)     // same parameters
    DirectRectangle ClearFillImage()

  * DirectRectangle.ImageFillMode: Stretch (fill, ignore aspect), Fit (whole
    image inside, aspect kept), Fill (cover, aspect kept, overflow clipped),
    Center (native size, centred, clipped), PixelPerfect (largest whole-number
    scale that fits, never below native size), Repeat (tiled).
  * `scale` and `offsetPx` apply to Repeat only. `scale` must be finite and
    greater than zero and `mode` must be a defined enum value, or the call
    throws ArgumentOutOfRangeException; a null source throws
    ArgumentNullException. A rejected call leaves the existing fill intact.
  * The fill is clipped to the rectangle INCLUDING its rounded corners, and
    setting an image fill enables filled mode.
  * The image source stays CALLER-OWNED — the rectangle never disposes it.
  * Image fill and pattern fill are mutually exclusive: setting one clears the
    other. SetFillPattern validates its scale the same way.
  * DirectRectangle and DirectImage now release their cached GfxPaint (and the
    pattern shader) deterministically in Dispose, instead of leaving them to
    the finalizer.

IMAGEINSTANCELAYER IN SCENE-LAYER MODE. Two constructors bind the layer to a
View (screen space, the original behaviour) and two to a SceneLayer (world
space), each with a plain form and a callbacks form:

    ImageInstanceLayer(host, View view, Rectangle screenBounds, string? nickname = null)
    ImageInstanceLayer(host, SceneLayer sceneLayer, Rectangle worldBounds,
                       string? nickname = null)
    ImageInstanceLayer(host, view|sceneLayer, bounds,
                       Func<Rectangle, Random, IEnumerable<ImageInstance>>? initializer,
                       Func<ImageInstance, Rectangle, bool>? shouldRecycle = null,
                       Func<ImageInstance, Rectangle, Random, ImageInstance>? recycleInstance = null,
                       Action<ImageInstance, float>? updateInstance = null,
                       string? nickname = null)

  * In SceneLayer mode the instances live in WORLD pixels, so they scroll with
    the camera and follow the layer's parallax and the view's zoom; the
    initializer / should-recycle / recycle callbacks receive WorldBounds, and
    dirty rectangles go to that layer's own refresh queue. In View mode the
    callbacks receive ScreenBounds, exactly as before.
  * ImageInstance.Bounds is world pixels in SceneLayer mode and screen pixels
    in View mode.
  * View-mode drawing now maps instance bounds INTO the destination rectangle
    rather than using absolute screen coordinates; with matching origins and
    equal sizes (the ordinary case) the output is identical, and a letterboxed
    or scaled destination now renders correctly.
  * Change Instances on the engine thread only: they are painted there, on both
    tiers.

DRAW LISTS (Mode A, immediate-mode)
--------------------------------------------------------------------------------
For games that draw many short-lived things (shots, HUD text, menus, a whole
screen from game state) without creating a retained object for each: build a
list of draw commands every frame, publish it, and let one drawing paint the
last published copy. Namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists.

    var images = new DrawImageLibrary();            // shared by several lists
    var world = new DrawList(images);               // one list per drawing
    var hud = new DrawList(images);

    // once, after the scene exists (a pixel layer is the natural home):
    var layer = scene.AddPixelLayer(1280, 720);
    new DrawListDrawing(host, layer, new Rectangle(0, 0, 1280, 720), world) { ZOrder = 0 };
    new DrawListDrawing(host, host.ViewManager.Views[0],
                        new Rectangle(0, 0, 1280, 720), hud) { ZOrder = 100 };

    // every frame, on the engine thread (AfterBackgroundTasksExecute or
    // GameHostBase.OnAfterFixedUpdates):
    world.Clear();
    world.Image("kenney-space:sheet", "playerShip1_blue.png", x, y, 64, 64,
                rotation: 0, alpha: 1);             // asset key + frame name
    world.Image(frame, x, y, 32, 32);               // a tilesheet Frame
    world.Image(skImage, x, y, 32, 32, fit: DrawImageFit.Stretch);
    world.Circle(x, y, 3, GfxColors.White);
    world.Publish();
    hud.Clear();
    hud.Rectangle(640, 40, 400, 48, 0xC0101830, GfxColors.Cyan,
                  strokeWidth: 2, cornerRadius: 8);  // uint ARGB works too
    hud.Text($"SCORE {score}", 640, 40, "ui-font", 28, GfxColors.White,
             GfxTextAlign.Center);                   // FontManager key
    hud.HitRegion(640, 40, 400, 48, "pause-button");
    hud.Publish();

    // pointer input, in the same coordinates:
    var hit = hud.Published.HitTest(pointerX, pointerY);   // DrawHitRegion?
    if (hit?.Id == "pause-button") { ... }

  * Commands: Image (GfxImage, Frame, or asset key + frame name; tint
    multiplies its colors), ImageRegion (a part of a GfxImage), ImageTarget (a render target, below), Rectangle
    (fill, outline, corner radius; centre + size, or an GfxRect), Circle and
    Ellipse (fill and/or outline), Line, Polyline (open, corners joined),
    Polygon (fill and/or outline; any outline that does not cross itself,
    convex or concave), Text (one line; FontManager key or GfxTypeface; size,
    color, GfxTextAlign Left/Center/Right at X, Y = the middle of the line),
    TextBox (a paragraph, below). Every command takes alpha (0..1); images,
    rectangles, ellipses and text take a clockwise rotation in degrees about
    their point. Outlines are centred on the edge. Images fit their box keeping
    their aspect (DrawImageFit.Contain, the default) or stretch to it. Commands
    are drawn back to front in the order added. DrawCommand.ForImage/
    ForRectangle/... + DrawList.Add(command) build the same thing by value; keep
    a ForPolygon or ForPolyline command whose points do not change and Add it
    every frame, because the list methods copy the points.
  * A position, size or angle that is not finite (0 / 0 in the game's
    arithmetic) is not added; it is counted in SkippedCount and logged once.
  * Coordinates: world pixels for a scene-layer drawing, screen pixels for a
    view drawing (as ParticleSurface). Painting is clipped to the drawing's
    bounds and scales with the camera zoom.
  * Publish() copies the list into an immutable DrawListSnapshot (numbered
    1, 2, 3, ...) and makes it DrawList.Published (latest wins). The builder
    keeps its contents until Clear(). Published is safe to read from any
    thread; every other DrawList member belongs to the building thread.
  * Pictures and typefaces are resolved when the command is ADDED, on the
    building thread: an asset key goes through DrawImageLibrary (a sheet in
    TilesheetRegistry of that name, else GameAssetProviderRegistry.
    LoadTilesheet; the frame name is a region, its first tile is the picture;
    no frame name = the default region, a whole loose picture), a typeface
    key through FontManager.Instance.Get (an unknown key throws
    KeyNotFoundException). The published commands carry the GfxImage and
    GfxTypeface themselves.
  * DrawImageLibrary remembers every lookup. A key or frame it cannot find
    draws nothing, is listed in Missing ("key" or "key / frame") and is
    logged ONCE as a warning with the closest real names; it never throws
    mid-frame. Preload(assetKey, frameNames) at load time finds spelling
    mistakes before the first frame; AddTilesheet(key, sheet) and
    AddImage(key, frameName, image) register pictures the game loaded itself.
  * DrawListDrawing(host, SceneLayer|View, bounds, DrawList list) or
    (..., Func<DrawListSnapshot?> source) — the second form paints whatever
    snapshot the function returns (a game that publishes world and HUD lists
    together in one record of its own passes two selectors). Update (engine
    thread) takes the latest snapshot as Current and marks the drawing dirty
    when it changed, so the CPU tier's dirty-rectangle path repaints it while
    the game keeps publishing and leaves it alone when it stops. Both tiers
    paint Current. FilterQuality defaults to ImageFilterQuality.Low (linear, no
    mipmaps). It is an ordinary direct drawing: ZOrder, Visible, Opacity,
    FadeTo, Dispose.
  * Keep every picture, tilesheet and font a published list uses alive while
    it is published (they stay caller-owned; nothing here disposes them). A
    RenderTarget is the exception: disposing one is safe at any time.
  * Two lists are published one after the other. When they are built on another
    thread than the engine's, a frame can pair one list's frame N with the
    other's frame N+1; when that matters, publish both in one object and use the
    Func source form.
  * Unit tests that build draw lists (a game's painter tests) need the native
    Skia library, because image and text commands carry real GfxImage and
    GfxTypeface objects: a test project references the
    CodeBrix.GraphicsCore.<platform> package of its machine, since only an
    application head brings the native library with it.

  TRANSFORMS, CLIPS, BLEND MODES apply to the commands after them:
    hud.PushTransform(Matrix3x2.CreateRotation(angle, centre));  // System.Numerics
    hud.PushClip(new GfxRect(left, top, right, bottom));         // a scrolled panel
    ...
    hud.PopClip(); hud.PopTransform();
    hud.SetBlend(DrawBlendMode.Additive);   // light, glow; Multiply: shade; Alpha: back
  * Both nest, and they are two separate stacks. The transform pushed last is
    the innermost (applied first). A clip lies in the transforms of its moment,
    is cut to the clips already pushed, and is always upright: under a rotation
    it is the box around the turned rectangle.
  * Hit regions follow them: a region is the upright box around what is drawn,
    cut to the clips. One that is clipped away is not added.
  * Under Multiply the alpha of a color or command does not weaken the effect
    (use a lighter color); a transparent part of a picture leaves what is under
    it. Alpha 0 still draws nothing. Blending is done on the colors as they
    are stored (sRGB), like all 2D drawing of the engine.
  * Every list starts without any of them, and a push that is never popped ends
    with its list. A pop without a push does nothing.

  TEXT IN A BOX: wrapped, aligned, limited, measured.
    var laid = hud.TextBox(story, left, top, width, "ui-font", 18, GfxColors.White,
                           GfxTextAlign.Left, maxHeight: 200, shrinkToFit: 10);
    hud.HitRegion(laid.Bounds(left, top), "story");
  * (left, top) is the TOP-LEFT corner of the box, and the default alignment is
    Left; Text is placed by the middle of its line and centred. Rotation turns
    about the corner.
  * Lines break at \n and wrap after spaces; breakAnywhere: true is for scripts
    written without spaces. maxLines and maxHeight cut the rest. shrinkToFit is
    the smallest allowed size: the text becomes as large as it can be, up to
    size, with all of it in the box. lineSpacing multiplies the distance of the
    lines. A word wider than the box is broken inside itself; there is no
    hyphenation, no full justification and no fallback font.
  * The returned TextBoxLayout tells the result: Lines (TextStart, TextEnd, X,
    Baseline, Width, BrokenInsideWord), Size, Height, ContentWidth, LineHeight,
    Ascent, Descent, Fits, Truncated, TextEnd (where the cut is),
    MissingCharacters; Bounds(x, y), LineBounds(line, x, y), InkBounds(x, y).
    TextBoxLayout.Create(...) makes one before drawing (to size a panel), and
    TextBox(laid, x, y, color) draws it. Layouts of the same text are remembered,
    so a list may ask for them every frame.

  RENDER TARGETS: a RenderTarget is a picture of a fixed size that lists draw
  into and then show like an image: a light map, a mini-map, a panel drawn once,
  a small picture shown large for a coarse-pixel look.
    var light = new RenderTarget(320, 180);          // up to RenderTarget.MaxDimension
    // every frame:
    world.BeginTarget(light, clear: ambientColor);   // null: draw over what it holds
    world.SetBlend(DrawBlendMode.Additive);
    world.Circle(lampX / 4, lampY / 4, 30, GfxColors.White);   // in the target's pixels
    world.EndTarget();
    world.SetBlend(DrawBlendMode.Multiply);
    world.ImageTarget(light, 640, 360, 1280, 720, fit: DrawImageFit.Stretch);
    world.SetBlend(DrawBlendMode.Alpha);
  * Between BeginTarget and EndTarget nothing is pushed and the blend mode is
    Alpha; what was in force before is back afterwards. Targets may nest. A
    target cannot be drawn into itself (left out, logged once).
  * A target keeps its picture until it is drawn into again. The part for a
    target is carried out ONCE per published list, when a DrawListDrawing takes
    that list (also a hidden one), before anything of the frame reaches the
    screen. An image in the same list shows what the commands before it drew; an
    image in another list shows the newest picture. When one list draws a target
    and another shows it, the other can be one frame behind: put both parts in
    one list when that matters.
  * Without any drawing: target.Draw(list.Publish(), clear) draws a list into the
    target at once, for example at load time or in a 3D game.
  * For everything that is not a list: DrawTo(canvas, rect, alpha) on any thread,
    for example in an ISceneOverlay of a GameScene3D; ToImage() (a copy, the
    caller disposes it) for a DirectImage; ToBitmap() for
    TilesheetRegistry.Instance.LoadFromBitmap(name, bitmap), so that sprites and
    tiles show it.
  * It is drawn by the CPU on both render tiers, holds no GPU memory of its own
    and survives a lost graphics device. Under GpuRendering each new picture is
    uploaded: a target that changes every frame should be small (a quarter of the
    screen size is plenty for light); one that changes rarely may be large.
  * Resize makes it transparent until it is drawn into. Dispose it when the game
    no longer needs it; lists that still name it draw nothing for it.

LIGHTING (Mode A)
--------------------------------------------------------------------------------
Two independent halves, usable together or alone: LIGHTS that ADD glow, and
DARKNESS OVERLAYS that subtract it and are punched through by reveal sources.
Everything draws through the backbuffer canvas, so both work on CpuRendering
and GpuRendering.

    DirectRadialLight(Color lightColor, RenderSurfaceHostBase host,
                      SceneLayer sceneLayer, PointF centerWorldPx,
                      float radiusWorldPx, string? nickname = null)
        CenterWorldPx, RadiusWorldPx, LightColor, Intensity, EffectiveIntensity,
        BlendMode (GfxBlendMode, Screen for a torch), HotspotRadiusRatio,
        MidpointRadiusRatio, MidpointIntensityRatio, IsAntialias,
        FlickerEnabled, FlickerAmount, FlickerRefreshHz, Blockers, event Changed;
        fluent MoveTo(centerWorldPx) / SetRadius(r) / SetIntensity(i)

    DirectLightLayer(RenderSurfaceHostBase host, SceneLayer sceneLayer)
        the logical owner of a group of lights on ONE layer:
        AddTorchLight(PointF centerWorldPx, float radiusWorldPx,
                      Color? color = null, string? nickname = null),
        Remove(light), Clear(), Lights, DefaultZOrder (10,000), Blockers,
        events LightAdded / LightRemoving; IDisposable

    DirectDarknessOverlay(host, View view, SceneLayer projectionLayer,
                          string? nickname = null)
        a VIEW-mode darkness quad over the whole viewport (player vision, fog of
        war). It needs the projectionLayer to map world points to screen.
    DirectSceneLayerDarknessOverlay(host, SceneLayer sceneLayer,
                                    Rectangle worldBounds, string? nickname = null)
        the SCENE-LAYER sibling: a world-bounded darkness region
        (DarknessWorldBounds) that scrolls with its layer and is visible to
        every view looking at that part of the world (swamp fog, a dark room).
        It refuses lights that belong to a different layer.

    Both overlays share the same surface:
        DarknessColor, DarknessOpacity, InnerClearRadiusRatio,
        MidpointRadiusRatio, MidpointStrength, RevealSources
        RevealSource AddRevealSource(PointF centerWorldPx, float radiusWorldPx,
                                     string? nickname = null)
        RevealSource TrackLight(DirectRadialLight light, ...)
        void TrackLightLayer(DirectLightLayer lightLayer, ...)
        bool UntrackLight(light);  bool RemoveRevealSource(source);  ClearRevealSources()
        fluent SetDarknessColor / SetDarknessOpacity / SetInnerClearRadiusRatio /
               SetMidpointRadiusRatio / SetMidpointStrength
               (+ SetDarknessWorldBounds on the scene-layer overlay)

A torchlit room, end to end:

    var lights = new DirectLightLayer(host, dungeonLayer);
    var torch  = lights.AddTorchLight(new PointF(520, 320), 110f, nickname: "torch-01");
    torch.FlickerEnabled = true;

    var darkness = new DirectDarknessOverlay(host, mainView, dungeonLayer, "dungeon-darkness")
                      .SetDarknessColor(Color.Black)
                      .SetDarknessOpacity(190);
    darkness.TrackLightLayer(lights);       // every present and future light carves a hole
    torch.MoveTo(playerWorldCenterPx);      // glow and reveal move together

  * Tracking is IDEMPOTENT per light and per light layer. To change a tracked
    light's radiusScale / intensityScale / trackIntensity, UntrackLight first,
    then TrackLight again. A tracked light that is disposed drops its hole.
  * Lights default to ZOrder 10,000 (DirectLightLayer.DefaultZOrder) and
    overlays to 20,000, so darkness composites over the lights.
  * Flicker is pause-safe: a flickering torch does not jump phase across
    Engine.Pause() / Resume().

WALLS THAT BLOCK LIGHT. Without more, a light shines through everything. Say
which places block light, and glow and cleared darkness both end at the walls:

    DirectLightBlockers(SceneLayer sceneLayer,
                        Func<SceneLayerTile, bool>? tileRule = null)
        TileRule, RefreshTiles()
        RectangleBlocker AddRectangle(RectangleF worldBounds)
            WorldBounds, Enabled
        RemoveRectangle(blocker), Rectangles
        float? FaceDepthPx      how far light goes into a wall; null = one tile
        float SourceSizePx      radius of the flame in world pixels: how soft the
                                edges of shadows are; 4 by default, 0 = sharp

    lights.Blockers = new DirectLightBlockers(actorLayer,
        tile => isWall[tile.GridCoordinatesAbs.X, tile.GridCoordinatesAbs.Y]);

    // a door that opens and a wall that falls
    var door = lights.Blockers.AddRectangle(new RectangleF(448, 352, 32, 128));
    door.Enabled = false;
    isWall[14, 9] = false;
    lights.Blockers.RefreshTiles();

  * Where to set it: DirectLightLayer.Blockers for all its present and future
    lights, DirectRadialLight.Blockers for one light, RevealSource.Blockers for
    a reveal source that tracks no light (what a player sees). A tracked reveal
    source follows its light; do not set it there.
  * The tile rule is asked once per tile when it is set, and its answers are
    kept. When the game changes what the rule looks at, call RefreshTiles();
    without it the light does not change. Rectangles need no such call.
  * WALL FACES ARE LIT: light goes into a wall, straight in from the lit face,
    by one tile or FaceDepthPx, never deeper than the blocker itself and never
    out on the other side. Only the stretch of a face that the light sees is
    lit. A pillar of one tile is lit all over; the shadow begins behind it. The
    corner tile of a room is lit when both walls that meet there are. Walls that
    touch only at a corner let nothing through.
  * A LIGHT INSIDE A WALL (a sconce on a wall tile) lights its own tile and
    shines out of every side of it that has no other blocker beside it. In a
    wall between two rooms that is both rooms. To light one room, put the center
    of the light just in front of the wall, a pixel outside of its tile. A light
    with blockers on all sides lights only its own tile.
  * The walls may be on another layer than the lights when both layers have the
    same Parallax; otherwise setting Blockers throws an ArgumentException, and
    when a Parallax is changed later the light ignores the blockers. Origin,
    tile size, tiles that are not square, zoom and wrapping are all respected.
  * TILES BLOCK LIGHT ONLY ON ORTHOGONAL LAYERS. On isometric, hexagonal and
    oblique layers a tile rule throws a NotSupportedException; use AddRectangle
    there (world pixels, always parallel to the axes).
  * SOFT EDGES: a flame is not a point, so the edge of a shadow is narrow at the
    corner that throws it and becomes wider with the distance from it. The
    larger the light and the nearer it is to the corner, the wider. SourceSizePx
    is the radius of the light itself, not how far it shines:
        lights.Blockers.SourceSizePx = 6;       // all lights with these blockers
        lantern.SourceSizePx = 2;               // one light; null = as its blockers
        source.SourceSizePx = 0;                // a RevealSource that tracks none
    A tracked reveal source takes over the size of its light, so glow and
    darkness have the same edge. 2 to 4 suits a torch in tiles of 32 pixels; a
    pillar thinner than the light is wide throws a shadow that fades away behind
    it. Nothing comes through a wall at any size: a light that touches a wall is
    moved off it for its shadows, and in a gap narrower than the light it
    counts as smaller. 0 gives sharp, antialiased edges.
  * There is no reflected light, and there are no blockers of other shapes.
    Sprites block no light by themselves: give a rectangle their bounds.
  * COST: the lit area of a light is computed when the light is drawn after it
    was moved, or after a blocker near it has changed; with soft edges it takes
    a fraction of a millisecond, growing with the reach of the light and the
    number of wall edges in it, with sharp ones some microseconds. A light and
    the reveal sources that track it share one computation. Lights that stand
    still are not computed again, not even when they flicker, but each keeps an
    image of its shadows. So many lights that MOVE at the same time are what
    costs: give those a SourceSizePx of 0 when it matters, first of all with
    CpuRendering. A light with no blocker in reach is drawn exactly as one
    without Blockers.
  * Blockers are not part of the engine state, like the lights themselves: make
    both again after loading a saved game, on the loaded layers.

DISPLAY EFFECTS (Mode A)
--------------------------------------------------------------------------------
Presentation-level transitions over a whole View or a whole SceneLayer, driven
by the render surface host. Effects change PRESENTATION only — they never move
world objects, alter collision geometry, or change a layer's origin.

    host.Effects                              -- EffectsManager on RenderSurfaceHostBase
        TEffect Run<TEffect>(View target, TEffect effect)
        TEffect Run<TEffect>(SceneLayer target, TEffect effect)
        void Cancel(DisplayEffect effect);  void CancelAll()
        ReadOnlyCollection<DisplayEffect> ActiveEffects

    // fade the HUD view in over 400 ms, then wipe the map layer away
    host.Effects.Run(hudView, new FadeInEffect(0.4f));
    host.Effects.Run(mapLayer, new EraseEffect(EffectDirection.FromLeftToRight, 0.8f));

The effect types (namespace CodeBrix.GameEngine.Effects):
    FadeInEffect(float durationSeconds, EasingKind easing = Linear)      view or layer
    FadeOutEffect(float durationSeconds, EasingKind easing = Linear)     view or layer
    SlideInEffect(EffectDirection, float durationSeconds,
                  EasingKind easing = EaseOutCubic)                      view or layer
    SlideOutEffect(EffectDirection, float durationSeconds,
                  EasingKind easing = EaseInCubic)                       view or layer
    FillEffect(EffectDirection, float durationSeconds,
               EasingKind easing = Linear)                               view or layer
    EraseEffect(EffectDirection, float durationSeconds,
               EasingKind easing = Linear)                               view or layer
    ZoomInEffect(float targetZoom, float durationSeconds)                VIEW only
    ZoomOutEffect(float targetZoom, float durationSeconds)               VIEW only
    EarthquakeEffect(float durationSeconds, float intensityPx = 8f,
                     bool decay = true, int? randomSeed = null)          VIEW only

    EffectDirection: None, FromLeftToRight, FromRightToLeft, FromTopToBottom,
        FromBottomToTop, FromTopLeftToBottomRight, FromTopRightToBottomLeft,
        FromBottomLeftToTopRight, FromBottomRightToTopLeft

The concrete types sit under four public abstract bases — FadeEffect (FadeIn /
FadeOut), SlideEffect (SlideIn / SlideOut), WipeEffect (Fill / Erase) and
ZoomEffect (ZoomIn / ZoomOut) — all deriving DisplayEffect. The constructors of
the bases, DisplayEffect's included, are `private protected` (the sealed
concrete effects such as FadeInEffect have public ones), so the set of effect
types is CLOSED: use the bases for type tests and pattern matching, not for
subclassing. They also carry the read-back properties:

    SlideEffect.Direction        EffectDirection, get-only
    WipeEffect.Direction         EffectDirection, get-only
    ZoomEffect.TargetZoom        float, get-only
    EarthquakeEffect.IntensityPx float, get-only
    EarthquakeEffect.Decay       bool, get-only

Every DisplayEffect carries Id, DurationSeconds, Easing, Status
(EffectStatus: Pending -> Running -> Completed | Cancelled), Progress, the
events Completed and Cancelled, and Cancel().

RULES WORTH KNOWING:
  * ONE EFFECT PER TARGET PER CHANNEL. The channels are Transform (slides,
    earthquake), Opacity (fades), Reveal (fill/erase) and Zoom. Running a
    second effect on the same target+channel REPLACES the first WITHOUT
    restoring its state, so the new effect continues from the value the old one
    had reached. Cancel / CancelAll / disposing the host DO restore the state.
  * An effect INSTANCE runs once. Construct a new one for the next run.
  * An effect whose target the host no longer owns (a removed view, a layer of
    a scene that has been unbound) is dropped silently.
  * A view running a presentation effect no longer CLIPS the views beneath it,
    so a translucent, wiped or slid view reveals what is below.
  * While ANY view-level effect is running, the CPU dirty-rectangle
    optimisation is suspended for its duration and the surface is recomposed in
    full each frame. Layer-only effects keep dirty-rect rendering.
  * View-mode direct drawings shift with their view's effect offset.
  * Effects advance on the FOREGROUND (render) cadence, so Engine.Pause()
    freezes one mid-effect and Resume() shifts its time baseline — nothing
    bursts to completion across a pause.
  * ZoomInEffect / ZoomOutEffect delegate the animation to
    Viewport.ZoomToOverDuration; the effect owns lifecycle only, and View.Update
    still drives the zoom.

INTRODUCTION, PAUSE AND END SCREENS (both modes)
--------------------------------------------------------------------------------
    using CodeBrix.GameEngine.Screens;         // the screens, in the core
    using CodeBrix.GameEngine.Host.Screens;    // GameScreenView, the control

Three kinds of screens every game needs, ready to use with the controller, the
keyboard, the mouse and touch. They are opt-in. Put the view over the picture
of the game, in the same cell of the page:

    xmlns:screens="using:CodeBrix.GameEngine.Host.Screens"
    <Grid>
        <rendering:GameSurfaceCanvas x:Name="Surface" />
        <screens:GameScreenView x:Name="ScreenView" />
    </Grid>

    var screens = new GameScreens(Engine.Instance);
    ScreenView.Screens = screens;

    var controls = new GameControlsTable()
        .AddActions("Walk", map.Profile, "Left", "Right", "Ahead", "Back")
        .AddActions("Call your friends", map.Profile, "Call")
        .Add("Look around", "Right stick", "Arrow keys");

    var introduction = new GameScreen("My Game")
        {
            Subtitle = "A walk in the forest",
            ButtonsHint = "Click the button, press A, or press Enter.",
        }
        .AddText("It is night, and your friends are lost.")
        .AddSection("How to play", "Find them.", "Keep the fire alive.")
        .AddControls(controls)
        .AddButton("Start the game", game.Begin);
    screens.Open(introduction);

    GameScreen pause = GameScreen.CreatePause("My Game", game.Begin);
    GameScreen end = GameScreen.CreateEnd("Everyone is home!",
        "You needed four minutes.", game.Begin);

  * Open and Close can be called on any thread, so a fixed step may open the
    pause screen when the player presses Menu. Changed comes on the thread that
    made the change; the action of a button runs on the thread of the page.
  * While a screen is open the engine is paused (PausesEngine). It goes on
    when the last screen closes, but only if the pause came from the screens:
    a game that was paused before stays paused. A window that is minimized and
    restored behind an open screen does not let the game go on.
  * Controller: left and right select, A presses, B goes back, Menu goes back
    or presses the first button, the right stick and up and down scroll.
    Keyboard: arrow keys, Enter or the space bar, Escape, page up and down.
    With ButtonsInColumn up and down select.
  * B and Escape do something only when the screen has a BackButton;
    CreatePause sets it to "Go on".
  * A press acts when it ends and only once. The press that opens a screen does
    nothing in it, and the one that closes it does not reach the game. If the
    game reads its InputActionMap while a screen is open (PausesEngine off),
    put the map into GameScreens.GameControls.
  * The action of a button runs before the screen closes, while the engine is
    paused. Do not wait for the engine thread in it.
  * A screen opened over another one (KeepsScreenOpen on the button) gives the
    other one back when it closes.
  * Long texts scroll, the buttons stay in view, and a row of buttons becomes a
    column in a narrow window. The buttons never take the keyboard focus.
  * GameScreens.Style (or GameScreen.Style) has the font, colours, sizes and
    corners; GameScreen.MaxWidth the width.
  * The table names the buttons of an Xbox controller. For the connected one set
    Names = binding => GameControlsTable.NameOf(binding, pad.Style) before the
    lines are added; Names can also give them in another language.
  * After a change of an open screen call GameScreens.Refresh.
  * The title and the line under it stand on the left. GameScreenStyle
    .CentersTitle puts them in the middle; at the bottom of the page the title
    is always in the middle.
  * GameScreenView.Screens can be bound: Screens="{Binding Screens}".
  * To change the texts of an open screen, for example when another controller
    is used, change its Parts on the thread of the page and call Refresh. Do not
    open a new screen for it: a button held down at that moment would not count.

There are no screens for settings, saves or high scores.

SPLASH AND HUD COMPONENTS (Mode A)
--------------------------------------------------------------------------------
Two ready-made DirectComposite subclasses, so common game furniture does not
have to be rebuilt per game.

SPLASHOVERLAY — a view-sized splash that fades in, holds, fades out and
disposes itself:

    static SplashOverlay? TryCreate(string imagePath | Stream imageStream,
                                    RenderSurfaceHostBase host, View view,
                                    float fadeInSeconds = 0.45f,
                                    float holdSeconds = 3f,
                                    float fadeOutSeconds = 0.45f,
                                    Action? onHolding = null,
                                    Func<Task>? onHoldingAsync = null,
                                    Action? onSplashCompleted = null,
                                    string? nickname = null)
    Image (the DirectImage), Phase (SplashPhase: Hidden, FadingIn, Holding,
    FadingOut, Completed), FadeInSeconds / HoldSeconds / FadeOutSeconds

  * TryCreate returns NULL and logs a warning when the file is missing or the
    stream does not decode, or when the host has no views — so a game can start
    without a splash instead of throwing. A negative duration throws
    ArgumentOutOfRangeException.
  * The image is drawn with ScaleMode.Fit at ZOrder int.MaxValue and
    re-stretches when the viewport's target rectangle changes.
  * onHolding / onHoldingAsync run on the engine thread when the hold phase
    starts — the place to load content behind the splash. THE HOLD ENDS WHEN
    THE HOLD TIMER AND THAT WORK ARE BOTH FINISHED, whichever is later.
  * onSplashCompleted is raised on the engine thread AFTER the fade-out and
    after the overlay has disposed itself. Start music and show the title
    screen there.
  * The hold uses an engine Timer, so it is pause-shifted like everything else.

HEALTHBAR — a world-space bar that tracks a sprite:

    HealthBar(RenderSurfaceHostBase host, Sprite target, float maxValue,
              Size? size = null, Point? offsetPx = null, string? nickname = null)
    HealthBar(RenderSurfaceHostBase host, SceneLayer sceneLayer, Sprite target,
              float maxValue, int width, int height, int offsetY = 0,
              string? nickname = null)
    Target, Value, MaxValue, Fraction, BarSize, OffsetPx,
    FillColor / WarningColor / CriticalColor, WarningFraction / CriticalFraction,
    UseThresholdColors, TrackBoundsWorld, FillBoundsWorld
    HealthBar(RenderSurfaceHostBase host, SceneLayer sceneLayer, PointF anchorPx,
              float maxValue, Size? size = null, Point? offsetPx = null,
              string? nickname = null)
    HealthBar(RenderSurfaceHostBase host, SceneLayer sceneLayer,
              Func<PointF> anchorProvider, float maxValue, Size? size = null,
              Point? offsetPx = null, string? nickname = null)
    fluent SetValue(v), SetFillColor(c), SetTrackColors(background, border),
           SetThresholdColors(warning, critical), SetThresholds(warningFraction,
           criticalFraction), Show(), Hide(), SetAnchor(PointF); RefreshPosition()
    AnchorPx, HasAnchorProvider; Target is null for an anchored bar

  * It is a SceneLayer-mode composite of two DirectRectangles (track + fill,
    StrokeAlign.Inside on the track), centred above its target with OffsetPx,
    and it follows the sprite's SpriteMoved event.
  * Threshold colours are OPT-IN: set UseThresholdColors (or call
    SetThresholdColors) to have the bar switch to warning/critical colours.
  * It disposes itself with its target sprite. maxValue must be greater than
    zero and the bar big enough to draw, or the constructor throws
    ArgumentOutOfRangeException.
  * No sprite to follow (a game that draws its own entities)? Anchor the bar
    to a WORLD-PIXEL point on any layer, a pixel layer included: it is centred
    horizontally on the anchor and sits DefaultGapPx (6) above it, so the
    anchor is the top-centre of whatever the bar labels. Move a fixed anchor
    with SetAnchor(point) (throws InvalidOperationException on a sprite bar),
    or pass a Func<PointF> provider: the bar reads it once at construction and
    then once per RENDERED frame on the engine thread (keep it cheap), and
    repositions only when the point moved. SetAnchor drops a provider.

3D SCENES (both packages; needs neither mode A nor mode B)
--------------------------------------------------------------------------------
A game can show a real 3D world with lights, shadows, animated characters and
a sky. The parts are in two namespaces:

    using CodeBrix.GameEngine.Graphics3D;       // scene, models, camera, ground
    using CodeBrix.GameEngine.Host.Graphics3D;  // Game3DView, the XAML control

Everything but the control is in the engine core, without a UI type: write the
scene there, in the library of the game, and only the page belongs to the
platform. A 3D scene needs no render surface and no 2D Scene; the engine runs
with Engine.Start() and gives the fixed steps, input, sound and saves.

THE PAGE
    xmlns:game3d="using:CodeBrix.GameEngine.Host.Graphics3D"
    <game3d:Game3DView Scene="{Binding Scene}" />

Game3DView draws one picture with each frame of the page, so movement is even.
Elements inside it are shown over the picture. IsPaused stops drawing and keeps
the last picture; TargetFrameRate limits the rate (0 = every frame of the page).

THE SCENE
Derive from GameScene3D. Put things into Objects once and move them in OnUpdate:

    public sealed class RaceScene : GameScene3D
    {
        private readonly StepFeed<RaceState> _feed;
        private readonly Character3D _hero =
            new("Models/hero.glb") { Height = 1.2f };

        public RaceScene(StepFeed<RaceState> feed)
        {
            _feed = feed;
            Sky = new ProceduralSkyOptions();
            FollowCamera = new FollowCamera { Distance = 7f };
            Objects.Add(_hero);
            Objects.Add(new SceneObject("Models/tree.glb")
            {
                Place = new Vector2(3f, 8f), Height = 5f,
                Clearance = CameraClearance.Fade,
            });
        }

        protected override void OnUpdate(float seconds)
        {
            if (_feed.Newest is not { } steps)
                return;
            float amount = steps.AmountNow();
            _hero.MoveBetween(
                steps.Previous.Hero, steps.Current.Hero, amount);
            FollowCamera!.Target = _hero.Position;
        }
    }

  * The order of one picture: OnUpdate, the camera and what it fades,
    OnPrepare, SceneEffect.Update, then the pass: OnDrawFirst, OnDrawModels and
    the Objects, the sky, OnDrawBlended, SceneEffect.Draw. Bloom and tone
    mapping follow. ISceneOverlay draws last, in 2D, in the full size of the
    window.
  * OnPrepare knows the camera: move a light that goes with the camera there.
  * Settings: Lighting, Sky, ShowsSky, BackColor, Bloom (null = off), Exposure,
    ToneMapping, Samples (4 or 1), SunShadows, PictureScale.
  * Mood = a LightMood (see READY-MADE 3D EFFECTS) sets the sky, the main light,
    Exposure and the bloom for each picture, and a SkyLightsEffect of the scene
    follows it. Blend two moods with SetBetween in OnUpdate for an evening.
  * PictureScale draws fewer pixels on a slow machine and more on a fast one.
    Lowest and Highest limit it; IsAdaptive = false gives always Highest.
  * SunShadows moves the shadowed box with Camera.Target. Make Reach as small as
    the game allows: a smaller box has sharper shadows.
  * IsPaused = true stands the 3D world still (characters, effects, camera) and
    goes on drawing it. OnUpdate is still called, with 0 seconds.

COORDINATES. Y is up and the ground is X/Z; the unit is the metre. A place on
the ground is a Vector2 (X, Z). Heading 0 looks along +Z and heading pi/2 along
+X; Headings converts (Direction, Right, Of, Turn, Between, At, Under). A model
is expected to look along +Z.

THE DEVICE CAN GO AT ANY TIME
A driver restart, and also a page that leaves the window, takes the graphics
device away. When there is a device again, these come back BY THEMSELVES: every
SceneObject and Character3D in Objects, their models from a file, a stream or
ModelSource.Create, Sky, the effects, and every setting of the scene. These do
NOT: what the game made itself in OnLoad (OnLoad is called again, make it
there), and a model given with ModelSource.FromModel, which belongs to the game.
Never keep a Model or ModelInstance in a field over a loss; ask Models.Get.

MOVEMENT BETWEEN THE FIXED STEPS
Rules run in Engine.FixedUpdate, pictures are drawn in between. StepFeed<T>
hands the last two states over, also from one thread to another:

    private void OnFixedUpdate(FixedUpdateStep step)
    {
        _state = _rules.Step(_state, step.DeltaSeconds);
        _feed.Publish(_state, step);
    }

  * T must be a class that does not change any more (a record). Publish a new
    one for each step.
  * After a teleport, a respawn or a new level: Publish(state, step,
    isJump: true). Nothing is drawn between the old place and the new one.
  * A state outside the steps (in a menu or a pause): Show(state).
  * GroundPose is a position with heading, speed and height. GroundPose.Between
    takes the shorter way round, and can refuse to go over a large distance.

MODELS
A SceneObject takes the name of a game file (see GameFiles), a stream, code or a
Model. Each file is loaded once, however many things show it.

    new SceneObject("Models/rock.glb") { Height = 1.5f }
    new SceneObject(ModelSource.FromStream("rock", OpenRock)) { Size = 2f }

  * .glb and .gltf. Pictures and buffers in files of their own are read through
    GameFiles too, from beside the model, and models of a kit share them.
  * Height is the wanted height in metres, Size the wanted largest side; the
    foot of the model stands at Position. Transform replaces all of that.
  * The first use loads the model, which takes a moment. Call
    Models.Preload(...) in OnLoad for what appears during the game.
  * A model that is missing throws FileNotFoundException with the missing name.
  * IsBackground = true is for the ground: it is drawn last, where nothing else
    is. NeverCull = true is for what is always in the picture.

CHARACTERS
Character3D plays the clips of its model by name and fades between them:

    hero.Moves = new CharacterMoves("Idle", "Walking", "Running");
    hero.Speed = 2.5f;                  // MoveTo and MoveBetween set it too
    hero.PlayOnce("jump");              // then back to the moves
    hero.Clip = "dance";                // until Clip = null
    hero.Carry(lamp, new Vector3(0.4f, 0.5f, 0.7f));  // right, up, ahead

  * Standing, walking and running follow from Speed, and the pace of the feet
    too. Set the strides of CharacterMoves (metres in one second of the clip)
    when the feet slide. IsRunning chooses between walking and running by hand.
  * A clip the model does not have is no error: the character goes on with what
    it has. Set Moves = null for a model without moves.
  * A carried thing is drawn with its character; do not put it into Objects.

THE FOLLOWING CAMERA
FollowCamera stays behind Target. The game sets Target, Heading, Pitch and
Distance; the limits are Lowest/HighestPitch and Nearest/FarthestDistance.

  * SmoothSeconds makes it softer; call Jump() after a teleport. Leave it at 0
    when Target is already drawn between two steps.
  * IsOrbiting goes slowly round the target, for a title or an end screen.
  * Things with Clearance = Fade become transparent where they hide the target
    and disappear near the camera. HideWhenNear is for grass. Both are off by
    default. NearClearance, HideWidth, FadeWidth and FadedAlpha adjust it.

THE GROUND: WALLS, FREE PLACES AND WAYS
GroundWorld needs no graphics device, and the same calls give the same results,
so rules with it can be tested and repeated:

    GroundWorld world = GroundWorld.Round(30f);      // or Rectangle(size)
    world.Add(GroundObstacle.Circle(new Vector2(3f, 8f), 0.5f));
    world.Add(GroundObstacle.Box(at, new Vector2(4f, 2f), heading));

    position = world.Walk(position, way, radius: 0.35f);

    var rules = new GroundPlaceRules
    {
        Radius = 0.6f, Nearest = 8f, Others = places, DistanceToOthers = 4f,
    };
    var random = new Random(7);
    if (world.TryFindPlace(random, rules, out Vector2 place))
        places.Add(place);

    IReadOnlyList<Vector2> path = world.FindPath(position, goal, radius: 0.35f);

  * Walk slides along what is in the way and never jumps over a thin wall.
    PushOut brings somebody who stands in a thing to a free place.
  * FindPath gives the corners of the way, from the start to the goal, or an
    empty list. Each call is a search, and the first one after a change of the
    obstacles takes longer: do not call it for everybody in each step.
    PathCellSize must be smaller than the narrow ways of the world.
  * IsWayFree answers whether something stands between two places.
  * WalkedTrail lets followers walk where their leader walked: Add(position) in
    each step, then Behind(leader, distance).
  * GroundModel.Disc and GroundModel.Rectangle make the ground itself, with a
    colour for each place; Noise and SmoothStep help with the colours.

TESTING A SCENE WITHOUT A WINDOW
GameScene3D has the entry points a view uses: Load(context), Render(frame,
target, seconds), DrawOverlays(canvas, size) and Unload(context). With
GraphicsContext.TryCreate, CreateHeadlessTarget and ReadRgba a test can draw a
scene and look at its pixels. Unload(context) does nothing for a context the
scene has already left.

READY-MADE 3D EFFECTS (namespace CodeBrix.GameEngine.Graphics3D.Effects)
--------------------------------------------------------------------------------
Fire, smoke, bursts, explosions of sparks, fireflies, pillars of light, rain,
snow, stars and the light of a time of day. Each effect is a SceneEffect: create it, add it to the
3D scene, change its settings at any time. The scene calls Load, Update, Draw
and Unload. Lengths are metres, colours are LINEAR (1 is white). Settings
outlive the graphics device. While the game stands still nothing moves.

    var fire = FireEffect.Campfire(new Vector3(0f, 0f, 0f));
    var torches = FireEffect.Torches(leftFlame, rightFlame);
    var smoke = SmokeEffect.Smoke(new Vector3(6f, 3f, 0f));   // a chimney
    fire.Strength = 0.4f;      // 0 = out; follows softly
    fire.ThrowSparks();        // wood was put on it

ORDER: effects are drawn in the order they were added. Add the sky lights
first, then smoke that belongs to no fire, then fires, then rain or snow.

FireEffect       Flames, sparks, a glow and a flickering light. Burns at all its
                 Places with one size and strength. WeakLook and FullLook hold
                 every number for a fire nearly out and a full one. SetColor
                 changes the whole fire (magic fire). Smoke gives it smoke of
                 its own, which rises behind the flames and stays dark there:
                 new FireEffect(place) { Smoke = new SmokeEffect(above) }.
                 Do not add that smoke to the scene as well.
SmokeEffect      Smoke(place) or Steam(place). Strength, Wind, Opacity. Lit by
                 the sun or moon and SceneLighting.AmbientColor; not by lamps.
BurstEffect      Add it once, call Burst(place) whenever something is found or
                 hit. Up to 32 at once, each with a flash that lights the scene.
SparkExplosionEffect
                 A bang that harms nothing. Add it once, call Explode(place).
                 A flash and a ball of fire, sparks that shoot out (Reach,
                 Force), hang in the air (HangSeconds) and then float up in
                 swirls (RiseSpeed, Swirl, Sway, Twinkle). FloatingPart = 0
                 leaves only sparks that fall and go out; SetColor makes it
                 magic. Set GroundHeight so that sparks bounce on flat ground.
                 An explosion keeps the settings it began with. It moves no
                 object and makes no sound: that is up to the game.
DriftingLightsEffect
                 Fireflies around its Places. They glow but light nothing.
LightPillarEffect
                 Shows the way from far away, also through trees. HiddenWithin
                 and FullFrom hide it when the camera is near the place.
RainEffect, SnowEffect
                 Follow the camera. Strength 0..1, Wind, Count. Set
                 GroundHeight for splashes of the rain on flat ground. It rains
                 under roofs too: set Strength to 0 inside a house.
SkyLightsEffect  Stars, and the sun or the moon. Use(mood) takes them from a
                 LightMood.

PLACES: Places (EffectPlaces) may change for each picture: Add, Set, Clear, or
places[i] = newPlace. Lights and flames belong to the INDEX of a place. To take
one out and leave the others as they are, set it to new Vector3(float.NaN).

COST: flames are cheap, LIGHTS are not: every light makes the whole picture
slower. FireEffect.MostLights limits them to the places nearest to the camera,
and they come and go softly. Use ONE FireEffect with many places for torches,
not one effect for each torch.

LIGHT MOODS: LightMood.Day, Sunset, Night and Overcast each give a NEW mood whose
values may all be changed. From one to another, for each picture:

    Mood = _mood;                                // once, in the scene
    _mood.SetBetween(_sunset, _night, amount);   // 0..1, allocates nothing

Between sun and moon (IsMoon differs) the sun goes out before the moon comes up.

GameScene3D.Mood does the rest. WITHOUT the scene class, drawing by hand: call
Use(mood) of the sky lights, keep one MoodSky for each graphics
device, call Update(mood, realSeconds) before the passes, then set
lighting.Environment = sky.Environment and call mood.ApplyTo(lighting). Exposure,
BloomThreshold and BloomIntensity are for the tone mapper and the bloom. Making a
sky is slow, so MoodSky does it only when the mood has changed visibly and at
most every SecondsBetweenBuilds.

COMMON MISTAKES
  * A new LightMood.Night for each picture: it allocates. Keep the mood.
  * Overcast suits rain and snow; Day has a blue sky and a sun.
  * Seed of fire, smoke and burst is read when the effect is loaded.

SAVE / LOAD: EngineState (Mode A)
--------------------------------------------------------------------------------
EngineState (Engine.Instance.State) is a serializable snapshot of the engine's
live registries: AssetsFiles, Tilesheets, Cycles, Scenes, Sprites, and
SoundResources (State.ValueBag is deliberately NOT serialized).

    Engine.Instance.State.SaveToFile("save1.json", compress: true);
    EngineState.LoadFromFile("save1.json", compressed: true);
    EngineState.MergeFromFile("patch.json", overwriteExisting: true,
        parts: EngineStateParts.Scenes | EngineStateParts.Sprites);

WHAT ROUND-TRIPS: the full populated object graph — scenes with their layers
(tile grids, per-tile frames/visibility/flags, wrap flags, origin, parallax,
z-order, tile size, collision groups), sprites (position, layer reference,
frame, alignment/nudge/render-size, collision flag), animation cycles
(sequences, throttle, chained/self NextCycle references), the state and inputs
of sprites with a state machine, audio specs
(source, volume/pan/looping), asset-pack references, and tilesheets
(re-registered by definition). SHARED REFERENCES are preserved as identities:
a sprite's layer reference and the scene's layer entry deserialize to the SAME
instance ($id/$ref via CodeBrix.Json.Extensions reference handling). Loaded
content is fully REHYDRATED: layer collision registries/refresh queues, tile
colliders, tile->layer back-references, sprite animators/movement/colliders,
and scene<->layer event wiring are rebuilt during the load's merge step.

NOT persisted (by design): State.ValueBag and the per-tile/per-scene ValueBags
(open-ended object data), in-flight movement scripts/jiggle/pulse state
(sprites load at rest), animation playback position, and audio playback
position. A sprite with a state machine plays the animation of its state from the
beginning, or keeps its frame when that one had ended. The state machines
themselves are not saved: the save names their key, so make and register them
(AnimationStateMachine.Register) before loading. A sprite whose key is not
registered loads without one, and a warning is logged. Live wiring (devices,
streams, Skia objects) is never serialized — audio specs re-load from their
persisted source (loose file path or asset-pack entry) and re-apply
volume/pan/looping.

MECHANICS AND RULES:
  * Save writes a versioned envelope { "schema": 1, "state": {...} };
    compress = GZip. The compress/compressed flags must AGREE between save
    and load — the loader does not sniff. Pre-v1 (Newtonsoft) files are
    rejected by design.
  * LoadFromFile CLEARS the selected parts first (overwrite semantics);
    MergeFromFile merges (scenes matched by ID, sprites by Nickname, cycles/
    audio by key). Audio specs whose resource came from an asset pack apply
    their saved settings to the pack-loaded resource.
  * An ID that appears twice in a save: the last copy wins, for that ID only;
    with overwriteExisting:false a live scene/sprite of the same ID is still
    kept. A sprite the merge skips, and a live sprite it replaces, are
    disposed (their colliders leave the layer's collider registry).
  * Scene.Empty (the shared placeholder) is never listed by GetAllScenes and
    never written to a save.
  * Loading is STAGED internally: asset packs and tilesheets are registered
    FIRST, then the object graph deserializes (tile/sprite Frames resolve
    tilesheets BY NAME against the live registry during that read — this is
    why a save file's tilesheets must load with it: don't load parts:Scenes
    alone into a process that hasn't loaded the tilesheets those scenes use).
  * EngineStateParts is a flags enum (AssetsFiles, Tilesheets, Cycles,
    Scenes, Sprites, Audio, All); Tilesheets/Audio automatically pull in
    AssetsFiles they depend on. separateGtsFiles:true writes tilesheets as
    sidecar .gts files next to the save.
  * SaveToFile writes a second file in the same folder and puts it in the place
    of the old save when it is complete. A save that fails or is interrupted
    leaves the old one as it was. The same holds for AssetsFile.Save(), .gts
    files and EngineConfigurationFile.Save(). The folder must allow new files.
  * A save file mounts automatically at engine init via
    Configuration.StateFiles (List<StateFileMount>): File, IsCompressed,
    OverwriteExisting, EngineStateParts.
  * The proper hook for save-on-pause: call SaveToFile from the Paused event
    (or OnEnginePaused) — game state is quiescent there by contract. Load/
    merge likewise belongs at quiescent moments (before Start, or while
    paused), never mid-cycle from another thread.
  * EngineState.SerializerOptions is the options template (public, settable).
    It carries the EngineSaveContractResolver (namespace
    CodeBrix.GameEngine.Serialization) — the piece that makes the
    engine's model types round-trip under System.Text.Json (object contracts
    for the referenceable types, non-public-member access, deserialization
    constructors) — plus leaf converters for Frame, FrameSequence, the
    SceneLayerTile[,] grid, and CollisionGroupRegistry. If a game replaces
    SerializerOptions, keep the resolver and those converters or save/load
    breaks. Do NOT add the CodeBrix.Json.Extensions polymorphism fallback
    converter factory to these options — it would take precedence over
    reference handling.
  * Per-frame animation durations are saved as a "frameDurations" array on
    the cycle's sequence, and ONLY for a sequence that has at least one
    (untimed cycles save exactly as before). Saves written before per-frame
    durations existed load unchanged, as untimed cycles; a saved duration
    that is not positive fails the load with a JsonException.
  * A bundle read with AssetsFile.Load(Stream) has no file path, so a save
    leaves it out; a load that includes the AssetsFiles part clears it with
    the rest of the registry - load it again afterwards if still needed.
  * Custom Sprite/Tile SUBCLASSES are not round-trip-aware out of the box:
    the save contracts cover the engine's own types. A game that must persist
    a subclass should keep its persistent data in engine-visible members and
    rebuild the subclass wiring itself after load (or serialize its own data
    alongside the engine save).

FILES OF THE GAME AND FILES OF THE PLAYER (both modes)
--------------------------------------------------------------------------------
    using CodeBrix.GameEngine.Files;

GameFiles opens what the game brings with it, Engine.Storage keeps what the game
writes. The same code works on every system. Do not use
AppContext.BaseDirectory or File.* for either: an application package has no
folder for its files on every system.

GAMEFILES
    using var stream = GameFiles.OpenRead("Assets/sounds/step.ogg");
    byte[] level = GameFiles.ReadAllBytes("Assets/levels/1.bin");
    string text = GameFiles.ReadAllText("Assets/story.txt");
    foreach (string name in GameFiles.ListFiles("Assets/levels")) { ... }

  * A name starts at the folder of the application and has forward slashes.
  * Upper and lower case count on EVERY system, so a wrong name fails on the
    computer of the author and not first at the player. The error says when the
    same name in another case is there.
  * "..", a backslash, a drive, a name Windows reserves (CON, NUL ...) and a
    part that ends with a dot or a space are refused (ArgumentException).
  * ListFiles does not look into folders below. Its names can be opened.
  * GameFiles.Source can be replaced, for tests or for files from elsewhere.
  * Files that a GameFileLoader has loaded are found too; see the next part.

LOADING WITH PROGRESS, AND FILES FROM A SERVER (opt-in)
GameFileLoader loads files into memory while the game goes on. Nothing uses it by
itself. Each item is a file of the game, or a function of the game that fetches
it. THE ENGINE NEVER CONTACTS A SERVER: the game does, with its own HttpClient.

    private static readonly HttpClient Http = new() { BaseAddress = new Uri("https://game.example/files/") };
    private readonly GameFileLoader _loader = new();

    void BeginLevel()
    {
        _loader.Add("Assets/sounds/river.ogg");               // comes with the game
        foreach (var file in _level.Files)                    // comes from the server
            _loader.AddStream(file.Name, Fetch, file.Size);   // Size: if it is known
        _loader.Start();                                      // returns at once
    }

    static async ValueTask<Stream> Fetch(GameFileRequest request)
    {
        var answer = await Http.GetAsync(request.Name, HttpCompletionOption.ResponseHeadersRead, request.CancellationToken);
        answer.EnsureSuccessStatusCode();
        request.Report(0, answer.Content.Headers.ContentLength);   // the size, if the server says it
        return await answer.Content.ReadAsStreamAsync(request.CancellationToken);
    }

    void StepLoadingScreen(DrawList list)                     // in every step
    {
        GameFileLoadProgress progress = _loader.Progress;
        list.Rectangle(100, 300, 440 * progress.Fraction, 16, GfxColors.White);
        if (!progress.IsComplete)
            return;
        if (progress.Failed == 0)
            StartLevel();                                     // GameFiles.OpenRead finds them all
        else if (_playerWantsToTryAgain)                      // _loader.Failures: Name and Error
            _loader.Retry();                                  // only those that failed
    }

  * Add(name, function) is for a function that gives a whole byte[]. With it call
    request.Report(received, total) for the progress within a file.
  * The functions run on OTHER THREADS, MaximumAtOnce (6) at the same time. Do not
    touch the game in them. Everything of the loader can be used from any thread,
    and nothing of it waits.
  * Progress: Done, Failed, Total (items), BytesReceived, BytesExpected (null while
    a size is missing), Fraction, IsComplete. Fraction goes by bytes when every
    size is known and else by items, so give the sizes if you have them: a size that
    comes late can move the bar back.
  * A failed item throws nothing and stops nothing. Failures has each with its
    exception. Retry() and Retry(name) fetch again.
  * Cancel() keeps what is loaded; a later Start() goes on with the rest.
  * Code that waits: await _loader.LoadAsync(progress, token), with an
    IProgress<GameFileLoadProgress>. It throws only when it is cancelled. The event
    Completed comes on a thread of the loader: Post to the EngineDispatcher there.
  * IN FRONT OF THE OTHERS. A loaded file is found before one of the same name that
    came with the game. So a server can bring a newer one, and a file of the game
    that was loaded ahead is read from memory. Of several loaders the one started
    last comes first. ListFiles has the loaded files too.
  * MEMORY. The loaded files stay in memory only; nothing is written to the disk.
    When they have become sounds and pictures, free them: Remove(name) for one,
    Clear() for all, Dispose() for good. TakeBytes(name) hands the bytes to the
    game instead. Keep the loader while its files are needed.

GAMESTORAGE: Engine.Storage AND IGameStorage
THE ENGINE KEEPS NOTHING UNTIL THE GAME REGISTERS A STORAGE. Do it once, when the
game starts; it works before Initialize:

    Engine.Instance.Storage = LocalFolderGameStorage.Open("My Game");

Without that, every use of Engine.Storage throws a NotImplementedException that
says so. Then use it anywhere, always through the interface:

    IGameStorage storage = Engine.Instance.Storage;
    await storage.WriteJsonAsync("settings.json", settings);
    Settings settings =
        await storage.ReadJsonAsync<Settings>("settings.json") ?? new Settings();
    await storage.WriteTextAsync("note.txt", text);      // ReadTextAsync
    await storage.WriteAsync("saves/1.bin", bytes);
    byte[]? saved = await storage.ReadAsync("saves/1.bin");  // null: no such file
    foreach (string name in await storage.ListAsync("saves")) { ... }
    bool wasThere = await storage.DeleteAsync("saves/1.bin");

  * A write is complete or does not happen: the old file stays when writing
    fails. Writing throws when it fails.
  * ReadTextAsync and ReadJsonAsync give null for a missing file AND for one
    whose content is damaged; the latter is also in the log. Start with defaults
    then. (A value type gives its default.)
  * Everything that reads throws when the storage itself fails: no connection, no
    permission, no storage registered. IF READING THROWS, DO NOT SAVE OVER IT: the
    file may be there and be good. Start with defaults if you like, but write only
    what the player changes then, or nothing:

        try
        {
            _scores = await storage.ReadJsonAsync<Scores>("scores.json") ?? new();
            _mayKeepScores = true;
        }
        catch (Exception problem)
        {
            Engine.Logger.LogWarning(problem, "The scores could not be read.");
        }

  * Names follow the same rules as those of GAMEFILES. ListAsync gives them with
    the folder, as the other members take them.
  * For trimmed applications use the overloads that take a JsonTypeInfo.
  * Wait for a write before the next one of the same file begins.
  * Setting Storage to null goes back to "no storage". Engine.Dispose keeps it.

LocalFolderGameStorage keeps the files in a folder on this computer:
  * Open uses the folder the system has for the data of applications.
    OpenBesideApplication uses the folder of the program instead, as far as
    the system has such a folder. Open("My Game", folder) is for tests.
  * TryReadText and TryReadJson also give false for a file that cannot be read.
  * Its asynchronous members are finished when they return, so a game can also
    save while its window closes.
  * The same class has direct methods for code that is not asynchronous, for
    streams and for paths: Exists, OpenRead, TryReadText, TryReadJson, Write,
    WriteText, WriteJson, Delete, ListFiles, GetFullPath. Keep the object of this
    type in a field if the game needs them.
  * Nothing is created before the first write.

A STORAGE OF YOUR OWN. Implement the five members, for a database, a web server or
anything else; text and JSON come with them. One on a web server:

    public sealed class ServerStorage(HttpClient http) : IGameStorage
    {
        private static string Url(string name)
        {
            GameFileName.Check(name);            // the rules for names
            return "saves/" + name;              // below http.BaseAddress
        }

        public async ValueTask<byte[]?> ReadAsync(
            string name, CancellationToken cancellationToken = default)
        {
            using var answer = await http.GetAsync(Url(name), cancellationToken);
            if (answer.StatusCode == HttpStatusCode.NotFound)
                return null;                     // no such file
            answer.EnsureSuccessStatusCode();    // a failure is thrown, never null
            return await answer.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        public async ValueTask WriteAsync(string name,
            ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default)
        {
            using var body = new ReadOnlyMemoryContent(content);
            using var answer = await http.PutAsync(Url(name), body, cancellationToken);
            answer.EnsureSuccessStatusCode();
        }

        // ExistsAsync, DeleteAsync (true if it was there) and ListAsync (check
        // the folder with GameFileName.CheckFolder) in the same way
    }

    Engine.Instance.Storage = new ServerStorage(http);

With a database: one table with the name as its key and the content as a blob;
WriteAsync replaces the row in one statement, so it is all or nothing.
Such a storage needs time: wait for the last write before the game closes.

LOADING FROM STREAMS
The loaders that take a path have one that takes a stream (the exceptions are at
the end). The stream stays open and need not be able to seek:

    AudioResourceManager.Instance.LoadFromStream("step", stream, ".ogg");
    CachedSound.FromStream(stream, ".ogg");
    MusicStemSet.FromGameFiles("battle", GameFiles.Source,
        "Assets/drums.ogg", "Assets/bass.ogg");
    MidiMusicTrack.FromMidiStream("theme", soundFont, stream);
    MusicTimeline.FromMidiStream(stream);
    TilesheetRegistry.Instance.LoadFromStream("tiles", imageStream);
    TilesheetRegistry.Instance.LoadFromDefinitionFile(
        GameFiles.Source, "Assets/tiles.gts");
    SvgResource.Load(stream);
    FontManager.Instance.LoadFromStream("title", stream);
    AssetsFile.Load(stream);          AssetsFile.Validate(stream);
    EngineConfigurationFile.Load(stream);

A definition that names other files finds them from its own folder
(LoadFromDefinitionFile), or through a function of the game:

    TilesheetRegistry.Instance.LoadFromDefinitionStream(
        gts, name => GameFiles.OpenRead("Assets/" + name));

A saved state works in the same way:

    using var file = new MemoryStream();
    new EngineState().SaveToStream(file);
    await Engine.Instance.Storage.WriteAsync("save.json", file.ToArray());

    if (await Engine.Instance.Storage.ReadAsync("save.json") is { } saved)
        EngineState.LoadFromStream(new MemoryStream(saved), GameFiles.OpenRead);

  * The function gets the path as it is written in the state. What it opened
    is saved under the same name the next time.
  * A tilesheet made from a bitmap or from an image stream has no name to load
    it from, so such a state cannot be saved to a stream
    (InvalidOperationException). Use a .gts definition.
  * SFZ and DecentSampler instruments and stems downloads are folders or
    archives that CodeBrix.Audio reads from the disk only. A SoundFont can
    come from a stream that can seek.

ASSETS: AssetsFile
--------------------------------------------------------------------------------
AssetsFile is a zip-backed asset container (optionally AES-256 encrypted).
Contents are fully buffered into memory at load; the file handle closes
immediately.

    var pack = AssetsFile.LoadOrCreate("assets.pack");
    using Stream? img = pack.Get(AssetTypes.Image, "hero.png");
    // or pack[AssetTypes.Image, "hero"] — extension optional, case-insensitive
    pack.Add(AssetTypes.Font, "/path/SomeFont.ttf");
    pack.Save();                                    // rewrites the zip

  * AssetTypes: Image, Audio, Video, Font, Misc (any other file), Svg,
    TilesheetDefinition, and the reserved definition types SceneDefinition,
    AnimationDefinition, AudioDefinition, SpriteDefinition. The engine does
    not read the reserved types: such entries load and are reachable by type
    (Get/GetAllEntries), nothing interprets them. The numeric values are part
    of the bundle format and never move.
  * LoadOrCreate registers the pack in AssetsFile.AllAssetsFiles only when
    the load succeeds; a wrong password or a damaged archive throws and
    leaves nothing registered.
  * FROM A STREAM (embedded resources, packaged app assets on mobile, a
    download) - no file path needed:
        using (var stream = typeof(MyGame).Assembly
                   .GetManifestResourceStream("MyGame.Assets.game.pack")!)
            pack = AssetsFile.Load(stream);            // password: null, register: true
    static AssetsFile Load(Stream stream, string? password = null,
    bool register = true). The CALLER owns the stream: Load never closes or
    disposes it, reads it from its current position, copies every entry into
    memory before returning (so dispose the stream right away), and needs no
    seeking (a forward-only stream is buffered first). register:false keeps
    the bundle out of AllAssetsFiles. A failed load throws and registers
    nothing, as with LoadOrCreate. The result has an empty FilePath, so
    Save() throws InvalidOperationException, and an engine save leaves it out
    (see SAVE / LOAD). Dispose the bundle to release its entries.
  * Get returns a fresh read-only MemoryStream per call; exact-name match
    first, then base-name match ignoring extension.
  * AssetsFileIdentifier(pack, type, name) is a serializable pointer to one
    entry (used by audio/tilesheet loading and save files); IsValid guards a
    missing entry. AssetsFileEntry describes one stored entry.
  * AudioResourceManager.LoadFromEngineAssetsFile(pack) bulk-loads every
    audio entry; SvgResourceManager.Instance.LoadFromEngineAssetsFile(pack)
    does the same for SVGs; TilesheetRegistry.LoadFromAssetsFile /
    LoadFromDefinitionAsset pull images and .gts definitions.
  * static void AssetsFile.Validate(string path, string? password = null,
    bool testData = true) is the STRICT check an authoring tool wants: it
    rejects an entry key that cannot be parsed, names an undefined asset type or
    an empty asset name, or collides with another entry, and then runs the
    archive integrity check (testData: false skips payload verification but
    still checks the keys). Run-time loading stays permissive, and the inspected
    bundle is NOT added to AssetsFile.AllAssetsFiles.

TILED MAPS: TiledMap
--------------------------------------------------------------------------------
    using CodeBrix.GameEngine.Assets.Tiled;
    using CodeBrix.GameEngine.Assets.Providers;   // TiledMapImport, TiledObject ...

Reads the maps (.tmx) and tile sets (.tsx) of the Tiled map editor and makes scene
layers of them. Nothing has to be registered first.

    TiledMap map = TiledMap.Read("Assets/maps/town.tmx");
    TiledMapImport import = map.ImportInto("town", scene);
    foreach (string warning in import.Warnings) { Engine.Logger.LogWarning(warning); }

    foreach (TiledObject spot in map.FindObjectGroup("spawns")!.Objects)
        PlaceEnemy(spot.Type, spot.Bounds.Location);

OPENING THE FILES. A map names its tile sets, and a tile set its picture. They are
asked for by name, put together from the folder of the file that names them:

  * TiledMap.Read(name) takes everything from GameFiles.
  * TiledMap.Read(name, openFile) asks a function of the game:
    name => bundle.Open(name). The engine disposes the streams.
  * TiledMap.Read(stream, name, openFile) has the map already; the name only says
    which folder the others are in. The stream stays open.
  * TiledMap.Parse(text, name) reads the map alone. ReadTilesets(openFile) brings
    the external tile sets later; without them the map cannot be imported.
  * TiledTileset.Read / Parse read a .tsx alone.
  * A name that leads out of the files of the game ("../../x") is refused.

WHAT IS READ. All four orientations; finite and infinite maps (chunks become one
layer with StartColumn and StartRow); layer data as CSV, XML, or base64 plain, zlib
or gzip; external and embedded tile sets; flips and rotations; animations; tile,
object and image layers; layer groups (opened up: offset, opacity, parallax and
visibility are worked into the layers, GroupPath keeps the names); all object
shapes, texts and tile objects; collision shapes; properties with their types
(TiledProperties.GetInt, GetBool, GetColor ...; null when missing or of another
type).
Not read: zstd compression (save the map with zlib or gzip) and the files of object
templates (a warning; TiledObject.Template has the name).

THE IMPORT. ImportInto adds one SceneLayer for each tile layer and registers one
tilesheet for each tile set, as "<mapKey>#<name of the tile set>":

  * Every tile is where Tiled draws it, also in isometric, staggered and hexagonal
    maps, with layer offsets, tile offsets, and tiles larger or smaller than a cell
    (bottom left corner; the overhang of the region does it).
  * The tiles are in the region "tiles" (TiledMap.TilesRegionName). A tile of an
    engine sheet cannot be flipped or tinted when it is drawn, so for every flip,
    rotation, opacity and tint that the map uses, the picture is drawn once more
    into the sheet as another region. Give an animated fade another way (an effect,
    a drawing on top), not through many layers of different opacity.
  * In a staggered map, and a hexagonal one that moves the even lines, the engine
    counts the cells in another way: map.EngineCell(layer, column, row) gives the
    cell of the scene layer for a cell of the map.
  * Z order is the place of the layer in the document plus ZOrderBase, so that
    object and image layers leave a gap.
  * COLLISION: a property "collision" of the tile, or of its tile set, with the value
    blocking, true or trigger; or CollisionSelector of the options. A tile with ONE
    plain rectangle as its collision shape collides with that rectangle; other
    shapes are a warning, and can be read from TiledTile.Collision.
  * ANIMATED TILES stand still until the game starts them:
        for (int i = 0; i < import.AnimatedTiles.Count; i++)
            import.AnimatedTiles[i].Start($"town-{i}");
    The name is that of the Cycle and has to be a different one for each. Flipped
    cells are an entry of their own.
  * OBJECT AND IMAGE LAYERS ARE DATA (ObjectGroups, ImageLayers). Nothing is spawned
    from them, and the Offset of a group is not worked into the Bounds of its objects.
  * The pictures can come from the game: ImportInto(key, scene, set => bitmap). The
    bitmap belongs to the engine then.
  * A sheet that is registered under its name already is used as it is, so importing
    a map again is cheap. The layers are added again.

WHAT IS REFUSED, before anything is changed:
  * TiledMapException: the document is damaged, or larger than a game needs
    (TiledMap.MaxLayerCells, MaxMapCells; elements nested without end). DocumentPath
    says which file. It is a FormatException.
  * UnsupportedGameAssetException: Tiled can draw the map and the engine cannot: a
    staggered map that moves COLUMNS (stagger axis x), an infinite map that is not
    orthogonal, hexagons whose side is not half a tile, and a tile layer that uses a
    tile set with one picture per tile. Reading such a map works; only ImportInto
    refuses it.
  * FileNotFoundException, InvalidDataException: a file is missing, or a picture
    cannot be decoded.

XML SPRITE ATLASES: TextureAtlas
--------------------------------------------------------------------------------
    using CodeBrix.GameEngine.Drawing.Tilesheets;

One image with many pictures, and an XML document that says where each one is
(<TextureAtlas imagePath=".."><SubTexture name=".." x=".." y=".." width=".."
height=".."/>):

    Tilesheet ships = TextureAtlas.Read("Assets/ships.xml").RegisterTilesheet("ships");
    Frame beam = ships["beam0.png", 0, 0];
    drawList.Image("ships", "beam0.png", x, y, 24, 32);   // the same two names

  * The image is opened the same way as the files of a map: GameFiles, a function of
    the game, or a bitmap that RegisterTilesheet(name, bitmap) takes over.
  * Each picture is a region with one frame, by the name in the document.
  * What is wrong with one picture (no name, no size, a name twice) does not stop the
    others; Warnings says what was left out. OutsideOf(imageSize) finds the pictures
    that reach beyond the image; they get no region.
  * Where empty space was cut off round a picture (frameX, frameY, frameWidth,
    frameHeight), SubTexture.Trim has the size before. The region is the cut one.
  * A picture that lies turned in the image (rotated="true") is a warning and is
    shown turned. Save the atlas without rotation.

ASSET PROVIDERS: Engine.Managers.AssetProviders
--------------------------------------------------------------------------------
An asset PROVIDER catalogs assets that live in somebody else's layout — a
third-party art pack, an archive, a folder tree — and materializes them into the
engine's own registries on demand. The core describes and dispatches; the
provider does the transforming. Nothing specific to one asset collection lives
in the engine.

    Engine.Managers.AssetProviders.Register(myProvider);
    var providers = Engine.Managers.AssetProviders;
    Tilesheet sheet = providers.LoadTilesheet("artpack:ui/buttons");

  * A provider implements IGameAssetProvider (ProviderId, SupportedKinds,
    Describe(query?), TryDescribe(key, out descriptor), OpenRaw(descriptor))
    plus whichever capability interfaces it can serve: ITilesheetAssetSource,
    IAudioAssetSource, IFontAssetSource, ITiledMapAssetSource,
    IModelAssetSource. SupportedKinds must list the kinds it can materialize —
    the registry gates on it as well as on the capability interface.
  * KEYS ARE NAMESPACED: "<providerId>:<provider-relative identifier>", matched
    case-insensitively; a ProviderId may not contain a colon. The key is also
    the registry key of the materialized object.
  * GameAssetKind: Unknown, Image, SpriteAtlas, Audio, Font, Vector, TiledMap,
    Model3D, Document, Archive, Other. GameAssetDescriptor carries ProviderId,
    Key, Kind, Name, Pack, Path, SizeBytes and a free-form Properties map;
    GameAssetQuery filters a Describe() call.
  * The registry dispatches LoadTilesheet(key, TilesheetMaterializeOptions?),
    LoadAudio(key, volume, pan), LoadFont(key), ImportTiledMap(key, scene,
    TiledMapImportOptions?), LoadModel(key, ModelMaterializeOptions?) and
    LoadModelAnimation(key, animationName, framesPerSecond) to the owning
    provider, and returns the engine's own types (Tilesheet, AudioResource,
    GfxTypeface, TiledMapImport with TiledObjectGroup / TiledObject /
    TiledTileInfo, GameModel, GameModelAnimationClip). An asset whose kind the
    engine cannot represent, or whose provider does not implement the matching
    capability, raises UnsupportedGameAssetException ("This type of asset is not
    supported at this time."); a key no provider owns raises KeyNotFoundException.
  * A MISSING KEY NAMES ITS CLOSEST REAL KEYS. The KeyNotFoundException message
    (unknown provider prefix, or a key the provider does not hold) ends with
    "Did you mean: 'k1', 'k2'?" - up to three keys taken from the providers'
    own Describe(), matched case-insensitively on the whole key or on its last
    path segment, so a misspelled name and a right name in the wrong folder are
    both found. Nothing is suggested when nothing is close. It is computed only
    when the lookup fails, and a provider whose Describe() throws just leaves
    the message without suggestions. The same goes for sheet["name"] on a
    Tilesheet that has no region of that name: its ArgumentException names the
    closest region names (atlas frame names). Message text only - never parse it.
  * TILE MAPS (a game with map files of its own needs no provider, see TILED MAPS):
    TiledMapImport carries the Scene, the Layers in the map's own
    order, the Tilesheets (one per tile set the map REFERENCES, so the list does
    not vary with a layer filter), MapSizePx, TileSize, Warnings, and the
    ObjectGroups — object layers arrive as DATA and nothing is spawned from
    them. A TiledObjectGroup carries Name, Objects, Offset (pixels, NOT folded
    into an object's Bounds), Visible, Opacity, DocumentIndex (its position
    among ALL the map's layers) and Properties; a TiledObject carries Id, Name,
    Type, Bounds (the UNROTATED rectangle as the map wrote it), Rotation
    (degrees clockwise), Visible, Properties, and Tile — a TiledTileInfo naming
    the tile set, the global and local tile id, the tile and tile-set properties
    and the flip flags — for a TILE OBJECT, null for a shape, point or text one.
    TiledObject.Shape says which it is; Points and Text have the rest.
  * 3D MODELS, TWO ROUTES for a model of a provider. (A 3D scene of the engine
    does not need them: it loads .glb files itself, see 3D SCENES.) A provider
    offers a model either way, or both:
      - MODEL DATA through IModelAssetSource / LoadModel: the format-neutral
        GameModel family in CodeBrix.GameEngine.Assets.Models
        (GameModel, GameModelMesh, GameModelMaterial, GameModelAlphaMode,
        GameModelAnimationClip, GameModelAnimationFrame, GameModelFrameMesh),
        built on System.Numerics alone — flat float arrays, uint indices, texture
        bytes as RGBA8888, bounds and a pivot, AnimationNames always filled and
        Animations holding whatever ModelMaterializeOptions asked to bake
        (nothing, by default). It is PURE DATA: no disposal, no GPU handles, and
        the registry registers none of it — LoadModel hands the model to the
        caller. THREE GUARANTEES a renderer may rely on: a clip frame's meshes
        align one-for-one with the model's meshes and carry the same vertex
        counts (GameModelAnimationClip.IsCompatibleWith(model) checks it); the
        payloads are GPU-upload friendly; and a clip carries Duration and
        FrameRate, so the CALLER owns timing (GetFrameIndex(seconds, loop)).
        LoadModelAnimation bakes one more clip later, aligned with the same
        model, and validates the returned clip's internal consistency.
      - PRE-RENDERED SPRITES through LoadTilesheet, whose kind gate admits
        Model3D: TilesheetMaterializeOptions.ModelRender (a ModelRenderOptions
        record: FrameSize, Directions, StartYawDegrees, PitchDegrees, Projection
        with FieldOfViewDegrees, AnimationNames, IncludeRestPose,
        AnimationFramesPerSecond, Supersample, LightDirection, AmbientLight,
        FitPadding) asks a provider to render the views once, at load time. THE
        LAYOUT CONTRACT, documented in full on that record: one uniform-grid
        region per rendered animation NAMED AFTER THE ANIMATION, plus a region
        named ModelRenderOptions.RestPoseRegionName ("rest"); COLUMNS are
        frames, ROWS are camera directions, row d at yaw StartYawDegrees +
        d * 360 / Directions; every cell is FrameSize; one common fit scale is
        shared by the whole sheet. So a frame is sheet["walk", frame,
        direction] and ordinary FrameSequence / Cycle animation drives it.
  * LIFETIME: Register is idempotent by ProviderId — registering a different
    instance under an identifier that is already taken REPLACES the old provider
    and disposes it. Unregister(id, dispose = true) and Clear() dispose too, and
    Engine.Dispose() clears the registry. Provider registrations are runtime
    state and are never saved with engine state.
  * THREADING: registry bookkeeping is locked, but provider calls happen outside
    the lock, so a provider implementation must be callable from more than one
    thread.
  * Related loading unlocks: FontManager.LoadFromStream(key, Stream) /
    LoadFromBytes(key, byte[]), SvgResourceManager.LoadFromStream(key, Stream)
    with SvgResource.Load(Stream) now public, and Tilesheet.GetRegion(name)
    backed by a case-insensitive name index (constant time on a sheet carrying
    hundreds of single-tile regions; the public API is unchanged).
  * THE FIRST PROVIDER is the separate
    CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever package: Kenney
    asset bundles (.zip files and extracted folders) read where they lie, with
    images, sprite atlases, audio, fonts, SVG, Tiled maps and glTF models all
    materialized through the calls above. One call registers it —
    engine.UseKenneyAssets(paths) — and
    src/CodeBrix.Platform.GameEngine.KenneyAssets/AGENT-README.txt documents its
    key scheme, its per-kind rules and its limits. Read it as the worked example
    of this contract before writing a provider of your own.

CONFIGURATION: EngineConfiguration / EngineConfigurationFile
--------------------------------------------------------------------------------
Engine.Instance.Configuration (loaded by Initialize; default file
"gameengine.json"; a missing file just yields defaults):

    TargetFPS = 60                    -- render throttle; 0 = uncapped
    RenderScale = 1                   -- logical resolution = surface size x this
                                         (finite, > 0; > 1 supersamples). See
                                         RENDER RESOLUTION AND PRESENTATION
    RenderScalingFilter = Linear      -- presentation filtering: Linear or
                                         NearestNeighbor (pixel art)
    IntegerScaling = false            -- true = show the picture at a whole-number
                                         scale with bars around it
    VSync = true                      -- a request to a GPU adapter that presents
                                         its own surface; no effect with
                                         GameSurfaceCanvas
    SamplingTimeForCPS = 1.5          -- seconds between CPSCalculated events
    StartInitializationWaitTimeout = 30
                                      -- seconds Start() waits for an
                                         initialization running on another
                                         thread before it throws
    TimerDrivenSimulationRate = 120   -- timer-driven mode: fixed simulation
                                         updates per second
    MaxTimerDrivenSimulationSteps = 8 -- most fixed updates one Tick() may run;
                                         excess accumulated time is discarded
    TimeBetweenKeyboardEvents = 0.03  -- repeat-event throttle floors (seconds)
    TimeBetweenMouseEvents / TouchEvents / GamepadEvents = 0.03
                                      -- these ARE enforced (the mouse one used
                                         to be ignored). 0 = an event every
                                         cycle. TimeBetweenTouchEvents paces
                                         TouchMoved only. See INPUT.
    TimeBetweenGamepadStateUpdates = 0.008
                                      -- how often gamepad DEVICE state is re-read
                                         (and hotplug detected), in both modes;
                                         0 = every poll. Distinct from
                                         TimeBetweenGamepadEvents, which throttles
                                         how often a HELD button re-raises its event
    AllowGamepadInputWithoutFocus = false
                                      -- true = gamepads keep working while no
                                         window of the game has the keyboard
                                         focus. Takes effect at once. See GAMEPADS
    LoggingMode = Asynchronous        -- Synchronous = ordered but slower
    LoggingQueueCapacity = 8192       -- async overflow drops
    FlushAsyncLogsOnShutdown = true
    PauseSuspendsAudio = true         -- global pause suspends game audio
    PauseShortSoundEffectSeconds = 1.0-- fire-and-forget exemption threshold
    StateFiles                        -- state files auto-mounted at init
    ConfigurationSections             -- free-form string sections for the
                                         game's own settings, with
                                         Get/Set/Has/Remove helpers and
                                         config[section, key] indexers

EngineConfigurationFile.CreateNew/Load/Save manage the file:

    static EngineConfigurationFile CreateNew(string? configFileName = null,
                                             bool? autoSave = null)
    static EngineConfigurationFile Load(string? configFileName = null,
                                        bool? autoSave = null)
    string FileName;  string FilePath;  bool AutoSave;
    EngineConfiguration EngineConfig;  void Save();  void Save(string jsonPath);
    void Dispose()

THE JSON ROOT KEY IS "EngineConfig". A gameengine.json whose settings sit under
any other root object is read as an empty configuration — no error, just
defaults. The shipped file looks like this:

    {
      "EngineConfig": {
        "TargetFPS": 60,
        "RenderScale": 1,
        "RenderScalingFilter": "Linear",
        "IntegerScaling": false,
        "SamplingTimeForCPS": 1.5,
        "TimeBetweenKeyboardEvents": 0.03,
        "TimeBetweenGamepadEvents": 0.03,
        "AllowGamepadInputWithoutFocus": false,
        "TimeBetweenMouseEvents": 0.03,
        "StartInitializationWaitTimeout": 30,
        "TimerDrivenSimulationRate": 120,
        "MaxTimerDrivenSimulationSteps": 8
      }
    }

  * RenderScalingFilter is bound BY NAME ("Linear" / "NearestNeighbor"). A
    hand-edited file carrying an unknown name binds as Linear rather than
    throwing.

  * A key the engine does not know is ignored, so files written for earlier
    versions still load.

  * AUTO-SAVE WORKS. With autoSave true (Engine.Initialize(..., autoSaveConfig:
    true), or AutoSave on the file object) the configuration — including
    anything the game put in ConfigurationSections — is written back when the
    file is disposed, and Engine.Dispose() disposes it before the logging
    system shuts down. Earlier versions accepted the flag and never wrote.
  * THE DEFAULT PATH IS RELATIVE. Load()/Initialize() with no path resolve
    "gameengine.json" against the PROCESS WORKING DIRECTORY, which is not
    necessarily where the executable lives. Pass an absolute path for a
    predictable location:

        var configPath = LocalFolderGameStorage.OpenBesideApplication("My Game")
            .GetFullPath("gameengine.json");
        host.Initialize(configPath: configPath, autoSaveConfig: true);

  * THE FILE IS READ ONCE. Load materialises the settings and releases the
    configuration root immediately — no reload-on-change watcher is left
    behind, and an EngineConfigurationFile obtained from Load does not track
    later edits to the file on disk. Call Load again to pick them up.
  * Configuration.LoggingQueueCapacity is honoured at Initialize, and shutdown
    stops asynchronous logging whenever it is asynchronous, flushing according
    to FlushAsyncLogsOnShutdown.

PLUGINS, LOGGING, DI, VALUE BAGS, FONTS AND SVG
--------------------------------------------------------------------------------
PLUGINS (namespace ...Extensibility): IEnginePlugin hooks the cycle without
subscribing to events —
    string Name;  string Version
    void OnInitialize(Engine engine)
    void OnPreCycle(Engine engine, double deltaSeconds)
    void OnPreFrameRender(Engine engine, double deltaSeconds)
    void OnPostFrameRender(Engine engine, double deltaSeconds)
    void OnPostCycle(Engine engine, double deltaSeconds)
    void OnPostRenderCanvas(Engine engine, RenderSurfaceHostBase host, GfxCanvas canvas)
                                                  // default no-op overlay hook
    void OnShutdown(Engine engine)
    EnginePluginRegistry.Register(IEnginePlugin) / Unregister(IEnginePlugin) / All
The same thread rules as the matching events apply: engine thread, the canvas hook
included.
THE HOOK PARAMETER IS NAMED deltaSeconds (it was deltaMs, and the value was
always seconds). Source-compatible unless a plugin used the named argument.

LOGGING (namespace ...Logging): the engine logs through
Microsoft.Extensions.Logging. EngineLogger (static):
    EngineLoggingMode Mode            -- Asynchronous (default) / Synchronous
    void StartAsyncLogging(int capacity = ...);  void StopAsyncLogging(
        bool flush = true, TimeSpan? flushTimeout = null)
    void SwitchToSyncAndFlush(TimeSpan? flushTimeout = null);  void SwitchToAsync(int? capacity = null)
    ILoggerFactory EngineLoggerFactory;  ILogger<T> GetLogger<T>()
    void SetLogLevel(LogLevel level)  -- what GameHostBase.Initialize(logLevel:) calls
    event EventHandler<LoggingErrorEventArgs> LoggingError
        (LoggingErrorEventArgs: Exception, CategoryName, LogLevel)
Engine.Logger is the engine's own ILogger<Engine>; a game logs through
EngineLogger.GetLogger<MyGame>(). Configuration.LoggingMode /
LoggingQueueCapacity / FlushAsyncLogsOnShutdown govern the async queue.

DI: ServiceCollectionExtensions.AddEngineLogging(this IServiceCollection
services) makes the application and the engine share ONE logging pipeline.

    services.AddLogging(b => b.AddConsole());
    services.AddEngineLogging();          // engine logs now go through it too
    var provider = services.BuildServiceProvider();

  * If the collection already registers an ILoggerFactory, that factory becomes
    the engine's: an ImplementationInstance is adopted directly, and a factory
    or type registration is re-registered at the SAME lifetime around the
    original one. Resolving ILoggerFactory no longer recurses into itself
    (AddEngineLogging used to produce a circular registration that threw on the
    first resolve).
  * Once an application-supplied factory is in use, EngineLogger.SetLogLevel is
    a NO-OP — the application's own filters own the level, and
    GameHostBase.Initialize(logLevel:) will not override them. Configure the
    level through the application's logging builder instead.

VALUE BAGS: TypedValueBag is a typed, key-safe property bag carried by
EngineState (State.ValueBag), Scene, SceneLayer and every Tile/Sprite
(ValueBag) for the game's own per-object data. Keys are typed:
    public static readonly ValueKey<int> Hp = new("hp");
    tile.ValueBag.Set(Hp, 10);
    int hp = tile.ValueBag.Get(Hp, defaultValue: 0);
    void Set<T>(ValueKey<T> key, T value);  bool TryGet<T>(ValueKey<T> key, out T? value)
    T Get<T>(ValueKey<T> key, T defaultValue = default);  bool Remove<T>(ValueKey<T> key)
    bool Contains(string keyName) / Contains<T>(ValueKey<T> key);  void Clear()
    void MergeFrom(TypedValueBag? incoming, bool overwriteExisting = false)
    TypedValueBag Clone();  Dictionary<string, object?> ToDictionary()
Value bags are NOT part of the save file (see SAVE / LOAD) — persist their
contents yourself if they matter.

FONTS: FontManager.Instance (namespace ...Rendering.Text) is a keyed GfxTypeface
cache for TextBlock fonts:
    GfxTypeface LoadFromFile(string key, string filePath)
    GfxTypeface LoadFromStream(string key, Stream stream)
    GfxTypeface LoadFromBytes(string key, byte[] fontData)
    GfxTypeface LoadFromResource(string key, Assembly assembly, string resourceName)
    GfxTypeface LoadFromResource(string key, string resourceName)
    GfxTypeface Get(string key);  bool TryGet(string key, out GfxTypeface? typeface)
    GfxTypeface GetOrDefault(string key);  bool Contains(key);  bool Remove(key)
    void Clear();  IReadOnlyCollection<string> Keys
    string GetFamilyName(string key)
    bool TryGetFamilyName(string key, out string? familyName)
    IReadOnlyList<string> GetKeysByFamilyName(string familyName)
    bool TryGetByFamilyName(string familyName, out GfxTypeface? typeface)
FONT NAMES ARE PLATFORM-SPECIFIC IN SKIA — USE GetFamilyName. GfxTypeface.FamilyName
is whatever the OS font back end reports, and it differs for the SAME font
file: DirectWrite (Windows) moves style words out of the name, so a font whose
file declares "Kenney Future Narrow" reads "Kenney Future" on Windows and
"Kenney Future Narrow" on Linux. FontManager reads each registered font's family
name from the file's own OpenType name table — the typographic family (name ID
16) when present, else the family (name ID 1) — so GetFamilyName(key) is the
same on Windows, Linux and macOS. Identify fonts by key or by that name; never
branch on GfxTypeface.FamilyName. Family-name matching ignores case; when
several keys share a family (two weights of one typographic family, say),
TryGetByFamilyName returns the first key in GetKeysByFamilyName order, so use
keys to pick a specific face.

SVG: SvgResourceManager.Instance (namespace ...Drawing) is the keyed store for
vector art that DirectSvg draws:
    SvgResource LoadFromFile(string key, string path)
    SvgResource LoadFromStream(string key, Stream stream)
    List<SvgResource> LoadFromEngineAssetsFile(AssetsFile resourceFile)
    bool Contains(string key);  SvgResource? Get(string key)
    Dictionary<string, SvgResource> GetAll();  void Unload(string key);  void Clear()
    SvgResource: static Load(string path); static Load(Stream stream);
                 IntrinsicSize (SizeF);
                 GfxBitmap Rasterize(int width, int height);
                 GfxBitmap Rasterize(float scale = 1.0f); Dispose()
The stream/bytes loaders exist so a font or an SVG can come straight out of an
archive entry, with the same replace-by-key semantics as the file loaders; a
non-seekable stream is fine.

COMPLETE EXAMPLES
=================
The two host walkthroughs above (MODE A WALKTHROUGH 1 and MODE B WALKTHROUGH)
are the skeletons; this is a small but complete Mode-A game host that draws a
tile grid, places a sprite, moves it with the keyboard and tweens it on a
mouse click. Every call is a verified engine signature.

    using System.Drawing;
    using System.Numerics;
    using CodeBrix.GameEngine;
    using CodeBrix.GameEngine.Drawing;
    using CodeBrix.GameEngine.Drawing.Sprites;
    using CodeBrix.GameEngine.Drawing.Tilesheets;
    using CodeBrix.GameEngine.Host.Hosting;
    using CodeBrix.GameEngine.Host.Rendering;
    using CodeBrix.GameEngine.Input.Keyboard;
    using CodeBrix.GameEngine.Physics.Movement.Easing;
    using CodeBrix.GameEngine.Scenes;
    using Microsoft.Extensions.Logging;
    using Windows.System;

    public sealed class TinyGameHost : CodeBrixGameHost
    {
        private Tilesheet _sheet = null!;
        private SceneLayer _layer = null!;
        private Sprite _hero = null!;

        public TinyGameHost(GameSurfaceCanvas canvas) : base(canvas) { }

        protected override void LoadTilesheets()
        {
            _sheet = TilesheetRegistry.Instance.LoadFromImageFile("tiles", "assets/tiles.png");
            _sheet.DefaultRegion.TileSize = new Size(32, 32);
        }

        protected override Scene CreateInitialScene()
        {
            var scene = new Scene();
            _layer = scene.AddLayer(columnCount: 20, rowCount: 12, width: 32, height: 32);
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 20; x++)
                    _layer[x, y].CurrentFrame = _sheet[0, 0];     // grass everywhere
            return scene;
        }

        protected override void CreateInitialViews()
            => RenderSurface.Host.ViewManager.ConfigureSingleFullView();

        protected override void CreateSprites()
        {
            _hero = SpriteManager.Instance.CreateSprite(_layer, _sheet[1, 0], "hero");
            _hero.SetPosition(new Vector2(3, 3));       // grid cells
            _hero.Visible = true;
        }

        protected override void OnKeyboardAdapterInitialized()
        {
            var kb = Engine.Input.KeyboardEventPoller!;
            kb.KeyDown += OnKeyDown;
            kb.StartMonitoringKeys(new[] { (int)VirtualKey.Left, (int)VirtualKey.Right,
                                           (int)VirtualKey.Up,   (int)VirtualKey.Down });
        }

        private void OnKeyDown(KeyDownEventArgs e)          // engine thread
        {
            if (e.KeyAction != KeyAction.Pressed) return;
            Vector2 delta = e.KeyCode switch
            {
                (int)VirtualKey.Left  => new Vector2(-1, 0),
                (int)VirtualKey.Right => new Vector2( 1, 0),
                (int)VirtualKey.Up    => new Vector2(0, -1),
                (int)VirtualKey.Down  => new Vector2(0,  1),
                _ => Vector2.Zero
            };
            if (delta != Vector2.Zero)
                _hero.Movement.MoveBy(delta, 0.2f, EasingKind.SmootherStep)
                              .OnComplete(() => Engine.Logger.LogInformation("arrived"));
        }

        protected override void OnEngineStarted() => Engine.Configuration.TargetFPS = 60;

        protected override void OnDisposing()
        {
            if (Engine.Input.KeyboardEventPoller is { } kb) kb.KeyDown -= OnKeyDown;
            base.OnDisposing();
        }
    }

Page code-behind (the same in every sample):

    public sealed partial class MainPage : Page
    {
        private TinyGameHost? _host;

        public MainPage()
        {
            InitializeComponent();
            GameCanvas.FirstStarted += (_, _) =>
            {
                GameCanvas.SetRenderResolution(640, 384);     // 20x12 tiles of 32 px
                _host = new TinyGameHost(GameCanvas);
                _host.Initialize(logLevel: LogLevel.Warning);
            };
            Unloaded += (_, _) => { _host?.Dispose(); _host = null; };
        }
    }

MINIMUM VIABLE PROJECT
======================
A CodeBrix.Platform application is one shared library that holds the game
plus one thin executable per head. The layout below is the one the Spot.Brix
sample uses (three heads; a game library; a shared XAML project). Version
attributes are omitted — use the latest of each package.

MyGame.Core/MyGame.Core.csproj  (the shared library — engine reference lives here)

    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <RootNamespace>MyGame</RootNamespace>
        <Nullable>enable</Nullable>
      </PropertyGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.Platform.ApacheLicenseForever" />
        <PackageReference Include="CodeBrix.Platform.Fonts.OpenSans.ApacheLicenseForever" />
        <PackageReference Include="CodeBrix.Platform.GameEngine.MitLicenseForever" />
      </ItemGroup>
      <ItemGroup>
        <Content Include="assets\**\*" CopyToOutputDirectory="PreserveNewest" />
      </ItemGroup>
    </Project>

MyGame.Linux/MyGame.Linux.csproj  (one head; swap the single head package for
CodeBrix.Platform.Runtime.Windows.ApacheLicenseForever or
CodeBrix.Platform.Runtime.MacOS.ApacheLicenseForever for the others, and give a
project called MyGame.Windows the <RootNamespace> MyGame.WindowsHead)

    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <OutputType>Exe</OutputType>
      </PropertyGroup>
      <ItemGroup>
        <Page Include="**\*.xaml" Exclude="bin\**\*.xaml;obj\**\*.xaml" />
        <None Remove="**\*.xaml" />
      </ItemGroup>
      <Import Project="..\MyGame.UI\MyGame.UI.projitems" Label="Shared" />
      <ItemGroup>
        <ProjectReference Include="..\MyGame.Core\MyGame.Core.csproj" />
      </ItemGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.Platform.Runtime.Linux.ApacheLicenseForever" />
      </ItemGroup>
    </Project>

MyGame.Linux/Program.cs

    using CodeBrix.Platform.UI.Hosting;
    using System;

    namespace MyGame;

    internal class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            var host = CodeBrixPlatformHostBuilder.Create()
                .App(() => new App())
                .UseLinux()             // .UseWindows() / .UseMacOS() on the other heads
                .Build();
            host.Run();
        }
    }

MyGame.UI/App.xaml  (shared project; the .projitems lists App.xaml, App.xaml.cs,
Views/MainPage.xaml and Views/MainPage.xaml.cs)

    <Application x:Class="MyGame.App"
           xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
           xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
      <Application.Resources>
        <ResourceDictionary>
          <ResourceDictionary.MergedDictionaries>
            <XamlControlsResources xmlns="using:Microsoft.UI.Xaml.Controls" />
          </ResourceDictionary.MergedDictionaries>
          <FontFamily x:Key="OpenSansFont">ms-appx:///CodeBrix.Platform.Fonts.OpenSans/Fonts/OpenSans.ttf</FontFamily>
        </ResourceDictionary>
      </Application.Resources>
    </Application>

MyGame.UI/App.xaml.cs

    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    namespace MyGame;

    public partial class App : Application
    {
        public App()
        {
            global::CodeBrix.Platform.UI.FeatureConfiguration.Font.DefaultTextFontFamily =
                "ms-appx:///CodeBrix.Platform.Fonts.OpenSans/Fonts/OpenSans.ttf";
            InitializeComponent();
        }

        protected Window MainWindow { get; private set; }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            MainWindow = new Window { Title = "MyGame" };
            if (MainWindow.Content is not Frame rootFrame)
            {
                rootFrame = new Frame();
                MainWindow.Content = rootFrame;
            }
            if (rootFrame.Content == null)
                rootFrame.Navigate(typeof(Views.MainPage), args.Arguments);
            MainWindow.Activate();
        }
    }

MyGame.UI/Views/MainPage.xaml  (the canvas is the whole page)

    <Page
        x:Class="MyGame.Views.MainPage"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:game="using:CodeBrix.GameEngine.Host.Rendering"
        FontFamily="{StaticResource OpenSansFont}">
        <Grid Background="#FF222222">
            <game:GameSurfaceCanvas x:Name="GameCanvas" />
        </Grid>
    </Page>

MyGame.UI/Views/MainPage.xaml.cs — the page code-behind from COMPLETE
EXAMPLES (FirstStarted -> new host -> Initialize; Unloaded -> Dispose).

Run it with `dotnet run --project MyGame.Linux`. The page hosts the
canvas; the canvas raises FirstStarted once it has a size; the host builds
the scene and starts the engine.

PERFORMANCE TIPS
================
THE LOOP
  [] Pick a real TargetFPS (60/90/120) for Mode A; 0 (unbounded) burns a core
     for no visible gain on most displays.
  [] Keep per-cycle handlers (Before/AfterBackgroundTasksExecute) trivial —
     they run thousands of times per second. Put periodic work on Timers.
  [] Mode B: pick the tic rate the GAME's logic wants (35/70 Hz retro rates
     are first-class); do heavy one-off work outside OnTic or accept dropped
     tics (watch DroppedTics/ActualTicsPerSecond).
  [] No per-frame allocations in hot paths (OnRenderFrame, fill callbacks,
     per-cycle handlers) — the SoftRender sample logs its per-frame allocs as
     a regression canary; zero steady-state garbage is achievable and worth it.
  [] Do not call blocking waits (Task.Wait, lock convoys, I/O) inside cycle
     events, timer handlers, or OnTic — one slow handler stalls the whole
     game.

SOUND EFFECTS
  [] Fire rapid SFX through AudioResourceManager.TryPlaySfx (or your own
     SfxVoicePool) — never a fresh decode or player per shot. Short effects
     preload automatically; check IsPreloaded if a pool play returns false.
  [] Keep music/ambience on streaming readers (one long-lived voice each);
     don't raise PreloadShortSoundEffectMaxSeconds to cover them.
  [] Pick the cull policy deliberately; with CullLowestPriority, give the
     player's critical cues the highest priorities so they are never stolen.
  [] Audio fill callbacks: fast, allocation-free, never block, never touch
     game state.

RENDERING
  [] Pin a render resolution (SetRenderResolution) when the game's layout
     assumes fixed coordinates, or set RenderScale to derive one; letterboxing
     is automatic and engine pointer input is already in logical ScreenPx.
  [] Do not force refreshes during window resizes; the canvas already
     suppresses and resumes presenting around a resize, and a resize no longer
     changes the render resolution at all.
  [] Size-anchored HUD content: anchor it ONCE from Host.Backbuffer.Width/Height
     rather than re-anchoring on every OnRenderSurfaceResized.
  [] A wrapped (periodic) layer composes the full view on the CPU tier and
     scans canonical content to pick its images — keep wrapped layers and
     zoomed-out views within reason.
  [] GpuRendering pays off for blending, scaling/rotation, SkSL shader scenes
     and views with many tiles. It re-renders the full surface every frame (no
     dirty rectangles on GPU), so a still picture of few tiles is cheaper on
     the CPU.
  [] Batch SceneLayer property changes — nearly every setter forces a full
     scene refresh; use SetTileSize(w, h) rather than TileWidth + TileHeight.
  [] Enable tile.EnableAnimator only on tiles that animate (one Animator each).
  [] Load content in the host's load hooks (before the loop starts), not
     mid-game on the hot path; AssetsFile/tilesheets/audio all support
     up-front loading.

COMMON PITFALLS TO AVOID
========================
THREADS
  [] Mutate game state on the engine thread (Mode A) or the game-loop thread
     (Mode B) only; use EngineDispatcher.Post to get there.
  [] Never touch XAML/UI from the engine or game-loop thread; use
     UiDispatcher.Post.
  [] Never await EngineDispatcher.PostAsync FROM the engine thread; and after
     the first await inside the posted action you are no longer on it.
  [] MusicManager Ended/playlist events arrive on a background or audio
     thread — marshal before touching game state.
  [] Drawing code (OnDraw, RenderBackbufferPostScene, OnPostRenderCanvas) runs on
     the engine thread on both tiers. Under GpuRendering its canvas only records:
     no pixels to read, no GPU-only images, nothing to keep after the call.
  [] Build a DrawList on one thread; read only DrawList.Published elsewhere.
  [] Draw into one RenderTarget on one thread at a time; DrawTo, ToImage and
     Dispose may be called anywhere.

PAUSE CORRECTNESS
  [] Wire the hosting app: minimize -> Pause(), restore -> Resume()
     (GameWindowLifecycle.Attach(window) does it, plus refocus on activate).
  [] Register save-game / pause-screen logic on Paused (or OnEnginePaused);
     tear down on Resumed. Never poll IsPaused from game logic to "stop
     yourself" — the engine already stopped you.
  [] Put un-pause input at the UI layer, never engine input (pollers are
     parked while paused).
  [] Long-running voices the game manages specially: set SuspendOnEnginePause
     explicitly instead of fighting the automatic rule.

MUTUAL-EXCLUSIVITY RULES (each throws if violated)
  [] One mode per canvas: Host XOR UsePixelFramePresenter().
  [] InputPump.PollNow() only when the engine loop is NOT running.
  [] AudioSystem.Initialize before SoundChannel/callback streams.
  [] Presenter.Configure before the Mode-B loop starts (OnLoadContent).
  [] UseGpuRendering BEFORE the first access to Host (SetRenderResolution is
     safe before or after, and TrackWindowSize is the alternative to it — use
     one or the other, not both).
  [] ConfigureSingleFullView / Bind only from FirstStarted onward, on the UI
     thread.

SETTINGS AND SAVED GAMES
  [] Set Engine.Instance.Storage when the game starts, before anything reads
     its settings. Until then every use of it throws NotImplementedException.
  [] If reading throws, do not save over it: the storage has failed, and the
     file may be good. null means missing or damaged, an exception does not.
  [] Use it through IGameStorage and with await. Only code that needs a real
     path or a stream uses LocalFolderGameStorage directly.

RESOURCES AND SHUTDOWN
  [] Dispose the game host on page close; it stops the loop, unhooks events,
     and (CodeBrixGameHost) tears the engine down in the right order — it stops
     platform scheduling and JOINS the cycle (Engine.StopAndWait) BEFORE any
     cleanup hook runs. After Engine.Dispose() the singleton is dead for the
     process — do not try to restart it. SoftwareRenderedGameHostBase.Dispose
     does NOT dispose the engine; call AudioSystem.Shutdown() /
     MusicManager.Instance.Dispose() yourself in that mode.
  [] Releasing native drawing resources by hand: call Engine.StopAndWait()
     first, from a thread that is NOT the engine thread (it throws there).
  [] Unsubscribe any engine events you subscribed outside the host bases
     (the bases unhook their own).
  [] Scenes self-register globally: Dispose() them (or Scene.ClearAllScenes())
     or they linger. Never call Animator.Dispose directly.

API TRAPS
  [] MoveBy(delta, float) — the float is a SPEED without an easing argument
     and a DURATION with one. Pass EasingKind/Func explicitly for a tween.
  [] OnBeginning(...) throws if no scripted move is active (a move that
     snapped instantly). OnComplete is safe.
  [] The nickname of a direct drawing belongs to one drawing at a time, over all
     scenes and hosts: constructing a second one with the same nickname disposes
     the first. Leave it out when you do not look the drawing up.
  [] Configuration.TimeBetween*Events are SECONDS (0.03), whatever older doc
     comments say — and the mouse one is now enforced. Set
     TimeBetweenMouseEvents = 0 for a mouse event every cycle.
  [] Start/StopMonitoring* registrations apply at the NEXT poll, not
     instantly; keys must be registered before KeyDown fires for them.
  [] Desktop mouse does NOT arrive as touch contact 0 any more. Pass
     emulateMouse: true, or override EmulateMouseAsTouch on the host base, for
     a game that reads only the touch stream.
  [] CollisionAdjust INSETS on every edge: positive shrinks the box on that
     edge, negative grows it. Positive Bottom/Right no longer push outward.
     They are pixels of the picture: a sprite drawn at twice the size of its
     frame has insets twice as large. Never work the drawn size in yourself.
  [] One render-surface host per Scene — Bind throws if the scene is already
     bound elsewhere. Use several Views on the one host instead.
  [] A WINDOW RESIZE NO LONGER RESIZES THE BACKBUFFER. The resolution is
     established once and every later resize only letterboxes the image. Lay
     content out from Host.Backbuffer.Width/Height (or LogicalWidth/Height),
     never from the canvas/adapter size, and never from OnRenderSurfaceResized's
     arguments — those are the SURFACE's size, not ScreenPx.
  [] Presentation filtering defaults to Linear. A pixel-art game scaled up into
     a larger window goes blurry until it sets
     Configuration.RenderScalingFilter = NearestNeighbor (that is separate from
     tile/image filter quality — set both).
  [] layer[col, row] NEVER wraps, even on a periodic layer; use
     ResolveWrappedTile, or WrapGrid first. WrapGrid normalizes only the ENABLED
     axes and returns its input unchanged when neither axis wraps.
  [] ColliderRegistry.QueryAabb reports unique CANONICAL colliders, so on a
     periodic layer one result can stand for several visible images; use
     QueryInstances when the translated bounds matter.
  [] IEnginePlugin hook parameters are deltaSeconds, not deltaMs (the value
     was always seconds) — only named arguments break.
  [] In timer-driven mode Engine.Tick() is one PRESENTATION opportunity: zero or
     more fixed simulation steps (TimerDrivenSimulationRate, capped by
     MaxTimerDrivenSimulationSteps) and at most one render. Excess accumulated
     time is discarded rather than replayed.
  [] Engine.StopAndWait() throws if called from the engine thread; Engine
     .Dispose() called there defers its managed cleanup to a continuation, so
     the Disposed event arrives after the cycle task finishes, not inline.
  [] Viewport.Zoom > 1 zooms IN. Code written against the older, inverted
     behaviour has to drop its compensation.
  [] Timer.Add validates its length: zero, negative, NaN, infinite and
     sub-tick lengths throw instead of hanging the engine thread.
  [] TilesheetDefinitionSerializer.Save(path, tilesheet) MUTATES a bitmap-only
     tilesheet — it writes a sibling .png and re-points the sheet at it.
  [] gameengine.json's root key is "EngineConfig", and the default path is
     RELATIVE to the process working directory. Pass an absolute path.
  [] An EffectsManager effect instance runs once, and a second effect on the
     same target+channel replaces the first WITHOUT restoring its state.
  [] Keyboard focus: a toolbar click steals focus from the canvas and the
     engine poller then sees nothing. Call EnsureFocus() and hand focus back
     after toolbar interactions.
  [] Sprite positions are GRID cells; RenderSize/Nudge/CollisionArea are
     pixels. SizeNewSpritesToSceneLayer (default true) resizes new sprites to
     the layer's tile size.
  [] Cycle keys are global; constructing a Cycle with an existing key
     replaces it, and StartAnimation(key) fetches a CLONE.
  [] StartAnimation() called on every update shows the first frame for ever.
     Call it when the animation changes.
  [] Save/load: compress flags must agree; load tilesheets with the scenes
     that use them; keep EngineSaveContractResolver if you replace
     SerializerOptions; ValueBags and subclasses do not round-trip.
  [] A TILED MAP has its tiles in the region "tiles", not in the default one, and
     its animated tiles stand still until AnimatedTiles is used. Ask
     TiledMap.EngineCell for the cell of a staggered or hexagonal map.
  [] MusicDuckMultiplier is owned by MusicManager — duck through PushDuck/
     Duck, never by writing AudioMixer.MusicVolume. ClearDucks() rescues a
     leaked duck handle.
  [] PlayStinger rides the music bus: the music slider and any duck turn it
     down. A warning cue the player must hear goes on AudioBus.Sfx through
     PlayStingerOnBus or PlayStingerWithHeldDuck.
  [] An AudioBus of the game's own (AudioMixer.GetBus) is kept in files by its
     NAME; the number is another one in the next run.
  [] The functions of a GameFileLoader run on other threads: no game state in
     them. Clear() or Dispose() the loader when its files are no longer needed.
  [] AN INSTRUMENT FROM AN ASSET PACK MUST REACH THE DISK, EXCEPT .sf2. A .sfz
     and a .dspreset REFERENCE sample files beside them; a .dslibrary or
     .dsbundle IS one file, but it is read IN PLACE BY PATH and nothing is
     unpacked. Only a .sf2 loads from a Stream. Extract the rest from an
     AssetsFile before loading.
  [] Decent Sampler knob positions and modulated parameters are INSTRUMENT
     state, not synthesizer state, so two tracks over one instrument share
     them — right for two players of the same sound, wrong when each part must
     move its own. The (key, instrumentPath, midiFilePath) constructor shares by
     design, through the process-wide MidiMusicPlayer.SharedDecentSamplerCache;
     hand a part its own instrument when it needs its own knobs.
  [] MusicStemSet.FromSunoStems decodes every stem it is given to memory (about
     23 MB per stereo minute at 48 kHz). Name the layers the game will actually
     cross-fade rather than taking the whole export.
  [] Never call IGamepadManager.Update() yourself — the engine refreshes
     gamepad state in both modes.
  [] InputBinding.Key(0x10) (any Shift) does not act on the desktop: the keyboard
     reports the left (0xA0) or the right one (0xA1). Bind both. The same goes
     for Ctrl (0xA2, 0xA3) and Alt (0xA4, 0xA5).

MOVING FROM THE SKIASHARP-BASED VERSIONS
========================================
A game written for a version of this package that drew with SkiaSharp needs these
changes. Behaviour that is not listed is the same.

  * TYPES: every SK* type is now the Gfx* type of the same name, in the namespace
    CodeBrix.GraphicsCore.Skia: SKCanvas -> GfxCanvas, SKPaint -> GfxPaint,
    SKImage -> GfxImage, SKRect -> GfxRect, SKColor -> GfxColor, SKTypeface ->
    GfxTypeface. Replace "using SkiaSharp;" by "using CodeBrix.GraphicsCore.Skia;".
  * EXTENSIONS: the namespace CodeBrix.GameEngine.SkiaSharp is now
    CodeBrix.GameEngine.Skia; ToSKColor() is ToGfxColor(), ToSKRect() is
    ToGfxRect(), and so on.
  * PACKAGES: remove every SkiaSharp package and SkiaSharp.NativeAssets.* package,
    also from the test projects (see INSTALLATION for what a headless project
    references instead).
  * HEADS: one head package per operating system, with .UseLinux() for
    .UseLinuxX11() and .UseWindows() for .UseWindowsWin32() (see MINIMUM
    VIABLE PROJECT). UseDirectSkiaCanvasMode() is gone; remove the call. Drawing on the window directly is what the canvas always does now.
  * GPU TIER: EngineConfiguration.MsaaSampleCount is gone; remove it from code. In
    a configuration file it is ignored. IsGlThreadRendered, GlRenderAndSnapshot,
    GlRenderToCanvas, GlDrawCurrentFrameToCanvas and GlSnapshotCurrentFrame have
    "Gpu" in place of "Gl" in their names, and GpuBackbuffer takes a GfxGpuContext.
    GpuFps is now at most the refresh rate of the display, because a frame is
    drawn when the window is painted. GpuRenderToCanvas and GpuRenderAndSnapshot
    draw the newest recorded frame and no longer have a renderWhilePaused
    parameter. GpuBackbuffer.Initialize is gone; EnsureInitialized(context) is
    all an adapter calls.
  * DRAWING CODE ON THE GPU TIER now runs on the engine thread, as it always did
    on the CPU tier: RenderBackbufferBegin / PostScene / End, OnPostRenderCanvas
    and OnDraw. Code in them that touched XAML elements must use
    UiDispatcher.Post; locks and copies that were there because the UI thread drew
    are not needed any more. An exception in them is now handled like any other in
    the engine cycle. The canvas records (see WHERE A FRAME IS DRAWN).
  * GAMEPADS: part of this package now; see the end of GAMEPADS.

WHAT THIS PACKAGE DOES NOT DO
=============================
  * No LEDs, gyro, touchpad or battery level of a gamepad, and no raw
    joysticks: a device SDL does not know as a gamepad is not reported.
  * 2D and 3D are separate pictures. GpuRendering draws the 2D/2.5D scene on the
    GPU; a 3D world is a GameScene3D in a Game3DView (see 3D SCENES). A 3D model
    does not stand among the sprites of a 2D Scene: ask an asset provider to
    pre-render it into sprite frames (see ASSET PROVIDERS).
  * The 3D part has no physics engine and no networking; GroundWorld knows
    obstacles on flat ground.
  * Mode B (presenter mode) shows pixels the game computed on the CPU; it has no
    way to draw a frame on the GPU.
  * The engine singleton is not restartable after Engine.Dispose(): one game
    host per process lifetime. Stop() (not Dispose) is the restartable halt.
  * It does not un-pause itself: engine input pollers are parked while paused,
    so the resume trigger must come from the hosting application's UI layer.
  * Save files do not persist: value bags (TypedValueBag on state, scenes,
    layers, tiles), in-flight movement/jiggle/pulse state, animation
    playback position, audio playback position, or the music system's state.
    Custom Sprite/Tile subclasses are not round-trip aware.
  * Pre-schema (Newtonsoft-era) save files are rejected, not migrated.
  * Collision overlap events are engine-internal: response is automatic
    (Solid push-out / Trigger report); game logic queries
    ColliderRegistry.QueryAabb itself.
  * No beat/tempo detection for decoded audio — the game supplies the
    MusicTimeline; a MIDI file supplies its own.
  * .opus is not built in (license separation); register
    CodeBrix.Audio.Opus.BsdLicenseForever yourself.
  * It brings no native graphics library of its own — the CodeBrix.Platform head
    package does; a headless consumer references a
    CodeBrix.GraphicsCore.<platform> package.
  * Tiled maps: no zstd compression, no object templates, no staggered map with
    the stagger axis x, and no tile layers of tile sets with one picture per tile.
    XML atlases: no turned pictures. No pictures with a palette cycle.
  * No lock around the scene: a game that changes it from another thread than the
    engine's races with the drawing, on both tiers.

WORKING EXAMPLES ON GITHUB
==========================
Repository root: https://github.com/ellisnet/CodeBrix.Platform.GameEngine

SAMPLES — complete games/demos, each with Linux, Windows and MacOS
heads plus a shared .UI project and a .Game library; each is the reference
consumer for the subsystems it exercises. None of them is in the repository
.slnx: each sample carries its OWN .slnx and is built and run on its own.

  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/Spot.Brix
      Mode A via CodeBrixGameHost: scenes, sprites, tilesheets, engine
      mouse+keyboard input, the toolbar/focus recipe (src/Spot.Brix.UI/Views/
      MainPage.xaml.cs), per-move callbacks (src/libs/Spot.Brix.Game/
      SpotBrixGameHost.cs). It also demonstrates the whole start-up shape a
      finished game wants: a SplashOverlay title card whose completion callback
      starts the music and the opening screen; a CodeBrix.Platform XAML
      ContentDialog (New Game: 2-4 players, names/colours, human or computer,
      board 3x3 to 12x12) driving the engine from the UI thread through
      Engine.EngineDispatcher.Post; a second one with the rules (How to Play);
      a pause while a dialog is open that resumes only what it paused itself
      (src/libs/Spot.Brix.Game/GameDialogGate.cs); option persistence (music, sound effects,
      jiggle, clouds, GPU) in the "spot" section of a gameengine.json kept
      through Engine.Storage (src/libs/Spot.Brix.Game/SpotSettings.cs); and
      EngineState.SaveToFile("savegame.json") when a game ends.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/Platformer.Brix
      Mode A via CodeBrixGameHost, at a pinned 960x576 render resolution
      (GameSurfaceCanvas.SetRenderResolution): a side-view platform game and the
      reference consumer for fixed layer-tile colliders. Collision profiles and
      Tile.CollisionType on world tiles, CollisionAdjust in its INSET form on
      the player/hazards/relics, a foot probe through
      ColliderRegistry.QueryAabb, integrated velocity + gravity movement,
      horizontal camera follow with a dead zone, a view-bound
      DirectRectangle + TextBlock HUD, and a procedural tilesheet painted in
      code (TilesheetRegistry.LoadFromBitmap), so the sample ships no image
      assets. Angry-mushroom enemies walk towards the player and fall into
      pits: side or underside contact returns the player to the start, while
      landing on a mushroom's head while descending flattens it, bounces the
      player, and fades the mushroom out over its fade strip. It is also the
      pixel-art reference for presentation filtering — it sets
      RenderScalingFilter = NearestNeighbor so the letterboxed image stays
      crisp when the window is enlarged.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/SpaceDuel.Brix
      Mode A via CodeBrixGameHost on the GPU tier: Sprite.Rotation on ships and
      lasers, MovementController.WrapX/WrapY for a wrap-around world, two
      parallax star layers, ParticleSurface explosion bursts, AI raiders, a
      per-ship HealthBar, a SplashOverlay title card, explicit Actor/Projectile
      collision profiles with CollisionAdjust insets, TargetFPS 0 / VSync off
      set from Engine.InitializationComplete, and a view-space HUD fed by
      CPSCalculated (GpuFps ?? NetCPS). SPACEDUEL_USE_CPU=1 runs the identical
      game on CpuRendering. All of its art is generated in code.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/Campfire.Brix
      Direct Engine without a canvas, with a GameScene3D in a Game3DView.
      Engine.FixedUpdate runs plain rule classes and a StepFeed hands each step
      to the scene (src/Campfire.Brix.Core/Hosting/CampfireSession.cs). Two
      SoundStages, one around the player and one for the fire, with 3D sound in
      a forest as a setting of the player (Audio/GameSounds.cs). GameScreens with PausesEngine off, opened by the
      phase of the game and renamed in place for another controller
      (Hosting/CampfireScreens.cs). Names of keys and buttons from the bindings
      (Hosting/GameControls.cs), rumble (Hosting/GameRumble.cs), settings kept
      through Engine.Storage (Hosting/GameSettings.cs), and models out of a Kenney zip with
      OpenModelAsGlb (Rendering/GameModels.cs).
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/EffectsDemo
      The reference for 3D scenes: a Game3DView on a page shows a GameScene3D
      with every ready-made effect (FireEffect, SmokeEffect, BurstEffect,
      SparkExplosionEffect, DriftingLightsEffect, LightPillarEffect,
      RainEffect, SnowEffect, SkyLightsEffect) and a LightMood that blends from
      one hour to another (src/libs/EffectsDemo.Game/Scene/EffectsScene.cs).
      Sounds made in code come from a SoundStage. Plain rule classes run
      in Engine.FixedUpdate, a StepFeed hands their states to the scene, and a
      FollowCamera keeps the view free. All of it is in a library that uses the
      core of the engine only, so that it is written once for every platform;
      the page and its view model are the rest. Its tests draw each picture of
      the tour without a window.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/StarSiege.Brix
      Mode A via CodeBrixGameHost on the GPU tier: game rules at a fixed rate
      in OnFixedUpdate (FixedUpdateRate, MaxFixedUpdateSteps) with the HUD in
      OnAfterFixedUpdates (src/libs/StarSiege.Brix.Game/StarSiegeGameHost.cs),
      a boss moved as one CompositeSprite, ParticleSurface emitters and
      bursts, SetRenderResolution, and rules in plain classes with unit tests.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/Torchlight.Brix
      Mode A via CodeBrixGameHost on the GPU tier: a DirectLightLayer with
      DirectLightBlockers (walls from one tile rule, a torch on a wall), both
      darkness overlays tracking it, a following camera with zoom, and a HUD
      above the darkness
      (src/libs/Torchlight.Brix.Game/TorchlightGameHost.cs).
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/Slider
      Mode A, direct Engine: a sliding picture puzzle whose rules are plain
      classes with unit tests, and whose sprites only show them. Changes posted
      with EngineDispatcher.Post, answers through UiDispatcher, slow work on a
      worker thread, engine mouse and keyboard events, rebuild-while-running
      (src/libs/Slider.Game/SliderGame.cs).
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/CoordinateTest
      Mode A, direct Engine: coordinate systems (orthogonal, isometric, hex),
      cameras/views, and a horizontally wrapped scene layer — pan left and the
      wrapped layer keeps going while the parallax layer beside it stops.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/ParticleTest
      Mode A, direct Engine: ParticleSurface/emitters, DirectComposite/
      TextBlock/DirectRectangle, movement easing — plus the campfire click =
      global Pause()/Resume() toggle (UI-level pointer input + letterbox
      mapping; src/libs/ParticleTest.Game/ParticleTestGame.cs,
      OnCanvasPointerPressed). PARTICLETEST_USE_GPU=1 runs it on GpuRendering.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/SoftRender
      Mode B end-to-end: 320x200/70 Hz plasma+starfield, presenter, InputPump,
      raw-PCM blips (SoundChannel), streamed drone (StreamingAudioSource),
      zero-alloc frame loop, loop health stats (src/libs/SoftRender.Game/
      SoftRenderGameHost.cs).
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/GpuRender
      Mode A, direct Engine: the GpuRendering (GPU) showcase and SoftRender's
      GPU-first counterpart — resolution-independent SkSL plasma + starfield
      via a custom DirectDrawingBase subclass (PlasmaBackdrop), stats
      TextBlock with live GPU FPS, click-anywhere pause with a pause overlay
      (paused-frame + snapshot demo), and the default presentation behaviour —
      the resolution is established once and later resizes letterbox, with every
      overlay laid out from the Backbuffer size. GPURENDER_USE_CPU=1 runs the
      same scene on CpuRendering.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/MusicDemo
      The MUSIC SYSTEM reference: volume buses, fades and equal-power
      crossfades, ducking (fire-and-forget and the held-handle form),
      stingers, playlists, layered adaptive stems (MusicStemSet) AND the MIDI
      per-channel route, MIDI rendered through both an SFZ and a Decent
      Sampler instrument, a bar-quantised crossfade ACROSS A TEMPO CHANGE (the
      log says what the tempo map answered and what a fixed grid would have),
      a stems export loaded with MusicStemSet.FromSunoStems, marker jump
      points, and the global pause freezing music and fades together. It
      GENERATES every asset it plays on first run (src/libs/MusicDemo.Game/
      MusicAssetFactory.cs: layers, two tracks, a stinger, an SFZ and a Decent
      Sampler instrument, two MIDI files and a whole stems export), so the
      sample runs anywhere.
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/samples/KenneyAssetsDemo
      The ASSET PROVIDER reference, on the separate
      CodeBrix.Platform.GameEngine.KenneyAssets package: real CC0 Kenney bundles
      shipped beside the executable and registered with one UseKenneyAssets
      call, a Tiled map imported into scene layers, a pre-rendered 3D character
      (a glTF model turned into eight directions of sprite frames by the
      provider) driven by the keyboard and animated through Cycle /
      FrameSequence, atlas sprites as collectibles, a pick-up sound, HUD text in
      a Kenney text font and one rasterised SVG icon — every asset it shows read
      straight out of a bundle. It logs one line per loading step, which is the
      shape a game's own asset loading wants.

TESTS — headless unit tests that double as usage references, in an engine core
suite and a host suite:

  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/tests/CodeBrix.GameEngine.Tests
      EngineStateRoundTripTests.cs / EngineStateSaveTests.cs — populated-graph
          save/load round-trips (scenes/layers/tile grids, shared sprite
          references, cycles, loose-file and asset-pack audio, compression,
          merge semantics), plus a legacy-save regression that strips the newer
          collision members from a real save file and reloads it
      EngineStateMergeTests.cs — IDs repeated inside a save, and the disposal
          of sprites a merge skips or replaces
      AnimatorTests.cs — throttles of zero or below, and a cycle that ends
          with no next cycle
      AnimationStateMachineTests.cs — state machines of sprites: transitions,
          conditions, priorities, events, wrong descriptions, clones and saves
      SpriteTemplateTests.cs — sprites made from a template, and templates that
          cannot be used
      SpriteRotationRoundTripTests.cs, CollisionProfileRoundTripTests.cs — the
          rotation and collision-profile/type members through save and load
      EnginePauseTests.cs — park/resume semantics, no-burst time shifting,
          audio suspend rules, snapshot capture
      EngineInitializationTests.cs, FixedStepAccumulatorTests.cs — the bounded
          start-up wait, retry after a failed Initialize, StopAndWait, dispose
          from inside a cycle, and the timer-driven fixed-step accumulator
      EngineFixedUpdateTests.cs — the fixed-step update hook: step counts per
          cycle, the stall cap, pause freezing, timer-driven mode, rate 0 = off
      SceneTests.cs — pixel layers (and their save/load), and Scene.Empty
          staying out of the scene list
      SceneLayerWrappingTests.cs, LayerPeriodTests.cs, WrappedCameraTests.cs,
          WrappedCollisionTests.cs, WrappedRenderingTests.cs,
          WrappedSpriteTests.cs — layer wrapping end to end: period vectors per
          projection, ResolveWrappedTile/WrapGrid, seam collisions, camera
          follow across a seam, repeated drawing and fog/grid overlays
      ViewportScalingTests.cs, BackbufferBaseTests.cs — the presentation
          transform, establishing and pinning a logical resolution, letterbox
          pointer mapping, and the post-tile overlay pass
      TimerTests.cs — length validation, schedule preservation, one-shot timers,
          missed ticks
      CollisionContactTests.cs — the contacts a game can read, and swept movers
      SeededRandomTests.cs — the fixed numbers of a seed
      SmoothStepMovementTests.cs — the guide's example of smooth 2D movement
      ViewTests.cs, ViewportTests.cs, TextBlockTests.cs — zoom direction,
          anchored zoom, fixed-duration zoom tweens, the render-pass snapshot
      HexAxialCoordinatesTests.cs, SceneLayerCoordinateSystemTests.cs — the
          seven coordinate systems and fractional hex anchors
      SpriteTests.cs, SpriteRotationTests.cs, CompositeSpriteTests.cs,
          SpriteManagerTests.cs, TileTests.cs, SceneLayerTileTests.cs
      TilesheetCollisionAdjustTests.cs, TilesheetCollisionTypeTests.cs,
          TilesheetFactoryTests.cs, TilesheetDefinitionSerializerTests.cs,
          CollisionProfileTests.cs — the collision metadata and .gts round trip
      KeyboardEventPollerTests.cs — IsMonitoringKey answering at once after
          each StartMonitoring* / StopMonitoring* call
      MouseEventPollerTests.cs, TouchEventPollerTests.cs,
          TapGestureRecognizerTests.cs, SwipeGestureRecognizerTests.cs,
          PinchGestureRecognizerTests.cs — throttling, touch lifecycle, gestures
      EffectsManagerTests.cs, EffectGeometryTests.cs, EffectsRenderingTests.cs —
          the effects subsystem, including its pause behaviour
      DirectRadialLightTests.cs, DirectDarknessOverlayTests.cs,
          DirectSceneLayerDarknessOverlayTests.cs — lighting, sampled from a
          rendered backbuffer
      DirectLightBlockersTests.cs, LitAreaBuilderTests.cs — walls that block
          light: the picture and what is redrawn, the lit area compared with
          single rays on random maps, and soft edges with an average of many
      RevealBoundsTests.cs — each reveal source fills only its own part of the
          darkness, with the same bytes as if it filled all of it
      NavigationGridTests.cs, NavigationProfileTests.cs — finding ways: the search
          compared with the distance field on random maps, settings and saving
      SplashOverlayTests.cs, HealthBarTests.cs — the two ready-made components
      DrawOrderTests.cs — the order of things with the same ZOrder: tiles and
          sprites, direct drawings, parts of a composite, views
      ViewOrderTests.cs — changing View.ZOrder, also from another thread and during
          a frame
      InputActionMapTests.cs, InputBindingProfileTests.cs, InputBindingTests.cs,
          InputRepeatTests.cs — the input-action layer over fake keyboards and
          gamepads: latched taps between steps, held-at-start and profile-swap
          suppression, hold-to-repeat timing, stick hysteresis and the
          spring-back settle window, every pad aggregated through hot-plug,
          last device, key claims, and a tap caught by an attached map
      InputActionMapScreenAndMouseTests.cs — actions bound to the mouse, to taps
          and swipes, to buttons on the screen and to diagonals, and the simulated
          gamepad
      InputProfileFormatTests.cs — control profiles as JSON: texts of the web
          engine, every kind of binding, bad documents, the table of the keys
      DrawListTests.cs, DrawListSnapshotTests.cs, DrawCommandTests.cs,
          DrawImageLibraryTests.cs, DrawListDrawingTests.cs — building and
          publishing draw lists (including a reader thread that only ever
          sees whole frames), hit tests, picture lookup and missing-key
          reports, and the pixels each command kind paints on both tiers
      DrawListShapesTests.cs, TextBoxLayoutTests.cs, RenderTargetTests.cs —
          lines, polygons, ellipses, tints, nested transforms and clips, blend
          modes and hit regions under them; where a text box breaks, cuts and
          shrinks its text; what an image of a render target shows, nesting,
          disposal at every moment, and one thread reading while another draws
      DirectRectangleTests.cs, DirectImageTests.cs, ImageInstanceLayerTests.cs,
          DirectDrawingMovableBaseTests.cs, ParticleSurfaceTests.cs,
          MovementControllerTests.cs, PathMovementTests.cs, RefreshQueueTests.cs,
          RenderSurfaceHostTests.cs (the image-layer and particle tests
          include the GPU tier's published copy and a paint thread racing
          the engine thread)
      CachedSoundTests.cs / SfxVoicePoolTests.cs — decode-once preload and the
          pool's cull-policy selection (nothing opens the audio device)
      AudioMixerTests.cs, MusicManagerTests.cs, MusicStemSetTests.cs,
          MusicStemSetSunoTests.cs, MusicTimelineTests.cs,
          MusicQuantizedTransitionTests.cs, MidiMusicTrackLayerTests.cs,
          MidiMusicTrackInstrumentTests.cs — the music system, with fades
          advanced by hand and every instrument, MIDI file and stems export
          built in code (SyntheticInstrumentAssets.cs), so no binary fixture is
          needed to run them
      AudioBusTests.cs — buses of a game's own, mute and fades, with the clock
          of the fades moved by hand and the sound calculated without a device
      GameFileLoaderTests.cs — loading with progress from a fetch function that
          the test answers: sizes, failures, retry, cancel, lookup, freeing
      MusicManagerStingerTests.cs, IMusicManagerTests.cs — stingers on a chosen
          bus and with a held duck (voices go to an internal hook, not an audio
          device), and a music policy tested against a recording IMusicManager
      FixedRateGameLoopTests.cs, PixelFramePresenterTests.cs — Mode B
      InputPumpGamepadTests.cs — the Mode-B gamepad refresh path
      EngineConfigurationTests.cs, ServiceCollectionExtensionsTests.cs,
          EngineLoggerTests.cs, PlatformAudioFactoryTests.cs (the .opus
          registration proof), DirectCompositeTests.cs, GpuBackbufferTests.cs,
          GpuBackbufferOnGpuTests.cs (on a real graphics device; skipped without
          one), GpuFrameRecordingTests.cs and RenderFrameMailboxTests.cs (frames
          recorded on one thread and drawn on another), GpuTextureCacheTests.cs,
          ImageFilterQualityTests.cs, SpacingTests.cs, VariableRateSampleProviderTests.cs,
          AudioResourceTests.cs, AudioResourceDisposalTests.cs,
          AudioResourceManagerPcmTests.cs, SoundChannelTests.cs
      FrameSequenceTests.cs, CycleTests.cs — per-frame animation durations
          (the save-format side is in EngineStateRoundTripTests.cs, including
          a save written before the feature)
      TilesheetDefinitionValidatorTests.cs, TilesheetTests.cs, AssetsFileTests.cs,
          GameAssetProviderRegistryTests.cs, FontManagerTests.cs,
          SvgResourceTests.cs, SvgResourceManagerTests.cs — authoring-time
          validation, the asset-provider contract and the loading unlocks
      KeySuggestionsTests.cs — the "Did you mean" suggestions on a missing
          asset key or region name
  https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/tests/CodeBrix.Platform.GameEngine.Host.Tests
      CodeBrixPlatformUiDispatcherTests.cs — the Host UI dispatcher
      GameHostBaseTests.cs — the host shutdown order (cleanup hooks must not run
          until the cycle has finished) and the fixed-update hooks
      KeyClaimsTests.cs — claiming keys on CodeBrixKeyboardAdapter, which
          keys count as used, and the adapter as an IKeyClaimingAdapter
      WindowLifecycleCoordinatorTests.cs, WindowLifecycleParticipantsTests.cs —
          GameWindowLifecycle's pause/resume/refocus decisions
      ExternalLinkOpenerTests.cs — ExternalLinks' answers for relative links,
          no dispatcher, and a launcher that refuses or fails
      PointerCoordinateMapperTests.cs — pointer normalization across the
          letterbox bars
      SdlGamepadManagerTests.cs, SdlGamepadInputTests.cs — the gamepad manager
          with and without controllers, a gamepad that SDL simulates (hot-plug,
          every kind of input, updates from another thread) and the keyboard
          focus rule in both settings
      SdlAxisConversionTests.cs, SdlGamepadButtonsTests.cs,
          JoystickDeviceScanTests.cs — stick and trigger conversion, the order
          of the button names, and the check for unreadable input devices

QUICK REFERENCE CARD
====================
LIFECYCLE (Engine.Instance)
    void Initialize(string? configFileName = null, bool? autoSaveConfig = null,
                    IKeyboardAdapter? keyboardAdapter = null, IMouseAdapter? mouseAdapter = null,
                    ITouchAdapter? touchAdapter = null,
                    IGamepadManager<IGamepadAdapter>? gamepadManager = null)
    void Start();  void Start(SynchronizationContext uiContext)
    void StartTimerDriven(SynchronizationContext uiContext);  void Tick()
        (Tick = fixed simulation steps + at most one render; see
         Configuration.TimerDrivenSimulationRate / MaxTimerDrivenSimulationSteps)
    void Stop();  void StopAndWait();  void Pause();  void Resume();  void Dispose()
        (StopAndWait joins the cycle thread; it throws on the engine thread)
    bool IsRunning / IsPaused / IsInitialized / IsDisposed
    GfxImage? LastFrameBeforePause;  byte[]? LastFrameBeforePauseAsRgba(out int w, out int h)
    IEngineDispatcher EngineDispatcher   -- Post(Action), PostAsync(Func<Task>), IsOnEngineThread
    IUiDispatcher? UiDispatcher          -- Post(Action), Send(Action), IsOnUIThread
    EngineConfiguration Configuration;  EngineState State;  EngineInputSystems Input
    IGameStorage Storage                 -- NoGameStorage (throws) until the game sets one
    static ILogger<Engine> Logger

HOST (CodeBrix.GameEngine.Host.*)
    class GameSurfaceCanvas : GfxCanvasElement
        event FirstStartedEventHandler FirstStarted   (FirstStartedEventArgs.NewSize)
        RenderSurfaceHost<BackbufferBase> Host;  RenderSurfaceAdapterBase RenderSurfaceAdapter
        bool UseGpuRendering;  void SetRenderResolution(int width, int height)
        bool TrackWindowSize      // false = establish once and letterbox
        PixelFramePresenter UsePixelFramePresenter();  void EnsureFocus()
        void SetPointerCursorHidden(bool hidden)
        Point? WindowToBuffer(Point canvasPoint);  Point? BufferToWindow(Point bufferPoint)
    abstract class CodeBrixGameHost : GameHostBase
        ctor(GameSurfaceCanvas renderSurface);  GameSurfaceCanvas RenderSurface
        void Initialize(string? configPath = null, bool? autoSaveConfig = null,
                        LogLevel logLevel = LogLevel.Warning)
        overrides: LoadAssets, LoadTilesheets, LoadAnimationCycles, Scene CreateInitialScene,
                   CreateInitialViews, CreateSprites, CreateDirectDrawings, OnSceneBound,
                   OnEngineInitialized, OnEngineStarted, OnEnginePaused, OnEngineResumed,
                   OnConfigureGamepads, OnKeyboardAdapterInitialized, OnMouseAdapterInitialized,
                   OnTouchAdapterInitialized, OnRenderSurfaceResized(int, int), OnDisposing,
                   OnFixedUpdate(FixedUpdateStep), OnAfterFixedUpdates(int),
                   OnWindowHidden, OnWindowShown, OnWindowActivated, OnWindowDeactivated,
                   bool EmulateMouseAsTouch (default false)
    abstract class SoftwareRenderedGameHostBase
        ctor(GameSurfaceCanvas renderSurface, int ticsPerSecond)
        void Initialize(LogLevel logLevel = LogLevel.Warning)
        PixelFramePresenter Presenter;  FixedRateGameLoop GameLoop;  GameSurfaceCanvas RenderSurface
        abstract OnLoadContent(), OnTic(), OnRenderFrame(Span<byte> frameBuffer)
        virtual ConfigureInput(), ConfigureGamepads(), ConfigureAudio(), OnShutdown(),
                OnEnginePaused(), OnEngineResumed(), OnWindowHidden(), OnWindowShown(),
                OnWindowActivated(), OnWindowDeactivated(), bool EmulateMouseAsTouch (default false)
    GameWindowLifecycle.Attach(Window, bool pauseWhenHidden = true, bool refocusOnActivate = true)
    static Task<bool> ExternalLinks.OpenAsync(Uri) / OpenAsync(string)
    static class EngineExtensions
        InitializeCodeBrixKeyboardAdapter(this Engine, UIElement element)
        InitializeCodeBrixMouseAdapter(this Engine, UIElement element,
                                       MouseEventConfiguration? mouseEventConfiguration = null)
        InitializeCodeBrixTouchAdapter(this Engine, UIElement element, bool emulateMouse = false)
    CodeBrixKeyboardAdapter(UIElement) / CodeBrixMouseAdapter(UIElement) /
    CodeBrixTouchInputAdapter(UIElement, bool emulateMouse = false);
    static int? CodeBrixKeyboardAdapter.GetKeyCodeFromString(string)
    CodeBrixKeyboardAdapter key claims: ClaimKey(int); ClaimKeys(IEnumerable<int>); UnclaimKey(int);
        UnclaimAllKeys(); IsKeyUsed(int) (any thread); MarkUsedKeysHandled (default true)
    RelativeMouseSession(GameSurfaceCanvas): Begin(), End(), (int DeltaX, int DeltaY) ConsumeDelta()
    CodeBrixPlatformUiDispatcher(DispatcherQueue);  static CodeBrixPlatformUiDispatcher? ForCurrentThread()

MODE B
    FixedRateGameLoop(int ticsPerSecond, Action onTic): Start(), Stop(), Pause(), Resume(),
        PauseWithEngine, MaxCatchUpTics, TicCount, DroppedTics, ActualTicsPerSecond,
        LastException, event Action<Exception> UnhandledException
    PixelFramePresenter: Configure(width, height, PixelBufferFormat, FrameOrientation,
        PixelFrameScaleMode, ImageFilterQuality); PresentFrame(ReadOnlySpan<byte> | uint[] |
        ReadOnlyMemory<byte>); GfxPoint? WindowToBuffer(GfxPoint); GfxPoint? BufferToWindow(GfxPoint)
    static void InputPump.PollNow()

INPUT
    KeyboardEventPoller: StartMonitoringKey(int keyCode, string? displayName = null,
        double timeBetweenEvents = -1, bool isPaused = false); StartMonitoringKeys(IEnumerable<int>,
        double = -1); StartMonitoringAllKeys(double = -1); StopMonitoringKey(int|string);
        StopMonitoringAllKeys(); IsMonitoringKey(int) (at once, any thread);
        event Action<KeyDownEventArgs> KeyDown; IKeyboardAdapter? Adapter
    KeyDownEventArgs: KeyCode, KeyAction (Pressed/Released/Repeated), Modifiers, KeyConfig
    MouseEventPoller: StartMonitoringMouse(bool trackMouseMovement = true,
        double timeBetweenEvents = -1, bool isPaused = false); StopMonitoringMouse();
        event Action<MouseEventArgs> MouseEvent; CurrentPosition; ButtonStates; ScrollDelta
        (both pollers: IDisposable + static Reset(); Engine.Dispose calls both)
    TouchEventPoller: StartMonitoringTouch(double = -1, bool = false); StopMonitoringTouch();
        ActiveTouches; TouchBegan/TouchMoved/TouchEnded (never throttled);
        event Action<GestureEventArgs> TouchEvent;
        TapRecognizer.Tapped / SwipeRecognizer.Swiped /
        PinchRecognizer.PinchStarted|PinchUpdated|PinchEnded
    SwipeGestureRecognizer: MinimumSwipeSpeedPixelsPerSecond (200),
        MinimumSwipeDistancePixels (30)
    PinchedEventArgs: Phase (PinchPhase Began/Updated/Ended), TouchIds, Center,
        StartingDistance, PreviousDistance, CurrentDistance, ScaleDelta, TotalScale
    ITouchAdapter: ActiveTouches; ConsumeEndedTouches(); ConsumeBeganTouches()
    TouchPoint(int Id, Point Position, TouchPhase Phase)
    GamepadEventPoller: StartMonitoringButton(string gamepadId, string button,
        double timeBetweenEvents = -1, bool isPaused = false); StopMonitoringButton(gamepadId,
        button); StopMonitoringAllButtons(gamepadId); event Action<GamepadButtonDownEventArgs> ButtonDown
    Engine.InitializeSdlGamepadManager(bool logStatus = true) -> SdlGamepadManager (Host):
        static bool TryStart(out SdlGamepadManager); IsAvailable; UnavailableReason;
        UnavailableCause; ConnectedAdapters; GetNoControllersHint(); Dispose()
    SdlGamepadAdapter : IGamepadAdapter: InstanceId, Name, IsConnected, GetMappingString()
    SdlGamepadButtons: A B X Y Back Guide Start LeftStick RightStick LeftShoulder
        RightShoulder DPadUp DPadDown DPadLeft DPadRight; All
    IGamepadAdapter: GamepadId, PressedButtons, LeftStick/RightStick (GamepadStickState?),
        LeftTrigger/RightTrigger;  GamepadStickState: X, Y, Magnitude, Angle,
        IsEngaged(float threshold = 0.15f), Direction(float = 0.15f), WithDeadzone(float = 0.15f)
    InputBindingProfile(string name): Bind/Rebind(string action, params InputBinding[]);
        Unbind(action); GetBindings(action); Copy(string name); Actions; KeyCodes
    InputBinding: Key(int keyCode, string? displayName = null); GamepadButton(string);
        DPad(StickDirection); StickPush(GamepadStick, StickDirection); MouseButton(MouseButton);
        VirtualButton(string); Tap(); Swipe(SwipeDirection); Kind; Device
    InputProfileFormat: ToJson(profile | profiles); FromJson(string); AllFromJson(string);
        Write(profile | profiles, Stream); Read(Stream); ReadAll(Stream)
    KeyNames: GetName(int | MouseButton); GetProfileName(int); GetKeyCodes(string)
    SimulatedGamepad(string id = "simulated"): Press/Release(params string[]); ReleaseAll();
        LeftStick/RightStick; LeftTrigger/RightTrigger; Style; SetButtonLabel; HasRumble;
        RumbleRequests; ClearRumbleRequests()
    SimulatedGamepadManager(params IGamepadAdapter[]): Connect/Disconnect(gamepad)
    InputActionMap(InputBindingProfile) | (profile, Func<IKeyboardAdapter?>,
        Func<IEnumerable<IGamepadAdapter>?>[, Func<IMouseAdapter?>, Func<ITouchInput?>]): Profile (swappable); Attach(Engine); Detach();
        Poll(double); Update(double stepSeconds); IsHeld/WasPressed/WasReleased/IsTriggered(action);
        AnyPressed; PressedBindings; GetAxis(neg, pos, GamepadStick? = null, bool vertical = false);
        GetStick(GamepadStick); SetRepeat(action, InputRepeat(delay, interval)); ClearRepeat;
        SuppressHeld(); ClearLatched(); SimulatePress(action); LastDevice; NoteDeviceUsed;
        StickPressThreshold 0.5 / StickReleaseThreshold 0.3 / StickSettleSeconds 0.08 /
        StickDeadZone 0.15; ClaimKeys (true)
    IKeyClaimingAdapter: ClaimKeys(IEnumerable<int>); UnclaimKey(int); IsKeyUsed(int)

TIMERS
    static Timer Timer.Add(string timerID, TimerType type, TimerCycles cycles, double length)
    static Timer Timer.Add(TimerType type, TimerCycles cycles, double length)
        (length must be finite, > 0, >= 1 high-res tick and fit a positive Int64
         of ticks, or ArgumentOutOfRangeException)
    static void Timer.Remove(string timerID);  static void Timer.ClearAll();  static bool Timer.PausedAll
    Timer: event Tick; Paused; SkipMissedTicks (false); MissedTicks; TickCount; Dispose()
    Fixed-step hook: Configuration.FixedUpdateRate (0 = off), MaxFixedUpdateSteps (5);
        Engine events FixedUpdate (Action<FixedUpdateStep>), AfterFixedUpdates (Action<int>);
        FixedUpdateStep: StepNumber, DeltaSeconds, Tick, IndexInCycle, StepsInCycle, IsLastInCycle

SCENE GRAPH
    Scene: SceneLayer AddLayer(int columnCount, int rowCount, int width = 32, int height = 32,
        int zOrder = 0, float parallax = 1f, CoordinateSystemTypes coordinateSystem = Orthogonal);
        AddLayer(SceneLayer); AddPixelLayer(int widthPx, int heightPx, int zOrder = 0,
        float parallax = 1f); RemoveAllLayers(); FullRefreshNeeded; CollisionProfiles;
        CollisionGroups; ValueBag; Dispose()
    CoordinateSystemTypes: Orthogonal 0, IsometricRhombic 1, IsometricAxial 2,
        HexAxialFlatTop 3, HexAxialPointedTop 4, ObliqueRight 5, ObliqueLeft 6
    SceneLayer: this[x, y] (SceneLayerTile?, bounds-checked, never wraps),
        SetTileSize(w, h), ZOrder, Parallax, Visible, IsPixelLayer,
        WrapHorizontally/WrapVertically, OriginPx, ShowGridLines, ShowCollisionBoxes,
        DefaultTileCollisionProfile ("World"),
        GridToWorldPx / WorldPxToGrid / GetAdjacentTile(tile, CardinalDirections),
        SceneLayerTile? ResolveWrappedTile(int column, int row);
        PointF WrapGrid(PointF); GetWrappedOffsets(RectangleF contentBounds,
        RectangleF queryBounds), ColliderRegistry, CollisionResolutionEnabled (true),
        SweepFastMovers (false),
        RefreshQueue, ValueBag
    Tile (SceneLayerTile, Sprite): CurrentFrame, Visible, CollisionsEnabled, CollisionType,
        CollisionTypeByFrame, CollisionArea, AdjustCollisionArea (CollisionAdjust),
        AdjustCollisionAreaByFrame, CollisionProfileName, SetCollisionProfile(name),
        EnableAnimator, TileAnimator, ValueBag
    RenderSurfaceHost<T>: void Bind(Scene newScene, bool limitCameraToWorldBoundPx = true)
        (throws InvalidOperationException if the scene is bound to another host);
        ViewManager; Backbuffer; Effects; RedrawDirtyRectangleOnly;
        event Action<GfxCanvas> RenderBackbufferPostScene
    RenderSurfaceHostBase (presentation): int LogicalWidth / LogicalHeight;
        float PresentationScale; void RequestRenderResolution(int width, int height);
        bool TrackAdapterSize; bool GpuRenderToCanvas(GfxCanvas);
        bool GpuDrawCurrentFrameToCanvas(GfxCanvas); GfxImage? GpuRenderAndSnapshot();
        GfxImage? GpuSnapshotCurrentFrame()
    RenderSurfaceAdapterBase: PresentationTransform Presentation; float PresentationScale;
        Point AdapterPxToScreenPx(PointF); void DrawImage(GfxCanvas, GfxImage, GfxColor);
        protected SetDevicePixels(float devicePixelsPerUnit, int deviceWidth, int deviceHeight)
    PresentationTransform (readonly record struct): float Scale; GfxRect DestinationRect;
        static Fit(int bufferW, int bufferH, int adapterW, int adapterH); FitInteger(same
        [, int deviceW, int deviceH, float devicePixelsPerUnit]);
        bool TryAdapterPxToScreenPx(PointF, out PointF); Rectangle ScreenRectToAdapterRect(Rectangle)
    RenderScalingFilter: Linear, NearestNeighbor
    ViewManager: ConfigureSingleFullView(float zoom = 1f, int zOrder = 0);
        ConfigureVerticalSplit(float leftZoom = 1f, float rightZoom = 1f);
        AddView(Rectangle targetRectPx, float zoom = 1f, int zOrder = 0, RectangleF? worldBoundsPx = null);
        ClearViews(); Views
    View: Camera; Viewport; ZOrder; MinZoom 0.1; MaxZoom 8;
        ZoomAroundScreenPoint(layer, screenPoint, targetZoom, durationSeconds);
        ScreenPxToWorldPx / WorldPxToScreenPx / ScreenPxToGrid /
        WorldRectToScreenRect / ScreenRectToWorldRect
    Viewport: Zoom (>1 = zoomed IN); SnapZoom(zoom); ZoomTo(zoom, lerpPerSecond);
        ZoomToOverDuration(zoom, durationSeconds); TargetRectPx; Resize(w, h);
        ScreenOffsetPx; VisibleWorldSizePx; events TargetRectChanged, ZoomChanged

TILESHEETS / SPRITES / ANIMATION
    TilesheetRegistry.Instance: LoadFromImageFile(string name, string imageFilePath);
        LoadFromBitmap(name, GfxBitmap); LoadFromStream(name, Stream);
        LoadFromAssetsFile(AssetsFile, string entryName); LoadFromDefinitionFile(string gtsPath);
        LoadFromDefinition(TilesheetDefinition, string? baseDirectory = null);
        LoadFromDefinitionAsset(AssetsFile, string gtsEntryName); TryGet; GetOrNull; this[name]
    Tilesheet: DefaultRegion, Regions, GetRegion(name), this[regionName],
        this[regionName, x, y], GetFrame(x, y), ApplyMask(GfxColor? maskColor = null, byte tolerance = 5);
        AddRegion(string name, Rectangle area, Size tileSize, Spacing? tilePadding = null,
        Spacing? regionMargin = null, CollisionAdjust? collisionAdjust = null,
        TileCollisionType collisionType = None);
        PersistImageToFile(string path, GfxEncodedImageFormat format = Png, int quality = 100)
    TextureAtlas: static Read(string name, Func<string, Stream>? openFile = null);
        static Read(Stream, string documentPath = "", openFile = null); static Parse(xml, documentPath = "");
        RegisterTilesheet(sheetName[, GfxBitmap]); Find(name); SubTextures; Repeated; Warnings;
        ImagePath; ImageFileName; OutsideOf(Size)
        (SubTexture: Name, Area, Trim; sheet["beam0.png", 0, 0])
    TilesheetRegion: CollisionAdjust; CollisionType; CollisionArea;
        Get/TryGet…Override/Set/Clear FrameCollisionAdjust(x, y, …);
        Get/TryGet…Override/Set/Clear FrameCollisionType(x, y, …); GetFrameCollisionArea(x, y)
    Frame: CollisionAdjust; CollisionArea; HasCollisionAdjustOverride;
        ClearCollisionAdjustOverride(); CollisionType; HasCollisionTypeOverride;
        ClearCollisionTypeOverride()
    TilesheetDefinitionSerializer: Load(string|Stream); Save(string filePath, TilesheetDefinition);
        FromJson(string); ToJson(TilesheetDefinition); FromTilesheet(Tilesheet, string? baseDirectory = null,
        bool makePathsRelative = false); Save(string filePath, Tilesheet, bool makePathsRelative = true)
        (the Tilesheet overload writes a sibling .png for a bitmap-only sheet
         and re-points the sheet at it; Load/FromJson throw InvalidDataException
         for a null entry in Regions)
    TilesheetDefinitionValidator (static): IReadOnlyList<string> Validate(TilesheetDefinition,
        int? imageWidth = null, int? imageHeight = null);
        (long Columns, long Rows) GridSize(TilesheetRegionDefinition)
    SpriteManager.Instance: Sprite CreateSprite(SceneLayer sceneLayer, Frame frame, string? id = null,
        string? collisionProfileName = null); CreateSprite(SpriteTemplate, SceneLayer, Vector2,
        string? id = null); CloneSprite(Sprite[, SceneLayer]);
        Sprite? GetSpriteByID(string ID); GetSpritesAtViewPixel(...);
        GetSpritesInWorldRectRange(...); GetSpritesInViewRectRange(...);
        bool SizeNewSpritesToSceneLayer; string DefaultCollisionProfile ("Actor")
    Sprite: SetPosition(Vector2 pos) (grid); Visible; RenderSize; Rotation (degrees, clockwise,
        applied in Sprite.Draw); VisualBoundsWorld; GetVisualBoundsScreen(View);
        event Action<Sprite>? VisualBoundsChanged; Movement; TileAnimator;
        ResizeTo / ScaleBy / PulseTo / PulseBy / StopPulse / CancelResize; StartJiggle / JiggleOnce / StopJiggle
    FrameSequence: AddFrame(sheet, x, y); AddFrame(Frame, double durationSeconds);
        SequenceCycleType (CycleType Simple/Repeating/PingPong); per-frame durations:
        double? GetDurationSeconds(int); SetDurationSeconds(int, double?); HasFrameDurations;
        ClearFrameDurations()
    Cycle(FrameSequence seq, double throttleSeconds, string key); NextCycle;
        CurrentFrameDurationSeconds; TotalCycleTime
    Animator: CurrentCycle; IsCycling; StartAnimation(); StartAnimation(key);
        StopAnimation(); events Started, Stopped (StopReason), Cycled
    AnimationStateMachine(AnimationStateMachineDefinition); static Register(machine), Get(key),
        TryGet(key, out machine), Unregister(key); Key; DefaultState; ValidStates
    Sprite: BindStateMachine(machine, string? initialState = null, bool startAnimation = true);
        bool SetState(name); UnbindStateMachine(); CurrentState; event StateChanged;
        StateMachine: SetBoolean(name, bool); SetNumber(name, double); Trigger(name);
        IsTransitioning; Definition

MOVEMENT / COLLISION
    MovementController: MoveTo(target, seconds, EasingKind|Func); MoveBy(delta, seconds, easing)
        or MoveBy(delta, speed); MoveToward(target, speedPerSec); OnBeginning(Action); OnComplete(Action);
        CancelScript(); StopAllMovement(); SetVelocity / SetAcceleration / SetMaxSpeed / SetLinearDamping;
        FollowPixelSoft/Hard, FollowTileSoft/Hard, Unfollow(); StopAllMovement() also unfollows;
        WrapX / WrapY (public setters); MovementState; IsScripted;
        NavigateTo(NavigationGrid, Point destination, float speed[, NavigationProfile?]);
        FollowPath(NavigationPath, float speed);
        event Action<Point>? WaypointReached, PathCompleted, PathBlocked
    NavigationGrid(SceneLayer) / (int width, int height) / (bool[,] walkable): Width; Height; Layer;
        Version; AllowDiagonals; FindPath(Point start, Point destination[, profile]);
        GetReachableTiles(Point start, double budget = infinity, profile = null);
        CreateDistanceField / CreateStepField(Point destination, profile = null);
        CanStep(from, to[, profile]); IsWalkable(tile[, profile]); GetTraversalCost(tile[, profile]);
        SetWalkable(tile | x, y, bool); SetTraversalCost(tile | x, y, double); SetTerrain; GetTerrain;
        SetSettings(tile, NavigationSettings?); GetSettings(tile); MaximumTraversalCost
    NavigationPath: Found; Waypoints; TotalCost; GetStepOffset(int waypointIndex)
    DistanceField: Destination; GetDistance(Point from); Point? GetNextStep(Point from)
    NavigationSettings (record): Terrain; Walkable; TraversalCost; Entry; Exit;
        Resolve(tile, frame, region); GetValidationError()
    NavigationDirections (flags): None, N, NE, E, SE, S, SW, W, NW, All
    NavigationProfile: Allow(string terrain, double cost = 1); Block(string terrain); AdjustCost
    NavigationProfileRegistry (Scene.NavigationProfiles): Define(name, profile); Get(name);
        TryGet(name, out profile); GetProfileNames()
    SceneLayerTile / Frame: Navigation; EffectiveNavigation
    TilesheetRegion: Navigation; GetFrameNavigationOverride(x, y); SetFrameNavigation(x, y, settings)
    Sprite: SetNavigationProfile(string? name); NavigationProfileName; NavigationProfile
    TileCollider(Tile tile, int collisionGroup, int collidesWith,
                 CollisionResponseType responseType = Solid)
    TileCollisionType: None, Blocking, Trigger   (serialized as a string)
    CollisionAdjust(int top, int bottom, int left, int right): Top/Bottom/Left/Right are
        INSETS on their own edge in pixels of the picture (positive shrinks the box); None;
        ApplyTo(Rectangle); Scale(Size sourceSize, Size destinationSize)
    CollisionProfileNames: World, Actor, Projectile, Sensor
    CollisionProfileRegistry (Scene.CollisionProfiles): Define(name, collisionGroup,
        collidesWith, collidesWithAll); Get(name); TryGet(name, out); GetProfileNames()
    CollisionGroupRegistry: int Define(string name); int Get(string name);
        int GetMask(IEnumerable<string> names); WorldStatic/Actors/Projectiles/Triggers
    ColliderRegistry.QueryAabb(in Aabb area, int layerMask, int collidesWithMask,
                               List<ICollider> results, ICollider? ignore = null)
        (unique CANONICAL colliders)
    ColliderRegistry.QueryInstances(in Aabb area, int layerMask, int collidesWithMask,
                               List<ColliderInstance> results, ICollider? ignore = null)
    ColliderRegistry: TeleportDistancePx (512); ForgetMotion(ICollider)
    ColliderInstance(ICollider Collider, Aabb BoundsWorldPx)
    CollisionManager (Engine.Managers.Collisions): CollectContacts (false); TakeContacts();
        TakeContacts(List<CollisionContact>); PendingContacts; MaxPendingContacts;
        DroppedContacts; Clear()
    CollisionContact: Layer; First; Second; FirstCollider; SecondCollider; Kind; Push
    ContactKind: Solid, Trigger
    Sprite: bool? SweepFastMovement (null = as SceneLayer.SweepFastMovers); ForgetMotion()
    Aabb(float minX, float minY, float maxX, float maxY): Intersects(in Aabb), Center, ToRectangle()

EFFECTS / LIGHTING / COMPONENTS
    host.Effects (EffectsManager): Run<TEffect>(View|SceneLayer target, TEffect effect);
        Cancel(effect); CancelAll(); ActiveEffects
    FadeInEffect / FadeOutEffect(float seconds, EasingKind = Linear)
    SlideInEffect / SlideOutEffect(EffectDirection, float seconds, EasingKind)
    FillEffect / EraseEffect(EffectDirection, float seconds, EasingKind = Linear)
    ZoomInEffect / ZoomOutEffect(float targetZoom, float seconds)          -- View only
    EarthquakeEffect(float seconds, float intensityPx = 8f, bool decay = true,
                     int? randomSeed = null)                               -- View only
    DisplayEffect: Id, DurationSeconds, Easing, Status (EffectStatus), Progress,
        events Completed / Cancelled, Cancel()
    DirectRadialLight(Color, host, SceneLayer, PointF centerWorldPx, float radiusWorldPx, nickname)
    DirectLightLayer(host, SceneLayer): AddTorchLight(centerWorldPx, radiusWorldPx, color, nickname)
    DirectLightBlockers(SceneLayer, Func<SceneLayerTile, bool>? tileRule = null): AddRectangle(RectangleF) /
        RemoveRectangle / RefreshTiles / FaceDepthPx / SourceSizePx (soft edges);
        set as Blockers of a light layer, light or reveal source
    DirectDarknessOverlay(host, View, SceneLayer projectionLayer, nickname)
    DirectSceneLayerDarknessOverlay(host, SceneLayer, Rectangle worldBounds, nickname)
        both: AddRevealSource / TrackLight / TrackLightLayer / UntrackLight / ClearRevealSources
    SplashOverlay.TryCreate(string|Stream image, host, View, fadeIn 0.45f, hold 3f,
        fadeOut 0.45f, onHolding, onHoldingAsync, onSplashCompleted, nickname) -> null on failure
    HealthBar(host, Sprite target, float maxValue, Size? size = null, Point? offsetPx = null,
        string? nickname = null); HealthBar(host, SceneLayer, PointF anchorPx | Func<PointF>
        anchorProvider, float maxValue, ...): SetValue / SetFillColor / SetTrackColors /
        SetThresholdColors / SetThresholds / Show / Hide / SetAnchor; AnchorPx;
        HasAnchorProvider; Target (null for an anchored bar)

PARTICLES (Drawing.Direct.Particles)
    ParticleSurface: Emitters; Burst(emitter, count); ActiveParticleCount; GlobalEmitScale;
        Random (SeededRandom?); UpdatesItself (true); Advance(float seconds); Restart(ulong seed);
        Clear(); Particles
    SeededRandom(ulong seed = DefaultSeed): static FromInt32(int); State; NextUInt64();
        NextDouble(); NextSingle(); Range(min, max); Below(count); Gaussian();
        GaussianRange(min, max, stdDev01)

DRAW LISTS (Drawing.Direct.DrawLists)
    DrawList(DrawImageLibrary? images = null, int capacity = 256): Clear(); Publish() ->
        DrawListSnapshot; Published; Count; Commands; HitRegions; Images; Add(in DrawCommand)
        bool Image(GfxImage?|Frame|string assetKey, string? frameName, x, y, width, height,
            rotation = 0, alpha = 1, DrawImageFit fit = Contain, GfxColor? tint = null)
        bool ImageRegion(GfxImage?, GfxRect source, x, y, width, height, ... as Image)
        bool ImageTarget(RenderTarget target, x, y, width, height, rotation = 0, alpha = 1,
            fit = Contain, tint = null)
        Rectangle(x, y, width, height, GfxColor fill, GfxColor stroke = default, strokeWidth = 0,
            cornerRadius = 0, alpha = 1, rotation = 0);  Rectangle(GfxRect, fill, ...)
        Circle(x, y, radius, fill, stroke = default, strokeWidth = 0, alpha = 1)
        Ellipse(x, y, width, height, fill, stroke = default, strokeWidth = 0, alpha = 1,
            rotation = 0)
        Line(x1, y1, x2, y2, color, thickness = 1, alpha = 1)
        bool Polyline(ReadOnlySpan<GfxPoint>, color, thickness = 1, alpha = 1)
        bool Polygon(ReadOnlySpan<GfxPoint>, fill, stroke = default, strokeWidth = 0, alpha = 1)
        Text(text, x, y, string typefaceKey|GfxTypeface, size, GfxColor color,
            GfxTextAlign align = Center, alpha = 1, rotation = 0)
        TextBoxLayout TextBox(text, left, top, width, string typefaceKey|GfxTypeface, size, color,
            GfxTextAlign align = Left, alpha = 1, rotation = 0, bool breakAnywhere = false,
            int? maxLines = null, double? maxHeight = null, double? shrinkToFit = null,
            lineSpacing = 1);  TextBox(TextBoxLayout, left, top, color, alpha = 1, rotation = 0)
        PushTransform(Matrix3x2); PopTransform(); PushClip(GfxRect); PopClip();
        SetBlend(DrawBlendMode Alpha|Additive|Multiply);
        BeginTarget(RenderTarget, GfxColor? clear); EndTarget()
        HitRegion(x, y, width, height, string id);  HitRegion(GfxRect, string id); SkippedCount
    DrawListSnapshot: Empty; Commands; HitRegions; Number; HitTest(x, y) -> DrawHitRegion?;
        HitRegion(id) -> DrawHitRegion?
    TextBoxLayout.Create(text, width, string typefaceKey|GfxTypeface, size, align = Left,
        breakAnywhere = false, maxLines = null, maxHeight = null, shrinkToFit = null,
        lineSpacing = 1): Lines; Size; Width; Height; ContentWidth; LineHeight; Ascent; Descent;
        Fits; Truncated; TextEnd; MissingCharacters; Bounds(x, y); LineBounds(line, x, y);
        InkBounds(x, y)
    RenderTarget(width, height): Width; Height; Resize(width, height);
        Draw(DrawListSnapshot, GfxColor? clear); DrawTo(GfxCanvas, GfxRect, alpha = 1,
        filterQuality = Low); GfxImage ToImage(); GfxBitmap ToBitmap(); IsDisposed; Dispose();
        MaxDimension
    DrawListDrawing(host, SceneLayer|View, Rectangle bounds, DrawList | Func<DrawListSnapshot?>,
        nickname = null): Current; FilterQuality
    DrawImageLibrary: Get(assetKey, frameName = null); Preload(assetKey, frameNames);
        AddTilesheet(key, Tilesheet); AddImage(key, frameName, GfxImage); Missing; Count

AUDIO / MUSIC
    AudioResourceManager.Instance: LoadFromFile / LoadFromStream / LoadFromPcm(key, data, rate,
        bits, channels) / LoadFromEngineAssetsFile(pack); bool TryPlaySfx(string key, float volume,
        float pan, int priority); TryPlaySfxOnBus(key, AudioBus, volume, pan, priority); SfxPool;
        PreloadShortSoundEffectMaxSeconds;
        AudioResource? Clone(key, newKey = null, volume = null, pan = null)
    AudioResource: Play(fromStart) / Pause / Resume / Stop / Seek; IsLooping; Volume; Pan;
        PlaybackSpeed (1.0 default, clamped MinimumPlaybackSpeed 0.25 - MaximumPlaybackSpeed 4.0;
        pitch follows speed); Duration; CurrentTime
    AudioSystem.Initialize(int sampleRate, int channels); AudioSystem.Shutdown()
    SoundChannel: SetClip(key); Play(volume, pan, pitch); Volume/Pan/Pitch; State
    StreamingAudioSource: FillAudioBuffer(Span<float>) callback or ISampleProvider; Start/Stop; Volume
    AudioMixer: MasterVolume, MusicVolume, SfxVolume, MusicDuckMultiplier (read-only); MasterMuted;
        GetBus(name) -> AudioBus; GetBusName(bus); Buses; GetBusVolume(bus) (heard now);
        GetBusVolumeSetting(bus); SetBusVolume(bus, volume); FadeBus(bus, volume, TimeSpan);
        FadeMaster(volume, TimeSpan); IsBusMuted(bus); SetBusMuted(bus, muted);
        EffectiveVolume(volume, bus); Reset()
    AudioBus: None (master only), Music, Sfx, or one of the game's own. Bus property on AudioResource,
        SoundChannel, StreamingAudioSource, SfxVoicePool, PlacedSound, MusicTrack
    SfxVoicePool: TryPlay / TryPlayOnBus(.., AudioBus, ..)(CachedSound | AudioResource | key);
        SoundStage: TryPlay / TryPlayOnBus(key | CachedSound, AudioBus, place, volume, priority, falloff)
    MusicManager.Instance: Play(track, fadeIn[, MusicTransitionQuantize]); CrossfadeTo(track,
        TimeSpan duration[, MusicTransitionQuantize]); Stop(fadeOut[, quantize]); Pause(); Resume();
        Seek(); PushDuck(depth, attack, release) -> IDisposable; Duck(depth, attack, hold, release);
        ClearDucks(); PlayStinger(key, volume, duckMusic); PlayStingerOnBus(key, bus, volume, duckMusic,
        duckDepth) -> bool; PlayStingerWithHeldDuck(key, duckDepth, attack, release, bus = Sfx, volume)
        -> IDisposable; MusicVolume (the music slider); Play(playlist, crossfade); Next(crossfade);
        JumpToMarker(name); HasPendingTransition; CancelPendingTransition(); NowPlaying; IsPlaying;
        PlayStreaming(fadeIn) -> StreamingMusicTrack (plays the registered provider; idempotent)
    IMusicManager (MusicManager implements it; the test seam): MusicVolume; DuckMultiplier; PushDuck;
        Duck; ClearDucks; PlayStinger; PlayStingerOnBus; PlayStingerWithHeldDuck
    Engine.Instance.Managers.StreamingMusic (StreamingMusicRegistry): Provider; HasProvider;
        Register(IStreamingMusicProvider); Unregister(); CreateTrack()
    IStreamingMusicProvider: Name; Description; State; Fault; StateChanged; Start(sampleRate,
        channels); Stop(); int Render(Span<float> left, Span<float> right)
    StreamingMusicState: Stopped, Starting, Playing, Starved, Faulted
    StreamingMusicTrack(provider) / (key, provider): Provider; State; Fault; SampleRate; Channels;
        SuspendOnEnginePause; UnclaimedOutputSampleRate (48000)
    MusicTimeline(beatsPerMinute, beatsPerBar[, offsetSeconds, markers]);
        MusicTimeline(MidiTempoMap, beatsPerBar[, offsetSeconds, markers]);
        static FromMidiFile(path) / FromMidiEvents(events) / FromMidiSequence(sequence, beatsPerBar);
        TempoMap; HasTempoChanges; BeatsPerMinute; BeatsPerBar; SecondsPerBeat; SecondsPerBar;
        OffsetSeconds; Markers; TimeToNextBoundary(position, quantize); TryGetMarker(name, out time);
        MusicMarker(string Name, TimeSpan Time)
    MusicStemSet(key, params stem paths) / (key, IReadOnlyDictionary<string,string>) /
        (key, names, decoded): this[stem].FadeTo(volume, TimeSpan); Stems; Count; Problems;
        static FromSunoStems(key, stemsZipOrFolder[, SunoLoadOptions], params stemNames)
    MidiMusicTrack(key, instrumentPath, midiFilePath) -- .sf2 / .sfz / .dspreset / .dslibrary /
        .dsbundle / a folder holding a preset; (key, SoundFont | SfzInstrument |
        DecentSamplerInstrument, MidiSequence); Problems; Player (MPE lives here);
        SetLayerVolume(channel, v); FadeLayerTo(channel, v, TimeSpan); SetLayerPan; Speed

SAVE / LOAD / ASSETS / CONFIG
    EngineState: SaveToFile(path, compress); static LoadFromFile(path, compressed[, parts]);
        static MergeFromFile(path, overwriteExisting, parts); SerializerOptions; ValueBag
    AssetsFile.LoadOrCreate(path); Get(AssetTypes, name); this[AssetTypes, name]; Add(AssetTypes, path); Save()
        static AssetsFile Load(Stream stream, string? password = null, bool register = true)
            (caller owns the stream; empty FilePath, so no Save and not in engine saves)
        static void Validate(string path, string? password = null, bool testData = true)
    TiledMap: static Read(string name, Func<string, Stream>? openFile = null);
        static Read(Stream, string documentPath = "", openFile = null); static Parse(xml, documentPath = "");
        ReadTilesets(openFile = null); ImportInto(mapKey, Scene[, Func<TiledTileset, GfxBitmap> imageFor],
        TiledMapImportOptions? options = null); EngineCell(layer, column, row); TilesetFor(gid);
        TileInfo(gid); FindTileLayer(name); FindObjectGroup(name); Tilesets; TileLayers;
        ObjectGroups; ImageLayers; Properties; Warnings; MaxLayerCells; MaxMapCells
    TiledMapImport: Scene; Layers; LayerNames; Tilesheets; ObjectGroups; ImageLayers;
        AnimatedTiles (Start(cycleKey), CreateSequence()); CoordinateSystem; MapSizePx; TileSize; Warnings
    TiledTileset: static Read(Stream, documentPath = ""); static Parse(xml, documentPath = "");
        FindTile(id); Tiles (TiledTile: Type, Properties, Animation, Collision, Image)
    TiledTileLayer: Gids; GidAt(column, row); StartColumn; StartRow; Width; Height; Opacity; TintColor
    TiledProperties: GetString / GetInt / GetDouble / GetBool / GetColor(name) (null = missing); Find(name)
    TiledGid (static): GetTileId(gid); IsEmpty(gid); IsFlippedHorizontally / Vertically / Diagonally(gid)
    Engine.Managers.AssetProviders (GameAssetProviderRegistry): Register(IGameAssetProvider);
        Unregister(id, dispose = true); Providers; TryFind(key, out provider);
        TryDescribe(key, out descriptor); Describe(GameAssetQuery? query = null);
        LoadTilesheet(key, TilesheetMaterializeOptions?); LoadAudio(key, volume, pan);
        LoadFont(key); ImportTiledMap(key, Scene, TiledMapImportOptions?);
        LoadModel(key, ModelMaterializeOptions?);
        LoadModelAnimation(key, animationName, framesPerSecond = 24); Clear()
        (capabilities: ITilesheetAssetSource, IAudioAssetSource, IFontAssetSource,
         ITiledMapAssetSource, IModelAssetSource; model data = the GameModel family
         in Assets.Models; model sprites = TilesheetMaterializeOptions.ModelRender,
         region per animation, sheet["walk", frame, direction])
    GameFileLoader: Add(name); Add(name, Func<GameFileRequest, ValueTask<byte[]>>, bytesExpected);
        AddStream(name, Func<GameFileRequest, ValueTask<Stream>>, bytesExpected); Start(); Cancel();
        LoadAsync(IProgress<GameFileLoadProgress>?, token); Retry([name]); Progress; IsRunning; Items;
        Failures; MaximumAtOnce (6); Completed; TakeBytes(name); Remove(name); Clear(); Dispose()
    GameFileRequest: Name; CancellationToken; Report(bytesReceived, bytesExpected)
    GameFileLoadProgress: Done; Failed; Total; Fraction; BytesReceived; BytesExpected; IsComplete
    EngineConfiguration: TargetFPS, RenderScale, RenderScalingFilter, IntegerScaling, VSync,
        TimeBetween*Events, TimeBetweenGamepadStateUpdates, AllowGamepadInputWithoutFocus,
        StartInitializationWaitTimeout,
        TimerDrivenSimulationRate, MaxTimerDrivenSimulationSteps, FixedUpdateRate (0 = off),
        MaxFixedUpdateSteps (5), LoggingMode,
        LoggingQueueCapacity, FlushAsyncLogsOnShutdown, PauseSuspendsAudio,
        PauseShortSoundEffectSeconds, StateFiles, ConfigurationSections
    EngineConfigurationFile: static CreateNew/Load(string? configFileName = null,
        bool? autoSave = null); FileName; FilePath; AutoSave; EngineConfig; Save();
        Save(string jsonPath); Dispose()  -- JSON root key "EngineConfig";
        the default file name is RELATIVE to the working directory; read once
    IGameStorage (Engine.Instance.Storage), all asynchronous with a CancellationToken last:
        ExistsAsync(name); ReadAsync(name) -> byte[]?; WriteAsync(name, bytes);
        DeleteAsync(name) -> bool; ListAsync(folder = "") -> IReadOnlyList<string>
        extensions: ReadTextAsync; WriteTextAsync(name, text);
            ReadJsonAsync<T>(name[, options | JsonTypeInfo<T>]);
            WriteJsonAsync<T>(name, value[, options | JsonTypeInfo<T>])
        LocalFolderGameStorage: static Open(gameName, folder = null);
            static OpenBesideApplication(gameName); static SystemFolder; Folder;
            GetFullPath(name); OpenRead; Write(name, Action<Stream>); TryReadText; WriteText;
            TryReadJson; WriteJson; Exists; Delete; ListFiles
        NoGameStorage: the default, throws NotImplementedException
        GameFileName (static): Check(name); CheckFolder(folder)  -- throw ArgumentException
    TypedValueBag: Set<T>(ValueKey<T>, T); Get<T>(ValueKey<T>, T defaultValue = default);
        TryGet<T>(ValueKey<T>, out T?); Remove<T>; Contains; Clear(); Clone()

================================================================================
END OF AGENT-README
================================================================================
