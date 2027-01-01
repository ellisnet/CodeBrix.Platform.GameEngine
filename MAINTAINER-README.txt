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

  CodeBrix.Platform.GameEngine.MitLicenseForever          License: MIT
      A fully managed, cross-platform 2D / 2.5D game engine for .NET that
      draws through CodeBrix.GraphicsCore, plus its CodeBrix.Platform host layer
      with gamepad support. Packed by
      src/CodeBrix.Platform.GameEngine.Host, and it CARRIES BOTH ASSEMBLIES —
      the engine core dll is injected into the host's package (see PACKAGING).
      Consumer documentation: AGENT-README.txt (repository root).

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

The packages are versioned and PUBLISHED INDEPENDENTLY; they do not share a
version number. The add-ons use the public engine API.

REPOSITORY LAYOUT
=================
    src/CodeBrix.Platform.GameEngine/          engine CORE (IsPackable=false)
    src/CodeBrix.Platform.GameEngine.Host/     host layer; PACKS both assemblies
    src/CodeBrix.Platform.GameEngine.KenneyAssets/
                                               Kenney asset add-on; packs itself
    src/CodeBrix.Platform.GameEngine.CardsAndDice/
                                               cards and dice add-on; PACKS both
                                               itself and the .Assets assembly
    src/CodeBrix.Platform.GameEngine.CardsAndDice.Assets/
                                               embedded artwork (IsPackable=false)
    tests/CodeBrix.Platform.GameEngine.Tests/
    tests/CodeBrix.Platform.GameEngine.Host.Tests/
    tests/CodeBrix.Platform.GameEngine.KenneyAssets.Tests/
                                               + fixtures/ (CC0 Kenney bundles)
    tests/CodeBrix.Platform.GameEngine.CardsAndDice.Tests/
    samples/                                   complete games/demos
    tools/padcheck/                            hand-run gamepad hardware check
    tools/cards-and-dice/                      CardsAndDice asset import/notices
    global.json                                selects the test runner; pins no SDK
    CodeBrix.Platform.GameEngine.slnx          product projects + tests only

Engine-core source is grouped into sub-folders that mirror the sub-namespaces
(Assets, Audio, Configuration, Drawing, Extensibility, Input, Logging, Physics,
Rendering, Scenes, Serialization, Skia, Timers); entry types (Engine.cs,
EngineState.cs, EngineDispatcher.cs, ...) sit at the project root. The asset
PROVIDER contract lives in Assets/Providers/ and the format-neutral model data
types in Assets/Models/. The Host project follows the same rule (Hosting/, Input/,
Rendering/, ...); its gamepad support is in Input/Gamepad/. The KenneyAssets
project does so with Sources/ (archive readers and the pack catalog), Parsing/ (the
classifier and the atlas and Tiled document parsers), Materialize/ (tilesheet,
audio, font and Tiled-import work) and Models/ (the glTF reader and the software
model sprite renderer), and EngineKenneyAssetsExtensions.cs,
KenneyGameAssetProvider.cs, KenneyAssetsOptions.cs and KenneyPackSummary.cs at
the root. The CardsAndDice project groups its source into Cards/ (definitions,
cards, piles, decks, the built-in decks and the card composer), Dice/, Layout/
(layout kinds and the pure layout calculations) and Table/ (CardsAndDiceTable,
split into partial files by concern, and the table-side types), with
EngineCardsAndDiceExtensions.cs at the root; like the other projects, each
sub-folder is its own sub-namespace (CodeBrix.Platform.GameEngine.CardsAndDice
.Cards, .Dice, .Layout, .Table) and the extension class sits in the root
namespace. Its Assets project holds
AssetCatalog.cs and AssetEntry.cs at the root, the embedded files under
Resources/, catalog.json, and the provenance records (Provenance/ and
tarot-provenance.json), which are not embedded.

Neither samples/ nor tools/ is in the .slnx, deliberately: the solution holds
only product projects and their tests. Each sample carries its own .slnx.
Where a sample has tests (samples/<Name>/tests/libs/), they are in the sample's
.slnx too, so a run over the repository's solution does not include them.
The C# tool under tools/ (padcheck) follows the family's tools/<name>/<name>.csproj
shape: an Exe with IsPackable=false that ships in no package and is built and
run by hand.

