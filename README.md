# CodeBrix.Platform.GameEngine

A fully managed, cross-platform game engine for .NET for 2D, 2.5D and 3D games. CodeBrix.Platform.GameEngine provides tile maps, sprites, layered scenes, camera/view systems, animation, physics and collision, 3D scenes with animated characters and ready-made effects, input handling, audio, and rendering through CodeBrix.GraphicsCore — designed for tile-based and 3D worlds and a practical engine architecture.

This repository ships the engine in **two** libraries, plus optional add-ons:

* **`CodeBrix.GameEngine.Core`** — the platform-agnostic engine core. It has no UI-framework dependency and is headless-testable; its rendering seam is `GfxImage` (CodeBrix.GraphicsCore) plus a render-surface-adapter abstraction.
* **`CodeBrix.Platform.GameEngine.Host`** — the host layer that runs the engine on **CodeBrix.Platform**, on every head (Linux, Windows, macOS and the Linux frame buffer). It provides the CPU and GPU render-surface adapters, pointer/keyboard input adapters, game controller (gamepad) support, and a UI dispatcher.
* **`CodeBrix.Platform.GameEngine.KenneyAssets`** — *optional* Kenney asset bundle support; see below.
* **`CodeBrix.Platform.GameEngine.GeneratedMusic`** — *optional* generated in-game music; see below.
* **`CodeBrix.Platform.GameEngine.CardsAndDice`** — *optional* cards, decks, dice and tabletop interactions, with embedded card, dice and symbol artwork; see below.

CodeBrix.Platform.GameEngine is provided as .NET 10 libraries and NuGet packages: `CodeBrix.Platform.GameEngine.MitLicenseForever`, the host, which brings the engine core (`CodeBrix.GameEngine.Core.MitLicenseForever`) with it, the optional `CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever` for Kenney asset bundles, the optional `CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever` for generated music, and the optional `CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever` for cards and dice.

CodeBrix.Platform.GameEngine supports applications and assemblies that target Microsoft .NET version 10.0 and later.
Microsoft .NET version 10.0 is a Long-Term Supported (LTS) version of .NET, and was released on Nov 11, 2025; and will be actively supported by Microsoft until Nov 14, 2028.
Please update your C#/.NET code and projects to the latest LTS version of Microsoft .NET.

## Installation

```
dotnet add package CodeBrix.Platform.GameEngine.MitLicenseForever
```

```
dotnet add package CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever
```

```
dotnet add package CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever
```

```
dotnet add package CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever
```

Note that the NuGet package IDs and the namespaces are different. The namespaces have no "Platform" in them, because the same game code is meant to run on every system that has a host layer:

| NuGet package ID | Namespace |
|---|---|
| `CodeBrix.Platform.GameEngine.MitLicenseForever` | `CodeBrix.GameEngine.Host` and below |
| `CodeBrix.GameEngine.Core.MitLicenseForever` (comes with it) | `CodeBrix.GameEngine` and below |
| `CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever` | `CodeBrix.GameEngine.KenneyAssets` |
| `CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever` | `CodeBrix.GameEngine.GeneratedMusic` |
| `CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever` | `CodeBrix.GameEngine.CardsAndDice` and below |

Moving from an older version: replace `CodeBrix.Platform.GameEngine` by `CodeBrix.GameEngine` in the `using` lines and in the `xmlns` lines of the pages. The package names stay.

**Which one do I reference?** Every game references `CodeBrix.Platform.GameEngine.MitLicenseForever`. A library that holds only game code can reference `CodeBrix.GameEngine.Core.MitLicenseForever` by itself. Add `CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever` only when your game loads Kenney asset bundles, `CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever` only when it plays generated music, and `CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever` only when it uses cards or dice: they are separate packages so that games which do not want these things do not inherit them.

XML documentation (IntelliSense) ships alongside the assemblies.

The engine package pulls in the following automatically; no version pinning is needed in the consuming project:

