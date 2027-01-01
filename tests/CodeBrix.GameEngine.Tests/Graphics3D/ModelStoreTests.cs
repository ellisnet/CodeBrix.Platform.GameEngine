using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.Imaging;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="ModelStore"/>, <see cref="ModelSource"/> and the reading of models with files beside them.</summary>
public class ModelStoreTests
{
    private const string Name = "Assets/kit/quad.glb";

    // A square that looks along -Z, as in a file of a kit: its picture, and for a .gltf its corners too, are files of their own.
    private static string QuadJson(string picture, string? buffer) =>
        $$$$"""
        {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0,"name":"quad"}],
        "meshes":[{"primitives":[{"attributes":{"POSITION":0,"NORMAL":1,"TEXCOORD_0":2},"indices":3,"material":1}]}],
        "materials":[{"name":"unused"},{"name":"skin","emissiveFactor":[1,1,1],"emissiveTexture":{"index":0},
        "pbrMetallicRoughness":{"baseColorTexture":{"index":0},"metallicFactor":0,"roughnessFactor":1}}],
        "textures":[{"source":0}],"images":[{"uri":"{{{{picture}}}}","mimeType":"image/png"}],
        "buffers":[{{{{{(buffer is null ? "" : $"\"uri\":\"{buffer}\",")}}}}"byteLength":140}],
        "bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":48},{"buffer":0,"byteOffset":48,"byteLength":48},
        {"buffer":0,"byteOffset":96,"byteLength":32},{"buffer":0,"byteOffset":128,"byteLength":12}],
        "accessors":[{"bufferView":0,"componentType":5126,"count":4,"type":"VEC3","min":[-1,0,0],"max":[1,2,0]},
        {"bufferView":1,"componentType":5126,"count":4,"type":"VEC3"},{"bufferView":2,"componentType":5126,"count":4,"type":"VEC2"},
        {"bufferView":3,"componentType":5123,"count":6,"type":"SCALAR"}]}
        """;

    private static byte[] QuadData()
    {
        float[] numbers =
        [
            -1, 0, 0, -1, 2, 0, 1, 2, 0, 1, 0, 0,
            0, 0, -1, 0, 0, -1, 0, 0, -1, 0, 0, -1,
            0, 1, 0, 0, 1, 0, 1, 1,
        ];
        ushort[] corners = [0, 1, 2, 0, 2, 3];
        return [.. MemoryMarshal.AsBytes<float>(numbers), .. MemoryMarshal.AsBytes<ushort>(corners)];
    }

    private static byte[] Glb(string picture = "Textures/my%20colours.png")
    {
        byte[] json = Encoding.UTF8.GetBytes(QuadJson(picture, null));
        json = [.. json, .. Enumerable.Repeat((byte)' ', (4 - (json.Length % 4)) % 4)];
        byte[] data = QuadData();
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write(0x46546C67u);
        writer.Write(2u);
        writer.Write((uint)(28 + json.Length + data.Length));
        writer.Write((uint)json.Length);
        writer.Write(0x4E4F534Au);
        writer.Write(json);
        writer.Write((uint)data.Length);
        writer.Write(0x004E4942u);
        writer.Write(data);
        writer.Flush();
        return file.ToArray();
    }

    private static byte[] Png(byte red, byte green, byte blue)
    {
        using var image = new Image<Rgba32>(4, 4, new Rgba32(red, green, blue));
        using var file = new MemoryStream();
        image.SaveAsPng(file);
        return file.ToArray();
    }

    private static TestScene SceneWith(ModelSource model)
    {
        var scene = new TestScene { ToneMapping = ToneMapOperator.Clamp };
        scene.Objects.Add(new SceneObject(model) { Height = 2f, Position = new Vector3(0f, -0.5f, 0f) });
        return scene;
    }

