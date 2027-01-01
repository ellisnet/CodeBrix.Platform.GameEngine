================================================================================
EXTRAS-README: CodeBrix.Platform.GameEngine
Samples, tools and other content in this repository that is not part of a NuGet package
================================================================================

Nothing described in this file ships in any of the NuGet packages, and nothing
here builds as part of the library build, the test run or the packaging build.
None of it is in CodeBrix.Platform.GameEngine.slnx, deliberately: that solution
holds only the product projects and their tests.

  samples/    complete games/demos — the living reference for the engine
  tools/      hand-run developer and maintainer utilities

SAMPLES
=======
samples/ holds complete CodeBrix.Platform applications. Each has the same
shape: a shared .UI shared-project (App.xaml, Views/MainPage.xaml), a .Core
library holding the view models and the engine reference, a .Game library
holding the game itself, and three executable heads — Linux, Windows and
MacOS. Each sample carries its OWN .slnx, so it is built and run on its own:

    dotnet run --project samples/<Name>/src/<Name>.Linux/<Name>.Linux.csproj

Swap the head project for <Name>.Windows or <Name>.MacOS on the other
platforms. Each sample is the reference consumer for the subsystems it
exercises.

samples/Spot.Brix
-----------------
Mode A via CodeBrixGameHost — the recommended hosting shape. Scenes, sprites,
tilesheets, engine mouse and keyboard input, the toolbar/focus recipe
(src/Spot.Brix.UI/Views/MainPage.xaml.cs) and per-move callbacks
(src/libs/Spot.Brix.Game/SpotBrixGameHost.cs). Start here to see what a normal
game host looks like.

It is also the reference for a finished game's start-up and settings shape: a
SplashOverlay title card whose completion callback starts the music and the
opening screen; two CodeBrix.Platform XAML ContentDialogs: New Game (2-4
players, per-player name / human-or-computer / colour with automatic
de-duplication, board 3x3 to 12x12) reached from the toolbar button or from the
first left click on the opening screen, driving the engine from the UI thread
through Engine.EngineDispatcher.Post, and How to Play (the rules), also on the
toolbar. The game and its music pause while a dialog is open and go on when it
closes, unless something else had paused the game before
(src/libs/Spot.Brix.Game/GameDialogGate.cs, with tests in the sample's tests/
folder); a new game that the dialog starts is posted while the engine is still
paused and runs first when it goes on. Also here: option persistence (music,
sound effects, jiggle, clouds, GPU) through Engine.Storage, in the "spot" section
of a gameengine.json beside the program; and
EngineState.SaveToFile("savegame.json") when a game ends. The GPU option takes effect on the next start.

The game is laid out for a picture of one fixed size (SetRenderResolution), which
the canvas fits into the window. src/libs/Spot.Brix.Game/Game/SpotBoardLayout.cs
puts the board in the middle of that picture and makes its squares as large as
the height allows, so every board size fills the picture and the scores have
their own room in the corners. The tests check, for every board size, that a
click hits the square that is drawn there.

samples/Platformer.Brix
-----------------------
Mode A via CodeBrixGameHost at a pinned 960x576 render resolution
(GameSurfaceCanvas.SetRenderResolution) — a side-view platform game and the
reference consumer for fixed layer-tile colliders. Collision profiles and
Tile.CollisionType on the world tiles, CollisionAdjust in its INSET form on the
player, hazards and relics, a foot probe through ColliderRegistry.QueryAabb,
integrated velocity + gravity movement, horizontal camera follow with a dead
zone, a view-bound DirectRectangle + TextBlock HUD, and a procedural tilesheet
painted in code (TilesheetRegistry.LoadFromBitmap), so the sample ships no
image assets. Angry-mushroom enemies walk towards the player and fall into pits:
side or underside contact returns the player to the start, while landing on a
mushroom's head while descending flattens it and bounces the player. It is also
the pixel-art reference for presentation filtering (RenderScalingFilter =
NearestNeighbor, alongside the tile filter it already set). A/D or the arrow keys
move, W / Up / Space jump, R restarts, Esc quits.
samples/Platformer.Brix/README.md explains the level rules and how the sample is
put together.