* `CodeBrix.GameEngine.Core.MitLicenseForever` - the engine core
* `CodeBrix.Platform.ApacheLicenseForever` - the UI platform
* `CodeBrix.Platform.Graphics.ApacheLicenseForever` and `CodeBrix.GraphicsCore.Graphics3D.ApacheLicenseForever` - 3D drawing
* `CodeBrix.Platform.Svg.ApacheLicenseForever` and `CodeBrix.GraphicsCore.Svg.ApacheLicenseForever` - SVG drawing
* `CodeBrix.GraphicsCore.ApacheLicenseForever` - all drawing, on the CPU and on the GPU
* `CodeBrix.Sdl3.ZlibLicenseForever` - gamepads
* `CodeBrix.Audio.MitLicenseForever` - device audio I/O
* `CodeBrix.Compression.MitLicenseForever` and `CodeBrix.Json.Extensions.MitLicenseForever` - save/load
* `Microsoft.Extensions.Configuration` (plus `.Binder` and `.Json`) and `Microsoft.Extensions.Logging.Console` / `.Debug`

Your game is a CodeBrix.Platform application, so each executable project also adds exactly one CodeBrix.Platform head package - for example `CodeBrix.Platform.Runtime.Linux.ApacheLicenseForever` for Linux - and that head supplies the native graphics library. Add `CodeBrix.Audio.Opus.BsdLicenseForever` if you want `.opus` audio assets.

## CodeBrix.Platform.GameEngine supports:

* Tile maps, tilesheets, and layered scenes with camera/view systems — seven tile geometries (orthogonal, two isometric, two hex, oblique-right and oblique-left)
* Pixel layers for games without a tile map: a layer sized in world pixels that carries sprites, particles, health bars and a game's own drawings, with no tile grid to fake
* Wrapping (periodic) scene layers: an endlessly repeating world with no seam, across rendering, collision queries, camera follow and world-space drawings, on every tile geometry
* A logical render resolution that is independent of the window: pick an exact size or a scale factor, and the finished image is fitted, centred and letterboxed — with linear or nearest-neighbour presentation filtering, and pointer input normalized into the same coordinate space
* Sprites, composite sprites, sprite rotation, and frame-based animation cycles, where any frame may hold for its own length of time
* Animation state machines: states, conditions and transitions described once, and used by any number of sprites
* Sprite templates for making many sprites of one kind
* Direct drawing primitives (images, rectangles with pattern and image fills, SVG, text, particles, image-instance layers)
* Draw lists: build a list of images, shapes, lines, text, wrapped paragraphs and clickable regions each frame, with transforms, clips, blend modes and pictures to draw into, publish it as a finished copy, and let one drawing paint it — the renderer only ever reads a list the game has finished
* Radial lights and darkness/fog overlays that lights carve holes in, with walls that block the light
* Display effects over a whole view or layer: fades, wipes, slides, zooms and an earthquake shake
* Ready-made components: a self-disposing splash overlay and a health bar that tracks a sprite or any world-pixel point
* Physics: movement, easing, scripted motion, and collision detection — with named collision profiles, per-tile and per-animation-frame collision shapes and types, all authorable in a `.gts` tilesheet definition
* Finding ways: the cheapest way over square, isometric and hexagonal layers, with terrain costs, one-way tiles and rules per kind of unit; sprites that walk it and look for another way when it is blocked; reachable tiles and distance fields for many units with one goal
* 3D scenes: a ready-made 3D game view with lights, shadows, sky, bloom and a picture size that adapts to the machine; models from `.glb` and `.gltf` files or streams; animated characters with soft changes between their clips and things they carry; and a camera that follows the player and fades out what hides them
* A ground world for 3D games: obstacles to walk around, free places for things, and path finding
* Ready-made, adjustable 3D effects: fire with flickering light, smoke and steam, bursts, explosions of sparks that float up into the sky, fireflies, pillars of light, rain, snow, and the light of day, sunset and night
* Input: keyboard, mouse, gamepad, and touch (with tap, swipe and pinch gestures)
* On-screen sticks and buttons for touch, which a game reads like a gamepad
* Gamepad rumble, and button names for on-screen hints that match the gamepad in use
* Input actions: named actions bound to any mix of keys, mouse buttons, gamepad buttons, D-pad and stick directions, buttons on the screen, taps and swipes, with swappable control profiles that can be saved as JSON, presses latched so a tap shorter than a game step is never lost, hold-to-repeat, a stick that reads as a clean menu direction, every connected gamepad at once, and the last device used for on-screen prompts
* Audio playback and mixing (via CodeBrix.Audio): master/music/sfx volume buses, a preload-to-PCM sound-effect voice pool, per-clip playback speed, and support for WAV, MP3, Ogg Vorbis and FLAC out of the box (plus any other format registered with CodeBrix.Audio, such as Opus)
* Sounds with a place in the world: volume and side follow the distance and the direction to the listener
* Optional 3D sound for headphones (`SoundStage.Use3DSound`): in front, behind and above too, with the echo of a place such as a forest or a cave. It can be switched while the game runs, so a game can offer it to the player as a setting
* MIDI music rendered live through a sampled instrument — SoundFont, SFZ and Decent Sampler instruments — with per-channel layering, a tempo control that does not change pitch, and MPE
* A music system: fades and equal-power crossfades, reference-counted ducking, stingers (on the music bus, or on the effects bus so a warning cue is heard whatever the music slider says, with a duck held until you release it), playlists, layered adaptive stems (including the stems of a Suno download, loaded straight from the zip or folder), and transitions quantised to the next beat or bar — exactly, through the tempo map, even where the music changes tempo
* Endless streaming music: a provider contract for music that is produced as it plays (generated music, a procedural score), played with one call and handled by the music system like any other track — silence while the provider starts or falls behind is part of the contract, never an error
* Introduction, pause and end screens that work with the gamepad, the keyboard, the mouse and touch
* Files of the game opened by name, with the same code on every system; almost everything can also be loaded from a stream
* Settings and saves through one small interface, `IGameStorage`: a folder on the computer with the class that comes with the engine, or a database, a web server or anything else with a class of your own. The engine keeps nothing until the game registers a storage
* Maps and tile sets of the Tiled map editor (`.tmx`, `.tsx`) as scene layers, in all four orientations, and XML sprite atlases as tilesheets, from any files of the game
* Save/load of engine state as JSON (via System.Text.Json + CodeBrix.Json.Extensions), including shared-reference object graphs
* Asset bundles (zip-based, optionally encrypted) loaded from a file or from any readable stream, such as an embedded resource or a packaged app asset
* An opt-in fixed-step update hook for deterministic game logic at a set rate, capped against stalls and frozen across the pause
* A global pause that parks the whole engine at near-zero CPU and shifts every time baseline on resume, so nothing bursts or teleports
* One-call window wiring: pause while minimized, resume when shown, and keyboard focus back to the game whenever the window is activated
* Opening links in the player's browser from any thread, with a plain yes/no answer instead of an exception
* A UI-agnostic core with a render-surface-adapter seam for headless unit testing

