using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Somebody in a <see cref="GameScene3D"/>: a model with animations that stands on the ground, walks, runs and carries
/// things. For most games it is enough to set where it is and how fast it goes - with <see cref="MoveTo"/> or
/// <see cref="MoveBetween"/> - and <see cref="Moves"/> chooses the animation.
/// </summary>
/// <remarks>A clip that the model does not have is no error: the character goes on with what it does.</remarks>
public sealed class Character3D : SceneObject
{
    private readonly List<CarriedThing> _carried = [];
    private string? _askedClip;
    private int _askedIndex = -1;
    private int _playing = -1;
    private AnimationState? _once;
    private string? _onceClip;
    private float _oncePace = 1f;

    /// <summary>Creates somebody without a model.</summary>
    public Character3D()
    {
    }

    /// <summary>Creates somebody.</summary>
    /// <param name="model">Where the model comes from; a text is the name of a file of the game.</param>
    public Character3D(ModelSource model)
        : base(model)
    {
    }

    /// <summary>
    /// Gets or sets how the animation follows from the speed; <see langword="null"/> to play only <see cref="Clip"/>. By
    /// default the clips are called "idle", "walk" and "run".
    /// </summary>
    public CharacterMoves? Moves { get; set; } = new();

    /// <summary>Gets or sets how fast it goes, in metres per second. It only chooses the animation; the game moves the character.</summary>
    public float Speed { get; set; }

    /// <summary>Gets or sets whether it runs when it moves; <see langword="null"/>, the default, to take that from the speed.</summary>
    public bool? IsRunning { get; set; }

    /// <summary>Gets or sets the clip that is played instead of what <see cref="Moves"/> chooses; <see langword="null"/> for none.</summary>
    public string? Clip { get; set; }

    /// <summary>Gets or sets how fast <see cref="Clip"/> is played; 1 for its own pace.</summary>
    public float ClipPace { get; set; } = 1f;

    /// <summary>Gets or sets how long one clip takes to become the next, in seconds.</summary>
    public float FadeSeconds { get; set; } = 0.18f;

    /// <summary>Gets the clip that is played now; <see langword="null"/> while there is none.</summary>
    public string? PlayingClip => Instance is { } instance && _playing >= 0 ? instance.Model.AnimationNames[_playing] : null;

    /// <summary>Gets whether a clip of <see cref="PlayOnce"/> is not finished yet.</summary>
    public bool IsPlayingOnce => _onceClip is not null;

    /// <summary>Gets the things it carries.</summary>
    public IReadOnlyList<CarriedThing> Carried => _carried;

    /// <summary>Puts it somewhere.</summary>
    /// <param name="pose">Where it is, where it looks and how fast it goes.</param>
    public void MoveTo(in GroundPose pose)
    {
        Position = Headings.At(pose.Position, pose.Height);
        Heading = pose.Heading;
        Speed = pose.Speed;
    }

    /// <summary>Puts it between two steps of the game, so that it moves smoothly whatever the rate of the display.</summary>
    /// <param name="from">The pose of the step before.</param>
    /// <param name="to">The pose of the last step.</param>
    /// <param name="amount">How far, from 0 to 1; see <see cref="StepPair{T}.AmountNow"/>.</param>
    /// <param name="farthest">The longest way that is walked between two steps; over a longer one it jumps.</param>
    public void MoveBetween(in GroundPose from, in GroundPose to, float amount, float farthest = float.PositiveInfinity) =>
        MoveTo(GroundPose.Between(from, to, amount, farthest));

    /// <summary>Plays a clip one time and then goes on as before, for a jump or a greeting.</summary>
    /// <param name="clip">The clip. One that the model does not have is not played.</param>
    /// <param name="pace">How fast it is played; 1 for its own pace.</param>
    public void PlayOnce(string clip, float pace = 1f)
    {
        ArgumentException.ThrowIfNullOrEmpty(clip);
        _onceClip = clip;
        _oncePace = pace;
        _once = null;
    }

    /// <summary>Gets a point that goes with the character, such as the one where its hand is.</summary>
    /// <param name="offset">The way from its foot: X to its right, Y up, Z ahead, in metres.</param>
    /// <returns>The point of the scene.</returns>
    public Vector3 PointAt(Vector3 offset)
    {
        Vector2 place = (Headings.Right(Heading) * offset.X) + (Headings.Direction(Heading) * offset.Z);
        return Position + Headings.At(place, offset.Y);
    }

