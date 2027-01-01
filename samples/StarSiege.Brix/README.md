# StarSiege.Brix

A space shooter that scrolls upwards. Five waves of enemy ships come from above; after the last one the
Dreadnought arrives, a boss that is made of parts.

Shoot the parts off the Dreadnought first: while one of them is left, its core takes no damage. When the core is
exposed, the Dreadnought fires more shots, and faster ones. You start with three lives.

## Play

| Key | Action |
| --- | --- |
| `W` / `A` / `S` / `D`, or the arrow keys | move |
| `Space` | start the mission; hold it to fire |
| `P` | pause, and go on |
| `R` | restart |
| `Esc` | exit |

The game surface takes keyboard focus as soon as it loads, and again whenever it is clicked.

## Run it

```
dotnet run --project src/StarSiege.Brix.Linux   -c Debug     # Linux
dotnet run --project src/StarSiege.Brix.MacOS   -c Debug     # macOS
dotnet run --project src/StarSiege.Brix.Windows -c Debug     # Windows
```

The game draws on the GPU render tier. Set `STARSIEGE_USE_CPU=1` to run the identical game on the CPU render tier
instead.

## What the sample exercises

- game rules at a fixed rate: `OnFixedUpdate` gets steps of the same length whatever the frame rate is
  (`EngineConfiguration.FixedUpdateRate` and `MaxFixedUpdateSteps`), and `OnAfterFixedUpdates` brings the HUD up to
  date once for all the steps of a cycle
- a fixed render resolution (`SetRenderResolution`) that is fitted into a window of any size
- a boss made of several sprites that move as one, with `CompositeSprite`
- `ParticleSurface` with continuous emitters for the two star fields, and with bursts for engine trails, hits and
  explosions
- a tilesheet painted in code (`TilesheetRegistry.LoadFromBitmap`), so there are no image files
- a view-space HUD with `TextBlock`, in a font that is loaded from a file
- keyboard input through the engine's poller, and a key that closes the window: the game host raises an event on
  the engine thread, and the page closes the window on the UI thread

## How it is put together

The rules are plain classes without sprites or a window: `WaveSchedule` says which enemy comes when and where,
`Enemy` moves and fires, `Dreadnought` and `BossPart` know which part can be hit and when the core is exposed.
`StarSiegeGameHost` moves the sprites after them. The tests in the `tests` folder check these classes.

Hits are tested by the game itself, as distances between circles. No collider is registered with the engine's
collision system.

`MainViewModel.CanvasFirstStart` sets `GameSurfaceCanvas.UseGpuRendering` and the render resolution **before** the
first access to `canvas.Host`, because the render tier cannot change once the scene pipeline exists. Then it
constructs and initializes `StarSiegeGameHost`.

## Layout

```
StarSiege.Brix.slnx
src/libs/StarSiege.Brix.Game/           the game: host, art, and the rules in Game/
src/StarSiege.Brix.Core/                app services and the view model that owns the game host
src/StarSiege.Brix.UI/                  shared App.xaml and Views/MainPage.xaml
src/StarSiege.Brix.Linux/               platform heads - exactly one head package each
src/StarSiege.Brix.MacOS/
src/StarSiege.Brix.Windows/
tests/libs/StarSiege.Brix.Game.Tests/   tests of the rules
```
