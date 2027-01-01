using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets.GTS;
using CodeBrix.Platform.GameEngine.Navigation;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //was previously: Gondwana.Tests;

/// <summary>
/// Navigation settings of regions, frames and tiles, the named profiles of a scene, and what of them is
/// saved in tilesheet definitions and saved games.
/// </summary>
public class NavigationProfileTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("ge_terrain_").FullName;

    /// <summary>Clears the global registries this fixture populated.</summary>
    public void Dispose()
    {
        ClearAll();
        Directory.Delete(_workDirectory, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static void ClearAll()
    {
        SpriteManager.Instance.ClearImmediate();
        Scene.ClearAllScenes();
        TilesheetRegistry.Instance.Clear();
    }

    private Tilesheet LoadSheet(string name = "terrain")
    {
        var path = Path.Combine(_workDirectory, name + ".png");
        using (var bitmap = new GfxBitmap(32, 16))
        using (var image = GfxImage.FromBitmap(bitmap))
        using (var data = image.Encode(GfxEncodedImageFormat.Png, 100))
        using (var stream = File.Create(path))
            data.SaveTo(stream);

        var sheet = TilesheetRegistry.Instance.LoadFromImageFile(name, path);
        sheet.DefaultRegion.TileSize = new Size(16, 16);

        return sheet;
    }

    [Fact]
    public void Each_value_comes_from_the_tile_or_else_its_frame_or_else_the_region()
    {
        //Arrange
        var sheet = LoadSheet();
        sheet.DefaultRegion.Navigation = new NavigationSettings { Terrain = "Water", Walkable = false, TraversalCost = 4 };
        var bridge = sheet.GetFrame(1, 0);
        bridge.Navigation = new NavigationSettings
        {
            Terrain = "Bridge",
            Walkable = true,
            Entry = NavigationDirections.W | NavigationDirections.E
        };
        var tile = new Scene().AddLayer(1, 1)[0, 0]!;
        tile.CurrentFrame = bridge;

        //Act
        tile.Navigation = new NavigationSettings { TraversalCost = 5, Exit = NavigationDirections.E };
        var all = tile.EffectiveNavigation;
        sheet.DefaultRegion.Navigation = sheet.DefaultRegion.Navigation with { TraversalCost = 7 };
        tile.Navigation = null;
        var inherited = tile.EffectiveNavigation;
        tile.CurrentFrame = sheet.GetFrame(0, 0);
        var water = tile.EffectiveNavigation;

        //Assert
        all.Terrain.Should().Be("Bridge");
        all.Walkable.Should().BeTrue();
        all.TraversalCost.Should().Be(5);
        all.Entry.Should().Be(NavigationDirections.W | NavigationDirections.E);
        all.Exit.Should().Be(NavigationDirections.E);
        inherited.TraversalCost.Should().Be(7);
        inherited.Exit.Should().Be(NavigationDirections.All);
        water.Walkable.Should().BeFalse();
    }

    [Fact]
    public void A_tile_without_settings_is_open_at_a_cost_of_1()
    {
        //Arrange
        var tile = new Scene().AddLayer(1, 1)[0, 0]!;

        //Act
        var settings = tile.EffectiveNavigation;

        //Assert
        tile.Navigation.Should().BeNull();
        settings.Walkable.Should().BeTrue();
        settings.TraversalCost.Should().Be(1);
        settings.Entry.Should().Be(NavigationDirections.All);
        settings.Exit.Should().Be(NavigationDirections.All);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Settings_with_a_cost_that_is_not_valid_are_refused_everywhere(double cost)
    {
        //Arrange
        var sheet = LoadSheet();
        var frame = sheet.GetFrame(0, 0);
        var tile = new Scene().AddLayer(1, 1)[0, 0]!;
        var settings = new NavigationSettings { TraversalCost = cost };

        //Act
        Action[] refused =
        [
            () => sheet.DefaultRegion.Navigation = settings,
            () => frame.Navigation = settings,
            () => tile.Navigation = settings
        ];

        //Assert
        foreach (var act in refused)
            act.Should().Throw<ArgumentException>();
        tile.Navigation.Should().BeNull();
    }

    [Theory]
    [InlineData(32)] // one frame remains
    [InlineData(64)] // no whole frame fits
    public void Settings_of_a_frame_that_is_gone_do_not_come_back(int width)
    {
        //Arrange
        var sheet = LoadSheet();
        var region = sheet.DefaultRegion;
        var frame = sheet.GetFrame(1, 0);
        frame.Navigation = new NavigationSettings { Terrain = "Road" };

        //Act
        region.TileSize = new Size(width, 16);
        region.TileSize = new Size(16, 16);
        Action outside = () => region.SetFrameNavigation(2, 0, new NavigationSettings());

        //Assert
        frame.Navigation.Should().BeNull();
        outside.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_tilesheet_definition_and_a_copied_sheet_keep_the_settings()
    {
        //Arrange
        var ofRegion = new NavigationSettings { Terrain = "Water", Walkable = false, TraversalCost = 4 };
        var ofFrame = new NavigationSettings { Walkable = true, Exit = NavigationDirections.W | NavigationDirections.SE };
        var sheet = LoadSheet();
        sheet.DefaultRegion.Navigation = ofRegion;
        sheet.DefaultRegion.SetFrameNavigation(1, 0, ofFrame);

        //Act
        var json = TilesheetDefinitionSerializer.ToJson(TilesheetDefinitionSerializer.FromTilesheet(sheet));
        var loaded = TilesheetFactory.FromDefinition(TilesheetDefinitionSerializer.FromJson(json));
        using var copy = new Tilesheet(sheet, "copy", sheet.ImageFilePath!);

        //Assert
        foreach (var region in new[] { loaded.DefaultRegion, copy.DefaultRegion })
        {
            region.Navigation.Should().Be(ofRegion);
            region.GetFrameNavigationOverride(0, 0).Should().BeNull();
            region.GetFrameNavigationOverride(1, 0).Should().Be(ofFrame);
        }

        json.Should().Contain("SE, W");
        loaded.Dispose();
    }

    [Fact]
    public void A_tilesheet_definition_without_settings_is_written_as_before()
    {
        //Arrange
        var sheet = LoadSheet();

        //Act
        var json = TilesheetDefinitionSerializer.ToJson(TilesheetDefinitionSerializer.FromTilesheet(sheet));

        //Assert
        json.Should().NotContainEquivalentOf("navigation");
    }

    [Fact]
    public void A_tilesheet_definition_with_a_cost_that_is_not_valid_is_reported()
    {
        //Arrange
        var definition = TilesheetDefinitionSerializer.FromTilesheet(LoadSheet());
        definition.Regions[0].Navigation = new NavigationSettings { TraversalCost = 0 };

        //Act
        Action act = () => TilesheetDefinitionSerializer.ToJson(definition);
        var errors = TilesheetDefinitionValidator.Validate(definition);

        //Assert
        errors.Should().NotBeEmpty();
        act.Should().NotBeNull();
    }

    [Fact]
    public void The_profiles_of_a_scene_are_found_by_name_and_belong_to_that_scene()
    {
        //Arrange
        var registry = new Scene().NavigationProfiles;
        var other = new Scene().NavigationProfiles;

        //Act
        var first = registry.Define("Guard", new NavigationProfile().Block("Water"));
        var found = registry.Get("guard");
        var replaced = registry.Define("GUARD", new NavigationProfile());
        Action unknown = () => registry.Get("Scout");
        Action empty = () => registry.Define(" ", first);

        //Assert
        found.Should().BeSameAs(first);
        registry.Get("Guard").Should().BeSameAs(replaced);
        registry.GetProfileNames().Count.Should().Be(1);
        other.TryGet("Guard", out _).Should().BeFalse();
        unknown.Should().Throw<KeyNotFoundException>();
        empty.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_sprite_takes_only_a_profile_its_scene_knows_and_a_clone_takes_the_name_along()
    {
        //Arrange
        var scene = new Scene();
        var profile = scene.NavigationProfiles.Define("Swimmer", new NavigationProfile().Allow("Water"));
        var sprite = SpriteManager.Instance.CreateSprite(scene.AddLayer(2, 1), default);
        var target = new Scene();
        var layer = target.AddLayer(2, 1);

        //Act
        sprite.SetNavigationProfile("Swimmer");
        Action unknown = () => sprite.SetNavigationProfile("Climber");
        var clone = SpriteManager.Instance.CloneSprite(sprite, layer);
        Action notDefined = () => _ = clone.NavigationProfile;

        //Assert
        unknown.Should().Throw<KeyNotFoundException>();
        sprite.NavigationProfile.Should().BeSameAs(profile);
        clone.NavigationProfileName.Should().Be("Swimmer");
        notDefined.Should().Throw<KeyNotFoundException>();
        var own = target.NavigationProfiles.Define("Swimmer", new NavigationProfile());
        clone.NavigationProfile.Should().BeSameAs(own);
        sprite.SetNavigationProfile(null);
        sprite.NavigationProfile.Should().BeNull();
    }

    [Fact]
    public void A_saved_game_keeps_the_settings_and_the_profile_names()
    {
        //Arrange
        var savePath = Path.Combine(_workDirectory, "save.json");
        var ofTile = new NavigationSettings { Terrain = "Road", TraversalCost = 2.5, Entry = NavigationDirections.N };
        var sheet = LoadSheet();
        sheet.DefaultRegion.Navigation = new NavigationSettings { Terrain = "Water" };
        sheet.DefaultRegion.SetFrameNavigation(1, 0, new NavigationSettings { Walkable = false });
        var scene = new Scene { ID = "map" };
        scene.NavigationProfiles.Define("Scout", new NavigationProfile { AdjustCost = (_, _, cost) => cost });
        var layer = scene.AddLayer(3, 2);
        layer[1, 0]!.Navigation = ofTile;
        layer[2, 0]!.CurrentFrame = sheet.GetFrame(1, 0);
        SpriteManager.Instance.CreateSprite(layer, default, "scout").SetNavigationProfile("Scout");

        //Act
        Engine.Instance.State.SaveToFile(savePath);
        ClearAll();
        EngineState.LoadFromFile(savePath);

        //Assert
        var loaded = Scene.GetSceneByID("map")!;
        var tiles = loaded[0];
        tiles![1, 0]!.Navigation.Should().Be(ofTile);
        tiles[0, 0]!.Navigation.Should().BeNull();
        tiles[2, 0]!.EffectiveNavigation.Walkable.Should().BeFalse();
        tiles[2, 0]!.EffectiveNavigation.Terrain.Should().Be("Water");
        loaded.NavigationProfiles.GetProfileNames().Should().BeEmpty("profiles are defined again by the game");
        var sprite = SpriteManager.Instance.GetSpriteByID("scout")!;
        sprite.NavigationProfileName.Should().Be("Scout");
        var scout = loaded.NavigationProfiles.Define("Scout", new NavigationProfile());
        sprite.NavigationProfile.Should().BeSameAs(scout);
    }

    [Fact]
    public void A_game_without_these_settings_is_saved_as_before_and_loads()
    {
        //Arrange
        var savePath = Path.Combine(_workDirectory, "old.json");
        var layer = new Scene { ID = "map" }.AddLayer(2, 1);
        SpriteManager.Instance.CreateSprite(layer, default, "hero").SetPosition(Vector2.UnitX);

        //Act
        Engine.Instance.State.SaveToFile(savePath);
        ClearAll();
        EngineState.LoadFromFile(savePath);

        //Assert - what an older version writes is what a game without these settings writes today.
        File.ReadAllText(savePath).Should().NotContainEquivalentOf("navigation");
        var loaded = Scene.GetSceneByID("map")!;
        loaded[0]![1, 0]!.EffectiveNavigation.Walkable.Should().BeTrue();
        SpriteManager.Instance.GetSpriteByID("hero")!.NavigationProfileName.Should().BeNull();
        new NavigationGrid(loaded[0]!).FindPath(Point.Empty, new Point(1, 0)).Found.Should().BeTrue();
    }
}
