using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// A thing in a <see cref="GameScene3D"/>: a model that stands somewhere. It is made without a graphics device and keeps its
/// settings when the device is lost; the scene gives it a new model then. Once its scene is on the screen, it is changed on
/// the thread that draws.
/// </summary>
public class SceneObject
{
    private ModelSource? _model;
    private ModelInstance? _instance;
    private Vector3 _position;
    private float _heading;
    private float _height;
    private float _size;
    private float _scale = 1f;
    private Matrix4x4? _transform;
    private bool _isMoved = true;

    /// <summary>Creates a thing without a model; it is not drawn until it gets one.</summary>
    public SceneObject()
    {
    }

    /// <summary>Creates a thing.</summary>
    /// <param name="model">Where its model comes from; a text is the name of a file of the game.</param>
    public SceneObject(ModelSource model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
    }

    /// <summary>Gets or sets where the model comes from; <see langword="null"/> for none.</summary>
    public ModelSource? Model
    {
        get => _model;
        set
        {
            if (Equals(_model, value))
                return;
            _model = value;
            Forget();
        }
    }

    /// <summary>Gets or sets the point its foot stands on.</summary>
    public Vector3 Position
    {
        get => _position;
        set => Move(ref _position, value);
    }

    /// <summary>Gets or sets where it stands on the ground; the height above the ground stays as it is.</summary>
    public Vector2 Place
    {
        get => Headings.Under(_position);
        set => Position = Headings.At(value, _position.Y);
    }

    /// <summary>Gets or sets where it looks, in radians: 0 along +Z, a quarter turn along +X. See <see cref="Headings"/>.</summary>
    public float Heading
    {
        get => _heading;
        set => Move(ref _heading, value);
    }

    /// <summary>Gets or sets how high it is, whatever size the model has in its file; 0 for the size in the file.</summary>
    public float Height
    {
        get => _height;
        set => Move(ref _height, value);
    }

    /// <summary>
    /// Gets or sets how long its longest side is, whatever size the model has in its file; 0 for the size in the file. It
    /// counts only without a <see cref="Height"/>.
    /// </summary>
    public float Size
    {
        get => _size;
        set => Move(ref _size, value);
    }

    /// <summary>Gets or sets how many times larger it is than <see cref="Height"/> and <see cref="Size"/> say; 1 by default.</summary>
    public float Scale
    {
        get => _scale;
        set => Move(ref _scale, value);
    }

    /// <summary>
    /// Gets or sets the whole placement of the model as a matrix, for a thing that hangs, lies or flies;
    /// <see langword="null"/> to stand it on <see cref="Position"/>.
    /// </summary>
    public Matrix4x4? Transform
    {
        get => _transform;
        set
        {
            _transform = value;
            _isMoved = true;
        }
    }

    /// <summary>Gets or sets whether it is drawn.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Gets or sets the colour its own colours are multiplied with.</summary>
    public Vector3 Tint { get; set; } = Vector3.One;

    /// <summary>Gets or sets how solid it is, from 0 to 1. Below 1 it casts no shadow.</summary>
    public float Alpha { get; set; } = 1f;

    /// <summary>Gets or sets how strongly the parts of the model glow that glow by themselves; 1 by default.</summary>
    public float GlowStrength { get; set; } = 1f;

    /// <summary>Gets or sets whether it casts shadows.</summary>
    public bool CastsShadows { get; set; } = true;

    /// <summary>Gets or sets whether the shadows of others fall on it.</summary>
    public bool ReceivesShadows { get; set; } = true;

    /// <summary>
    /// Gets or sets whether it is drawn after everything else that is solid. For the ground and for walls that are hidden
    /// for the most part: what is hidden costs little when it is drawn last.
    /// </summary>
    public bool IsBackground { get; set; }

    /// <summary>
    /// Gets or sets whether it is drawn even when its box is outside the view. Needed only for a model that a game bends
    /// beyond its own animations.
    /// </summary>
    public bool NeverCull { get; set; }

    /// <summary>Gets or sets what happens when it is in the way of the camera; nothing by default.</summary>
    public CameraClearance Clearance
    {
        get;
        set
        {
            field = value;
            ClearanceAlpha = 1f;
        }
    }

    /// <summary>
    /// Gets the instance that is drawn, for what this class does not offer, such as hiding a part of the model. It is
    /// <see langword="null"/> while the scene has no graphics device, and another one after the device was lost.
    /// </summary>
    public ModelInstance? Instance => _instance;

    /// <summary>Gets or sets what the camera leaves of it, from 0 to 1.</summary>
    internal float ClearanceAlpha { get; set; } = 1f;

    /// <summary>Gets where it is, also when it is placed with a matrix.</summary>
    internal Vector3 Middle => _transform?.Translation ?? _position;

    /// <summary>Lets time go by. The scene calls it once for each picture, before the thing is drawn.</summary>
    /// <param name="seconds">The time since the last picture; 0 while the game stands still.</param>
    internal virtual void Advance(float seconds)
    {
    }

    /// <summary>Called when the thing has a new instance.</summary>
    /// <param name="instance">The instance.</param>
    private protected virtual void OnInstance(ModelInstance instance)
    {
    }

    /// <summary>Lets go of the model; the next picture takes it from the store again.</summary>
    internal virtual void Forget()
    {
        _instance = null;
        _isMoved = true;
    }

    /// <summary>Takes the model from the store if it is not there yet.</summary>
    /// <param name="models">The store.</param>
    internal virtual void Load(ModelStore models)
    {
        if (_model is null || _instance is { Model.IsDisposed: false })
            return;

        Forget();
        _instance = models.Find(_model)?.CreateInstance();
        if (_instance is not null)
            OnInstance(_instance);
    }

    /// <summary>Puts what is to be drawn into the queue.</summary>
    /// <param name="queue">The queue.</param>
    /// <param name="models">The store.</param>
    /// <param name="alpha">How solid the one who carries it is.</param>
    internal virtual void Collect(SceneQueue queue, ModelStore models, float alpha = 1f)
    {
        alpha *= Alpha * ClearanceAlpha;
        if (!IsVisible || !(alpha > 0f))
            return;

        Load(models);
        if (_instance is null)
            return;

        if (_isMoved)
        {
            _instance.World = _transform ?? ModelPlacement.Standing(_instance.Model, _position, ScaleOf(_instance.Model), _heading);
            _isMoved = false;
        }

        _instance.Tint = Tint;
        _instance.Alpha = alpha;
        _instance.EmissiveStrength = GlowStrength;
        _instance.CastsShadows = CastsShadows;
        _instance.ReceivesShadows = ReceivesShadows;
        _instance.NeverCull = NeverCull;
        queue.Add(_instance, Middle, IsBackground);
    }

    private float ScaleOf(Model model)
    {
        if (_height > 0f)
            return ModelPlacement.ScaleForHeight(model, _height) * _scale;
        return _size > 0f ? ModelPlacement.ScaleForSize(model, _size) * _scale : _scale;
    }

    private void Move<T>(ref T field, T value)
        where T : struct, IEquatable<T>
    {
        if (field.Equals(value))
            return;
        field = value;
        _isMoved = true;
    }
}
