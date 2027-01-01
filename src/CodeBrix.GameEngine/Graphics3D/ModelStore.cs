using System;
using System.Collections.Generic;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The models of a scene. Each is loaded once, when it is first asked for, and shared by everything that is drawn with it.
/// The store empties itself when the graphics device is lost, and a model that is asked for again is loaded again. It is used
/// on the thread that draws.
/// </summary>
public sealed class ModelStore
{
    private readonly Dictionary<ModelSource, Model> _models = [];
    private readonly ModelTextures _textures = new();
    private readonly Action<Model>? _onRelease;
    private GraphicsContext? _graphics;

    internal ModelStore(Action<Model>? onRelease = null)
    {
        _onRelease = onRelease;
    }

    /// <summary>Gets the number of models that are loaded.</summary>
    public int Count => _models.Count;

    /// <summary>Gets the number of pictures that models share.</summary>
    internal int TextureCount => _textures.Count;

    /// <summary>Gets a model, and loads it the first time.</summary>
    /// <param name="source">Where it comes from; a text is the name of a file of the game.</param>
    /// <returns>The model. It belongs to the store.</returns>
    /// <exception cref="InvalidOperationException">There is no graphics device now, or the model is gone with an earlier one.</exception>
    public Model Get(ModelSource source) =>
        Find(source) ?? throw new InvalidOperationException($"The model \"{source.Name}\" is gone: it was made with a graphics device that is no longer there.");

    /// <summary>Loads models that will be needed, so that the game does not wait for them later.</summary>
    /// <param name="sources">Where they come from.</param>
    public void Preload(params IEnumerable<ModelSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        foreach (ModelSource source in sources)
            Get(source);
    }

    /// <summary>
    /// Releases a model that is no longer needed, such as the ground of an old level. What is still drawn with it loads it
    /// again.
    /// </summary>
    /// <param name="source">Where it came from.</param>
    public void Release(ModelSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_models.Remove(source, out Model? model))
        {
            _onRelease?.Invoke(model);
            if (!source.IsBorrowed)
                model.Dispose();
        }
    }

    internal Model? Find(ModelSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_graphics is null)
            throw new InvalidOperationException("The scene has no graphics device now, so it cannot load a model.");
        if (_models.TryGetValue(source, out Model? model) && !model.IsDisposed)
            return model;

        model = source.Load(_graphics, _textures);
        if (model is null)
            _models.Remove(source);
        else
            _models[source] = model;
        return model;
    }

    internal void Load(GraphicsContext graphics) => _graphics = graphics;

    internal void Unload()
    {
        foreach ((ModelSource source, Model model) in _models)
        {
            if (!source.IsBorrowed)
                model.Dispose();
        }

        _models.Clear();
        _textures.Dispose();
        _graphics = null;
    }
}