## Samples

Complete games and demos live under `samples/`, each with Linux, Windows and macOS heads and its own `.slnx`:

* `Spot.Brix` — the recommended hosting shape end to end: splash overlay, XAML dialogs that pause the game and drive the engine, option persistence and save-on-game-over
* `Platformer.Brix` — a side-view platform game: tile colliders, collision profiles, `CollisionAdjust` insets, gravity and jumping, camera follow, stompable enemies, and a pinned 960x576 letterboxed render resolution kept crisp with nearest-neighbour presentation filtering
* `SpaceDuel.Brix` — a GPU-tier space duel: rotated sprites, a wrap-around world, parallax star layers, particle explosions, health bars and a splash
* `StarSiege.Brix` — a GPU-tier space shooter: game rules at a fixed rate, waves of enemies, a boss made of parts, particle star fields and explosions, and a pinned render resolution
* `Torchlight.Brix` — the light and darkness reference: torches in a dark dungeon, walls that block the light, two kinds of darkness overlay, and a following camera with zoom
* `Campfire.Brix` — the 3D reference: a small night game with a lit 3D forest (`GameScene3D` in a `Game3DView`), game rules in fixed steps, sounds with a place, 3D sound that the player can switch, rumble, button names of the connected controller, ready-made introduction, pause and end screens, and models read straight out of a Kenney kit
* `EffectsDemo` — every ready-made 3D effect in one small clearing: fire, torches, smoke, steam, bursts, a wet log that explodes into floating sparks, drifting lights, a pillar of light, rain, snow and the moods of the light, each to be switched on, adjusted and looked at, with a tour that shows them all by itself
* `KenneyAssetsDemo` — the Kenney asset reference: bundles registered with one call, a Tiled map imported into scene layers, a pre-rendered 3D character walking in eight directions, atlas sprites, a sound, HUD text in a Kenney font and a rasterised SVG icon
* `CardsAndDiceDemo` — the cards and dice reference: a playable table game with shuffling, dealing, flipping, dragging and dice rolls, plus a gallery of the embedded artwork
* `Slider` — the engine-direct hosting path as a finished sliding picture puzzle: rules that are separate from the sprites and tested, every change on the engine thread, own pictures, best times, and save and load
* `CoordinateTest`, `ParticleTest`, `SoftRender`, `GpuRender`, `MusicDemo` — focused references for coordinate systems and layer wrapping, particles, the software-rendered (Mode B) path, GPU rendering and the music system

