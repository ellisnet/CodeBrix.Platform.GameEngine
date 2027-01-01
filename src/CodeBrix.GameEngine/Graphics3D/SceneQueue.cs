using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The models of one picture, in the order they are drawn: the near ones first and the background last, because what is
/// hidden behind something needs no shading. It allocates only while it grows.
/// </summary>
internal sealed class SceneQueue
{
    private ModelInstance[] _instances = new ModelInstance[64];
    private float[] _distances = new float[64];
    private Vector3 _eye;

    /// <summary>Gets the number of models.</summary>
    public int Count { get; private set; }

    /// <summary>Gets a model.</summary>
    /// <param name="index">Its place in the order.</param>
    public ModelInstance this[int index] => _instances[index];

    /// <summary>Starts a new picture.</summary>
    /// <param name="eye">Where the camera is.</param>
    public void Begin(Vector3 eye)
    {
        Count = 0;
        _eye = eye;
    }

    /// <summary>Adds a model.</summary>
    /// <param name="instance">The model.</param>
    /// <param name="middle">Where it is.</param>
    /// <param name="isBackground">Whether it comes after all others.</param>
    public void Add(ModelInstance instance, Vector3 middle, bool isBackground)
    {
        if (Count == _instances.Length)
        {
            Array.Resize(ref _instances, Count * 2);
            Array.Resize(ref _distances, Count * 2);
        }

        _instances[Count] = instance;
        _distances[Count++] = isBackground ? float.PositiveInfinity : Vector3.DistanceSquared(middle, _eye);
    }

    /// <summary>Puts the models in their order and hands them to the renderer.</summary>
    /// <param name="renderer">The renderer.</param>
    public void Draw(ModelRenderer renderer)
    {
        Sort();
        for (int index = 0; index < Count; index++)
            renderer.Draw(_instances[index]);
    }

    /// <summary>Puts the models in their order.</summary>
    public void Sort() => Array.Sort(_distances, _instances, 0, Count);

    /// <summary>Lets go of all models.</summary>
    public void Clear()
    {
        Array.Clear(_instances);
        Count = 0;
    }
}
