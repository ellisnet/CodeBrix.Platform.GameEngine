using Campfire.Brix.Game.Forest;
using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using CodeBrix.GraphicsCore.Graphics3D;
using System;
using System.Collections.Generic;
using System.IO;

namespace Campfire.Brix.Rendering;

/// <summary>The models of the game, loaded once and shared by everything that is drawn with them.</summary>
internal sealed class SceneModels : IDisposable
{
    private readonly GraphicsContext _graphics;
    private readonly string _folder;
    private readonly ModelTextureCache _textures = new();
    private readonly Dictionary<string, Model> _models = [];

    /// <summary>Creates the collection; a model is loaded when it is asked for.</summary>
    /// <param name="graphics">The context.</param>
    /// <param name="folder">The folder of the assets.</param>
    public SceneModels(GraphicsContext graphics, string folder)
    {
        _graphics = graphics;
        _folder = folder;
        Torch = SceneBuilder.CreateTorch(graphics);
        Lantern = SceneBuilder.CreateLantern(graphics);
    }

    /// <summary>Gets the fox.</summary>
    public Model Fox => Load("cube-pets", "animal-fox");

    /// <summary>Gets a torch.</summary>
    public Model Torch { get; }

    /// <summary>Gets the lantern of the fox.</summary>
    public Model Lantern { get; }

    /// <summary>Gets a piece of wood.</summary>
    public Model Wood => Prop("tree-log-small");

    /// <summary>Gets a friend.</summary>
    /// <param name="kind">Which one.</param>
    /// <returns>The model.</returns>
    public Model Friend(AnimalKind kind) => Load("cube-pets", "animal-" + GameTexts.Name(kind));

    /// <summary>Gets a thing of the survival kit.</summary>
    /// <param name="name">The name of its file.</param>
    /// <returns>The model.</returns>
    public Model Prop(string name) => Load("survival-kit", name);

    /// <summary>Gets what an obstacle looks like.</summary>
    /// <param name="kind">The obstacle.</param>
    /// <returns>The model.</returns>
    public Model Obstacle(ObstacleKind kind) => kind switch
    {
        ObstacleKind.Tree => Prop("tree"),
        ObstacleKind.TallTree => Prop("tree-tall"),
        ObstacleKind.AutumnTree => Prop("tree-autumn"),
        ObstacleKind.Rock => Prop("rock-c"),
        ObstacleKind.RockHeap => Prop("rock-b"),
        ObstacleKind.Campfire => Prop("campfire-pit"),
        ObstacleKind.Tent => Prop("tent-canvas"),
        _ => Torch,
    };

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (Model model in _models.Values)
            model.Dispose();
        Torch.Dispose();
        Lantern.Dispose();
        _textures.Dispose();
    }

    private Model Load(string kit, string name)
    {
        if (!_models.TryGetValue(name, out Model model))
        {
            model = _graphics.LoadModel(Path.Combine(_folder, kit, name + ".glb"), new ModelLoadOptions { TextureCache = _textures });
            _models[name] = model;
        }

        return model;
    }
}
