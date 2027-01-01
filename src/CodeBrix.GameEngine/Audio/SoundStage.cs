using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.Audio.Wave;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// Sounds with a place in the world of the game. The stage knows where the player listens (<see cref="Listener"/>) and
/// turns the place of a sound into its volume and its side: far is quieter, left is left.
/// </summary>
/// <remarks>
/// <para>
/// Short sounds (<see cref="TryPlay(string, Vector3, float, int, SoundFalloff?)"/>) are placed when they start and go
/// through the same pool of voices as <see cref="AudioResourceManager.TryPlaySfx"/>. Sounds that follow their place, and
/// endless ones, are started with <see cref="Start(string, Vector3, float, bool, SoundFalloff?)"/>; call
/// <see cref="Update"/> once per step of the game, or <see cref="Attach"/> the stage to the engine.
/// </para>
/// <para>
/// Places are <see cref="Vector3"/>. A flat game passes <see cref="OnGround"/> of its <see cref="Vector2"/>, or uses the
/// methods that take one.
/// </para>
/// <para>The volume sliders, the pause of the engine and the limits on voices work as for every other sound.</para>
/// </remarks>
public sealed class SoundStage : IDisposable
{
    // Less is not heard, and does not need a voice.
    private const float Inaudible = 0.001f;

    // A sound that is heard keeps its voice until another one is clearly louder.
    private const float KeepVoice = 1.15f;

    private readonly object _gate = new();
    private readonly SfxVoicePool? _pool;
    private readonly List<PlacedSound> _sounds = [];
    private readonly List<PlacedVoice> _ending = [];
    private readonly List<PlacedSound> _ranked = [];
    private readonly Comparison<PlacedSound> _byRank;
    private Engine? _engine;
    private float _panWidth = 0.85f;
    private float _panSoftDistance = 1f;
    private double _smoothingSeconds = 0.05;
    private int _maximumVoices = 16;
    private bool _disposed;
    private bool _use3DSound;
    private bool _spatialFailed;
    private StageOutput? _output;

    /// <summary>Creates a stage.</summary>
    /// <param name="pool">The voices of the short sounds; <see langword="null"/> for the shared
    /// <see cref="AudioResourceManager.SfxPool"/>. The caller keeps and disposes its own pool.</param>
    public SoundStage(SfxVoicePool? pool = null)
        : this(pool, static () => new WaveOutEvent())
    {
    }

    /// <summary>Creates a stage that plays through other players, for a test without a sound device.</summary>
    internal SoundStage(SfxVoicePool? pool, Func<IWavePlayer> createPlayer)
    {
        _pool = pool;
        CreatePlayer = createPlayer;
        _byRank = CompareRank;
        Spatial = new SpatialSoundSettings(OnSpatialSettingsChanged);
    }

    /// <summary>
    /// Gets or sets whether the sounds are heard in 3D: in front, behind and above too, as with one's own ears. At first
    /// <see langword="false"/>, which is left and right by volume. Everything else stays as it is: places, volumes, limits.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It can be changed at any time, also in the pause of the engine: started sounds go over smoothly from the same point,
    /// short ones play to their end as they began. 3D sound is meant for headphones, so offer it to the player as a choice.
    /// It costs more time of the processor, most of it for the echo of a <see cref="SpatialSoundSettings.Location"/>.
    /// </para>
    /// <para>
    /// The volume is that of <see cref="Falloff"/> in both cases. Each sound becomes one point, so that one with two sides
    /// loses its width. <see cref="PanSoftDistance"/> is not used; a sound that is very near moves to the front. A stage with
    /// a <see cref="PanWidth"/> of 0 has no directions and stays as it is without 3D.
    /// </para>
    /// </remarks>
    public bool Use3DSound
    {
        get => _use3DSound;
        set
        {
            lock (_gate)
            {
                if (_use3DSound == value)
                    return;

                _use3DSound = value;
                _spatialFailed = false;
                if (_disposed)
                    return;

                // Here, and not with the first sound in the middle of the game.
                if (IsSpatial && SharedAudioOutput.SampleRate > 0)
                    OutputFor(SharedAudioOutput.SampleRate);

                UpdateCore();
            }
        }
    }

