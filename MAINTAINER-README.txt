================================================================================
MAINTAINER-README: CodeBrix.Platform.GameEngine
Notes for people and agents MAINTAINING this repository — not for package consumers
================================================================================

If you are CONSUMING one of the NuGet packages, this is the wrong file. Read
AGENT-README.txt (repository root) for the game engine,
src/CodeBrix.Platform.GameEngine.KenneyAssets/AGENT-README.txt for Kenney asset
bundles, or src/CodeBrix.Platform.GameEngine.CardsAndDice/AGENT-README.txt for
cards and dice. See README-INDEX.txt for the map.

PURPOSE AND SCOPE
=================
This repository produces these published NuGet packages.

  CodeBrix.GameEngine.Core.MitLicenseForever              License: MIT
      The engine CORE: a fully managed game engine for .NET for 2D, 2.5D and 3D
      games that draws through CodeBrix.GraphicsCore. It is platform-neutral: no
      CodeBrix.Platform type, no SDL and no native library. Packed by
      src/CodeBrix.GameEngine. Consumer documentation: AGENT-README.txt
      (repository root).

  CodeBrix.Platform.GameEngine.MitLicenseForever          License: MIT
      The HOST: it runs the core in a CodeBrix.Platform application on the
      desktop systems, with gamepad support. This is the package an application
      adds; the core comes with it as a dependency. Packed by
      src/CodeBrix.Platform.GameEngine.Host. Consumer documentation:
      AGENT-README.txt (repository root), which covers both packages.

  CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever   License: MIT
      Kenney asset bundle support: it catalogs what a bundle holds and
      materializes images, sprite atlases, audio, fonts, SVG, Tiled maps and
      glTF models into engine objects, through the engine's asset-provider
      contract. Packed by src/CodeBrix.Platform.GameEngine.KenneyAssets.
      Consumer documentation:
      src/CodeBrix.Platform.GameEngine.KenneyAssets/AGENT-README.txt.

  CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever License: MIT
      Generated in-game music: CodeBrix.Audio.MusicGeneration's endless,
      model-generated music played on the engine's music bus. Packed by
      src/CodeBrix.Platform.GameEngine.GeneratedMusic. Consumer documentation:
      src/CodeBrix.Platform.GameEngine.GeneratedMusic/AGENT-README.txt.

  CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever   License: MIT
      Cards, decks, piles, dice and an animated tabletop, with embedded card,
      dice and symbol artwork and sound effects. Packed by
      src/CodeBrix.Platform.GameEngine.CardsAndDice, and it CARRIES BOTH
      ASSEMBLIES — the non-packable CardsAndDice.Assets dll (the embedded
      artwork) is injected into the package (see PACKAGING). Consumer
      documentation: src/CodeBrix.Platform.GameEngine.CardsAndDice/AGENT-README.txt.

The Host and the add-ons depend on the core package and on nothing else of this
repository, through plain project references. All packages are built, packed and
published TOGETHER (see PACKAGING AND PUBLISHING). The add-ons use the public
engine API.

NAMES. The namespaces are CodeBrix.GameEngine[.*] in every project: what a game
writes is the same on every system. The packages, assemblies and folders of the
Host and the add-ons keep "Platform" in their names, because they were published
under them; only the core, which is newer, has the shorter name everywhere.

ONE GAME FOR EVERY SYSTEM. A game is written once, for the desktop systems and for
others that get a Host of their own. So:
  * The core holds the logic. A Host holds thin views and the devices.
  * No public type of the core names something that only one system has.
  * Everything that is loaded can also be loaded from a stream or through
    CodeBrix.GameEngine.Files.GameFiles.
  * The Host's public names (CodeBrix.GameEngine.Host.*) are the ones another Host
    will have too. Do not put a type there that only the desktop can have, unless
    it is about the desktop.

REPOSITORY LAYOUT
=================
    src/CodeBrix.GameEngine/                   engine CORE; packs itself
    src/CodeBrix.Platform.GameEngine.Host/     host layer; packs itself
    src/CodeBrix.Platform.GameEngine.KenneyAssets/
                                               Kenney asset add-on; packs itself
    src/CodeBrix.Platform.GameEngine.CardsAndDice/
                                               cards and dice add-on; PACKS both
                                               itself and the .Assets assembly
    src/CodeBrix.Platform.GameEngine.CardsAndDice.Assets/
                                               embedded artwork (IsPackable=false)
    src/CodeBrix.Platform.GameEngine.GeneratedMusic/
                                               generated music add-on; packs itself
    tests/CodeBrix.GameEngine.Tests/
    tests/CodeBrix.Platform.GameEngine.Host.Tests/
    tests/CodeBrix.Platform.GameEngine.KenneyAssets.Tests/
                                               + fixtures/ (CC0 Kenney bundles)
    tests/CodeBrix.Platform.GameEngine.CardsAndDice.Tests/
    samples/                                   complete games/demos
    tools/padcheck/                            hand-run gamepad hardware check
    tools/cards-and-dice/                      CardsAndDice asset import/notices
    global.json                                selects the test runner and the .NET 10 SDK
    CodeBrix.Platform.GameEngine.slnx          product projects + tests only

Engine-core source is grouped into sub-folders that mirror the sub-namespaces
(Assets, Audio, Configuration, Drawing, Extensibility, Input, Logging, Physics,
Rendering, Scenes, Serialization, Skia, Timers); entry types (Engine.cs,
EngineState.cs, EngineDispatcher.cs, ...) sit at the project root. The asset
PROVIDER contract lives in Assets/Providers/, the format-neutral model data
types in Assets/Models/, and the reader and importer of Tiled maps in
Assets/Tiled/; XML atlases are Drawing/Tilesheets/TextureAtlas.cs. The Host project follows the same rule (Hosting/, Input/,
Rendering/, ...); its gamepad support is in Input/Gamepad/. The KenneyAssets
project does so with Sources/ (archive readers and the pack catalog), Parsing/ (the
classifier, and the rules for the atlases and Tiled maps of a bundle on top of the
readers of the core), Materialize/ (tilesheet,
audio and font work, and the files of a map inside a bundle) and Models/ (the glTF reader and the software
model sprite renderer), and EngineKenneyAssetsExtensions.cs,
KenneyGameAssetProvider.cs, KenneyAssetsOptions.cs and KenneyPackSummary.cs at
the root. The CardsAndDice project groups its source into Cards/ (definitions,
cards, piles, decks, the built-in decks and the card composer), Dice/, Layout/
(layout kinds and the pure layout calculations) and Table/ (CardsAndDiceTable,
split into partial files by concern, and the table-side types), with
EngineCardsAndDiceExtensions.cs at the root; like the other projects, each
sub-folder is its own sub-namespace (CodeBrix.GameEngine.CardsAndDice
.Cards, .Dice, .Layout, .Table) and the extension class sits in the root
namespace. Its Assets project holds
AssetCatalog.cs and AssetEntry.cs at the root, the embedded files under
Resources/, catalog.json, and the provenance records (Provenance/ and
tarot-provenance.json), which are not embedded.

