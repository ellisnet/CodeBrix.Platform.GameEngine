using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.KenneyAssets.Sources;
using CodeBrix.Graphics3D.Gltf2.Schema2;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.KenneyAssets.Tests;

/// <summary>
/// Covers the call that gives a model of a Kenney pack as one binary glTF file with everything in it.
/// </summary>
public sealed class ModelAsGlbTests : IDisposable
{
    private const string CharacterKey = "kenney:blocky-characters/Models/GLB format/character-a";
    private const string CharacterPath = "Models/GLB format/character-a.glb";
    private const string TexturePath = "Models/GLB format/Textures/texture-a.png";

    private readonly TestModelSources _sources = new();
    private readonly List<string> _folders = [];

    /// <summary>Closes the fixture sources and removes the folders the tests made.</summary>
    public void Dispose()
    {
        _sources.Dispose();
        foreach (string folder in _folders)
            TestFixtures.DeleteScratchFolder(folder);
    }

    [Fact]
    public void OpenModelAsGlb_puts_the_texture_and_all_animations_into_the_stream()
    {
        //Arrange
        using var provider = ProviderFor(TestFixtures.BundlePath(TestFixtures.BlockyCharactersFileName));
        byte[] texture = _sources.ReadFromBundle(TestFixtures.BlockyCharactersFileName, TexturePath);

        //Act
        using Stream glb = provider.OpenModelAsGlb(Describe(provider, CharacterKey));
        bool startsAtZero = glb.CanSeek && glb.Position == 0;
        byte[] bytes = BytesOf(glb);
        ModelRoot root = ModelRoot.ParseGLB(bytes);

        //Assert
        startsAtZero.Should().BeTrue();
        OtherFilesNamedIn(bytes).Should().BeEmpty();
        root.LogicalAnimations.Count.Should().Be(27);
        root.LogicalImages.Count.Should().Be(1);
        root.LogicalImages[0].Content.Content.ToArray().Should().Equal(texture);
        root.LogicalMeshes.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void OpenModelAsGlb_keeps_the_geometry_of_the_model()
    {
        //Arrange
        using var provider = ProviderFor(TestFixtures.BundlePath(TestFixtures.BrickKitFileName));
        var descriptor = Describe(provider, "kenney:brick-kit/Models/GLB format/bevel-hq-brick-1x1");
        int expectedTriangles = provider.MaterializeModel(descriptor).TriangleCount;

        //Act
        using Stream glb = provider.OpenModelAsGlb(descriptor);
        byte[] bytes = BytesOf(glb);
        ModelRoot root = ModelRoot.ParseGLB(bytes);

        //Assert
        OtherFilesNamedIn(bytes).Should().BeEmpty();
        root.LogicalMeshes.SelectMany(mesh => mesh.Primitives).Sum(part => part.GetTriangleIndices().Count())
            .Should().Be(expectedTriangles);
    }

    [Fact]
    public void OpenModelAsGlb_packs_a_gltf_model_with_its_separate_files()
    {
        //Arrange
        string folder = TestFixtures.CreateScratchFolder("gltf-parts");
        _folders.Add(folder);
        ModelRoot.ParseGLB(ReadSelfContainedCharacter()).SaveGLTF(Path.Combine(folder, "hero.gltf"));
        var parts = Directory.GetFiles(folder).ToDictionary(file => "Models/" + Path.GetFileName(file), File.ReadAllBytes);
        parts["License.txt"] = Encoding.UTF8.GetBytes(TestFixtures.LicenseText("Separate Files", "1.0"));
        using var provider = ProviderFor(_sources.BuildBundle("separatefiles", parts));

        //Act
        using Stream glb = provider.OpenModelAsGlb(Describe(provider, "kenney:separate-files/Models/hero"));
        byte[] bytes = BytesOf(glb);

        //Assert
        parts.Keys.Should().Contain(name => name.EndsWith(".bin", StringComparison.Ordinal));
        OtherFilesNamedIn(bytes).Should().BeEmpty();
        ModelRoot.ParseGLB(bytes).LogicalAnimations.Count.Should().Be(27);
    }

    [Fact]
    public void OpenModelAsGlb_names_the_model_and_the_texture_when_the_texture_is_missing()
    {
        //Arrange
        string bundle = _sources.BuildBundle("missingtexture", new Dictionary<string, byte[]>
        {
            ["License.txt"] = Encoding.UTF8.GetBytes(TestFixtures.LicenseText("Missing Texture", "1.0")),
            [CharacterPath] = _sources.ReadFromBundle(TestFixtures.BlockyCharactersFileName, CharacterPath),
        });
        using var provider = ProviderFor(bundle);
        var descriptor = Describe(provider, "kenney:missing-texture/Models/GLB format/character-a");

        //Act
        Action act = () => provider.OpenModelAsGlb(descriptor);

        //Assert
        FileNotFoundException failure = act.Should().Throw<FileNotFoundException>().Which;
        failure.Message.Should().Contain("Textures/texture-a.png");
        failure.Message.Should().Contain(CharacterPath);
    }

    [Fact]
    public void OpenModelAsGlb_refuses_a_damaged_model()
    {
        //Arrange
        string bundle = _sources.BuildBundle("damaged", new Dictionary<string, byte[]>
        {
            ["License.txt"] = Encoding.UTF8.GetBytes(TestFixtures.LicenseText("Damaged", "1.0")),
            ["Models/hero.glb"] = [1, 2, 3, 4, 5],
        });
        using var provider = ProviderFor(bundle);

        //Act
        Action act = () => provider.OpenModelAsGlb(Describe(provider, "kenney:damaged/Models/hero"));

        //Assert
        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void OpenModelAsGlb_refuses_a_model_that_is_not_glTF()
    {
        //Arrange
        using var provider = ProviderFor(TestFixtures.BundlePath(TestFixtures.BlockyCharactersFileName));
        var fbx = Describe(provider, "kenney:blocky-characters/Models/FBX format/character-a.fbx");

        //Act
        Action act = () => provider.OpenModelAsGlb(fbx);

        //Assert
        act.Should().Throw<UnsupportedGameAssetException>();
    }

    [Fact]
    public void OpenModelAsGlb_throws_when_the_provider_is_disposed()
    {
        //Arrange
        var provider = ProviderFor(TestFixtures.BundlePath(TestFixtures.BlockyCharactersFileName));
        var descriptor = Describe(provider, CharacterKey);
        provider.Dispose();

        //Act
        Action act = () => provider.OpenModelAsGlb(descriptor);

        //Assert
        act.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void The_registry_opens_a_model_by_its_key()
    {
        //Arrange
        using var provider = ProviderFor(TestFixtures.BundlePath(TestFixtures.BlockyCharactersFileName));
        var registry = Engine.Instance.Managers.AssetProviders;
        registry.Register(provider);

        try
        {
            //Act
            using Stream glb = registry.OpenModelAsGlb(CharacterKey);
            Action picture = () => registry.OpenModelAsGlb(TexturePathKey);

            //Assert
            ModelRoot.ParseGLB(BytesOf(glb)).LogicalAnimations.Count.Should().Be(27);
            picture.Should().Throw<UnsupportedGameAssetException>();
        }
        finally
        {
            registry.Unregister(provider.ProviderId, dispose: false);
        }
    }

    private const string TexturePathKey = "kenney:blocky-characters/Models/GLB format/Textures/texture-a";

    private byte[] ReadSelfContainedCharacter()
    {
        using var provider = ProviderFor(TestFixtures.BundlePath(TestFixtures.BlockyCharactersFileName));
        using Stream glb = provider.OpenModelAsGlb(Describe(provider, CharacterKey));
        return BytesOf(glb);
    }

    private static KenneyGameAssetProvider ProviderFor(string bundle) =>
        new(new KenneyAssetsOptions { Sources = [bundle], IgnoreUnreadableSources = false });

    private static GameAssetDescriptor Describe(KenneyGameAssetProvider provider, string key) =>
        provider.TryDescribe(key, out var descriptor)
            ? descriptor
            : throw new InvalidOperationException($"The fixture holds no asset keyed '{key}'.");

    private static byte[] BytesOf(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    // The files the JSON part of a .glb refers to.
    private static IReadOnlyList<string> OtherFilesNamedIn(byte[] glb)
    {
        int length = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        using var json = JsonDocument.Parse(glb.AsMemory(20, length));
        var files = new List<string>();
        foreach (string list in new[] { "buffers", "images" })
        {
            if (!json.RootElement.TryGetProperty(list, out var items))
                continue;

            files.AddRange(items.EnumerateArray()
                .Where(item => item.TryGetProperty("uri", out _))
                .Select(item => item.GetProperty("uri").GetString()!)
                .Where(uri => !uri.StartsWith("data:", StringComparison.Ordinal)));
        }
        return files;
    }
}
