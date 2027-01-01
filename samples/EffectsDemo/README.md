# EffectsDemo

Every ready-made 3D effect of the GameEngine in one small place: a clearing in the forest with a campfire, torches, a
cabin with a smoking chimney and a hot spring. It is not a game. It is there to look at the effects, to switch them on
and off, and to adjust them until they look right.

## Use it

The demo begins with its tour, "Show me all": it goes through combinations of the effects by itself and says what each
one shows. Any key, button or click ends it, and the panel with all settings appears. What was on the picture stays, to
go on with it. When nothing is touched for two minutes the tour begins again; after that one the own settings come back.

| | Mouse | Keyboard | Controller |
| --- | --- | --- | --- |
| Turn the camera | drag | arrow keys | right stick |
| Nearer and farther | wheel | `Page Up` and `Page Down` | left stick, or the shoulder buttons |
| Choose a line of the panel | | `W` and `S` | direction pad |
| Change it | click, or drag its slider | `A` and `D` | direction pad |
| Press it | click | `Enter` or space bar | `A` |
| Throw sparks | button on the panel | `F` | `X` |
| Let a burst go off | button on the panel | `B` | `B` |
| Lay a wet log on the fire | button on the panel | `L` | press the right stick |
| Camera goes round, or stands | button on the panel | `O` | `View` |
| Hide or show the panel | button on the panel | `H` | `Y` |
| Start the tour | button on the panel | `T` | `Menu` |

The wet log lies on the fire and hisses for a while. Then it goes off: a bang, and a great many sparks that float up into
the sky. Nothing but the log is harmed. It is the only thing in the demo that is heard; the panel switches the sound off.

The names of the buttons are those of an Xbox controller; the panel names them as the connected controller does. The
number in the corner says how many pictures are drawn in a second.

## Run it

```
dotnet run --project src/EffectsDemo.Linux   -c Release     # Linux
dotnet run --project src/EffectsDemo.MacOS   -c Release     # macOS
dotnet run --project src/EffectsDemo.Windows -c Release     # Windows
```

## What the sample exercises

- `Game3DView`, the control that shows a 3D scene on a page, with a panel of XAML over it
- `GameScene3D`: things on the ground, a sky, shadows, bloom and tone mapping, without a line of drawing code
- `FireEffect` for a campfire and for torches, with a strength that changes softly, other sizes and colours, and sparks
- `SmokeEffect` for a chimney, and as steam over a hot spring
- `SparkExplosionEffect` for the wet log, in the colour of the fire, together with steam, a fire that is kept low and then
  flares up, and two sounds from the place of the log (`SoundStage`)
- `BurstEffect`, `DriftingLightsEffect` and `LightPillarEffect`
- `RainEffect` with splashes on the ground, and `SnowEffect`; one wind for flames, smoke, rain and snow
- `LightMood`: day, sunset, night and overcast, and every light between two of them, with a `SkyLightsEffect` that shows
  the sun, the moon and the stars that belong to it
- `FollowCamera` with clearance: what stands between the camera and the camp becomes transparent
- `StepFeed`: the demo runs in the fixed steps of the engine, and the picture is drawn between two of them
- `GroundModel` and `ModelGeometry` for what is built in code: the ground, the cabin, the torches and the water
- `GameFiles` for the models, so that the same code reads them on every system
- one `InputActionMap` for keys, buttons and sticks, with repeats for the lines of the panel
- `GameWindowLifecycle.Attach`: the demo pauses while the window is minimized

## How it is put together

`EffectsDemo.Game` is the whole demo but its page, and uses the core of the engine only. Nothing in it belongs to a
desktop: another head, such as one for Android, could use it as it is.

`DemoRules` decides what happens: it holds the `DemoSettings`, runs the tour, and moves the camera. It knows nothing of a
picture, and the tests play it in fast motion. `DemoSession` runs it on the engine thread; after each step it hands a
`DemoState`, which never changes afterwards, to a `StepFeed`, and a `DemoDisplay` to the page when something on it
changed.

`WetLog` is the clock of the log: how long it lies there, when sparks jump out of it, and when it goes off. Scene and sound
read the same one, so they always fit together. `SoundSynth` makes the sounds from noise and sines.

`EffectsScene` draws. It reads the newest state for each picture and brings every effect softly to what the settings say.

The panel is a list, `Panel.Items`: each line knows its name and how it reads and changes the settings. The page makes
its buttons and sliders from that list, and keyboard and controller walk through the same one. A new line there is a new
control on the screen.

`TourPlan` has the pictures of the tour: title, settings, camera, and how often sparks and bursts come, and when a wet log
is laid on the fire. Run the tests with `EFFECTSDEMO_PICTURES` set to a folder to get every picture of the tour as a PNG
file, without a window.

## Layout

```
EffectsDemo.slnx
src/libs/EffectsDemo.Game/            the demo: Settings/, Tour/, Play/, Scene/ and Hosting/ (engine, input)
src/EffectsDemo.Core/                 ViewModels/ and Assets/
src/EffectsDemo.UI/                   shared App.xaml and Views/MainPage.xaml
src/EffectsDemo.Linux/                platform heads - exactly one head package each
src/EffectsDemo.MacOS/
src/EffectsDemo.Windows/
tests/libs/EffectsDemo.Game.Tests/    tests of the demo, and its pictures without a window
```

## Models

The trees, rocks, grass and things of the camp are from Kenney's Survival Kit (https://kenney.nl). It is in the public
domain (CC0); its licence file is beside the models in `src/EffectsDemo.Core/Assets/survival-kit`. The ground, the cabin,
the torches and the hot spring are built in code.