See `EXTRAS-README.txt` for what each one demonstrates.

## Sample Code

### Creating and configuring the engine

```csharp
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Configuration;
using CodeBrix.GameEngine.Files;

// Load engine configuration. The settings live under an "EngineConfig" root key,
// and the default file name is relative to the process working directory.
// LocalFolderGameStorage gives a full path that is right on every system.
var folder = LocalFolderGameStorage.OpenBesideApplication("My Game");
var configPath = folder.GetFullPath("gameengine.json");
var config = EngineConfigurationFile.Load(configPath, autoSave: true);

// Keep settings and saves in the same folder. Without a storage the engine keeps nothing.
Engine.Instance.Storage = folder;
await Engine.Instance.Storage.WriteJsonAsync("settings.json", new { Music = true });

// The engine is created and driven by the host layer
// (CodeBrix.GameEngine.Host) on a CodeBrix.Platform surface.
```

## Gamepad support

Game controller support is part of the engine package. One call attaches it to the engine, which then polls it every frame:

```csharp
using CodeBrix.GameEngine.Host.Input.Gamepad;

var gamepads = Engine.Instance.InitializeSdlGamepadManager();
```

It works on every head, the frame buffer included, and there is nothing to install: it uses SDL, which the CodeBrix.Platform heads bring with them. It never throws when support cannot start or no controller is connected; ask `gamepads.IsAvailable` and `gamepads.UnavailableReason` instead.

By default a gamepad does nothing while no window of the game has the keyboard focus. Set `AllowGamepadInputWithoutFocus` in the engine configuration, in code or in `gameengine.json`, to change that.

`Engine.Instance.Input.Rumble(low, high, seconds)` makes the gamepad that was used last rumble, and `GetActionLabel` of an `InputActionMap` gives the name of a button or key for a hint on the screen.

The former `CodeBrix.Platform.GameEngine.Sdl2.ZlibLicenseForever` package is no longer needed: remove it, and use the namespace above in place of `CodeBrix.Platform.GameEngine.Sdl2`.

## Kenney asset bundles (optional)

