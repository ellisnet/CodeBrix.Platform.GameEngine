# Torchlight.Brix

A walk through a dark dungeon with a torch in hand. Torches burn in the rooms, and one hangs on a wall; everything
else is dark until you bring your own light. Walls and pillars block the light: it falls through the doorways, and
a pillar throws a shadow.

There is nothing to win. The sample shows the lights and the darkness of the engine, and has a key for each of their
settings.

## Play

| Key | Action |
| --- | --- |
| `W` / `A` / `S` / `D`, or the arrow keys | move |
| mouse wheel, or `Z` / `X` | zoom out and in |
| `C` | reset the zoom |
| `V` | darkness on and off |
| `B` | change between the two darkness overlays: one covers the view, the other the dungeon |
| `T` | your torch on and off |
| `+` / `-` | make the light of your torch larger or smaller |
| `L` | the torches of the dungeon on and off |
| `F` | flicker on and off |
| `R` | back to the start |
| `Esc` | exit |

The game surface takes keyboard focus as soon as it loads, and again whenever it is clicked.

## Run it

```
dotnet run --project src/Torchlight.Brix.Linux   -c Debug     # Linux
dotnet run --project src/Torchlight.Brix.MacOS   -c Debug     # macOS
dotnet run --project src/Torchlight.Brix.Windows -c Debug     # Windows
```

The game draws on the GPU render tier. Set `TORCHLIGHT_USE_CPU=1` to run the identical game on the CPU render tier
instead. Lights and darkness work there too, but large translucent areas are much work for the CPU, so the frame
rate is lower.

## What the sample exercises

- `DirectLightLayer` as the owner of all lights, with torches that flicker (`AddTorchLight`, `DirectRadialLight`)
- walls that block the light: `DirectLightBlockers` with a rule that says for a tile whether it is a wall
- shadows with soft edges, as of a small flame: `DirectLightBlockers.SourceSizePx`
- the two darkness overlays, `DirectDarknessOverlay` for a view and `DirectSceneLayerDarknessOverlay` for a scene
  layer; both follow the light layer with `TrackLightLayer`, and take over its walls
- a torch on a wall: its light is placed one pixel in front of the wall, because a light inside a wall shines into
  the rooms on both sides
- a camera that follows a sprite, zoom, and camera limits that change with the zoom
- game rules at a fixed rate (`OnFixedUpdate`)
- a tilesheet painted in code (`TilesheetRegistry.LoadFromBitmap`), so there are no image files
- a view-space HUD with `TextBlock` above the darkness, in a font that is loaded from a file, with the frame rate
  from `Engine.CPSCalculated`

## How it is put together

`DungeonMap` is the plan of the dungeon, a plain class without sprites or a window. Its method `IsWall` is the one
rule for walls: the explorer is stopped by it, and the light is blocked by it. The tests in the `tests` folder check
this class.

`TorchlightGameHost` builds the scene from the plan, places the lights and reads the keys. The explorer is moved by
the game itself; no collider is registered with the engine's collision system.

`MainViewModel.CanvasFirstStart` sets `GameSurfaceCanvas.UseGpuRendering` and the render resolution **before** the
first access to `canvas.Host`, because the render tier cannot change once the scene pipeline exists. Then it
constructs and initializes `TorchlightGameHost`.

## Layout

```
Torchlight.Brix.slnx
src/libs/Torchlight.Brix.Game/           the game: host, art, and the plan of the dungeon in Game/
src/Torchlight.Brix.Core/                app services and the view model that owns the game host
src/Torchlight.Brix.UI/                  shared App.xaml and Views/MainPage.xaml
src/Torchlight.Brix.Linux/               platform heads - exactly one head package each
src/Torchlight.Brix.MacOS/
src/Torchlight.Brix.Windows/
tests/libs/Torchlight.Brix.Game.Tests/   tests of the plan of the dungeon
```