    /// <summary>
    /// Lets it carry a thing. The thing goes with the character, is drawn with it and disappears with it; do not add it to the
    /// scene as well.
    /// </summary>
    /// <param name="thing">The thing. Its own size, colour and visibility count.</param>
    /// <param name="offset">The way from the foot of the character to that of the thing: X to its right, Y up, Z ahead.</param>
    /// <param name="heading">How the thing is turned against the character.</param>
    /// <returns>The thing with its place, which may be changed later.</returns>
    public CarriedThing Carry(SceneObject thing, Vector3 offset, float heading = 0f)
    {
        ArgumentNullException.ThrowIfNull(thing);
        if (ReferenceEquals(thing, this))
            throw new ArgumentException("Nobody carries itself.", nameof(thing));
        PutDown(thing);
        var carried = new CarriedThing(thing, offset, heading);
        _carried.Add(carried);
        return carried;
    }

    /// <summary>Takes a thing away from it.</summary>
    /// <param name="thing">The thing.</param>
    /// <returns><see langword="true"/> if it carried the thing.</returns>
    public bool PutDown(SceneObject thing) => _carried.RemoveAll(carried => ReferenceEquals(carried.Thing, thing)) > 0;

    internal override void Advance(float seconds)
    {
        if (Instance is not null)
            Animate(Instance, seconds);
        foreach (CarriedThing carried in _carried)
        {
            carried.Thing.Position = PointAt(carried.Offset);
            carried.Thing.Heading = Heading + carried.Heading;
            carried.Thing.Advance(seconds);
        }
    }

    internal override void Load(ModelStore models)
    {
        base.Load(models);
        foreach (CarriedThing carried in _carried)
            carried.Thing.Load(models);
    }

    internal override void Forget()
    {
        base.Forget();
        _askedClip = null;
        _askedIndex = -1;
        _playing = -1;
        _once = null;
        foreach (CarriedThing carried in _carried)
            carried.Thing.Forget();
    }

    internal override void Collect(SceneQueue queue, ModelStore models, float alpha = 1f)
    {
        base.Collect(queue, models, alpha);
        if (!IsVisible)
            return;
        foreach (CarriedThing carried in _carried)
            carried.Thing.Collect(queue, models, alpha * Alpha * ClearanceAlpha);
    }

    // The first picture already shows the right pose, not that of the file.
    private protected override void OnInstance(ModelInstance instance) => Animate(instance, 0f);

    private void Animate(ModelInstance instance, float seconds)
    {
        AnimationPlayer player = instance.Animation;
        if (_onceClip is not null)
        {
            PlayTheOne(instance.Model, player);
        }
        else
        {
            int index = Choose(instance.Model, out float pace);
            if (index >= 0)
                Play(player, index, AnimationLoopMode.Loop).Speed = pace;
        }

        player.Update(seconds);
        if (_once is { IsFinished: true } or { IsActive: false })
        {
            _once = null;
            _onceClip = null;
        }
    }

    private void PlayTheOne(Model model, AnimationPlayer player)
    {
        if (_once is null)
        {
            int index = model.FindAnimation(_onceClip!);
            if (index < 0)
            {
                _onceClip = null;
                return;
            }

            // The same clip again starts at its beginning.
            player.FindState(index)?.Stop();
            _playing = -1;
            _once = Play(player, index, AnimationLoopMode.Once);
        }

        _once.Speed = _oncePace;
    }

    private int Choose(Model model, out float pace)
    {
        pace = ClipPace;
        int index = Clip is null ? -1 : Find(model, Clip);
        if (index >= 0 || Moves is null)
            return index;

        int move = Moves.MoveAt(Speed, IsRunning);
        for (; move >= 0; move--)
        {
            index = model.FindAnimation(Moves.ClipOf(move));
            if (index >= 0)
                break;
        }

        pace = Moves.PaceOf(move, Speed);
        return index;
    }

    private int Find(Model model, string clip)
    {
        if (!ReferenceEquals(clip, _askedClip))
        {
            _askedClip = clip;
            _askedIndex = model.FindAnimation(clip);
        }

        return _askedIndex;
    }

    private AnimationState Play(AnimationPlayer player, int index, AnimationLoopMode loop)
    {
        AnimationState? state = player.FindState(index);
        if (index == _playing && state is not null)
        {
            // A clip that was played once may be the next one as well.
            state.LoopMode = loop;
            return state;
        }

        _playing = index;
        if (player.StateCount == 0 || !(FadeSeconds > 0f))
            return player.Play(index, loop);
        if (state is null)
            return player.CrossFade(index, FadeSeconds, loop);

        // It is still on its way out: it comes back from where it is.
        for (int other = 0; other < player.StateCount; other++)
        {
            AnimationState another = player.GetState(other);
            if (!ReferenceEquals(another, state))
                another.FadeTo(0f, FadeSeconds, true);
        }

        state.LoopMode = loop;
        state.FadeTo(1f, FadeSeconds);
        return state;
    }
}
