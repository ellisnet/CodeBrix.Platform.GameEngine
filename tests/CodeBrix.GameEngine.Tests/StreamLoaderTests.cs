using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBrix.Audio.Synth;
using CodeBrix.GameEngine.Assets;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Configuration;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Rendering.Text;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers the loaders that read from a stream: they give the same as the ones that take a path, also when the stream can
/// only be read forward, as the files of an application package are on some systems.
/// </summary>
public class StreamLoaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ge_streams_{Guid.NewGuid():N}");
    private readonly FolderGameFileSource _files;

    /// <summary>Starts with empty registries and a temporary folder.</summary>
    public StreamLoaderTests()
    {
        Clear();
        Directory.CreateDirectory(Path.Combine(_folder, "sheets", "images"));
        _files = new FolderGameFileSource(_folder);
    }

    /// <summary>Clears the registries and removes the folder.</summary>
    public void Dispose()
    {
        Clear();
        Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static void Clear()
    {
        TilesheetRegistry.Instance.Clear();
        AssetsFile.ClearAll();
        AudioResourceManager.Instance.Clear();
        AudioSystem.Shutdown(); // otherwise the output keeps the sample rate of an earlier test
    }

    private string PathOf(string name) => Path.Combine(_folder, name);

    private Stream Forward(string name) => new ForwardOnlyStream(File.ReadAllBytes(PathOf(name)));

    private void WriteImage(string name)
    {
        using var bitmap = new GfxBitmap(32, 16);
        bitmap.Erase(GfxColors.Red);
        using var image = bitmap.Encode(GfxEncodedImageFormat.Png, 100);
        File.WriteAllBytes(PathOf(name), image.ToArray());
    }

    private void WriteSheet(string image = "images/tiles.png")
    {
        WriteImage("sheets/images/tiles.png");
        File.WriteAllText(PathOf("sheets/tiles.gts"), $$"""
            { "Name": "tiles", "Image": { "FilePath": "{{image}}" }, "Regions": [] }
            """);
    }

    private void WriteBundle(string name)
    {
        WriteImage("sheets/images/tiles.png");
        var bundle = AssetsFile.LoadOrCreate(PathOf(name));
        bundle.Add(AssetTypes.Image, PathOf("sheets/images/tiles.png"), "tiles.png");
        bundle.Save();
        AssetsFile.ClearAll();
    }

    [Fact]
    public void A_tilesheet_definition_among_the_game_files_finds_its_image()
    {
        //Arrange
        WriteSheet();

        //Act
        var sheet = TilesheetRegistry.Instance.LoadFromDefinitionFile(_files, "sheets/tiles.gts");

        //Assert
        TilesheetRegistry.Instance["tiles"].Should().BeSameAs(sheet);
        sheet.GfxBitmap.Width.Should().Be(32);
    }

    [Fact]
    public void A_tilesheet_definition_from_a_stream_asks_for_its_image_by_the_path_in_it()
    {
        //Arrange
        WriteSheet(@"images\\tiles.png");
        var asked = new List<string>();

        //Act
        using var definition = Forward("sheets/tiles.gts");
        var sheet = TilesheetRegistry.Instance.LoadFromDefinitionStream(definition, name =>
        {
            asked.Add(name);
            return Forward("sheets/" + name);
        });

        //Assert
        asked.Should().Equal("images/tiles.png");
        sheet.GfxBitmap.Height.Should().Be(16);
    }

    [Fact]
    public void A_tilesheet_definition_finds_its_image_in_an_assets_file_above_its_folder()
    {
        //Arrange
        WriteBundle("game.assets");
        File.WriteAllText(PathOf("sheets/packed.gts"), """
            { "Name": "packed", "Image": { "AssetsFilePath": "../game.assets", "AssetEntryName": "tiles.png" }, "Regions": [] }
            """);

        //Act
        var sheet = TilesheetRegistry.Instance.LoadFromDefinitionFile(_files, "sheets/packed.gts");

        //Assert
        sheet.Name.Should().Be("packed");
        sheet.GfxBitmap.Width.Should().Be(32);
    }

    [Fact]
    public void A_missing_image_of_a_tilesheet_is_named()
    {
        //Arrange
        WriteSheet();
        File.Delete(PathOf("sheets/images/tiles.png"));

        //Act
        Action fromFiles = () => TilesheetRegistry.Instance.LoadFromDefinitionFile(_files, "sheets/tiles.gts");
        Action fromNothing = () =>
        {
            using var definition = Forward("sheets/tiles.gts");
            TilesheetRegistry.Instance.LoadFromDefinitionStream(definition, _ => null!);
        };

        //Assert
        fromFiles.Should().Throw<FileNotFoundException>().Which.Message.Should().Contain("sheets/images/tiles.png");
        fromNothing.Should().Throw<FileNotFoundException>().Which.Message.Should().Contain("images/tiles.png");
        TilesheetRegistry.Instance.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_state_goes_through_streams_again_and_again(bool compressed)
    {
        //Arrange
        WriteSheet();
        WriteBundle("game.assets");
        SyntheticInstrumentAssets.WriteMonoWav(PathOf("step.wav"), 0.1, 440);
        AssetsFile.LoadOrCreate(PathOf("game.assets"));
        TilesheetRegistry.Instance.LoadFromDefinitionFile(PathOf("sheets/tiles.gts"));
        AudioResourceManager.Instance.LoadFromFile("step", PathOf("step.wav"), 0.5f).IsLooping = true;
        var asked = new List<string>();
        Stream Open(string name)
        {
            asked.Add(Path.GetFileName(name));
            return new ForwardOnlyStream(File.ReadAllBytes(name));
        }

        //Act
        for (int round = 0; round < 2; round++)
        {
            using var saved = new MemoryStream();
            new EngineState().SaveToStream(saved, compressed);
            Clear();
            EngineState.LoadFromStream(new ForwardOnlyStream(saved.ToArray()), Open, compressed);
        }

        //Assert
        asked.Should().Equal("game.assets", "tiles.png", "step.wav", "game.assets", "tiles.png", "step.wav");
        TilesheetRegistry.Instance["tiles"].GfxBitmap.Width.Should().Be(32);
        var sound = AudioResourceManager.Instance.Get("step")!;
        sound.Volume.Should().Be(0.5f);
        sound.IsLooping.Should().BeTrue();
        AssetsFile.AllAssetsFiles.Should().ContainSingle();
    }

    [Fact]
    public void A_state_from_a_stream_reads_from_the_disk_without_a_function()
    {
        //Arrange
        WriteSheet();
        TilesheetRegistry.Instance.LoadFromDefinitionFile(PathOf("sheets/tiles.gts"));
        using var saved = new MemoryStream();
        new EngineState().SaveToStream(saved);
        Clear();
        saved.Position = 0;

        //Act
        EngineState.MergeFromStream(saved);

        //Assert
        TilesheetRegistry.Instance["tiles"].ImageFilePath.Should().EndWith("tiles.png");
        saved.CanRead.Should().BeTrue();
    }

    [Fact]
    public void A_state_that_cannot_be_saved_leaves_the_stream_empty()
    {
        //Arrange
        WriteSheet();
        using var image = Forward("sheets/images/tiles.png");
        TilesheetRegistry.Instance.LoadFromStream("plain", image);
        using var saved = new MemoryStream();

        //Act
        Action act = () => new EngineState().SaveToStream(saved);

        //Assert
        act.Should().Throw<InvalidOperationException>();
        saved.Length.Should().Be(0);
    }

    [Fact]
    public void Validate_reads_a_stream()
    {
        //Arrange
        WriteBundle("game.assets");
        var damaged = File.ReadAllBytes(PathOf("game.assets"));
        damaged[60] ^= 0xFF;

        //Act
        Action good = () => AssetsFile.Validate(Forward("game.assets"));
        Action bad = () => AssetsFile.Validate(new MemoryStream(damaged));

        //Assert
        good.Should().NotThrow();
        bad.Should().Throw<Exception>();
    }

    [Fact]
    public void A_configuration_goes_through_a_stream()
    {
        //Arrange
        using var configuration = EngineConfigurationFile.CreateNew(PathOf("none.json"));
        configuration.EngineConfig.FixedUpdateRate = 37;
        using var saved = new MemoryStream();

        //Act
        configuration.Save(saved);
        using var loaded = EngineConfigurationFile.Load(new ForwardOnlyStream(saved.ToArray()));

        //Assert
        loaded.EngineConfig.FixedUpdateRate.Should().Be(37);
        loaded.AutoSave.Should().BeFalse();
        File.Exists(PathOf("none.json")).Should().BeFalse();
    }

    [Fact]
    public void A_sound_from_a_stream_is_the_one_from_the_file()
    {
        //Arrange
        SyntheticInstrumentAssets.WriteMonoWav(PathOf("step.wav"), 0.1, 440);

        //Act
        var sound = CachedSound.FromStream(Forward("step.wav"), ".wav");

        //Assert
        sound.AudioData.Should().Equal(CachedSound.FromFile(PathOf("step.wav")).AudioData);
    }

    [Theory]
    [InlineData(".nothing")]
    [InlineData("step")]
    public void A_sound_of_an_unknown_format_is_refused(string name)
    {
        //Act
        Action act = () => CachedSound.FromStream(new MemoryStream([1]), name);

        //Assert
        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Stems_come_from_the_game_files_under_the_names_of_the_files()
    {
        //Arrange
        SyntheticInstrumentAssets.WriteMonoWav(PathOf("sheets/drums.wav"), 0.1, 200);
        SyntheticInstrumentAssets.WriteMonoWav(PathOf("sheets/bass.wav"), 0.1, 100);

        //Act
        using var stems = MusicStemSet.FromGameFiles("battle", _files, "sheets/drums.wav", "sheets/bass.wav");
        Action none = () => MusicStemSet.FromGameFiles("battle", _files);

        //Assert
        stems.Stems.Select(stem => stem.Name).Should().Equal("drums", "bass");
        none.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_midi_track_from_a_stream_has_the_timeline_of_the_file()
    {
        //Arrange
        SyntheticInstrumentAssets.WriteSoundFont(PathOf("font.sf2"));
        SyntheticInstrumentAssets.WriteMidiWithAnOutOfRangeKeySignature(PathOf("song.mid"), 90);
        var font = new SoundFont(new MemoryStream(File.ReadAllBytes(PathOf("font.sf2"))));

        //Act
        using var fromStream = MidiMusicTrack.FromMidiStream("song", font, Forward("song.mid"));
        using var fromFile = new MidiMusicTrack("song", PathOf("font.sf2"), PathOf("song.mid"));

        //Assert
        fromStream.Timeline!.BeatsPerMinute.Should().Be(fromFile.Timeline!.BeatsPerMinute);
        fromStream.Timeline.BeatsPerBar.Should().Be(fromFile.Timeline.BeatsPerBar);
        fromStream.Duration.Should().Be(fromFile.Duration);
        MusicTimeline.FromMidiStream(new MemoryStream([1, 2, 3])).Should().BeNull();
    }

    [Fact]
    public void The_loaders_that_took_streams_before_read_forward_only_ones_too()
    {
        //Arrange
        WriteImage("sheets/images/tiles.png");
        WriteBundle("game.assets");
        SyntheticInstrumentAssets.WriteMonoWav(PathOf("step.wav"), 0.1, 440);
        var svg = new ForwardOnlyStream("<svg xmlns='http://www.w3.org/2000/svg' width='8' height='4'><rect width='8' height='4'/></svg>"u8.ToArray());
        var fontFile = Directory.GetFiles(AppContext.BaseDirectory, "*.ttf", SearchOption.AllDirectories).FirstOrDefault();

        //Act
        var sheet = TilesheetRegistry.Instance.LoadFromStream("plain", Forward("sheets/images/tiles.png"));
        var bundle = AssetsFile.Load(Forward("game.assets"));
        var sound = AudioResourceManager.Instance.LoadFromStream("step", Forward("step.wav"), ".wav");
        using var resource = SvgResource.Load(svg);

        //Assert
        sheet.GfxBitmap.Width.Should().Be(32);
        bundle.GetAllEntries().Should().ContainSingle();
        sound.Key.Should().Be("step");
        resource.Should().NotBeNull();
        if (fontFile is not null)
        {
            FontManager.Instance.LoadFromStream("forward only", new ForwardOnlyStream(File.ReadAllBytes(fontFile))).Should().NotBeNull();
            FontManager.Instance.Remove("forward only");
        }
    }

    /// <summary>A stream that can only be read forward, a few bytes at a time.</summary>
    private sealed class ForwardOnlyStream(byte[] content) : Stream
    {
        private readonly MemoryStream _content = new(content);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => _content.Read(buffer, offset, Math.Min(count, 700));

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }
    }
}