The solution's Solution Items folder carries .gitignore, AGENT-README.txt,
EXTRAS-README.txt, global.json, icon-codebrix-128.png, LICENSE,
MAINTAINER-README.txt, README-INDEX.txt, README.md, the current
RELEASE-NOTES-<yyyy-MM-dd>.md and THIRD-PARTY-NOTICES.txt; the Tests folder
carries every test project. The add-on packages' own AGENT-README.txt files
are not listed there because each is a <None> item of its own project and is
already visible inside it.

INTERNALS SEAMS
---------------
    CodeBrix.Platform.GameEngine  -> .Host, .Host.Tests and .Tests
    CodeBrix.Platform.GameEngine.Host -> .Host.Tests
    CodeBrix.Platform.GameEngine.KenneyAssets -> .KenneyAssets.Tests
    CodeBrix.Platform.GameEngine.CardsAndDice -> .CardsAndDice.Tests
    CodeBrix.Platform.GameEngine.CardsAndDice.Assets -> .CardsAndDice.Tests
Every packable project ships an InternalsVisibleTo.cs to its own .Tests
assembly (the CardsAndDice.Assets project, which ships inside the CardsAndDice
package, does too). Neither add-on project has a seam into the engine core. The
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

THE ADD-ON PROJECTS BUILD AGAINST THE PUBLISHED ENGINE
------------------------------------------------------
src/CodeBrix.Platform.GameEngine.KenneyAssets,
src/CodeBrix.Platform.GameEngine.GeneratedMusic and
src/CodeBrix.Platform.GameEngine.CardsAndDice consume the engine as a PUBLISHED
PackageReference, not a ProjectReference. They have to: the engine project is
IsPackable=false and its dll is embedded into the Host project's package, so a
ProjectReference would compile locally but produce a package with an unsatisfied
runtime dependency (NuGet emits no dependency for a non-packable
ProjectReference, and the engine dll would not be inside the add-on package
either).

Consequences to keep in mind:

  * If a change in an add-on needs the engine core to expose something new:
    publish the engine package FIRST, wait for it to index, bump the pinned
    version in the add-on csproj, then build and publish the add-on.
  * NEVER configure a local folder as a NuGet source holding a freshly-built
    engine package. Every engine build restamps its version, so a local source
    could shadow nuget.org and an add-on would be built against an engine
    version that was never published.

LOCAL VERIFICATION ESCAPE HATCH
-------------------------------
    dotnet build src/CodeBrix.Platform.GameEngine.KenneyAssets/CodeBrix.Platform.GameEngine.KenneyAssets.csproj \
        -p:UseLocalEngineProject=true

That swaps the engine PackageReference for a ProjectReference so a local run
tests THIS repository's engine source, and it forces GeneratePackageOnBuild off.
A _BlockPackWithLocalEngineProject target makes Pack fail outright while the
flag is set, because the resulting package would carry no engine dependency and
no engine dll and must never be published. Every add-on project carries the
switch and the guard.

tools/padcheck needs no flag: it references the engine core and the Host project
from source. Keep it that way. Gamepad support once shipped "fully
hardware-verified" while being completely dead on the InputPump path, because
nothing that ran against real hardware had ever been built from local engine
source.

WHAT THAT FLAG DEFAULTS TO
--------------------------
The rule is false, with a pinned PUBLISHED engine version in the csproj, so that an
ordinary build, test run or pack uses the engine from nuget.org. Local mode can
never be packed (the guard above) and it forces GeneratePackageOnBuild off.

The default is true only while an engine change that the add-ons need is not
published yet; the comment beside the property in each csproj says so. Once the
engine is on nuget.org, set the default back to false and pin that version in every
add-on, before any of them is packed.