Neither samples/ nor tools/ is in the .slnx, deliberately: the solution holds
only product projects and their tests. Each sample carries its own .slnx.
Where a sample has tests (samples/<Name>/tests/libs/), they are in the sample's
.slnx too, so a run over the repository's solution does not include them.

samples/Campfire.Brix has an Android head. It uses the package
CodeBrix.Android.GameEngine, which is built in the CodeBrix.Android repository
from a published CodeBrix.GameEngine.Core; the head itself takes the engine and
KenneyAssets from source like every sample (NuGet prefers the project to the
package of the same id). So after a change of the engine's internals the head
runs again only with a CodeBrix.Android.GameEngine built for it. The sample has a
global.json of its own, without an SDK, because Android needs the .NET 11 SDK,
and a second solution, Campfire.Brix.WithAndroid.slnx, so that Campfire.Brix.slnx
builds without the android workload.
The C# tool under tools/ (padcheck) follows the family's tools/<name>/<name>.csproj
shape: an Exe with IsPackable=false that ships in no package and is built and
run by hand.

The solution's Solution Items folder carries .gitignore, AGENT-README.txt,
EXTRAS-README.txt, global.json, icon-codebrix-128.png, LICENSE,
MAINTAINER-README.txt, README-INDEX.txt, README.md and THIRD-PARTY-NOTICES.txt; the Tests folder
carries every test project. The add-on packages' own AGENT-README.txt files
are not listed there because each is a <None> item of its own project and is
already visible inside it.

INTERNALS SEAMS
---------------
    CodeBrix.GameEngine -> CodeBrix.Platform.GameEngine.Host, .Host.Tests and
        .GeneratedMusic.Tests, CodeBrix.GameEngine.Tests, and
        CodeBrix.Android.GameEngine, which is built in a repository of its own
    CodeBrix.Platform.GameEngine.Host -> .Host.Tests
    CodeBrix.Platform.GameEngine.KenneyAssets -> .KenneyAssets.Tests
    CodeBrix.Platform.GameEngine.CardsAndDice -> .CardsAndDice.Tests
    CodeBrix.Platform.GameEngine.CardsAndDice.Assets -> .CardsAndDice.Tests
Every packable project ships an InternalsVisibleTo.cs to its own .Tests
assembly (the CardsAndDice.Assets project, which ships inside the CardsAndDice
package, does too). No add-on project has a seam into the engine core. The
KenneyAssets project keeps most of its own types internal — only six are public
— so its test suite reaches the archive readers, the parsers, the materializers
and the model code through that seam.

BUILDING
========
    dotnet build CodeBrix.Platform.GameEngine.slnx

Every project is net10.0 only; never multi-target. Every product project sets
<Nullable>enable</Nullable> and turns on GenerateDocumentationFile. The Host
project and its tests additionally set <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
for the calls into CodeBrix.Sdl3. The KenneyAssets project carries NO
NoWarn list of any kind, so an undocumented public member or a broken XML cref
there fails the build rather than passing quietly as it would in the engine core.
The same holds for both CardsAndDice projects.

The build NEVER reaches the network for native binaries, and this repository holds
none: graphics and SDL come from the CodeBrix packages.

PROJECT REFERENCES
------------------
Inside this repository every project references the others from source, samples and
tools included. NuGet turns the references between packable projects into package
dependencies with the version of the same build.

Keep tools/padcheck on project references too. Gamepad support once shipped "fully
hardware-verified" while being completely dead on the InputPump path, because
nothing that ran against real hardware had ever been built from local engine
source.

AUDIO. The core references CodeBrix.Audio.Core, the managed part. The native
library comes with CodeBrix.Audio, which the Host references; a test project that
uses the core without the Host and plays or mixes sound references it itself.

TESTING
=======
    dotnet test CodeBrix.Platform.GameEngine.slnx

xUnit v3 + SilverAssertions. No opt-in environment variable is required for the
suites to pass; head-dependent host behavior is env-gated or skipped with a
reason, and the ONE opt-in test in the repository (the Kenney corpus scan, below)
skips itself with a reason when its variable is unset.

Test dependencies, every suite: xunit.v3, xunit.runner.visualstudio,
Microsoft.NET.Test.Sdk and SilverAssertions.ApacheLicenseForever; the
engine-core, Kenney and CardsAndDice suites add the
CodeBrix.GraphicsCore.<Platform> packages, because they draw without a
CodeBrix.Platform head, and the engine-core suite adds CodeBrix.Audio (the native
audio library) and CodeBrix.Audio.Opus. No coverage collector is
referenced by any test project.

THE TEST RUNNER IS Microsoft.Testing.Platform (MTP), selected by global.json at
the repository root. That file does NOT pin an SDK version, so the newest
installed .NET 10 SDK is still used; it exists solely to select the runner:

    { "test": { "runner": "Microsoft.Testing.Platform" } }

Because the setting lives in global.json rather than in the csprojs, it applies
to every `dotnet test` run anywhere in the repository, including CI. Keep the
file committed. Each test assembly is therefore also a self-contained
executable. Running the built dlls
directly is the reliable fallback when `dotnet test` discovers nothing — on
.NET SDK 10.0.400 it reports zero tests for this repository — and it is the way
to filter down to one class or method while iterating:

    dotnet build CodeBrix.Platform.GameEngine.slnx -c Debug --nologo -v q
    dotnet tests/CodeBrix.GameEngine.Tests/bin/Debug/net10.0/CodeBrix.GameEngine.Tests.dll
    dotnet tests/CodeBrix.Platform.GameEngine.Host.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.Host.Tests.dll
    dotnet tests/CodeBrix.Platform.GameEngine.KenneyAssets.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.KenneyAssets.Tests.dll
    dotnet tests/CodeBrix.Platform.GameEngine.CardsAndDice.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.CardsAndDice.Tests.dll

    # filters
    ... .Tests.dll -class 'CodeBrix.GameEngine.Tests.TimerTests'
    ... .Tests.dll -method 'CodeBrix.GameEngine.Tests.TimerTests.Add_with_a_sub_tick_length_throws'

