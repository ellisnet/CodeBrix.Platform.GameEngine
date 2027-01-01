using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Loads a glTF model whose pictures and data may be in files beside it, with every file taken from
/// <see cref="GameFiles"/>. The library of the models reads such files only from a folder on a disk, and a game that is
/// installed as one package has none.
/// </summary>
internal static class ModelFileReader
{
    private const uint BinaryMagic = 0x46546C67;
    private const uint JsonChunk = 0x4E4F534A;

    // One white pixel. It stands in for a picture of a file of its own while the model is read.
    private const string WhitePixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVR42mP4DwQACfsD/Wj6HMwAAAAASUVORK5CYII=";

    private static readonly (string[] Path, ModelTextureKind Kind, TextureColorSpace ColorSpace)[] Slots =
    [
        (["pbrMetallicRoughness", "baseColorTexture"], ModelTextureKind.BaseColor, TextureColorSpace.Srgb),
        (["pbrMetallicRoughness", "metallicRoughnessTexture"], ModelTextureKind.MetallicRoughness, TextureColorSpace.Linear),
        (["normalTexture"], ModelTextureKind.Normal, TextureColorSpace.Linear),
        (["occlusionTexture"], ModelTextureKind.Occlusion, TextureColorSpace.Linear),
        (["emissiveTexture"], ModelTextureKind.Emissive, TextureColorSpace.Srgb),
    ];

    /// <summary>Loads a model.</summary>
    /// <param name="graphics">The context.</param>
    /// <param name="stream">The file.</param>
    /// <param name="name">The name of the file; what it refers to is looked for beside it.</param>
    /// <param name="textures">The pictures that several models share.</param>
    /// <returns>The model.</returns>
    public static Model Load(GraphicsContext graphics, Stream stream, string name, ModelTextures textures)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        byte[] file = copy.ToArray();
        (JsonNode? root, ReadOnlyMemory<byte> rest) = Read(file, name);
        var pictures = new Dictionary<int, string>();
        bool isChanged = root is not null && (TakeBuffers(root, name) | TakePictures(root, name, pictures));

        using var complete = new MemoryStream(isChanged ? Write(root!, rest) : file);
        Model model = graphics.LoadModel(complete, null, new ModelLoadOptions { Label = name });
        try
        {
            if (pictures.Count > 0)
                PutPictures(graphics, model, root!, pictures, textures);
        }
        catch
        {
            model.Dispose();
            throw;
        }

        return model;
    }

    /// <summary>Turns a name in a file into the name of a file of the game.</summary>
    /// <param name="file">The file of the game that has the name in it.</param>
    /// <param name="reference">The name: a relative URI.</param>
    /// <returns>The name, without any "..".</returns>
    internal static string Resolve(string file, string reference)
    {
        var parts = new List<string>(file.Split('/'));
        parts.RemoveAt(parts.Count - 1);
        foreach (string part in Uri.UnescapeDataString(reference).Replace('\\', '/').Split('/'))
        {
            if (part == ".." && parts.Count > 0)
                parts.RemoveAt(parts.Count - 1);
            else if (part is not ("" or "."))
                parts.Add(part);
        }

        return string.Join('/', parts);
    }

    // The JSON of the file and, for a .glb, the chunks after it. A file that is neither is left to the library, which
    // says best what is wrong with it.
    private static (JsonNode? Root, ReadOnlyMemory<byte> Chunks) Read(byte[] file, string name)
    {
        ReadOnlyMemory<byte> json = file;
        ReadOnlyMemory<byte> rest = default;
        if (file.Length >= 20 && BinaryPrimitives.ReadUInt32LittleEndian(file) == BinaryMagic)
        {
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(12));
            if (BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(16)) != JsonChunk || length > file.Length - 20)
                return default;
            json = file.AsMemory(20, (int)length);
            rest = file.AsMemory(20 + (int)length);
        }

        try
        {
            return (JsonNode.Parse(json.Span.TrimStart("\uFEFF"u8)) as JsonObject, rest);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The model \"{name}\" could not be read: {exception.Message}", exception);
        }
    }

    private static byte[] Write(JsonNode root, ReadOnlyMemory<byte> rest)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(root);
        if (rest.IsEmpty)
            return json;

        int padded = (json.Length + 3) & ~3;
        byte[] file = new byte[20 + padded + rest.Length];
        file.AsSpan(20 + json.Length, padded - json.Length).Fill((byte)' ');
        BinaryPrimitives.WriteUInt32LittleEndian(file, BinaryMagic);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(8), (uint)file.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12), (uint)padded);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(16), JsonChunk);
        json.CopyTo(file, 20);
        rest.CopyTo(file.AsMemory(20 + padded));
        return file;
    }

    private static bool TakeBuffers(JsonNode root, string name)
    {
        bool isChanged = false;
        foreach (JsonNode? buffer in Items(root, "buffers"))
        {
            if (ExternalFile(buffer, name) is not string file)
                continue;

            using Stream stream = GameFiles.OpenRead(file);
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            buffer!["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bytes.GetBuffer(), 0, (int)bytes.Length);
            isChanged = true;
        }

        return isChanged;
    }

    private static bool TakePictures(JsonNode root, string name, Dictionary<int, string> pictures)
    {
        int index = 0;
        foreach (JsonNode? image in Items(root, "images"))
        {
            if (ExternalFile(image, name) is string file)
            {
                pictures[index] = file;
                image!["uri"] = WhitePixel;
                (image as JsonObject)!.Remove("mimeType");
            }

            index++;
        }

        return pictures.Count > 0;
    }

    private static void PutPictures(GraphicsContext graphics, Model model, JsonNode root, Dictionary<int, string> pictures, ModelTextures textures)
    {
        JsonArray? all = root["textures"] as JsonArray;
        int material = 0;
        foreach (JsonNode? description in Items(root, "materials"))
        {
            foreach ((string[] path, ModelTextureKind kind, TextureColorSpace colorSpace) in Slots)
            {
                JsonNode? slot = description;
                foreach (string part in path)
                    slot = slot?[part];
                if (slot?["index"]?.GetValue<int>() is int texture
                    && texture >= 0 && texture < all?.Count
                    && all[texture]?["source"]?.GetValue<int>() is int image
                    && pictures.TryGetValue(image, out string? file))
                {
                    model.SetMaterialTexture(material, kind, textures.Get(graphics, file, colorSpace));
                }
            }

            material++;
        }
    }

    private static string? ExternalFile(JsonNode? item, string name)
    {
        string? uri = item?["uri"]?.GetValue<string>();
        return string.IsNullOrEmpty(uri) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? null : Resolve(name, uri);
    }

    private static JsonArray Items(JsonNode root, string name) => root[name] as JsonArray ?? [];
}