    /// <summary>Gets how the 3D sound is made, for a game that wants more than the switch.</summary>
    public SpatialSoundSettings Spatial { get; }

    /// <summary>Gets the ear of the player. Move it with the camera or with the figure.</summary>
    public SoundListener Listener { get; } = new();

    /// <summary>
    /// Gets or sets how sounds become quieter with the distance when they do not say it themselves. At first it is an
    /// even fall from 1 to 50 units; a game that measures in pixels needs its own.
    /// </summary>
    public SoundFalloff Falloff { get; set; } = SoundFalloff.Linear(1f, 50f);

    /// <summary>
    /// Gets or sets how far a sound goes to one side, 0 (never) to 1 (into one ear alone). At first 0.85: even a sound
    /// that is exactly on the right is still heard a little on the left, as in nature. In 3D sound only 0 has a meaning: the
    /// stage then plays in the middle, without 3D.
    /// </summary>
    public float PanWidth
    {
        get => _panWidth;
        set => _panWidth = value is >= 0f and <= 1f
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The pan width must be from 0 to 1.");
    }

    /// <summary>
    /// Gets or sets the distance within which a sound moves to the middle, so that it does not jump from ear to ear when
    /// the listener passes it. At first 1; 0 switches it off. Not used in 3D sound.
    /// </summary>
    public float PanSoftDistance
    {
        get => _panSoftDistance;
        set => _panSoftDistance = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The distance must be zero or more.");
    }

    /// <summary>
    /// Gets or sets how long volume and pan take to follow a change, in seconds. At first 0.05. It applies to sounds
    /// started afterwards.
    /// </summary>
    public double SmoothingSeconds
    {
        get => _smoothingSeconds;
        set => _smoothingSeconds = value >= 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The time must be zero or more seconds.");
    }