THE IN-REPO SAMPLES NEED THE FLAG when verifying an unpublished engine change,
where the default is false: KenneyAssetsDemo references the engine, the host and the
KenneyAssets project from source, so build it with the flag so that the add-on
compiles against the same engine source as the sample:

    dotnet build samples/KenneyAssetsDemo/src/KenneyAssetsDemo.Linux \
        -p:UseLocalEngineProject=true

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
CodeBrix.GraphicsCore.Native.<platform> packages, because they draw without a
CodeBrix.Platform head, and the engine-core suite adds CodeBrix.Audio.Opus. No coverage collector is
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
    dotnet tests/CodeBrix.Platform.GameEngine.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.Tests.dll
    dotnet tests/CodeBrix.Platform.GameEngine.Host.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.Host.Tests.dll
    dotnet tests/CodeBrix.Platform.GameEngine.KenneyAssets.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.KenneyAssets.Tests.dll
    dotnet tests/CodeBrix.Platform.GameEngine.CardsAndDice.Tests/bin/Debug/net10.0/CodeBrix.Platform.GameEngine.CardsAndDice.Tests.dll

    # filters
    ... .Tests.dll -class 'CodeBrix.Platform.GameEngine.Tests.TimerTests'
    ... .Tests.dll -method 'CodeBrix.Platform.GameEngine.Tests.TimerTests.Add_with_a_sub_tick_length_throws'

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
        -class 'CodeBrix.Platform.GameEngine.KenneyAssets.Tests.KenneyAllInOneCorpusScan'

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
Every packable project sets GeneratePackageOnBuild=true, so an ordinary Release
build produces the .nupkg — except while UseLocalEngineProject is true, which
forces it off (see LOCAL VERIFICATION ESCAPE HATCH above).

VERSIONING SCHEME (every package, independently)
------------------------------------------------
Date-stamped and auto-incrementing: 1.<x>.<y>.<z>, every field derived from UTC
"now" — major always 1; minor = whole years since the _VersionBaseYear property
in the csproj; build = day of year (1-based, UTC); revision = minute of day
(0..1439, UTC). Strictly increasing over time. Notes:

  * Every build produces a NEW version, so with GeneratePackageOnBuild=true each
    build yields a fresh .nupkg — and two builds in the SAME UTC minute produce
    the SAME version, so do not publish two packages from within one minute.
  * This is date-stamp versioning, not SemVer: minor encodes the year and major
    is pinned, so major/minor do not signal API compatibility.
  * Re-baseline by changing _VersionBaseYear.

WHAT SHIPS IN CodeBrix.Platform.GameEngine.MitLicenseForever
-------------------------------------------------------------
Packed by src/CodeBrix.Platform.GameEngine.Host.

  * BOTH assemblies in lib/<tfm>: the host's own output, plus
    CodeBrix.Platform.GameEngine.dll and its .xml injected by the
    _IncludeEngineInPackage target (TargetsForTfmSpecificBuildOutput). This is
    necessary because the engine project is IsPackable=false AND the
    ProjectReference to it uses PrivateAssets="all", so NuGet would otherwise
    ship neither a dependency nor the dll.
  * icon-codebrix-128.png, README.md (PackageReadmeFile),
    THIRD-PARTY-NOTICES.txt, and THE REPOSITORY-ROOT AGENT-README.txt.
  * PackageLicenseExpression MIT; PackageRequireLicenseAcceptance true.

WHAT SHIPS IN CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever
--------------------------------------------------------------------------
Packed by src/CodeBrix.Platform.GameEngine.KenneyAssets.

  * Its own assembly, plus PackageReference dependencies on the engine package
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
    by the _IncludeCardsAndDiceAssets target (TargetsForTfmSpecificBuildOutput)
    — the same shape the Host project uses for the engine core, and for the
    same reason: the Assets project is IsPackable=false and is referenced with
    PrivateAssets="all", so NuGet would otherwise ship neither a dependency nor
    the dll. There is NO Assets package and the package must carry no
    dependency on one.
  * A PackageReference dependency on the engine package, and nothing else.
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
(the engine package).

    dotnet pack src/CodeBrix.Platform.GameEngine.CardsAndDice -c Release -o <folder>

Source consumers (the in-repo sample and tests) reference the Assets project
explicitly when they use AssetCatalog, because the library's own reference to
it is private.

PUBLISH ORDER
-------------
ENGINE FIRST, then whichever add-on needs something new from it. Publish the
engine package, wait for it to index, bump the pinned engine version in the
add-on csproj, then build and publish that add-on. Never pack an add-on with
UseLocalEngineProject=true (the build blocks it). Consuming projects downstream
of an add-on are re-pinned afterwards.