samples/SpaceDuel.Brix
----------------------
Mode A via CodeBrixGameHost on the GPU tier. Sprite.Rotation on ships and
lasers, MovementController.WrapX/WrapY for a wrap-around world, two parallax
star layers, ParticleSurface explosion bursts, AI raiders, a per-ship HealthBar,
a SplashOverlay title card, explicit Actor and Projectile collision profiles
with CollisionAdjust insets, TargetFPS 0 / VSync off set from
Engine.InitializationComplete, and a view-space HUD fed by CPSCalculated
(GpuFps ?? NetCPS). Set SPACEDUEL_USE_CPU=1 to run the identical game on the CPU
path. All of its art — ships, effects and the title card — is generated in code,
so the sample ships no image assets; samples/SpaceDuel.Brix/README.md explains
how to drop in licensed ship art if you have some.

samples/Campfire.Brix
---------------------
A 3D game: a fox with a lantern leads its lost friends home before the campfire
burns out. The engine has no 2D render surface here (no canvas, no game host);
it gives the game its fixed steps (Engine.FixedUpdate), an InputActionMap for
controller and keyboard, rumble, and the pause while the window is minimized.
The picture is a GameScene3D in a Game3DView: models that walk, a following
camera, lights with shadows, fire, fireflies and stars. The voices of the
friends and the fire are on SoundStages and are heard from where they are, in 3D
if the player wants it. The introduction, the pause and the end are GameScreens
in a GameScreenView, with the button names of the connected controller. The
rules are plain classes in src/libs/Campfire.Brix.Game with unit tests that play
whole games. Models and some sounds are Kenney's (CC0), the other sounds are
made in code; the Survival Kit is read out of its original zip file with the
KenneyAssets package. samples/Campfire.Brix/README.md explains the controls and
how the parts work together. It also has an Android head (Campfire.Brix.Android,
Campfire.Brix.WithAndroid.slnx) that builds the same sources: the example of how
a game comes to Android.

samples/EffectsDemo
-------------------
Every ready-made 3D effect of the engine in one clearing in the forest, to look
at and to adjust: campfire and torches, smoke and steam, bursts, a wet log that
goes off in an explosion of sparks, drifting lights, a pillar of light, rain,
snow, and the moods of the light with a slider that blends two of them. A tour shows combinations by itself; any input ends it and
opens the panel. The picture is a GameScene3D in a Game3DView. Everything but the
page and its view model is in src/libs/EffectsDemo.Game, which uses the core of
the engine only. The panel is a list of lines (Panel.Items) from which the page
makes its controls, and through which keyboard and controller walk as well. The
unit tests play the rules in fast motion and draw every picture of the tour
without a window; with EFFECTSDEMO_PICTURES set to a folder they keep them as PNG
files. The models are Kenney's (CC0), the ground, the cabin, the torches and the
water are built in code, and so are the two sounds of the log.
samples/EffectsDemo/README.md explains the controls and how the parts work
together.

samples/StarSiege.Brix
----------------------
Mode A via CodeBrixGameHost on the GPU tier: a space shooter with five waves of
enemies and a boss that is made of parts. It is the reference for game rules at a
fixed rate (OnFixedUpdate, OnAfterFixedUpdates, FixedUpdateRate and
MaxFixedUpdateSteps), and shows a CompositeSprite, a ParticleSurface with
continuous star fields and with bursts, a pinned render resolution, and a HUD in
a font loaded from a file. The rules (waves, enemies, boss parts) are plain
classes with unit tests in the sample's tests/ folder. All of its art is
generated in code. WASD or the arrow keys move, Space starts and fires, P pauses,
R restarts, Esc quits. Set STARSIEGE_USE_CPU=1 to run the identical game on the
CPU path. samples/StarSiege.Brix/README.md explains how it is put together.

