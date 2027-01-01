using System;
using System.IO;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Says where a model comes from. It holds nothing of the graphics device, so it can be made at any time and on any thread,
/// and the model can be made again from it when the device was lost. A text is the name of a file of the game:
/// <c>new SceneObject("Assets/kit/tree.glb")</c>.
/// </summary>
/// <remarks>
/// Two sources with the same file name are equal, and a scene loads the model once. Every other source is equal only to
/// itself: keep it and use it again.
/// </remarks>
public sealed class ModelSource : IEquatable<ModelSource>
{
    private readonly string? _file;
    private readonly Func<GraphicsContext, ModelTextures, Model?> _create;

    private ModelSource(string name, string? file, Func<GraphicsContext, ModelTextures, Model?> create)
    {
        Name = name;
        _file = file;
        _create = create;
    }

    /// <summary>Gets the name of the file, or the name the source was given.</summary>
    public string Name { get; }

    /// <summary>
    /// Takes a model from a file of the game, a .glb or a .gltf. Pictures and data that are not inside it are taken through
    /// <see cref="GameFiles"/> too, from the place it names beside itself; models that name the same picture share it.
    /// </summary>
    /// <param name="name">The name of the file, with forward slashes, such as "Assets/kit/tree.glb".</param>
    /// <returns>The source.</returns>
    public static ModelSource FromFile(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new ModelSource(name, name, (graphics, textures) =>
        {
            using Stream stream = GameFiles.OpenRead(name);
            return ModelFileReader.Load(graphics, stream, name, textures);
        });
    }

    /// <summary>Takes a model that is complete in one stream.</summary>
    /// <param name="name">A name for messages.</param>
    /// <param name="open">Opens the stream; it is called again when the device was lost. The stream is disposed after reading.</param>
    /// <returns>The source.</returns>
    public static ModelSource FromStream(string name, Func<Stream> open)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(open);
        return new ModelSource(name, null, (graphics, _) =>
        {
            using Stream stream = open();
            return graphics.LoadModel(stream, null, new ModelLoadOptions { Label = name });
        });
    }

    /// <summary>Takes a model that the game makes itself.</summary>
    /// <param name="name">A name for messages.</param>
    /// <param name="create">Makes the model; it is called again when the device was lost. The scene disposes the model.</param>
    /// <returns>The source.</returns>
    public static ModelSource Create(string name, Func<GraphicsContext, Model> create)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(create);
        return new ModelSource(name, null, (graphics, _) => create(graphics));
    }

    /// <summary>
    /// Takes a model that is there already. The game keeps it and disposes it; after the device was lost it is gone, and
    /// what was drawn with it is not drawn until it gets another source.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The source.</returns>
    public static ModelSource FromModel(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new ModelSource(model.Name ?? "model", null, (_, _) => model.IsDisposed ? null : model) { IsBorrowed = true };
    }

    /// <summary>Takes a model from a file of the game.</summary>
    /// <param name="file">The name of the file.</param>
    public static implicit operator ModelSource(string file) => FromFile(file);

    /// <summary>Gets whether the model belongs to the game and not to the store.</summary>
    internal bool IsBorrowed { get; private init; }

    /// <summary>Makes the model.</summary>
    /// <param name="graphics">The context.</param>
    /// <param name="textures">The pictures that several models share.</param>
    /// <returns>The model, or <see langword="null"/> if it is gone for good.</returns>
    internal Model? Load(GraphicsContext graphics, ModelTextures textures) => _create(graphics, textures);

    /// <inheritdoc />
    public bool Equals(ModelSource? other) =>
        ReferenceEquals(this, other) || (other is not null && _file is not null && string.Equals(_file, other._file, StringComparison.Ordinal));

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as ModelSource);

    /// <inheritdoc />
    public override int GetHashCode() => _file is null ? base.GetHashCode() : StringComparer.Ordinal.GetHashCode(_file);

    /// <inheritdoc />
    public override string ToString() => Name;
}
