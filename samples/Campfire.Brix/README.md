# Campfire.Brix

A small 3D game: a fox with a lantern looks for its lost friends in a dark forest at night, and has to be back
before the campfire burns out.

The GameEngine draws no 3D. This sample shows how a game gets a 3D picture all the same: the engine runs the game -
clock, controller, keyboard, sound and pause - and the picture is drawn beside it with
`CodeBrix.GraphicsCore.Graphics3D`, on a `WebGpuRenderView` of CodeBrix.Platform.

## Play

The cat, the dog, the pig, the bunny and the panda are lost. Call them, listen, and look for a pillar of light where a
friend answers. A friend that was found follows the fox. Lead everyone back to the campfire.

The fire always burns down. Wood lies in the forest where the green fireflies are; carry it to the campfire and put it
on the fire. The game is won when all friends are at the camp, and lost when the fire is out. Nobody can win without
wood.

| | Controller | Keyboard |
| --- | --- | --- |
| Walk | left stick, or the direction pad | `W`, `A`, `S` and `D` |
| Look around | right stick | arrow keys |
| Run | hold `B` or the right shoulder button | hold `Shift` |
| Pick up or put down wood | `A` | `E` |
| Call your friends | `X` | space bar |
| Instructions and pause | `Menu` or `View` | `Escape` or `F1` |
| Start, go on, play again | `A` or `Menu` | `Enter` or space bar |
| New game, from the instructions | `Y` | `R` |

Controller and keyboard work side by side; nothing has to be chosen. The names of the buttons are those of an Xbox
controller. The game shows its instructions before the first game, and stands still while they are open.

## Run it

```
dotnet run --project src/Campfire.Brix.Linux   -c Release     # Linux
dotnet run --project src/Campfire.Brix.MacOS   -c Release     # macOS
dotnet run --project src/Campfire.Brix.Windows -c Release     # Windows
```

## What the sample exercises

- the engine without a render surface: `Engine.Initialize` and `Engine.Start` with no canvas and no game host
- game rules in the engine's fixed steps (`Engine.FixedUpdate`, `EngineConfiguration.FixedUpdateRate`)
- one `InputActionMap` for keys, buttons and sticks, with hints that name the device the player used last
- sound: files and sounds made in code, played with `AudioResourceManager.TryPlaySfx` with volume and pan, and two
  endless sounds that follow the game
- `GameWindowLifecycle.Attach`: the game pauses while the window is minimized, and shows its instructions after that
- a 3D scene in a page: a renderer derived from `GraphicsSceneRenderer`, with XAML over it for the display and the
  screens
- the lights of `Graphics3D`: a moon with soft shadows, a lantern beam (a spot light) that casts shadows, and point
  lights for the campfire, the torches and the glow of the lantern. Point lights cast no shadows
- glows and particles for flames, sparks, smoke and fireflies, bloom and tone mapping

## How it is put together

The rules are plain classes in `Campfire.Brix.Game`. They know nothing of the engine, of a window or of a picture:
`CampfireGame.Step` takes what the player does and the length of the step, and gives back a `GameSnapshot`, which
never changes afterwards. The tests play whole games with them.

`CampfireSession` runs these rules on the engine thread. After each step it hands the snapshot to a `SceneFeed`, plays
the sounds, and posts a new `GameDisplay` to the page when something on it changed.

`CampfireSceneRenderer` runs on the UI thread, where the view asks it for a picture. It takes the last two snapshots
from the feed and draws the scene between them, so that every movement is smooth whatever the rate of the display. No
object is shared between the two threads except those that never change.

The scene is drawn at a size of its own and then fitted into the window. `PictureScale` measures how fast the pictures
come and takes fewer pixels when the graphics processor is too slow for the window.

## Tune it

`GameBalance` has every number that makes the game easier or harder: how long the fire burns and what a piece of wood
gives, how fast the fox is, how far away the friends are, how much wood lies in the forest. Run the tests after a
change: they check that every forest can be won with wood, and that nobody wins without.

## Layout

```
Campfire.Brix.slnx
src/libs/Campfire.Brix.Game/            the rules: Forest/, Play/, Texts/ and GameBalance
src/Campfire.Brix.Core/                 Hosting/ (engine, input), Rendering/ (3D), Audio/, ViewModels/, Assets/
src/Campfire.Brix.UI/                   shared App.xaml and Views/MainPage.xaml
src/Campfire.Brix.Linux/                platform heads - exactly one head package each
src/Campfire.Brix.MacOS/
src/Campfire.Brix.Windows/
tests/libs/Campfire.Brix.Game.Tests/    tests of the rules
```

## Models and sounds

The animals are from Kenney's Cube Pets, the trees, rocks and things of the camp from Kenney's Survival Kit, and the
steps and the knocking of the wood from Kenney's Impact Sounds (https://kenney.nl). All three are in the public domain
(CC0); their licence files are beside them in `src/Campfire.Brix.Core/Assets`. The ground, the torches and the lantern
are built in code, and so are all other sounds: the voices of the animals, the fire, the crickets and the tunes.