The engine-core suite is by far the largest; the Kenney suite is next. One host test skips without a UI head and one
Kenney test skips unless its environment variable is set. Report the counts a run
actually printed rather than a number from this file — every wave of work moves
them.

ENGINE CORE TESTS
-----------------
Headless unit tests (the UI-agnostic core makes this clean): populated-graph
save/load round-trips (EngineStateRoundTripTests: scenes/layers/tile grids,
shared sprite references, cycles, loose-file and asset-pack audio, compression,
merge semantics), the global pause suite (EnginePauseTests: park/resume
semantics, no-burst time shifting, audio suspend rules, snapshot capture), the
audio SFX suites (CachedSoundTests, SfxVoicePoolTests — decode-once preload and
the pool's cull-policy selection logic; nothing in them opens the audio device),
and the music suites (AudioMixerTests, MusicManagerTests, MusicStemSetTests,
MusicTimelineTests, MusicQuantizedTransitionTests, MidiMusicTrackLayerTests —
fades advanced by hand through MusicFadeTicker.ManualTickingForTests rather than
slept through, so the assertions are exact instead of racy; the stem mixer's
actual output samples are read and summed; and the MIDI fixtures are BUILT IN
CODE — a MidiEventCollection exported through MidiFile.Export, and a one-region
SFZ over a generated tone — so there is no committed binary).

THE CORE TEST ASSEMBLY RUNS ITS COLLECTIONS SERIALLY
([assembly: Parallelization(Mode = ParallelMode.None)] in AssemblyInfo.cs, from
Xunit.v3 + Xunit.Sdk): the
engine under test is a process-global singleton machine (Engine.Instance plus
the scene/sprite/cycle/tilesheet/audio registries), so tests that populate or
clear that state cannot overlap. Keep new test classes compatible with that
assumption — clean up global state you create.

THE SHARED AUDIO OUTPUT IS PART OF THAT GLOBAL STATE, and it is the easiest one
to leak. The shared output ADOPTS A SAMPLE RATE from the first thing that plays,
and it keeps it. So a test that loads anything with its own rate — a
MidiMusicTrack builds a synthesizer and an output voice merely by LOADING,
without ever being played — leaves every later test whose source has a different
rate failing at WaveOutEvent.Init with "this source is N Hz but the shared audio
output runs at M Hz". The symptom is nasty: a VARYING number of unrelated
failures depending on the order the suite happened to run in, and nothing at all
when the offending class is run on its own. Any test class that causes a rate to
be adopted must call AudioSystem.Shutdown() in its Dispose to hand the output
back unclaimed (MidiMusicTrackLayerTests is the worked example). Tests that only
build CachedSounds or drive a StemMixSampleProvider directly never touch the
device and need none of this.

HOST TESTS
----------
Cover what can run without a live UI head: the UI dispatcher, the hosting classes,
the input adapters and the gamepad support.

GAMEPAD TESTS
-------------
The test classes that start SDL are in the xUnit collection "SDL", which never runs
beside another: SDL keeps its initialization state, its hints and its device list
in process-global native state. Put every new class that starts it there too.

They hold WITH OR WITHOUT a controller attached. Input comes from a gamepad that
SDL simulates (SDL_AttachVirtualJoystick), and the keyboard focus from a window of
SDL's dummy video driver, so no display is needed. The conversion logic (axis
inversion, the -32768 edge) is tested directly with fabricated raw values, and the
/dev/input access scan with fabricated /proc/bus/input/devices content. What only a
real controller can show is checked with tools/padcheck.

THE GPU TESTS OF THE CORE SUITE
-------------------------------
GpuBackbufferOnGpuTests, TileBatchPictureTests, LayerFrameQueryTests and TileAtlasTests
draw on a real graphics device without a window (TestGpu) and are skipped where there is
none. RenderFrameMailboxTests and GpuFrameRecordingTests need none; each has a test that
runs its threads at full speed for a few seconds.

TileBatchPictureTests compares batched tiles with tiles that are drawn one by one
(GpuBackbuffer.DrawsTilesInBatches = false) on the GPU, and between whole pixels with the
picture of the CPU. LayerFrameQueryTests makes every change that a kept list of tiles
could miss, for every kind of layer: a new property that moves, orders or hides tiles
belongs into its list of changes.

What the unit tests CANNOT cover is what is most likely to be wrong in practice:
whether each physical button reports under the correct name, whether pushing a
stick up actually reports Up, whether the left trigger is the one reporting as
left, and whether a controller that sleeps and wakes is picked back up. Those
need a person with a controller — see tools/padcheck (EXTRAS-README.txt), and
RUN BOTH OF ITS DRIVE MODES: the default mode supplies its own refresh and
therefore cannot detect a missing refresh on the InputPump path.

KenneyAssets TESTS
------------------
THIS ASSEMBLY ALSO RUNS SERIALLY, for the engine's reason: materializing an asset
registers it in the process-global tilesheet, audio and font registries and in
the provider registry, so tests that populate those cannot overlap. Test classes
clear what they registered, unload the audio keys they created and call
AudioSystem.Shutdown() on dispose, exactly as the core suites do.

IT TESTS AGAINST REAL BUNDLES. The suite's fixtures/ folder holds five Kenney
bundles, copied to the test output directory and read exactly as they are:

    kenney_puzzle-pack-1.zip        sprite atlases, identically named images in
                                    sibling folders, an SVG, and the bundle the
                                    extracted-FOLDER tests unzip
    kenney_sci-fi-sounds.zip        .ogg audio, plus a stray desktop.ini that
                                    must be classified rather than break anything
    kenney_blocky-characters_20.zip the same models in .fbx, .glb and .obj form,
                                    animated, with per-model textures
    kenney_brick-kit.zip            a larger model pack whose three sibling
                                    colormap.png files are why dependency
                                    resolution must never guess by file name
    simulated_bundle.zip            a small mixed bundle: audio, three fonts
                                    (one of them an ICON font), images, SVG,
                                    three glTF models and a Tiled map with two
                                    tile sizes, a tileoffset and flip bits