Support for the asset bundles published by [Kenney](https://kenney.nl) ships as a **separate** NuGet package, so that games which do not load them inherit neither the bundle reader nor its glTF dependency:

```
dotnet add package CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever
```

One call registers the bundles a game ships - as downloaded `.zip` files, as folders extracted from them, or as a folder holding many of those - and every asset in them then has a key the engine resolves:

```csharp
using CodeBrix.GameEngine.KenneyAssets;

Engine.Instance.UseKenneyAssets("assets/kenney_puzzle-pack.zip");

var sheet = Engine.Instance.Managers.AssetProviders.LoadTilesheet(
    "kenney:puzzle-pack/Spritesheet/spritesheet_default");
var ball = sheet["ballBlue", 0, 0];
```

Nothing is unpacked, renamed or repacked: the bundles are read where they lie. Images, sprite atlases, audio, fonts, SVG, Tiled maps and glTF models all become ordinary engine objects - tilesheets, audio resources, typefaces, scene layers, and models either as data or as pre-rendered sprite frames a 2D game can draw. It is the first implementation of the engine's asset-provider contract, so it is also the worked example for a provider of your own. Kenney's content is CC0 and is not part of the package.

A game that registers from more than one place can call `RegisterKenneyAssets` instead, which skips a bundle already registered and reports per bundle what was read, skipped, missing or unreadable. Every pack carries a ready-made credit line (`CreditLines` for all of them), `CheckKeys` tells a game's tests which of its hand-written keys do not resolve and what kind each one is, and `GetKeyCatalog` lists every key by pack - with the frame names inside each sprite atlas - to copy exact spellings from. A key that does not resolve names its closest real keys in the error message.

## Generated music (optional)

Endless, model-generated in-game music ships as a **separate** NuGet package, so that games which do not use it do not inherit the music generation stack:

```
dotnet add package CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever
```

Register an instrument library and, usually, a model package's generator at start-up, and one call starts the music on the engine's music bus - where fades, crossfades, ducking, stingers and the global pause work on it like on any other track:

```csharp
using CodeBrix.Audio.ModestSynth;
using CodeBrix.Audio.MusicGeneration.SkyTNT;
using CodeBrix.GameEngine.GeneratedMusic;

GeneralMidiInstrumentLibrary.Register();
SkyTNTModel.Register();

var music = Engine.Instance.UseGeneratedMusic(new GeneratedMusicOptions { Preset = "ClubArrangement" });

music.FollowUp("FourOnTheFloor");   // new music for the next level, at a bar line
```

The music is generated while the game runs and never ends; silence while a model loads or falls behind is part of the design, never an error. With no model registered a recorded piece plays in its place, and the engine log says so. The package registers no instruments and no model of its own: those are the game's choices, one `Register()` line each. It is the first implementation of the engine's streaming-music provider contract, so it is also the worked example for a provider of your own. A game's music policy can be unit-tested with no model and no audio device: the provider is an `IGeneratedMusicSession`, starting one goes through `IGeneratedMusicStarter`, and the engine's `MusicManager` is an `IMusicManager`, so a test hands the game's music code scripted fakes.

## Cards and dice (optional)

Cards, decks, dice and an animated tabletop ship as a **separate** NuGet package, so that games which do not use them do not inherit its embedded artwork:

```
dotnet add package CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever
```

One call puts a table on an engine view; decks, piles and dice are ordinary objects whose logic can also be used and tested without a table:

```csharp
using CodeBrix.GameEngine.CardsAndDice;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Dice;
using CodeBrix.GameEngine.CardsAndDice.Layout;

var table = Engine.Instance.UseCardsAndDice(host, view, new Rectangle(0, 0, 1280, 800));
var deck = BuiltInDecks.PlayingCards();
var hand = new CardPile("Hand");
table.AddArea(deck.DrawPile, new GfxRect(30, 200, 230, 530), CardLayout.Stack);
table.AddArea(hand, new GfxRect(270, 200, 1100, 530), CardLayout.Fan);
table.AddDie(Die.Traditional(), new Vector2(650, 650));

deck.Shuffle();
table.Deal(deck, hand, 5);
table.Roll();
```

Decks of any size and any number of copies, hands and piles, n-sided and symbolic dice, shuffling, sequential dealing, flipping, rolling, selection and drag-and-drop all animate on the table, while the outcomes are decided once, up front, by the logic. The package carries a second assembly that embeds traditional and simple playing cards, historical tarot cards, card backs, dice, symbols and optional sound effects as resources, so a game needs no loose asset files; `CardComposer` builds custom card faces from those symbols.

## Documentation

The NuGet package includes `AGENT-README.txt`, a complete API reference and usage guide written for AI coding agents - point your agent at that file when it is writing code against this library.

The Kenney asset package carries its own `AGENT-README.txt`, covering asset keys, the per-kind rules and the limits of its Tiled and model support; and so does the generated-music package, covering its options, follow-ups and degraded paths; and so does the cards and dice package, covering decks, piles, dice, the table's animation and input rules, and the embedded asset catalog.

Additional sample code and usage examples are available in the `CodeBrix.GameEngine.Tests` project:
https://github.com/ellisnet/CodeBrix.Platform.GameEngine/tree/main/tests/CodeBrix.GameEngine.Tests

## License

CodeBrix.Platform.GameEngine is licensed under the MIT License - see the
[LICENSE](https://github.com/ellisnet/CodeBrix.Platform.GameEngine/blob/main/LICENSE) file.

For licensing and provenance information about the open source code and the embedded artwork included in
these packages, see [THIRD-PARTY-NOTICES.txt](https://github.com/ellisnet/CodeBrix.Platform.GameEngine/blob/main/THIRD-PARTY-NOTICES.txt).
