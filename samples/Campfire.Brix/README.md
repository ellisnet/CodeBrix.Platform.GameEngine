# Campfire.Brix

A small 3D game: a fox with a lantern looks for its lost friends in a dark forest at night, and has to be back
before the campfire burns out.

The sample shows the 3D part of the GameEngine: the engine runs the game - clock, controller, keyboard, sound and
pause - and one class of the game, a `GameScene3D`, says what is in the picture. A `Game3DView` shows it on the page.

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

Controller and keyboard work side by side; nothing has to be chosen. The table has the names of an Xbox controller;
the game itself shows the names of the connected one, such as Cross and Options. The game shows its instructions before
the first game, and stands still while they are open. The arrow keys, the direction pad and the left stick select a
button there.

The controller rumbles when something important happens: wood on the fire, a friend found or home, a low fire, and the
end. `Rumble: on` on the instructions switches it off; the choice is kept in
`settings.json` beside the program (on Android in the folder of the application).

With headphones the friends and the fire are heard all around the fox: in front, behind, left and right, with the light
echo of a forest. So the ears help to find a friend, and the way back to the camp. On loudspeakers `3D sound: on`, beside
the button for the rumble, switches it off; that choice is kept too, and it can be changed in the middle of a game.

## Run it

```
dotnet run --project src/Campfire.Brix.Linux   -c Release     # Linux
dotnet run --project src/Campfire.Brix.MacOS   -c Release     # macOS
dotnet run --project src/Campfire.Brix.Windows -c Release     # Windows
```

On Android, with the .NET 11 SDK, its `android` workload and a connected device:

```
dotnet build src/Campfire.Brix.Android -c Release -t:Install
```

The game has no controls on the screen: play it with a controller or a keyboard.

The Android head is the same game. Nothing in the code of the game knows about it: `Campfire.Brix.Core.Android.csproj`
builds the sources of `Campfire.Brix.Core` with the CodeBrix.Android packages in the place of the CodeBrix.Platform
packages, and `Campfire.Brix.Android` holds the two classes every Android application has. `Campfire.Brix.WithAndroid.slnx`
has everything; `Campfire.Brix.slnx` needs no Android workload. The `global.json` of this folder is there for the .NET 11
SDK, because the one of the repository selects .NET 10.

## What the sample exercises

- the engine without a render surface: `Engine.Initialize` and `Engine.Start` with no canvas and no game host
- game rules in the engine's fixed steps (`Engine.FixedUpdate`, `EngineConfiguration.FixedUpdateRate`)
- one `InputActionMap` for keys, buttons and sticks, with walking and looking from `StandardActions`, and hints with the
  names of the device the player used last (`GamepadLabels`, `KeyNames`)
- rumble (`Input.Rumble`) on the controller in use, and the settings of the player in the storage of the engine
  (`Engine.Storage`), which is a `LocalFolderGameStorage` here
- sound with a place: two `SoundStage`s, one for the voices of the friends around the fox and one for the fire, with
  files and with sounds made in code
- 3D sound (`SoundStage.Use3DSound`, `SpatialSoundSettings.Location`) as a setting that the player can switch
- the introduction, the pause and the end as `GameScreen`s in a `GameScreenView`. They do not pause the engine: the rules
  wait by themselves, and the camera goes round the campfire behind the introduction
- files through `GameFiles`, and models straight out of a kit as Kenney packed it (`UseKenneyAssets`, `OpenModelAsGlb`)
- `GameWindowLifecycle.Attach`: the game pauses while the window is minimized, and shows its instructions after that
- a 3D scene in a page: a `GameScene3D` in a `Game3DView`, with XAML over it for the display
- models that walk, dance and carry things (`Character3D`), a `FollowCamera` with trees that fade when they are in its
  way, a `GroundModel`, and a `StepFeed` between the steps of the game and the pictures
- the light of a night (`LightMood.Night`) and effects: `FireEffect` with smoke, `DriftingLightsEffect` for the
  fireflies, `LightPillarEffect` for the answers of the friends, `SkyLightsEffect` for the stars and the moon
- lights of the game's own: a lantern beam (a spot light) that casts shadows, and its glow (a point light, which casts
  none)
- a forest that is different in every game and can always be walked through: `GroundWorld` finds free places, pushes
  the animals out of the trees, and knows which places can be reached

## How it is put together

The rules are plain classes in `Campfire.Brix.Game`. They know nothing of a window or of a picture, and use
of the engine only what calculates on the ground (`GroundWorld`, `Headings`, `GroundPose`, `WalkedTrail`).
`CampfireGame.Step` takes what the player does and the length of the step, and gives back a `GameSnapshot`, which
never changes afterwards. The tests play whole games with them.

`CampfireSession` runs these rules on the engine thread. After each step it hands the snapshot to a `StepFeed`, plays
the sounds and the rumble, and posts a new `GameDisplay` to the page when something on it changed. `CampfireScreens`
opens the screen for what the game is doing; a button on it only tells the rules what the player chose. The session and
everything under it know nothing of the page: only the page, its view model and the start do.

`CampfireScene` runs on the UI thread, where the view asks it for a picture. It takes the last two snapshots from the
feed and puts everything between them, so that every movement is smooth whatever the rate of the display. No object is
shared between the two threads except those that never change. All the rest - loading, culling, shadows, the size of
the picture on a slow graphics processor - is done by the engine.

## Tune it

`GameBalance` has every number that makes the game easier or harder: how long the fire burns and what a piece of wood
gives, how fast the fox is, how far away the friends are, how much wood lies in the forest. Run the tests after a
change: they check that every forest can be won with wood, and that nobody wins without.

## Layout

```
Campfire.Brix.slnx
Campfire.Brix.WithAndroid.slnx          the same and the Android head
src/libs/Campfire.Brix.Game/            the rules: Forest/, Play/, Texts/ and GameBalance
src/Campfire.Brix.Core/                 Hosting/ (engine, input, screens), Rendering/ (3D), Audio/, ViewModels/, Assets/
src/Campfire.Brix.UI/                   shared App.xaml and Views/MainPage.xaml
src/Campfire.Brix.Linux/                platform heads - exactly one head package each
src/Campfire.Brix.MacOS/
src/Campfire.Brix.Windows/
src/Campfire.Brix.Android/
tests/libs/Campfire.Brix.Game.Tests/    tests of the rules
```

## Models and sounds

The animals are from Kenney's Cube Pets, the trees, rocks and things of the camp from Kenney's Survival Kit, and the
steps and the knocking of the wood from Kenney's Impact Sounds (https://kenney.nl). All three are in the public domain
(CC0); their licence files are beside them in `src/Campfire.Brix.Core/Assets`. The Survival Kit is there as the zip file
Kenney offers, and the game reads its models out of it. The ground, the torches and the lantern
are built in code, and so are all other sounds: the voices of the animals, the fire, the crickets and the tunes.