samples/Torchlight.Brix
-----------------------
Mode A via CodeBrixGameHost on the GPU tier: a walk through a dark dungeon with a
torch in hand. It is the reference for light and darkness: a DirectLightLayer
with flickering torches, DirectLightBlockers with one tile rule for the walls, a
torch on a wall that lights one room only, and both darkness overlays
(DirectDarknessOverlay and DirectSceneLayerDarknessOverlay) tracking the same
light layer. It also shows a following camera with zoom and a HUD above the
darkness. The plan of the dungeon is a plain class with unit tests in the
sample's tests/ folder. All of its art is generated in code. WASD or the arrow
keys move, the wheel or Z and X zoom, Esc quits; the HUD names the keys for the
lights and the darkness. Set TORCHLIGHT_USE_CPU=1 to run the identical game on
the CPU path, at a lower frame rate. samples/Torchlight.Brix/README.md explains
how it is put together.

samples/KenneyAssetsDemo
------------------------
Mode A via CodeBrixGameHost — the reference consumer for the Kenney asset
package (src/CodeBrix.Platform.GameEngine.KenneyAssets). It ships real CC0 Kenney
bundles beside the executable and registers them with a single UseKenneyAssets
call, then builds everything it shows out of them: a Tiled map imported into
scene layers (two tile sizes, a tileoffset and flipped tiles, so the import's
overhang and flip-variant rules are all exercised), a PRE-RENDERED 3D character
(a glTF model turned into sprite frames by the provider, eight directions with an
idle and a walk animation) driven by the arrow keys or WASD, facing its direction
of travel and animating through the engine's Cycle / FrameSequence, atlas sprites
from a puzzle pack as collectible gems, a pick-up sound, heads-up display text in
Kenney text fonts and one prompt glyph from a Kenney ICON font, one rasterised
SVG badge, and an on-screen note listing the registered packs. Its own layer sits
on top of the imported ones, which is all there is to mixing imported content
with content a game builds itself. The game logic is deliberately tiny — there is
no collision and nothing to win — because the loading code is the documentation.

It is also the worked example of loading assets OBSERVABLY: every step writes one
line to the console with a fixed prefix — packs registered, assets described per
kind, the map's layers and tilesheets, the character sheet's regions and size,
the sounds, fonts and vectors loaded with their keys — and a READY line at the
end, which is what makes a provider problem legible without a screenshot.
samples/KenneyAssetsDemo/README.md covers the controls, how to build and run each
head, and where the bundles came from (Kenney, CC0).

samples/CardsAndDiceDemo
------------------------
Mode A, direct Engine — the reference consumer for the cards and dice package
(src/CodeBrix.Platform.GameEngine.CardsAndDice). A
playable score game across several tables — traditional and simple playing
cards, historical tarot, custom elemental decks built with CardComposer, dice
sets, a three-player dealer table using the queued DealRoundRobin/DealTo APIs —
plus a paged gallery of the embedded artwork with a large inspector. It shows
shuffle-then-deal sequencing without blocking the engine thread, background
artwork preparation with a progress bar, selection, drag between areas and onto a free
board, click-to-hold dice, and a layout that reflows on resize. All of its
artwork comes from the add-on's embedded Assets assembly, so the sample has no
asset folder. Setting CARDSDICE_WALKTHROUGH=1 runs an unattended pass over every
mode on a graphical desktop. samples/CardsAndDiceDemo/README.md covers the
controls and the walkthrough.