    [Fact]
    public void a_model_gets_its_picture_from_the_file_of_the_game_beside_it()
    {
        //Arrange
        using var files = new TestFiles();
        files.Add(Name, Glb()).Add("Assets/kit/Textures/my colours.png", Png(0, 255, 0));
        using var gpu = new TestGraphics();
        TestScene scene = SceneWith(Name);
        scene.Load(gpu.Context);

        //Act
        Picture picture = gpu.Draw(scene);

        //Assert
        picture.Middle.G.Should().BeGreaterThan(200);
        picture.Middle.R.Should().BeLessThan(20);
        scene.Models.Get(Name).Warnings.Should().BeEmpty();
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_gltf_gets_its_corners_from_the_file_of_the_game_beside_it_too()
    {
        //Arrange
        using var files = new TestFiles();
        files.Add("kit/quad.gltf", QuadJson("../shared/red.png", "quad.bin")).Add("kit/quad.bin", QuadData()).Add("shared/red.png", Png(255, 0, 0));
        using var gpu = new TestGraphics();
        TestScene scene = SceneWith("kit/quad.gltf");
        scene.Load(gpu.Context);

        //Act
        Picture picture = gpu.Draw(scene);

        //Assert
        picture.Middle.R.Should().BeGreaterThan(200);
        picture.Middle.G.Should().BeLessThan(20);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void models_of_one_kit_share_their_picture_and_a_model_is_loaded_once()
    {
        //Arrange
        using var files = new TestFiles();
        files.Add("kit/a.glb", Glb("p.png")).Add("kit/b.glb", Glb("./p.png")).Add("kit/p.png", Png(1, 2, 3));
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Load(gpu.Context);

        //Act
        Model first = scene.Models.Get("kit/a.glb");
        Model again = scene.Models.Get(ModelSource.FromFile("kit/a.glb"));
        scene.Models.Preload("kit/a.glb", "kit/b.glb");
        Model second = scene.Models.Get("kit/b.glb");

        //Assert
        again.Should().BeSameAs(first);
        second.Materials[1].EmissiveTexture.Texture.Should().BeSameAs(first.Materials[1].EmissiveTexture.Texture);
        scene.Models.Count.Should().Be(2);
        scene.Models.TextureCount.Should().Be(1);
        files.Opened["kit/p.png"].Should().Be(1);
        files.Opened["kit/a.glb"].Should().Be(1);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_file_that_is_missing_is_named()
    {
        //Arrange
        using var files = new TestFiles();
        files.Add(Name, Glb());
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Load(gpu.Context);

        //Act
        Action noModel = () => scene.Models.Get("no.glb");
        Action noPicture = () => scene.Models.Get(Name);

        //Assert
        noModel.Should().Throw<FileNotFoundException>().Which.FileName.Should().Be("no.glb");
        noPicture.Should().Throw<FileNotFoundException>().Which.FileName.Should().Be("Assets/kit/Textures/my colours.png");
        scene.Models.Count.Should().Be(0);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_file_that_is_no_model_is_an_error_and_not_a_crash()
    {
        //Arrange
        using var files = new TestFiles();
        files.Add("text.glb", "hello").Add("list.gltf", "[1]").Add("empty.glb", "").Add("cut.glb", Glb()[..200]);
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Load(gpu.Context);

        //Act //Assert
        foreach (string name in new[] { "text.glb", "list.gltf", "empty.glb", "cut.glb" })
        {
            Action load = () => scene.Models.Get(name);
            load.Should().Throw<InvalidDataException>();
        }

        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_store_without_a_device_says_so()
    {
        //Act
        Action get = () => new TestScene().Models.Get(Name);

        //Assert
        get.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void a_released_model_is_gone_and_what_is_drawn_with_it_loads_it_again()
    {
        //Arrange
        using var gpu = new TestGraphics();
        ModelSource box = TestGraphics.Box(Vector3.One);
        TestScene scene = SceneWith(box);
        scene.Load(gpu.Context);
        Picture before = gpu.Draw(scene);
        Model first = scene.Models.Get(box);

        //Act
        scene.Models.Release(box);
        Picture after = gpu.Draw(scene);

        //Assert
        first.IsDisposed.Should().BeTrue();
        scene.Models.Get(box).Should().NotBeSameAs(first);
        after.Pixels.Should().Equal(before.Pixels);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_model_the_game_keeps_is_drawn_and_never_disposed()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var geometry = new ModelGeometry();
        geometry.AddPost(0f, 1f, 0.7f, 0.7f, 4, Vector3.Zero);
        using Model own = geometry.ToModel(gpu.Context, "own", Vector3.One);
        TestScene scene = SceneWith(ModelSource.FromModel(own));
        scene.Load(gpu.Context);

        //Act
        Picture picture = gpu.Draw(scene);
        scene.Unload(gpu.Context);
        bool isKept = !own.IsDisposed;
        own.Dispose();
        scene.Load(gpu.Context);
        Picture without = gpu.Draw(scene);

        //Assert
        picture.Middle.R.Should().BeGreaterThan(200);
        isKept.Should().BeTrue();
        without.Middle.R.Should().Be(0);
        scene.Unload(gpu.Context);
    }

    [Theory]
    [InlineData("a/b/c.glb", "d.png", "a/b/d.png")]
    [InlineData("a/b/c.glb", "../d%20e.png", "a/d e.png")]
    [InlineData("c.glb", "./x/../d.png", "d.png")]
    [InlineData("c.glb", "x\\\\d.png", "x/d.png")]
    public void a_name_in_a_file_starts_from_the_place_of_the_file(string file, string reference, string expected)
    {
        //Act
        string name = ModelFileReader.Resolve(file, reference);

        //Assert
        name.Should().Be(expected);
    }

    [Fact]
    public void sources_are_equal_for_the_same_file_only()
    {
        //Arrange
        ModelSource file = "a.glb";
        ModelSource box = TestGraphics.Box(Vector3.One, "a.glb");

        //Act //Assert
        file.Equals(ModelSource.FromFile("a.glb")).Should().BeTrue();
        file.GetHashCode().Should().Be(ModelSource.FromFile("a.glb").GetHashCode());
        file.Equals(ModelSource.FromFile("b.glb")).Should().BeFalse();
        file.Equals(box).Should().BeFalse();
        box.Equals(box).Should().BeTrue();
        box.Equals(TestGraphics.Box(Vector3.One, "a.glb")).Should().BeFalse();
    }
}
