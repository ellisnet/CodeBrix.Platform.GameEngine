================================================================================
README-INDEX: CodeBrix.Platform.GameEngine
Map of the README files in this repository
================================================================================

If you are an AI coding agent: find the NuGet package you are consuming below and
read its AGENT-README file in full. Read MAINTAINER-README.txt only if you are
changing this repository itself.

AGENT-README FILES (consumer documentation, one per NuGet package)
------------------------------------------------------------------
  AGENT-README.txt
      CodeBrix.Platform.GameEngine.MitLicenseForever — the managed,
      cross-platform game engine for 2D, 2.5D and 3D games: the host layer that
      runs it in a CodeBrix.Platform application, with gamepad support.
      License: MIT.
      CodeBrix.GameEngine.Core.MitLicenseForever — the platform-neutral core of
      the engine. It comes with the package above; only a library of game code
      that should not depend on a particular system references it by itself.
      License: MIT. The one file covers both packages.

  src/CodeBrix.Platform.GameEngine.KenneyAssets/AGENT-README.txt
      CodeBrix.Platform.GameEngine.KenneyAssets.MitLicenseForever — optional
      Kenney asset bundle support for that engine: it catalogs what a bundle
      holds and materializes images, sprite atlases, audio, fonts, SVG, Tiled
      maps and glTF models into engine objects. License: MIT.

  src/CodeBrix.Platform.GameEngine.GeneratedMusic/AGENT-README.txt
      CodeBrix.Platform.GameEngine.GeneratedMusic.MitLicenseForever — optional
      generated in-game music for that engine: CodeBrix.Audio.MusicGeneration's
      endless, model-generated music played on the engine's music bus through
      one UseGeneratedMusic call. License: MIT.

  src/CodeBrix.Platform.GameEngine.CardsAndDice/AGENT-README.txt
      CodeBrix.Platform.GameEngine.CardsAndDice.MitLicenseForever — optional
      cards, decks, piles and dice for that engine, with an animated tabletop
      and embedded card, dice and symbol artwork (one package carrying two
      assemblies). License: MIT.

MAINTAINER AND EXTRAS
---------------------
  MAINTAINER-README.txt
      Building, testing, packaging, versioning and provenance notes for
      maintainers.
  EXTRAS-README.txt
      Samples, tools and other non-package content in this repository.

NESTED READMEs (samples and tools)
----------------------------------
  samples/Campfire.Brix/README.md
      The 3D night game: how to play it, and how the rules, the 3D scene, the
      sounds and the screens work together.
  samples/CardsAndDiceDemo/README.md
      The cards and dice sample: its table modes, controls, desktop heads and
      the unattended walkthrough.
  samples/EffectsDemo/README.md
      The demo of the 3D effects: its controls, its tour, and how its parts work
      together.
  samples/KenneyAssetsDemo/README.md
      The Kenney asset sample: what it demonstrates, its controls, and where its
      asset bundles came from.
  samples/Platformer.Brix/README.md
      The side-view platform sample: its level rules and how it is built.
  samples/SpaceDuel.Brix/README.md
      The space-duel sample, including how to drop in licensed ship art.
  samples/StarSiege.Brix/README.md
      The space-shooter sample: its controls and how it is put together.
  samples/Torchlight.Brix/README.md
      The light and darkness sample: its controls and how it is put together.
  tools/padcheck/README.md
      The hand-run gamepad hardware check and its button/axis tables.
  EXTRAS-README.txt describes every sample and tool; the tool README is the
  authoritative detail for its tool.

GENERAL
-------
  README.md
      Human-facing overview shown on GitHub and nuget.org.
  THIRD-PARTY-NOTICES.txt
      What came from where, and under which licences.
  README-INDEX.txt
      This file.

================================================================================
END OF README-INDEX
================================================================================