samples/Slider
--------------
A sliding picture puzzle; Mode A driving Engine directly, with no host base
class. What to look at:

  * The rules know nothing about the screen. SlidingPuzzle is the board and
    SliderRound is one puzzle from the shuffle to the solution (when a piece may
    slide, the clock, the win); the sprites of PuzzleBoardView only show what
    these say. So the rules have ordinary unit tests, in the sample's tests/
    folder.
  * Every change of the game happens on the engine thread. SliderGame posts the
    calls of the view model with EngineDispatcher.Post, reports back through
    UiDispatcher, and rebuilds the board while the engine keeps running. Reading
    and scaling a picture runs on a worker thread first, so the engine thread
    only swaps the finished board in, and a file that cannot be read leaves the
    present puzzle as it was.
  * The game pauses while a file picker or the best times are open, so the clock
    and a shuffle stop, and goes on when they close, unless something else had
    paused it before (src/libs/Slider.Game/GameDialogGate.cs). A puzzle is saved
    or loaded after the game goes on, because a save waits for an answer from
    the engine thread, which a paused engine does not give.
  * An animated shuffle: each slide starts when the last one has ended
    (Movement.MoveTo with OnComplete). A shuffle that is asked for while a piece
    slides waits for that piece.
  * Engine mouse and keyboard events: a click on a piece or an arrow key slides
    it, and holding Shift shows the home square of every piece by swapping the
    sprites' tilesheet.
  * Pictures made in code: the sample paints its own picture and cuts it with
    TilesheetRegistry.LoadFromBitmap. The player can open another one with the
    platform's file picker; it is fitted without distortion.
  * A win with a ParticleSurface burst and a sound, best times for each board
    size (best-times.json beside the program, through Engine.Storage), and saved
    puzzles (.slider, JSON)
    that carry their picture along.

    dotnet build samples/Slider/Slider.slnx

samples/CoordinateTest
----------------------
Mode A, direct Engine. Coordinate systems — orthogonal, isometric and hex — plus
cameras and views, and a horizontally wrapped scene layer: pan left and the
wrapped layer keeps going while the parallax layer beside it stops.

samples/ParticleTest
--------------------
Mode A, direct Engine. ParticleSurface and emitters, DirectComposite /
TextBlock / DirectRectangle, movement easing, and the campfire click that
toggles the GLOBAL pause — UI-level pointer input with letterbox mapping
(src/libs/ParticleTest.Game/ParticleTestGame.cs, OnCanvasPointerPressed).
Set the environment variable PARTICLETEST_USE_GPU=1 to run it on the GPU
rendering path instead of the CPU one.

samples/SoftRender
------------------
Mode B end-to-end, via SoftwareRenderedGameHostBase: a 320x200 / 70 Hz plasma
and starfield, the pixel-frame presenter, InputPump, raw-PCM blips
(SoundChannel), a streamed drone (StreamingAudioSource), a zero-allocation frame
loop and loop-health statistics (src/libs/SoftRender.Game/SoftRenderGameHost.cs).
This is the shape a software-rendered port uses.

samples/GpuRender
-----------------
Mode A, direct Engine — the GPU-rendering showcase and SoftRender's GPU-first
counterpart. A resolution-independent SkSL plasma and starfield drawn by a custom
DirectDrawingBase subclass (PlasmaBackdrop), a stats TextBlock with live GPU FPS,
click-anywhere pause with a pause overlay (the paused-frame and snapshot demo),
and window-tracking resolution with resize handling. Set GPURENDER_USE_CPU=1 to
run the identical scene on the CPU path for comparison.

samples/MusicDemo
-----------------
The MUSIC SYSTEM reference: volume buses, fades and equal-power crossfades,
ducking (both the fire-and-forget and the held-handle forms), stingers,
playlists, layered adaptive stems (MusicStemSet) and the MIDI per-channel route,
MIDI rendered through an SFZ and through a Decent Sampler instrument, a
bar-quantised crossfade across a tempo change, a stems export loaded with
MusicStemSet.FromSunoStems, marker jump points, and the global pause freezing
music and fades together. It GENERATES every asset it plays on first run
(src/libs/MusicDemo.Game/MusicAssetFactory.cs builds the layers, two tracks, a
stinger, an SFZ and a Decent Sampler instrument, two MIDI files and a whole stems
export), so the repository carries no binary music and the sample runs anywhere.