Four of them came from the KenneyAssetBrowser sample's bundle folder and the
mixed one was assembled from Kenney content; ALL FIVE ARE CC0 and are credited in
fixtures/FIXTURES-LICENSE.txt, which also says what each one exercises. They are
test data only and ship in no package. Synthetic bundles — a stale atlas, a
missing tile set image, a damaged zip, a base64 map — are BUILT IN CODE by the
suite's TestFixtures helper into the test output folder, so no further binary
needs committing; prefer that route for a new edge case.

THE OPT-IN CORPUS SCAN. KenneyAllInOneCorpusScan registers a WHOLE Kenney
collection as one source (the "all in one" layout, one pack per child folder) and
asserts that registering hundreds of packs at once raises nothing, that every
sprite atlas parses, that every tile map either parses or is refused with a
message saying why, that every audio asset carries an extension the engine has a
reader for, that no two packs share a slug and no two assets share a key, and
that the asset count agrees with what Describe lists. It is skipped WITH A REASON
unless an environment variable points at such a collection:

    KENNEY_ALLIN1_DIR="/path/to/Kenney Game Assets All-in-1" \
        dotnet tests/CodeBrix.Platform.GameEngine.KenneyAssets.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.KenneyAssets.Tests.dll \
        -class 'CodeBrix.GameEngine.KenneyAssets.Tests.KenneyAllInOneCorpusScan'

It reads no asset file — only the listing and the small documents — so it takes a
couple of seconds over a corpus of hundreds of packs and tens of thousands of
assets, and it is the check worth running after any change to the catalog, the
classifier or the key scheme. It is opt-in because the collection is a purchased
download that cannot live in the repository; the committed fixtures cover every
rule it exercises, at a smaller scale. RUN IT BEFORE PUBLISHING the KenneyAssets
package: both defects it has found so far (a tile set hiding the sprites it
lists, and an unclassified satellite buffer) were invisible at fixture scale.

CardsAndDice TESTS
------------------
Headless: the table is driven through Update(seconds), Draw(DrawList) and
Pointer(...) with no engine attached, so animation, dealing, selection and drag
are asserted from the published draw commands. AssetCatalogTests re-hashes
EVERY embedded resource against catalog.json, checks that the catalog and the
manifest resources list exactly the same keys, that every licence identifier is
one of MIT, CC0-1.0 or Public-Domain, and rasterizes every embedded SVG, so an
asset added without its catalog entry (or a catalog entry left behind after its
file was removed) fails the suite. Run update-notices.py (below) after any asset
change so THIRD-PARTY-NOTICES.txt carries the same hashes.

The suite does not touch the audio device (sound effects are opt-in and off in
every test) and runs in parallel.

THE CardsAndDiceDemo WALKTHROUGH
--------------------------------
samples/CardsAndDiceDemo carries an unattended pass over every table mode,
switched on by the environment variable CARDSDICE_WALKTHROUGH=1; it needs a
graphical desktop, prints "CARDSDICE WALKTHROUGH PASS" at the end and stops the
engine. See the sample's README.md.

    dotnet build samples/CardsAndDiceDemo/src/CardsAndDiceDemo.Linux

THE MusicDemo WALKTHROUGH
------------------------
The music system's most important behaviours are audible-only: which instrument
format actually loaded, what a file said about its own tempo, and whether a
bar-quantised transition across a TEMPO CHANGE lands where the tempo map says it
should. None of that can be asserted from a screenshot, and a headless test
cannot play anything.

samples/MusicDemo therefore carries an unattended pass over exactly those
behaviours (src/libs/MusicDemo.Game/MusicDemoWalkthrough.cs). It is OFF unless
the environment variable MUSICDEMO_SELFTEST is set to 1, so a person running the
sample never meets it. Build the head and run it with a timeout, then read the
log:

    dotnet build samples/MusicDemo/src/MusicDemo.Linux -c Release
    cd samples/MusicDemo/src/MusicDemo.Linux/bin/Release/net10.0
    DISPLAY=:0 MUSICDEMO_SELFTEST=1 timeout 90 ./MusicDemo.Linux > /tmp/musicdemo.log 2>&1

Every check writes a PASS/FAIL line prefixed MUSICDEMO-SELFTEST, and the last
line is "RESULT PASS (n/n checks)". Delete the head's GeneratedMusic folder first
when the asset factory has changed; assets are written only when missing.

PACKAGING AND PUBLISHING
========================
Every packable project sets GeneratePackageOnBuild, so an ordinary Release build
produces the .nupkg files. It is off while `dotnet pack` runs, because NuGet does
not build a project for which it is on.

    dotnet build CodeBrix.Platform.GameEngine.slnx -c Release

builds and packs all of them in one go, each depending on the core package of the
same build. Publish all packages of one build, the core first: the others cannot be
restored before it is there.

VERSIONING SCHEME (every package)
---------------------------------
Date-stamped and auto-incrementing: 1.<x>.<y>.<z>, every field derived from UTC
"now" — major always 1; minor = whole years since the _VersionBaseYear property
in the csproj; build = day of year (1-based, UTC); revision = minute of day
(0..1439, UTC). Strictly increasing over time. Notes:

  * Every build produces a NEW version, so with GeneratePackageOnBuild=true each
    build yields fresh .nupkg files, and two builds in the SAME UTC minute produce
    the SAME version: never publish from two builds of one minute.
  * A build that runs over the end of a minute can give the packages different
    versions. That does no harm: a package depends on the version the core really
    got in that build.
  * This is date-stamp versioning, not SemVer: minor encodes the year and major
    is pinned, so major/minor do not signal API compatibility.
  * Re-baseline by changing _VersionBaseYear.

WHAT SHIPS IN CodeBrix.GameEngine.Core.MitLicenseForever
--------------------------------------------------------
Packed by src/CodeBrix.GameEngine.

  * CodeBrix.GameEngine.dll and its .xml in lib/<tfm>, and its dependencies as
    package dependencies. No native library, and no dependency that brings one.
  * icon-codebrix-128.png, ITS OWN README.md (beside the csproj; the one in the
    root is the page of the Host package), THIRD-PARTY-NOTICES.txt, and THE
    REPOSITORY-ROOT AGENT-README.txt.
  * PackageLicenseExpression MIT; PackageRequireLicenseAcceptance true.

