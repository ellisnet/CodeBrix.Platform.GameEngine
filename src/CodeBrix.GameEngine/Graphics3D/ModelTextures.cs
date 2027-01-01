using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>The pictures beside the models of a scene, such as the one palette of a whole kit: each is on the device once.</summary>
internal sealed class ModelTextures : IDisposable
{
    private readonly Dictionary<(string Name, TextureColorSpace ColorSpace), GpuTexture> _textures = [];

    /// <summary>Gets the number of pictures.</summary>
    public int Count => _textures.Count;

    /// <summary>Gets a picture, and loads it the first time.</summary>
    /// <param name="graphics">The context.</param>
    /// <param name="name">The name of the file of the game.</param>
    /// <param name="colorSpace">How its values are meant.</param>
    /// <returns>The texture; it belongs to this object.</returns>
    public GpuTexture Get(GraphicsContext graphics, string name, TextureColorSpace colorSpace)
    {
        if (!_textures.TryGetValue((name, colorSpace), out GpuTexture? texture))
        {
            using Stream stream = GameFiles.OpenRead(name);
            texture = graphics.CreateTextureFromStream(stream, new TextureLoadOptions { ColorSpace = colorSpace, Label = name });
            _textures[(name, colorSpace)] = texture;
        }

        return texture;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (GpuTexture texture in _textures.Values)
            texture.Dispose();
        _textures.Clear();
    }
}