NOTE: no sample wires up gamepads. Controller behavior is verified with
tools/padcheck instead, because the thing that has to be checked is physical
hardware rather than an on-screen result.

TOOLS
=====

tools/padcheck
--------------
An interactive HARDWARE check for the gamepad support of the Host layer. It drives the real
SdlGamepadManager — it is not a reimplementation — so what it prints is what a
game would actually see. It is deliberately not in the repository .slnx.

It exists because the unit tests cover everything that can be asserted without
hardware (the availability and reason logic, the button-name table ordering, the
axis conversions, a gamepad that SDL simulates) but cannot cover what is most likely to be
wrong in practice: whether each PHYSICAL button reports under the CORRECT NAME,
whether pushing a stick UP actually reports Up, whether the LEFT trigger is the
one reporting as left, and whether a controller that SLEEPS AND WAKES is picked
back up.

    cd tools/padcheck
    dotnet run -- 45                  # direct mode; seconds to poll (default 30)
    dotnet run -- 45 --pump           # the InputPump (Mode-B) path
    dotnet run -- 90 --window         # with a window, for the keyboard focus rule

RUN BOTH MODES, EVERY TIME. Direct mode refreshes the manager itself, which is
exactly why it once could not detect that NOTHING refreshed the manager on the
InputPump path — gamepads were completely dead in Mode B (frozen state, no
events, no hotplug) while every hardware check passed. A check that supplies its
own driver cannot see a missing driver.

padcheck compiles against the engine source in this repository.

Suggested physical sequence, with the controller ON: press A, B, X, Y slowly in
that order; push the left stick straight up, hold, then straight down; click both
sticks inward; press both shoulders, all four D-pad directions, Start, Back and
Guide; squeeze both triggers fully. Then run again starting with the controller
OFF and power it on partway through, to exercise reconnect.

What to look for: face buttons print in the order pressed; stick up gives
dir=Up with a POSITIVE Y and stick down gives dir=Down with a negative Y; both
triggers reach 1.00, rest at 0.00, and L is L; "Buttons NOT seen" ends up
"(none - all 15 confirmed)"; hotplug shows a 1 -> 0 line then a 0 -> 1 line;
after reconnect the buttons still work and the GamepadId has CHANGED; and
"Resting-glitch seen" is False. With --window: a held button is released the
moment another window gets the keyboard focus, and nothing is reported without
the focus unless the space bar has switched AllowGamepadInputWithoutFocus on.

The face-button ORDER check is the important one. Controller mappings are not
sequential — an Xbox pad over Bluetooth reports A, B, X, Y as b0, b1, b3, b4,
skipping b2 — so an implementation reading raw joystick indices would put X and Y
on the wrong buttons while still looking plausible. Pressing them in a known
order is what catches that. A stick magnitude above 1.00 is EXPECTED, not a
fault; the tool prints a note when it sees one. tools/padcheck/README.md carries
the full tables.

tools/cards-and-dice
--------------------
Three Python scripts that maintain the CardsAndDice package's embedded assets:
import-assets.py (copies Kenney packs from a local bundle, and downloads the
traditional playing cards, the tarot scans and the Star of Ishtar on request),
generate-originals.py (the repository's original artwork) and update-notices.py
(regenerates the CardsAndDice provenance appendix of THIRD-PARTY-NOTICES.txt
from the asset catalog). No build, test, pack or consumer runs them; the files
they produce are committed. MAINTAINER-README.txt (CARDS AND DICE ASSETS) has
the commands, the prerequisites and the licensing rules for any new source.

OTHER NON-PACKAGE CONTENT
=========================
  tests/               The test projects. Not shipped in any package; see
                       MAINTAINER-README.txt for how to run them, for the
                       serial-execution and shared-audio-output rules, and for
                       the Kenney suite's asset fixtures and its opt-in corpus
                       scan.

================================================================================
END OF EXTRAS-README
================================================================================