WHAT SHIPS IN CodeBrix.Platform.GameEngine.MitLicenseForever
------------------------------------------------------------
Packed by src/CodeBrix.Platform.GameEngine.Host.

  * CodeBrix.Platform.GameEngine.Host.dll and its .xml in lib/<tfm>, and package
    dependencies on the core package, CodeBrix.Platform, CodeBrix.Audio and
    CodeBrix.Sdl3. Before the core had a package of its own, this one carried its
    dll too; the package id an application references did not change.
  * icon-codebrix-128.png, README.md (PackageReadmeFile),
    THIRD-PARTY-NOTICES.txt, and THE REPOSITORY-ROOT AGENT-README.txt.
  * PackageLicenseExpression MIT; PackageRequireLicenseAcceptance true.

WHAT SHIPS IN CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever
--------------------------------------------------------------------------
Packed by src/CodeBrix.Platform.GameEngine.KenneyAssets.

  * Its own assembly, plus package dependencies on the core package
    and on CodeBrix.Graphics3D.Gltf2.MitLicenseForever (the ONLY direct
    third-party reference; everything else — CodeBrix.GraphicsCore and its SVG
    package, CodeBrix.Compression for zip reading, CodeBrix.Audio — arrives transitively through
    the engine).
  * icon-codebrix-128.png, the repository-root README.md and
    THIRD-PARTY-NOTICES.txt, and ITS OWN LOCAL AGENT-README.txt (the file in the
    KenneyAssets project folder, NOT the repository-root one).
  * NO ASSETS. No Kenney bundle, no fixture and no native binary: the package is
    the reader, and a game ships the CC0 bundles it uses.
  * PackageLicenseExpression MIT; PackageRequireLicenseAcceptance true.

WHAT SHIPS IN CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever
--------------------------------------------------------------------------
Packed by src/CodeBrix.Platform.GameEngine.CardsAndDice.

  * BOTH assemblies in lib/<tfm>: its own output, plus
    CodeBrix.Platform.GameEngine.CardsAndDice.Assets.dll and its .xml injected
    by the _IncludeCardsAndDiceAssets target (TargetsForTfmSpecificBuildOutput):
    the Assets project is IsPackable=false and is referenced with
    PrivateAssets="all", so NuGet would otherwise ship neither a dependency nor
    the dll. There is NO Assets package and the package must carry no
    dependency on one.
  * A package dependency on the core package, and nothing else.
  * The artwork, the sound effects and catalog.json are EMBEDDED RESOURCES of
    the Assets dll ("cardsdice/<path>"): no contentFiles, no loose SVG/Ogg, no
    build target and no extraction step ship.
  * icon-codebrix-128.png, the repository-root README.md and
    THIRD-PARTY-NOTICES.txt (which carries the per-file provenance of every
    embedded asset), and ITS OWN LOCAL AGENT-README.txt.
  * PackageLicenseExpression MIT; PackageRequireLicenseAcceptance true.

Check a fresh package with unzip -l: both dlls and both .xml files under
lib/net10.0, README.md, AGENT-README.txt, icon-codebrix-128.png and
THIRD-PARTY-NOTICES.txt at the root, and in the .nuspec exactly one dependency
(the core package).

    dotnet pack src/CodeBrix.Platform.GameEngine.CardsAndDice -c Release -o <folder>

Source consumers (the in-repo sample and tests) reference the Assets project
explicitly when they use AssetCatalog, because the library's own reference to
it is private.

PROVENANCE AND VENDORED SOURCES
===============================
ENGINE CORE — a vendored port of an open-source, MIT-licensed game engine
((c) 2025 Michael Adkins). THIRD-PARTY-NOTICES.txt names the upstream project
and carries the exact revision this port tracks, plus the vendoring history;
update the "Version:" line there whenever upstream changes are merged in.
Namespaces are CodeBrix.GameEngine[.*]; the upstream namespaces are not
used. Ported files carry "//was previously:" markers on the changed namespace
lines, and files written for this port rather than ported carry
"//CodeBrix (not from Gondwana)" in the same position. Keep both markers
accurate: they are how a later merge tells ported code from ours.

GAMEPAD SUPPORT — our own code over CodeBrix.Sdl3; nothing is vendored. It must never
throw because SDL or a controller is missing: a failed start is reported through
IsAvailable and UnavailableReason.

KENNEY ASSET SUPPORT — NO VENDORED SOURCE. The KenneyAssets project is code
written for this repository; it vendors nothing and carries no provenance
markers. Its one direct third-party dependency,
CodeBrix.Graphics3D.Gltf2.MitLicenseForever, is an ordinary PackageReference
(MIT, no dependencies of its own) and is recorded in THIRD-PARTY-NOTICES.txt as
a package, not as incorporated source. What it READS — Kenney's bundles — is CC0
content a game supplies. Its test fixtures under
tests/CodeBrix.Platform.GameEngine.KenneyAssets.Tests/fixtures/ are credited in
FIXTURES-LICENSE.txt beside them and ship in no package. (The separate
CardsAndDice add-on does embed selected Kenney artwork and sounds; see below.)
When adding or replacing a fixture, keep it small, keep it CC0, and describe in
that file what rule it exercises.