RELEASE NOTES
-------------
A release that changes behaviour or API gets a dated release-notes file at the
repository root, named RELEASE-NOTES-<yyyy-MM-dd>.md. The current one is
RELEASE-NOTES-2026-09-17.md, which is not published yet and is therefore still
being amended in place. Conventions:

  * BREAKING changes come FIRST, each with the old shape, the new shape and
    what a consumer has to do. Behaviour changes that need no code edit but
    change what the game does (a reversed sign, a moved anchor, a new default)
    count as breaking and belong in that section.
  * Then new features, then fixes, then the sample/repository changes.
  * Say member names, default values and file names explicitly; a reader should
    be able to grep their own code from the notes.
  * The files are additive history — write a NEW dated file for the next
    release rather than rewriting an old one.
  * Put the new file in the .slnx Solution Items folder (replacing the previous
    one there) so it is visible in the IDE.

Release-notes files are repository content only: they are not packed into any
NuGet package (only README.md, THIRD-PARTY-NOTICES.txt and the relevant
AGENT-README.txt are — see PACKAGING). Update AGENT-README.txt in the same pass,
because that file DOES ship and consumers read it as the current truth.

PROVENANCE AND VENDORED SOURCES
===============================
ENGINE CORE — a vendored port of an open-source, MIT-licensed game engine
((c) 2025 Michael Adkins). THIRD-PARTY-NOTICES.txt names the upstream project
and carries the exact revision this port tracks, plus the vendoring history;
update the "Version:" line there whenever upstream changes are merged in.
Namespaces are CodeBrix.Platform.GameEngine[.*]; the upstream namespaces are not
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
CodeBrix.Platform.GameEngine (core)
    deps: CodeBrix.GraphicsCore, CodeBrix.GraphicsCore.Svg,
          CodeBrix.Compression, CodeBrix.Audio,
          System.Text.Json + CodeBrix.Json.Extensions, Microsoft.Extensions.*
    No CodeBrix.Platform UI dependency. Rendering seam = GfxImage + adapter base.
    No SDL either: the core only defines the gamepad contract and the
    AllowGamepadInputWithoutFocus setting, which the Host layer reads.

CodeBrix.Platform.GameEngine.Host
    refs: CodeBrix.Platform.GameEngine
    deps: CodeBrix.Platform, CodeBrix.Platform.Svg, CodeBrix.GraphicsCore,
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
    a game can show more than that in one frame.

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
    refs: the PUBLISHED engine package (a ProjectReference only with
          UseLocalEngineProject=true), and the Assets project privately.
    No other dependency. The logical model (CardDefinition, Card, CardPile,
    Deck, Die) is plain .NET with no engine dependency; CardsAndDiceTable is
    the presentation and input layer, drawing through a DrawList and attached
    to an engine view or scene layer by UseCardsAndDice. Outcomes are decided
    by the logic before any animation starts and animation never consumes the
    random source. SVG artwork is rasterized lazily into a table-owned image
    cache, optionally on a worker (ArtworkPreparation) that touches nothing but
    the isolated SVG.

CodeBrix.Platform.GameEngine.KenneyAssets
    refs: the PUBLISHED engine package (a ProjectReference only with
          UseLocalEngineProject=true).
    deps: CodeBrix.Graphics3D.Gltf2 only; CodeBrix.GraphicsCore,
          CodeBrix.Compression and CodeBrix.Audio come through the engine.
    Fills the engine's IGameAssetProvider seam for Kenney bundles, implementing
    every capability interface the contract defines. Two layers, deliberately:
    a CATALOG (Sources/ + Parsing/) that reads only the archive listing and the
    small atlas, tile set and map documents, and MATERIALIZING (Materialize/ +
    Models/) that turns one catalogued asset into an engine object registered
    under the asset's own key. All transformation lives here — the engine core
    knows nothing Kenney-shaped, and the contract stays describe-and-materialize.
    Only six types are public; the rest is internal and reached by the test seam.
    The model work is the largest piece: a glTF reader onto the engine's
    GameModel family, and a pure-managed z-buffered software rasterizer that
    pre-renders a model into a sprite sheet, so no GPU and no display is needed
    and the tests run headless.

NOTES
=====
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
    EXTRAS-README.txt and the RELEASE-NOTES-*.md files ship in none of them.

================================================================================
END OF MAINTAINER-README
================================================================================