    /// <summary>
    /// Gets or sets how many of the started sounds are heard at once. At first 16. Short sounds do not count; they have
    /// the limit of their pool.
    /// </summary>
    public int MaximumVoices
    {
        get => _maximumVoices;
        set => _maximumVoices = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "There must be at least one voice.");
    }

    /// <summary>Gets the sounds that were started and go on, heard or not: a copy.</summary>
    public IReadOnlyList<PlacedSound> Sounds
    {
        get
        {
            lock (_gate)
                return _sounds.ToArray();
        }
    }

    /// <summary>Turns a position of a flat game into a place: its x goes to the right, its y goes towards the player.</summary>
    /// <param name="position">The position on the screen or on the ground.</param>
    /// <returns>The place (x, 0, y).</returns>
    public static Vector3 OnGround(Vector2 position) => new(position.X, 0f, position.Y);

    /// <summary>Tells how a sound at a place would be heard, for a game that plays it in its own way.</summary>
    /// <param name="place">The place.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns>Volume, pan and distance. At a place that is not a number nothing is heard.</returns>
    public HeardSound Hear(Vector3 place, SoundFalloff? falloff = null)
    {
        if (!IsFinite(place))
            return new HeardSound(0f, 0f, float.PositiveInfinity);

        Vector3 way = place - Listener.Position;
        float distance = way.Length();
        float pan = 0f;
        if (distance > 0f && float.IsFinite(distance))
        {
            pan = Vector3.Dot(way / distance, Listener.Right) * _panWidth;
            if (distance < _panSoftDistance)
                pan *= distance / _panSoftDistance;
        }

        return new HeardSound((falloff ?? Falloff).VolumeAt(distance), Math.Clamp(pan, -1f, 1f), distance);
    }

    /// <summary>Plays a short loaded sound once, at a place. It stays as loud as it starts, also when
    /// the listener moves; in 3D sound it keeps its place when the listener turns.</summary>
    /// <param name="key">The key of the sound in <see cref="AudioResourceManager"/>; it must be preloaded, as short sounds are.</param>
    /// <param name="place">The place.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="priority">The importance, for a pool that gives up the least important sound.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns><see langword="true"/> if it plays; <see langword="false"/> if it is too far away, not loaded, or if no voice was free.</returns>
    public bool TryPlay(string key, Vector3 place, float volume = 1f, int priority = 0, SoundFalloff? falloff = null) =>
        PlayShort(key, null, place, volume, priority, falloff);

    /// <summary>Plays a short sound of a flat game once; see the overload with <see cref="Vector3"/>.</summary>
    /// <param name="key">The key of the sound in <see cref="AudioResourceManager"/>.</param>
    /// <param name="place">The place on the screen or on the ground.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="priority">The importance.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns><see langword="true"/> if it plays.</returns>
    public bool TryPlay(string key, Vector2 place, float volume = 1f, int priority = 0, SoundFalloff? falloff = null) =>
        TryPlay(key, OnGround(place), volume, priority, falloff);

    /// <summary>Plays a short sound from memory once, at a place.</summary>
    /// <param name="sound">The sound.</param>
    /// <param name="place">The place.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="priority">The importance, for a pool that gives up the least important sound.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns><see langword="true"/> if it plays.</returns>
    public bool TryPlay(CachedSound sound, Vector3 place, float volume = 1f, int priority = 0, SoundFalloff? falloff = null)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return PlayShort(sound, null, place, volume, priority, falloff);
    }

    /// <summary>
    /// Plays a short loaded sound once, at a place, as <see cref="TryPlay(string, Vector3, float, int, SoundFalloff?)"/>
    /// does, on another mixer bus than that of the pool.
    /// </summary>
    /// <param name="key">The key of the sound in <see cref="AudioResourceManager"/>.</param>
    /// <param name="bus">The bus for this play only, such as <c>AudioMixer.GetBus("voices")</c>.</param>
    /// <param name="place">The place.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="priority">The importance, for a pool that gives up the least important sound.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns><see langword="true"/> if it plays.</returns>
    public bool TryPlayOnBus(string key, AudioBus bus, Vector3 place, float volume = 1f, int priority = 0, SoundFalloff? falloff = null) =>
        PlayShort(key, bus, place, volume, priority, falloff);

    /// <summary>Plays a short sound of a flat game once, on another bus; see the overload with <see cref="Vector3"/>.</summary>
    /// <param name="key">The key of the sound in <see cref="AudioResourceManager"/>.</param>
    /// <param name="bus">The bus for this play only.</param>
    /// <param name="place">The place on the screen or on the ground.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="priority">The importance.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns><see langword="true"/> if it plays.</returns>
    public bool TryPlayOnBus(string key, AudioBus bus, Vector2 place, float volume = 1f, int priority = 0, SoundFalloff? falloff = null) =>
        PlayShort(key, bus, OnGround(place), volume, priority, falloff);

    /// <summary>Plays a short sound from memory once, at a place, on another mixer bus than that of the pool.</summary>
    /// <param name="sound">The sound.</param>
    /// <param name="bus">The bus for this play only.</param>
    /// <param name="place">The place.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="priority">The importance, for a pool that gives up the least important sound.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns><see langword="true"/> if it plays.</returns>
    public bool TryPlayOnBus(CachedSound sound, AudioBus bus, Vector3 place, float volume = 1f, int priority = 0, SoundFalloff? falloff = null)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return PlayShort(sound, bus, place, volume, priority, falloff);
    }

    /// <summary>
    /// Starts a loaded sound that follows its place and the listener until it is stopped. Any loaded sound will do, also
    /// a long one that is read while it plays.
    /// </summary>
    /// <param name="key">The key of the sound in <see cref="AudioResourceManager"/>.</param>
    /// <param name="place">The place.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="loop">Whether it goes round and round; otherwise it ends by itself.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns>The sound.</returns>
    /// <exception cref="KeyNotFoundException">No sound is loaded under the key.</exception>
    public PlacedSound Start(string key, Vector3 place, float volume = 1f, bool loop = true, SoundFalloff? falloff = null)
    {
        if (!AudioResourceManager.Instance.TryGet(key, out AudioResource? resource) || resource is null)
            throw new KeyNotFoundException($"No sound is loaded under the key '{key}'.");

        if (resource.CachedData is { } cached)
            return Start(cached, place, volume, loop, falloff, resource.Bus);

        return Add(
            sound =>
            {
                WaveStream stream = resource.CreateIndependentReader();
                return new PlacedVoice(sound, new LoopingSampleProvider(stream, loop), loop ? null : stream.TotalTime, this);
            },
            place, volume, loop, falloff, resource.Bus);
    }

    /// <summary>Starts a loaded sound of a flat game; see the overload with <see cref="Vector3"/>.</summary>
    /// <param name="key">The key of the sound in <see cref="AudioResourceManager"/>.</param>
    /// <param name="place">The place on the screen or on the ground.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="loop">Whether it goes round and round.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns>The sound.</returns>
    public PlacedSound Start(string key, Vector2 place, float volume = 1f, bool loop = true, SoundFalloff? falloff = null) =>
        Start(key, OnGround(place), volume, loop, falloff);

    /// <summary>Starts a sound from memory that follows its place and the listener until it is stopped.</summary>
    /// <param name="sound">The sound.</param>
    /// <param name="place">The place.</param>
    /// <param name="volume">The volume at the place itself, 0 to 1.</param>
    /// <param name="loop">Whether it goes round and round; otherwise it ends by itself.</param>
    /// <param name="falloff">How it becomes quieter; <see langword="null"/> takes <see cref="Falloff"/>.</param>
    /// <returns>The sound.</returns>
    public PlacedSound Start(CachedSound sound, Vector3 place, float volume = 1f, bool loop = true, SoundFalloff? falloff = null)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return Start(sound, place, volume, loop, falloff, AudioBus.Sfx);
    }

    private PlacedSound Start(CachedSound sound, Vector3 place, float volume, bool loop, SoundFalloff? falloff, AudioBus bus) => Add(
        placed => new PlacedVoice(placed, new LoopingSampleProvider(sound, loop), loop ? null : sound.Duration, this, sound.MonoLevel),
        place, volume, loop, falloff, bus);

    /// <summary>
    /// Lets every started sound follow: call it once per step, after the listener and the sounds have moved. It is not
    /// needed when the stage is attached to the engine.
    /// </summary>
    public void Update()
    {
        lock (_gate)
        {
            if (!_disposed)
                UpdateCore();
        }
    }

    /// <summary>Lets the engine call <see cref="Update"/> in every cycle, until <see cref="Detach"/>.</summary>
    /// <param name="engine">The engine.</param>
    /// <exception cref="InvalidOperationException">The stage is attached already.</exception>
    public void Attach(Engine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_engine is not null)
                throw new InvalidOperationException("The sound stage is attached to the engine already; call Detach first.");

            _engine = engine;
        }

        engine.AfterBackgroundTasksExecute += Update;
    }

    /// <summary>Ends what <see cref="Attach"/> began. Does nothing when the stage is not attached.</summary>
    public void Detach()
    {
        Engine? engine;
        lock (_gate)
        {
            engine = _engine;
            _engine = null;
        }

        if (engine is not null)
            engine.AfterBackgroundTasksExecute -= Update;
    }

    /// <summary>Fades out every started sound quickly and ends it. Short sounds play to their end.</summary>
    public void StopAll()
    {
        lock (_gate)
        {
            for (int i = _sounds.Count - 1; i >= 0; i--)
                StopCore(_sounds[i]);

            ReleaseEnded();
        }
    }

    /// <summary>Ends every started sound at once and detaches the stage.</summary>
    public void Dispose()
    {
        Detach();
        lock (_gate)
        {
            if (_disposed)
                return;

            StopAll();
            _disposed = true;
            foreach (PlacedVoice voice in _ending)
                voice.Dispose();

            _ending.Clear();
            _output?.Close();
            _output = null;
        }
    }

    internal static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    internal void Stop(PlacedSound sound)
    {
        lock (_gate)
        {
            StopCore(sound);
            ReleaseEnded();
        }
    }

    internal Func<IWavePlayer> CreatePlayer { get; }

    /// <summary>The output that the sounds share once 3D has been switched on, until nothing of it is heard any more.</summary>
    internal StageOutput? Output => _output;

    /// <summary>Gets the shared output for a new sound; <see langword="null"/> if it takes a player of its own.</summary>
    /// <param name="sampleRate">The rate the sound would start the sound system with.</param>
    internal StageOutput? OutputFor(int sampleRate)
    {
        if (_output is { IsAlive: false })
        {
            _output.Dispose();
            _output = null;
        }

        if (!IsSpatial)
            return _output;

        try
        {
            int rate = SharedAudioOutput.SampleRate;
            if (_output is null)
            {
                _output = new StageOutput(rate > 0 ? rate : sampleRate, Spatial, CreatePlayer);
                _output.Listen(Listener, Spatial.MetresPerUnit);
            }

            if (_output.Scene is null)
                _output.UseScene(Spatial);
        }
        catch (Exception ex)
        {
            // The game goes on with the simple way.
            _spatialFailed = true;
            Engine.Logger.LogError(ex, "3D sound could not be started.");
        }

        return _output;
    }

    // Without directions there is nothing that 3D could show, and the sound would only lose its two sides.
    private bool IsSpatial => _use3DSound && !_spatialFailed && !_disposed && _panWidth > 0f;

    private SfxVoicePool Pool => _pool ?? AudioResourceManager.Instance.SfxPool;

    private bool PlayShort(string key, AudioBus? bus, Vector3 place, float volume, int priority, SoundFalloff? falloff) =>
        TryHear(place, volume, falloff, out HeardSound heard, out float loudness)
        && Pool.TryPlay(key, loudness, heard.Pan, priority, AimShort(SoundUnder(key), place), bus);

    private bool PlayShort(CachedSound sound, AudioBus? bus, Vector3 place, float volume, int priority, SoundFalloff? falloff) =>
        TryHear(place, volume, falloff, out HeardSound heard, out float loudness)
        && Pool.TryPlay(sound, loudness, heard.Pan, priority, AimShort(sound, place), bus);

    private bool TryHear(Vector3 place, float volume, SoundFalloff? falloff, out HeardSound heard, out float loudness)
    {
        heard = Hear(place, falloff);
        loudness = Math.Clamp(volume, 0f, 1f) * heard.Volume;
        return loudness > Inaudible;
    }

    // Where a short sound is in the scene; null without 3D.
    private StageShot? AimShort(CachedSound? sound, Vector3 place)
    {
        lock (_gate)
        {
            if (sound is null || !IsSpatial || Spatial.MaximumShortSounds == 0)
                return null;

            StageOutput? output = OutputFor(sound.SampleRate);
            if (output?.Scene is null)
                return null;

            // A game with short sounds alone need not call Update, so those that are over are forgotten here.
            output.Tidy();
            output.Listen(Listener, Spatial.MetresPerUnit);
            Vector3 position = SpatialSpace.PositionOf(place, Listener, Spatial.MetresPerUnit, isTrue: false);
            var placement = new SpatialPlacement(position, Doppler: false, 0f, default, Spatial.Echo, null);
            return new StageShot(output, place, placement, Spatial.MaximumShortSounds);
        }
    }

    private CachedSound? SoundUnder(string key) =>
        IsSpatial && AudioResourceManager.Instance.TryGet(key, out AudioResource? resource) ? resource?.CachedData : null;

    private SpatialPlacement PlacementOf(PlacedSound sound)
    {
        // A sound keeps its true distance once it needed it: a jump would be heard as a change of its pitch.
        sound.NeedsTrueDistance |= sound.Doppler || Spatial.Air is not null;
        return new SpatialPlacement(
            SpatialSpace.PositionOf(sound.Place, Listener, Spatial.MetresPerUnit, sound.NeedsTrueDistance),
            sound.Doppler,
            sound.Occlusion,
            sound.Transmission,
            Spatial.Echo,
            Spatial.Air);
    }

    private void OnSpatialSettingsChanged()
    {
        lock (_gate)
        {
            _spatialFailed = false;
            if (!_disposed && _output is not null)
                UpdateCore();
        }
    }

    // Keeps the output of the stage in step with the switch, the settings and the listener.
    private void UpdateOutput()
    {
        if (_output is not { } output)
            return;

        output.Tidy();
        if (!output.IsAlive)
        {
            output.Dispose();
            _output = null;
        }
        else if (IsSpatial)
        {
            output.UseScene(Spatial);
            output.Listen(Listener, Spatial.MetresPerUnit);
        }
        else
        {
            output.RetireScenes();
            output.Listen(Listener, Spatial.MetresPerUnit);
            if (output.IsEmpty)
            {
                output.Dispose();
                _output = null;
            }
        }
    }

    private PlacedSound Add(Func<PlacedSound, PlacedVoice> createVoice, Vector3 place, float volume, bool loop, SoundFalloff? falloff, AudioBus bus)
    {
        var sound = new PlacedSound(this, createVoice, place, volume, loop, falloff);
        sound.Bus = AudioMixer.OwnBusOr(bus, sound.Bus);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sounds.Add(sound);
            UpdateCore();
        }

        return sound;
    }

    private void UpdateCore()
    {
        ReleaseEnded();
        UpdateOutput();

        _ranked.Clear();
        foreach (PlacedSound sound in _sounds)
        {
            sound.Heard = Hear(sound.Place, sound.Falloff);

            // A sound that ends by itself goes on unheard, so that it is at the right point when the listener comes near.
            if (!sound.IsLooping || Loudness(sound) > Inaudible)
                _ranked.Add(sound);
            else
                LoseVoice(sound);
        }

        _ranked.Sort(_byRank);
        for (int i = _ranked.Count - 1; i >= 0; i--)
        {
            PlacedSound sound = _ranked[i];
            if (i < _maximumVoices)
                GiveVoice(sound);
            else if (sound.IsLooping)
                LoseVoice(sound);
            else
                StopCore(sound);
        }
    }

    private void GiveVoice(PlacedSound sound)
    {
        try
        {
            StartOrMove(sound);
        }
        catch (Exception ex)
        {
            // One sound that cannot be played, for example without a sound device, must not end the step of the game.
            Engine.Logger.LogError(ex, "A sound with a place could not be started.");
            StopCore(sound);
        }
    }

    private void StartOrMove(PlacedSound sound)
    {
        bool isNew = sound.Voice is null;
        PlacedVoice voice = sound.Voice ??= sound.CreateVoice(sound);
        sound.IsHeard = true;
        voice.Follow();
        SceneSlot? scene = IsSpatial ? OutputFor(voice.SampleRate)?.Scene : null;
        SpatialPlacement placement = scene is null ? default : PlacementOf(sound);
        if (isNew)
        {
            voice.Start(scene, placement);
        }
        else
        {
            voice.Place(_output, scene, placement);
            voice.Play();
        }
    }

    private static void LoseVoice(PlacedSound sound)
    {
        sound.IsHeard = false;
        sound.Voice?.FadeOut();
        sound.Voice?.Wait();
    }

    private void StopCore(PlacedSound sound)
    {
        sound.IsPlaying = false;
        sound.IsHeard = false;
        _sounds.Remove(sound);
        if (sound.Voice is { } voice)
        {
            sound.Voice = null;
            voice.End();
            _ending.Add(voice);
        }
    }

    // The voices that faded out, and the sounds that came to their end.
    private void ReleaseEnded()
    {
        for (int i = _sounds.Count - 1; i >= 0; i--)
        {
            if (_sounds[i].Voice is { HasEnded: true })
                StopCore(_sounds[i]);
        }

        for (int i = _ending.Count - 1; i >= 0; i--)
        {
            if (_ending[i].HasEnded)
            {
                _ending[i].Dispose();
                _ending.RemoveAt(i);
            }
        }
    }

    private int CompareRank(PlacedSound one, PlacedSound other)
    {
        int byPriority = other.Priority.CompareTo(one.Priority);
        return byPriority != 0 ? byPriority : Rank(other).CompareTo(Rank(one));
    }

    private static float Rank(PlacedSound sound) => Loudness(sound) * (sound.IsHeard ? KeepVoice : 1f);

    private static float Loudness(PlacedSound sound) => sound.Loudness * sound.PartThatPasses;
}