CARDS AND DICE ASSETS — EMBEDDED, NO VENDORED SOURCE. The CardsAndDice code is
written for this repository. Its Assets project REDISTRIBUTES artwork and sounds
inside the package, so every embedded file needs an identified licence that
permits redistribution from an MIT repository. The sources in use are: Kenney
packs (CC0), Adrian Kennard's traditional playing cards (CC0), the 1909/1910
Rider-Waite-Smith tarot scans on Wikimedia Commons (public domain; traced to
vector paths), the Star of Ishtar SVG on Wikimedia Commons (released to the
public domain by its author), and original artwork generated by this
repository's tools (MIT). THIRD-PARTY-NOTICES.txt holds the authoritative
per-source permissions (section "CARDSANDDICE EMBEDDED ASSETS — PROVENANCE
APPENDIX") and a per-file manifest with source and shipped SHA-256 hashes.
catalog.json carries the same data at run time, and the test suite fails if the
two drift from the files. Copies of the Kenney pack licence files are kept in
the Assets project's Provenance/ folder, and the per-file Wikimedia evidence for
the tarot in tarot-provenance.json; neither is embedded.

The asset tools under tools/cards-and-dice are maintainer utilities: no build,
test, pack or consumer ever runs them, and none of their dependencies ship.

    tools/cards-and-dice/import-assets.py --kenney '/path/to/Kenney All-in-1'
    tools/cards-and-dice/import-assets.py --playing
    tools/cards-and-dice/import-assets.py --tarot
    tools/cards-and-dice/import-assets.py --ishtar
    tools/cards-and-dice/generate-originals.py
    tools/cards-and-dice/update-notices.py

  * import-assets.py copies or downloads third-party sources into Resources/
    and records them in catalog.json; the network imports run only when asked.
    --tarot additionally needs Pillow and vtracer in a Python environment you
    set up yourself (the exact versions used are recorded in the notices). It
    is resumable, throttles its requests, keeps its scans in the system temp
    folder (it honours TMPDIR), and skips tarot cards that already exist; to
    retrace one deliberately, delete that generated SVG first.
  * generate-originals.py regenerates the original MIT artwork.
  * update-notices.py rewrites ONLY the CardsAndDice appendix at the end of
    THIRD-PARTY-NOTICES.txt from catalog.json, re-checking every hash. Run it
    after any asset change, and run it last.
  * Never run two catalog-writing commands at the same time.
  * Verify the rights to any replacement source BEFORE importing it; a
    public-domain metadata field on a new edition is not a review of it. Keep
    every new source CC0, public domain, or authored for the repository unless
    the change is discussed first, and record its provenance in the notices.

THIRD-PARTY-NOTICES.txt (repository root) carries the full license texts and
ships inside EVERY package.

CODING CONVENTIONS
==================
  * Target net10.0 only; never multi-target.
  * File-scoped namespaces; usings at the top (System.* first), never global
    usings.
  * XML doc comments on public/protected members (GenerateDocumentationFile
    = true; fix CS1591 at the source, never suppress).
  * xUnit v3 + SilverAssertions for tests; no coverage collector.
  * No project-wide warning suppression except the documented port exceptions
    below.

PORT EXCEPTIONS (this repository)
---------------------------------
  * NULLABLE REFERENCE TYPES ARE ENABLED (<Nullable>enable</Nullable>) on all
    projects. The upstream source relies on "?" annotations throughout;
    stripping them would change observable public signatures and reduce
    fidelity. Because NRT is on, "?" on reference types and the
    "!" null-forgiveness operator ARE permitted in this repository, unlike the
    family default.
  * The engine core carries a scoped NoWarn list for warning categories inherent
    to the ~31k-line upstream and NOT introduced by the port: 1591 (undocumented
    public members — upstream set the same), 1573/1574/1572/1587/0419 (upstream
    XML-doc param/cref issues), and 8618/8603/8625/8602/8604 (nullable-reference
    FLOW warnings, a direct consequence of keeping NRT on for fidelity). A
    dedicated warning-cleanup pass, especially fixing the doc crefs, is a
    recommended follow-up. The Host project carries no such list.

ARCHITECTURE
============
CodeBrix.GameEngine (core)
    deps: CodeBrix.GraphicsCore, CodeBrix.GraphicsCore.Svg,
          CodeBrix.GraphicsCore.Graphics3D, CodeBrix.Compression,
          CodeBrix.Audio.Core,
          System.Text.Json + CodeBrix.Json.Extensions, Microsoft.Extensions.*
    No CodeBrix.Platform UI dependency. Rendering seam = GfxImage + adapter base.
    No SDL either: the core only defines the gamepad contract and the
    AllowGamepadInputWithoutFocus setting, which the Host layer reads.

CodeBrix.Platform.GameEngine.Host
    refs: CodeBrix.GameEngine
    deps: CodeBrix.Platform, CodeBrix.Platform.Svg, CodeBrix.Platform.Graphics (the
          3D view), CodeBrix.GraphicsCore, CodeBrix.Audio (the native library),
          CodeBrix.Sdl3 (gamepads)
    GameSurfaceCanvas is a GfxCanvasElement: it draws straight on the window, in the
    paint pass of the window, and holds no pixels of its own.
    CpuRendering = CPU BitmapBackbuffer adapter (default, all heads). The finished
    frame is uploaded to the window's graphics device (WindowTexture) and drawn.
    GpuRendering = GpuBackbuffer adapter (opt-in: GameSurfaceCanvas.UseGpuRendering).
    The backbuffer is a texture on the WINDOW'S OWN graphics context, handed to it
    as GfxGpuContext while the window is painted: the frame is recorded, drawn into
    the texture, and the texture is drawn on the window. Nothing is read back and no
    second context exists. A window without a graphics context (the software
    renderer) makes the backbuffer draw on the CPU instead, with one warning.
    THE TWO HALVES OF A GPU FRAME. The cycle's render step records the frame on the
    engine thread (RenderSurfaceHost.RecordGpuFrame: BeginFrame, the scene and the
    game's hooks, EndFrame) and the adapter plays the newest one on the UI thread
    while the window is painted (GpuBackbuffer.PlayNewestFrame). Between them is
    RenderFrameMailbox: three slots, newest wins, a lock only for who owns a slot.
    What is easy to break there:
      * A RenderFrameSnapshot is reference counted. The consumer keeps the slot of
        the frame it shows, because another surface (a lost device, a canvas that
        was unloaded) needs that frame again, also during a pause.
      * The size belongs to the frame. The surface is made in the size of the frame
        that is played, and it is fitted into the window by that size and not by
        the adapter's own transform, which is ahead of it after a resolution
        change. A frame during which the resolution changed is thrown away.
      * GpuBackbuffer.WantsFrame decides what is recorded. It must never depend on
        a paint alone: an untaken frame that has become old is always replaced.
        The adapter repeats a paint request that was not answered for the same
        reason.
      * Disposing the host waits for the frame that is being recorded.
    The pause snapshot draws the newest recorded frame once more, on the CPU; after
    the Paused handlers one more frame is recorded and the adapter is asked to
    paint. All three frame drivers (both adapters and the Mode-B presenter) stop
    posting to the dispatcher while their canvas is unloaded, and the GPU adapter
    gives up its surface then and makes it again on the next paint.
    IMAGES THAT ARE DRAWN ON THE GPU go through GpuTextureCache. It keeps several
    GfxGpuImageCache pages, because one of them holds a limited number of images and
    a game can show more than that in one frame. An image of a render target has a page
    of its own that goes as soon as a frame does not draw it: such images are replaced
    all the time and would otherwise fill the whole budget.

    DRAW LISTS (Drawing/Direct/DrawLists). DrawListPainter draws the commands, for a
    DrawListDrawing and for RenderTarget.Draw alike. What is easy to break there:
      * DrawCommand is copied at every publish and its size matters: what only one kind of
        command needs shares a field. Filling a list must not allocate, apart from the
        points of a polygon; a test watches that.
      * DrawListState holds the pushed transforms and clips, for the painter and for the
        hit regions of the list, so that both agree. They are two stacks: a clip outlives
        the pop of a transform. The canvas state is therefore rebuilt from them and not
        nested with Save and Restore.
      * Render targets are drawn in Update and not in OnDraw: OnDraw runs once per view,
        wrapped copy and repaint, and a part that draws over what a target holds must run
        once per published list. The snapshot remembers that it is done, and which picture
        each of its images has to show when a list draws one target several times.
      * A RenderTarget is a raster surface. Each finished picture is a snapshot of it, and
        pictures are disposed and drawn under the target's lock only. A replaced picture is
        kept until the painter that made it draws into the target again, because the lists
        of that painter still show it.
      * TextBoxLayout measures with the same font settings as the painter draws
        (TextBoxLayout.NewFont); change them in that one place.

    TILES ARE DRAWN IN BATCHES ON THE GPU. RenderToBackbufferGpuFull hands each layer to
    BackbufferBase.DrawLayer; GpuBackbuffer overrides it, and without a graphics context
    it draws tile by tile like the base class. The parts:
      * TileAtlas is the image of a tilesheet region with all frames, each with a border
        of one pixel of its own edge, so that no neighbour is seen at an edge. It belongs
        to the region, is made when the region shows enough tiles, and goes with the tile
        cache: whatever cuts, masks, replaces or disposes the sheet drops both. A region
        that is too large, or shows few tiles, is drawn from an atlas per frame.
        A recorded frame keeps the picture alive that it refers to.
      * TileBatcher collects the tiles of one atlas for one DrawVertices call. Tiles that
        can overlap are drawn strictly in their order; everything that is not a tile
        flushes the batches first.
      * LayerScreenMap places the edges of the tiles. Neighbours get the very same number
        for a shared edge, which is what closes the surface between them.
      * LayerFrameQuery finds what a layer shows, in the order of
        SceneLayer.GetDrawablesInWorldRect. An orthogonal layer is read from the grid in
        each frame and nothing is kept. For other layouts, wrapped layers and tiles with
        Z-orders the sorted list of the tiles is kept, one per view. It is made again
        when one of these changes: the visible part of the world (camera, zoom, view,
        parallax), the tile size, the origin, the layout, the wrapping, the grid itself,
        the ZOrder of a tile, the sheet or region of a tile, and the region or overhang
        behind it. Everything else about a tile, and all sprites and drawings, is read
        in each frame.

    THE 3D PART (Graphics3D/ in the core, Graphics3D/ in the host) draws through
    CodeBrix.GraphicsCore.Graphics3D. Everything a game writes is in the core; the host
    has only Game3DView, a WebGpuRenderView whose renderer hands device and frames to the
    GameScene3D. What is easy to break there:
      * The device can go at any time, also when a page is left. GameScene3D.Unload
        releases all that was made with it, and Load makes it again from settings,
        ModelSource and the effects. Nothing made with a device may be kept elsewhere.
      * SceneLighting.LocalLights holds the lights of the effects only while the picture
        is drawn. What an effect adds there is taken out again, also after an exception.
      * Overlays are drawn on another thread than the scene, so their list is replaced
        and never changed.
      * Objects are drawn from a SceneQueue that is filled for each picture and sorted from
        near to far, with the backgrounds last, so that hidden pixels cost little. What is
        transparent, ModelRenderer itself draws after the solid parts.
      * ModelFileReader reads models whose pictures are files of their own through
        GameFiles and hands CodeBrix.GraphicsCore.Graphics3D a complete model; the
        pictures are shared by all models of the ModelStore.
      * LightMood is plain data; MoodSky makes the sky of a mood, which is slow, and so
        only after a change that can be seen.

    The engine keeps nothing by itself. What a game keeps goes through IGameStorage
    (Engine.Storage), and the default, NoGameStorage, throws, so that a game cannot forget to
    choose. Engine code must use Engine.Storage and never a storage class, and nothing in
    src/ may write lasting files unless the game asked for it with a path, a flag or a
    storage. Temporary files in the temporary folder of the system are allowed.

    A storage that fails must never look like a missing file: GameStorageExtensions catches only
    what the content causes, because a game would save its defaults over a good file.

    LocalFolderGameStorage does its work before its asynchronous members return. Keep that:
    games save while their window closes, and nothing waits for a task then.

    A host for a system without a folder for the application sets GameFiles.Source and
    LocalFolderGameStorage.SystemFolder; that names a place and registers nothing. Names are
    checked for all systems on every system, upper and lower case included, so that a mistake
    is found by the author.

    GameFileLoader holds loaded files in memory. While it does, GameFiles.Source is a
    LayeredGameFileSource with them in front; the setter unwraps one, so that code that
    reads Source and gives it back later does no harm. What a fetch function brings counts
    only while it is the current attempt of its item (Item.Attempt), so cancelled and
    removed items need no waiting. No callback of a game runs under the lock of the loader.

    AudioMixer keeps the volume of every bus in a BusState. A bus of the game's own is an
    AudioBus value above those of the enum; saves keep its name. Bus fades have their own
    MusicFadeTicker, which the pause of the engine does not stop.

    GameScreens (core) has all rules of the introduction, pause and end screens;
    GameScreenView (host) only draws them and passes clicks on. The view is C# and not
    XAML, so that the package needs no XAML step. Pausing happens outside of the lock,
    because it waits for the engine thread, which may be opening a screen.

    SoundStage plays looping and long sounds itself (PlacedVoice) and short ones through
    SfxVoicePool. Volume and side glide in GlidingSampleProvider on the audio thread, so
    that a moving sound does not click. Update runs on the engine thread.

    VirtualControls are a gamepad without a device: InputActionMap reads their pad beside
    the real ones. The map reads the controls while it holds its own lock, so the controls
    must never call the map while they hold theirs.

    Taps and swipes reach InputActionMap through its GestureCounter, not through the
    recognizers of TouchEventPoller: those also see the fingers on VirtualControls. With
    controls the fingers come from them, and only those no control took. It only counts,
    and never calls the map.

    InputProfileFormat is a format shared with CodeBrix.WebPlatform.GameEngine
    (input/profile_format.rs there). A change is made in both, and a reader of a version
    skips members it does not know. The names of the keys are a table in KeyNames;
    KeyProfileNamesTests in the Host tests compares it with VirtualKey, which Core cannot see.

    A rumble needs somebody who updates the gamepads, because SDL ends it in Update. It is
    therefore stopped and refused wherever that ends: engine pause, loss of the focus, end
    of the engine.

    Input/Gamepad/ fills the engine's IGamepadManager<T> / IGamepadAdapter seam with
    SDL (SdlGamepadManager, SdlGamepadAdapter, SdlGamepadButtons,
    SdlGamepadUnavailableCause, EngineGamepadExtensions as the single entry point,
    and the internal SdlAxisConversion, separate so that axis inversion and the
    asymmetric range of a signed 16-bit value can be tested with fabricated values).
    What is easy to break there:
      * State is polled. SDL's joystick and gamepad events are switched off, the
        update-complete events one by one because the general switch leaves them on,
        so that nothing piles up in the event queue the platform reads.
      * SDL finds newly connected controllers on Linux only while its events are
        pumped. With windows, the platform does that and the manager wakes its loop
        once per second; without windows (frame buffer, tools) the manager pumps.
      * The subsystem starts and stops on SDL's main thread.
      * Without video the manager keeps SDL from taking over Ctrl+C.
      * SDL keeps a button that is held when the focus goes away as pressed. The
        manager reports nothing while there is no focus, so a game does not go on
        firing.
      * A Bluetooth controller reads full deflection on every stick axis until its
        first report, which can take seconds. SdlGamepadAdapter holds each such axis
        at its center until it has moved.

CodeBrix.Platform.GameEngine.CardsAndDice (+ .Assets)
    refs: CodeBrix.GameEngine, and the Assets project privately.
    No other dependency. The logical model (CardDefinition, Card, CardPile,
    Deck, Die) is plain .NET with no engine dependency; CardsAndDiceTable is
    the presentation and input layer, drawing through a DrawList and attached
    to an engine view or scene layer by UseCardsAndDice. Outcomes are decided
    by the logic before any animation starts and animation never consumes the
    random source. SVG artwork is rasterized lazily into a table-owned image
    cache, optionally on a worker (ArtworkPreparation) that touches nothing but
    the isolated SVG.

CodeBrix.Platform.GameEngine.KenneyAssets
    refs: CodeBrix.GameEngine.
    deps: CodeBrix.Graphics3D.Gltf2 only; CodeBrix.GraphicsCore,
          CodeBrix.Compression and CodeBrix.Audio come through the engine.
    Fills the engine's IGameAssetProvider seam for Kenney bundles, implementing
    every capability interface the contract defines. Two layers, deliberately:
    a CATALOG (Sources/ + Parsing/) that reads only the archive listing and the
    small atlas, tile set and map documents, and MATERIALIZING (Materialize/ +
    Models/) that turns one catalogued asset into an engine object registered
    under the asset's own key. The engine core knows nothing Kenney-shaped, and the
    contract stays describe-and-materialize. TILED MAPS AND XML ATLASES are read and
    imported by the core; this package only finds the files in the bundle, refuses
    what it never imported (TiledMapParser.cs: orientations, infinite maps, image
    collections), and takes out of a map what it reports as a warning instead
    (TiledMapImporter.cs: opacity, tint, collision shapes). Lifting one of these
    rules changes what a registered bundle looks like in a game.
    Only six types are public; the rest is internal and reached by the test seam.
    The model work is the largest piece: a glTF reader onto the engine's
    GameModel family, and a pure-managed z-buffered software rasterizer that
    pre-renders a model into a sprite sheet, so no GPU and no display is needed
    and the tests run headless.

NOTES
=====
  * TILED MAPS (Assets/Tiled). TiledMapReader reads and never looks at the engine;
    TiledGridPlan says how the cells of a map lie in a scene layer;
    TiledTilesheetBuilder draws the sheets; TiledMapImporter puts it together.
      * Everything that refuses a map comes before the first change. A new check goes
        into Prepare or before it, never behind Register.
      * Files come from anywhere, so no number of a document is used for an
        allocation before it was compared with a limit, and packed data is unpacked
        only as far as the layer has cells. XmlTree reads the XML instead of
        XDocument.Load, whose time grows much faster than the depth of a document.
      * TiledMapImportTests compare the place of every tile with the place in Tiled.
  * The CPU tier redraws only what changed. Each changed screen rectangle is
    cleared, and every layer is then drawn in exactly that rectangle, once: the
    rectangles of a view never overlap. A drawing therefore has to report all it
    paints; one that paints outside its bounds overrides PaintsOutsideBounds and
    GetPaintedBounds of DirectDrawingBase. The right picture is always the one a
    full refresh gives, and DirtyRegionRenderingTests compare with it.
    A changed rectangle that cuts a TURNED sprite can change single pixels on
    the smoothed edge of the sprite: the drawing library smooths a slanted edge
    differently under a clip. That is known and left as it is; those tests use
    sprites that are not turned.
  * The engine core is a process-global singleton machine. Anything that
    populates Engine.Instance or the scene/sprite/cycle/tilesheet/audio
    registries has to clean up after itself — in tests and in tools alike.
  * Engine.Dispose() does NOT dispose an attached gamepad manager; it only stops
    button monitoring. That is documented as a consumer-facing rule in
    AGENT-README.txt, and it is the reason the gamepad tests assert Dispose()
    idempotence and post-Dispose Update() safety.
  * samples/ is the living reference for the engine's subsystems and each sample
    carries its own .slnx; see EXTRAS-README.txt.
  * An asset PROVIDER must be callable from more than one thread: the registry
    locks its own bookkeeping but calls a provider outside that lock.
    Materializing also has to be idempotent by key, because the engine's
    registries hold one object per key and re-registering disposes what a game is
    already using — the KenneyAssets provider is the worked example of both.
  * Documentation files in this repository: see README-INDEX.txt. The
    repository-root AGENT-README.txt ships in the engine package; each add-on
    project's local AGENT-README.txt ships in that add-on's package; this file,
    EXTRAS-README.txt ships in none of them.

================================================================================
END OF MAINTAINER-README
================================================================================
