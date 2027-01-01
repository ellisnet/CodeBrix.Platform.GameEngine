using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Audio; //CodeBrix (not from Gondwana)

/// <summary>
/// A voice whose gain depends on <see cref="AudioMixer"/>, and which must recompute it when a bus
/// volume changes. Implemented by every engine audio voice.
/// </summary>
internal interface IMixerVoice
{
    /// <summary>Recomputes and applies this voice's gain from its own volume and its bus.</summary>
    void ApplyMixerVolume();
}

/// <summary>
/// The engine's volume buses: a master control plus the separate music and sound-effects sliders
/// players expect, applied to every engine voice without the game tracking any of them.
/// </summary>
/// <remarks>
/// <para>
/// A voice's audible gain is its own <c>Volume</c> multiplied by its bus's volume multiplied by
/// <see cref="MasterVolume"/>. Changing a bus volume takes effect immediately on everything already
/// playing on it — there is no need to walk live voices, and no need to re-apply anything after a
/// settings screen changes a slider.
/// </para>
/// <para>
/// All three default to 1.0, so a game that never touches this type sounds exactly as it did before
/// the buses existed.
/// </para>
/// <para>
/// Which bus a voice is on: <see cref="AudioResource"/>, <see cref="SoundChannel"/> and
/// <see cref="SfxVoicePool"/> voices default to <see cref="AudioBus.Sfx"/>;
/// <see cref="StreamingAudioSource"/> defaults to <see cref="AudioBus.Music"/> (it is the endless
/// material path); everything <see cref="MusicManager"/> plays is on <see cref="AudioBus.Music"/>.
/// Each of those exposes a <c>Bus</c> property to override.
/// </para>
/// <para>
/// BUSES OF THE GAME'S OWN: <see cref="GetBus"/> gives a bus by name ("voices", "ambience"), which every
/// <c>Bus</c> property takes. It works as the music and the effects bus do: own volume of the sound, times
/// this bus, times the master.
/// </para>
/// <para>
/// MUTE (<see cref="SetBusMuted"/>, <see cref="MasterMuted"/>) keeps the volume for later. FADES
/// (<see cref="FadeBus"/>, <see cref="FadeMaster"/>) move a volume over a time: a new fade goes on from
/// where the running one stands, setting a volume ends it, and muting ends it at its goal. Fades of buses go on
/// during the pause of the engine, as the sounds do that the pause leaves alone; the fades of
/// <see cref="MusicManager"/> wait.
/// </para>
/// <para>Thread-safe: set a volume from any thread.</para>
/// </remarks>
public static class AudioMixer
{
    private static readonly object _gate = new();
    private static readonly List<WeakReference<IMixerVoice>> _voices = new();

    // The value of the first bus of the game's own. The distance leaves room for more built-in ones.
    private const int FirstOwnBus = 1000;

    // The names the built-in buses have for GetBus. They are the same in the web engine.
    private const string MasterName = "master";
    private const string MusicName = "music";
    private const string EffectsName = "effects";

    private static readonly MusicFadeTicker _fades = new("CodeBrix bus fades");
    private static readonly BusState _master = new(MasterName);
    private static readonly BusState _music = new(MusicName);
    private static readonly BusState _sfx = new(EffectsName);
    private static readonly List<BusState> _ownBuses = new();
    private static float _musicDuckMultiplier = 1.0f;
    private static int _changes;

    /// <summary>
    /// The overall output level, 0.0 to 1.0. Scales every engine voice on every bus, including
    /// <see cref="AudioBus.None"/>. Defaults to 1.0. During a fade it is the volume the fade goes to.
    /// </summary>
    public static float MasterVolume
    {
        get { lock (_gate) { return _master.Setting; } }
        set => Fade(_master, value, TimeSpan.Zero);
    }

    /// <summary>
    /// The music slider, 0.0 to 1.0. Scales every voice on <see cref="AudioBus.Music"/>.
    /// Defaults to 1.0. During a fade it is the volume the fade goes to.
    /// </summary>
    public static float MusicVolume
    {
        get { lock (_gate) { return _music.Setting; } }
        set => Fade(_music, value, TimeSpan.Zero);
    }

    /// <summary>
    /// The sound-effects slider, 0.0 to 1.0. Scales every voice on <see cref="AudioBus.Sfx"/>.
    /// Defaults to 1.0. During a fade it is the volume the fade goes to.
    /// </summary>
    public static float SfxVolume
    {
        get { lock (_gate) { return _sfx.Setting; } }
        set => Fade(_sfx, value, TimeSpan.Zero);
    }

    /// <summary>
    /// Whether everything is silent. <see cref="MasterVolume"/> is kept and counts again afterwards.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public static bool MasterMuted
    {
        get { lock (_gate) { return _master.Muted; } }
        set => Mute(_master, value);
    }

    /// <summary>
    /// The buses that have a volume of their own: <see cref="AudioBus.Music"/>, <see cref="AudioBus.Sfx"/>, then
    /// those of the game in the order they were made. A copy, for a settings screen or for saving the settings.
    /// </summary>
    public static IReadOnlyList<AudioBus> Buses
    {
        get
        {
            lock (_gate)
            {
                var buses = new List<AudioBus> { AudioBus.Music, AudioBus.Sfx };
                for (var i = 0; i < _ownBuses.Count; i++)
                {
                    buses.Add((AudioBus)(FirstOwnBus + i));
                }

                return buses;
            }
        }
    }

    /// <summary>
    /// Gives the bus of a name, and makes it on first use with the volume 1.0. Use it wherever an
    /// <see cref="AudioBus"/> is asked for: <c>channel.Bus = AudioMixer.GetBus("voices");</c>
    /// </summary>
    /// <param name="name">
    /// The name; upper and lower case count. "music", "effects" and "master" are <see cref="AudioBus.Music"/>,
    /// <see cref="AudioBus.Sfx"/> and <see cref="AudioBus.None"/>.
    /// </param>
    /// <returns>The bus. It stays the same while the program runs; keep the NAME in files, not the number.</returns>
    public static AudioBus GetBus(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        switch (name)
        {
            case MasterName: return AudioBus.None;
            case MusicName: return AudioBus.Music;
            case EffectsName: return AudioBus.Sfx;
        }

        lock (_gate)
        {
            var index = _ownBuses.FindIndex(bus => bus.Name == name);
            if (index < 0)
            {
                index = _ownBuses.Count;
                _ownBuses.Add(new BusState(name));
            }

            return (AudioBus)(FirstOwnBus + index);
        }
    }

    /// <summary>The name of a bus, as <see cref="GetBus"/> takes it.</summary>
    /// <param name="bus">The bus.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentException">There is no such bus.</exception>
    public static string GetBusName(AudioBus bus) => bus == AudioBus.None ? MasterName : StateOf(bus).Name;

    /// <summary>
    /// The volume a bus is set to, 0.0 to 1.0: what its slider shows. Neither ducking nor mute nor a running fade
    /// changes it; see <see cref="GetBusVolume"/> for what is heard.
    /// </summary>
    /// <param name="bus">The bus. <see cref="AudioBus.None"/> is always 1.0.</param>
    /// <returns>The volume that was set, or that the running fade goes to.</returns>
    public static float GetBusVolumeSetting(AudioBus bus)
    {
        lock (_gate)
        {
            return Find(bus)?.Setting ?? 1.0f;
        }
    }

    /// <summary>Sets the volume of a bus at once. For the built-in buses it is the same as their property.</summary>
    /// <param name="bus">The bus.</param>
    /// <param name="volume">The volume, 0.0 to 1.0.</param>
    /// <exception cref="ArgumentException">There is no such bus, or it is <see cref="AudioBus.None"/>, which has no volume of its own.</exception>
    public static void SetBusVolume(AudioBus bus, float volume) => Fade(StateOf(bus), volume, TimeSpan.Zero);

    /// <summary>
    /// Moves the volume of a bus evenly to another one. A running fade of the bus ends where it stands, and this one
    /// goes on from there. On a muted bus the volume is set at once, since nothing is heard.
    /// </summary>
    /// <param name="bus">The bus.</param>
    /// <param name="volume">The volume to go to, 0.0 to 1.0. It is the setting of the bus from now on.</param>
    /// <param name="duration">How long it takes, in real time, also during the pause of the engine. Zero or less: at once.</param>
    /// <exception cref="ArgumentException">There is no such bus, or it is <see cref="AudioBus.None"/>; see <see cref="FadeMaster"/>.</exception>
    public static void FadeBus(AudioBus bus, float volume, TimeSpan duration) => Fade(StateOf(bus), volume, duration);

    /// <summary>Moves <see cref="MasterVolume"/> evenly to another volume, with the rules of <see cref="FadeBus"/>.</summary>
    /// <param name="volume">The volume to go to, 0.0 to 1.0.</param>
    /// <param name="duration">How long it takes. Zero or less: at once.</param>
    public static void FadeMaster(float volume, TimeSpan duration) => Fade(_master, volume, duration);

    /// <summary>Whether a bus is muted.</summary>
    /// <param name="bus">The bus.</param>
    /// <returns><see langword="true"/> if it is; <see cref="AudioBus.None"/> never is.</returns>
    public static bool IsBusMuted(AudioBus bus)
    {
        lock (_gate)
        {
            return Find(bus)?.Muted ?? false;
        }
    }

    /// <summary>
    /// Silences a bus, or lets it be heard again. Its volume is kept, and can be changed meanwhile. A running fade of
    /// the bus ends at its goal. Sounds play on unheard.
    /// </summary>
    /// <param name="bus">The bus.</param>
    /// <param name="muted">Whether it is silent.</param>
    /// <exception cref="ArgumentException">There is no such bus, or it is <see cref="AudioBus.None"/>; see <see cref="MasterMuted"/>.</exception>
    public static void SetBusMuted(AudioBus bus, bool muted) => Mute(StateOf(bus), muted);

    /// <summary>
    /// The ducking attenuation currently applied to the music bus, 0.0 to 1.0 — 1.0 when nothing is
    /// ducking. Owned by <see cref="MusicManager"/>'s ducking controls; read it for a mixer display,
    /// but duck through <see cref="MusicManager.PushDuck"/> rather than setting
    /// <see cref="MusicVolume"/>, so the player's own slider setting is not overwritten.
    /// </summary>
    public static float MusicDuckMultiplier
    {
        get { lock (_gate) { return _musicDuckMultiplier; } }
    }

    /// <summary>
    /// What a bus is heard with at this moment, before <see cref="MasterVolume"/> — including any ducking on the
    /// music bus and a fade that runs, and 0.0 while the bus is muted. See <see cref="GetBusVolumeSetting"/> for
    /// what it is set to.
    /// </summary>
    /// <param name="bus">The bus to read.</param>
    /// <returns>The bus's current multiplier, 0.0 to 1.0. <see cref="AudioBus.None"/> is always 1.0.</returns>
    public static float GetBusVolume(AudioBus bus)
    {
        lock (_gate)
        {
            return HeardVolume(bus);
        }
    }

    /// <summary>
    /// The gain a voice should actually apply: its own volume, scaled by its bus and the master.
    /// </summary>
    /// <param name="voiceVolume">The voice's own volume, 0.0 to 1.0.</param>
    /// <param name="bus">The bus the voice plays on.</param>
    /// <returns>The effective gain, clamped to 0.0-1.0; 0.0 while the bus or everything is muted.</returns>
    public static float EffectiveVolume(float voiceVolume, AudioBus bus)
    {
        lock (_gate)
        {
            return Math.Clamp(voiceVolume, 0f, 1f) * HeardVolume(bus) * _master.Heard;
        }
    }

    /// <summary>What the master is heard with at this moment: a running fade and mute count.</summary>
    internal static float HeardMasterVolume
    {
        get { lock (_gate) { return _master.Heard; } }
    }

    /// <summary>
    /// The bus of a sound if it is one of the game's own, else the other one. So a sound that a game sent to a bus of
    /// its own plays there on every way, and all others stay on the bus they always had.
    /// </summary>
    /// <param name="bus">The bus of the sound.</param>
    /// <param name="otherwise">The bus for a sound on a built-in one.</param>
    internal static AudioBus OwnBusOr(AudioBus bus, AudioBus otherwise) => IsOwn(bus) ? bus : otherwise;

    /// <summary>Whether it is a bus of the game's own.</summary>
    internal static bool IsOwn(AudioBus bus) => (int)bus >= FirstOwnBus;

    /// <summary>The name of a bus of the game's own; <see langword="null"/> for every other number.</summary>
    internal static string? OwnBusName(AudioBus bus)
    {
        lock (_gate)
        {
            return IsOwn(bus) ? Find(bus)?.Name : null;
        }
    }

    /// <summary>The clock of the fades, for tests that move it by hand.</summary>
    internal static MusicFadeTicker Fades => _fades;

    /// <summary>
    /// Sets the music bus's ducking multiplier. Internal because ducking is a policy
    /// <see cref="MusicManager"/> owns — it reference-counts overlapping ducks and fades between
    /// levels, neither of which a raw setter could do correctly.
    /// </summary>
    /// <param name="multiplier">The attenuation, 0.0 (silent) to 1.0 (no ducking).</param>
    internal static void SetMusicDuckMultiplier(float multiplier)
    {
        var clamped = Math.Clamp(multiplier, 0f, 1f);

        lock (_gate)
        {
            // A fade calls this every tick, so skipping imperceptible changes keeps the notification
            // (and every voice's gain recompute) off the hot path.
            if (Math.Abs(_musicDuckMultiplier - clamped) < 0.0005f)
            {
                return;
            }

            _musicDuckMultiplier = clamped;
            _changes++;
        }

        NotifyVoices();
    }

    /// <summary>
    /// Registers a voice so bus-volume changes reach it. Voices are held weakly, so registering
    /// does not keep one alive and there is nothing to unregister on disposal.
    /// </summary>
    /// <param name="voice">The voice to register.</param>
    internal static void Register(IMixerVoice voice)
    {
        if (voice is null)
        {
            return;
        }

        lock (_gate)
        {
            // Prune opportunistically so a game creating many transient voices does not grow this
            // list without bound - the same approach AudioPauseRegistry takes.
            _voices.RemoveAll(reference => !reference.TryGetTarget(out _));
            _voices.Add(new WeakReference<IMixerVoice>(voice));
        }
    }

    /// <summary>
    /// Restores every volume to 1.0, ends mutes and fades and clears any ducking. Intended for tests and for a game
    /// resetting its audio settings; it does not stop or change any voice's own volume. The buses of the game's own
    /// stay, and so do the sounds on them.
    /// </summary>
    public static void Reset()
    {
        _fades.CancelAll();

        lock (_gate)
        {
            _master.Reset();
            _music.Reset();
            _sfx.Reset();
            _ownBuses.ForEach(bus => bus.Reset());
            _musicDuckMultiplier = 1.0f;
            _changes++;
        }

        NotifyVoices();
    }

    // Callers hold _gate.
    private static float HeardVolume(AudioBus bus) =>
        bus == AudioBus.Music ? _music.Heard * _musicDuckMultiplier : Find(bus)?.Heard ?? 1.0f;

    // Callers hold _gate. Null for None, and for a number that is no bus.
    private static BusState? Find(AudioBus bus)
    {
        switch (bus)
        {
            case AudioBus.Music: return _music;
            case AudioBus.Sfx: return _sfx;
        }

        var index = (int)bus - FirstOwnBus;
        return index >= 0 && index < _ownBuses.Count ? _ownBuses[index] : null;
    }

    private static BusState StateOf(AudioBus bus)
    {
        lock (_gate)
        {
            return Find(bus) ?? throw new ArgumentException(
                bus == AudioBus.None
                    ? "AudioBus.None has no volume of its own: use MasterVolume, MasterMuted or FadeMaster."
                    : $"There is no audio bus {(int)bus}. Get a bus of the game's own with AudioMixer.GetBus(name).",
                nameof(bus));
        }
    }

    private static void Fade(BusState bus, float volume, TimeSpan duration)
    {
        var target = float.IsNaN(volume) ? 0f : Math.Clamp(volume, 0f, 1f);
        MusicFade? replaced;
        float from;
        int version;

        lock (_gate)
        {
            version = ++bus.Version;
            replaced = bus.Fade;
            bus.Fade = null;
            bus.Setting = target;
            from = bus.Current;
            if (bus.Muted || from == target)
            {
                duration = TimeSpan.Zero;
            }

            if (duration <= TimeSpan.Zero)
            {
                bus.Current = target;
                _changes++;
            }
        }

        _fades.Cancel(replaced);

        if (duration <= TimeSpan.Zero)
        {
            if (from != target)
            {
                NotifyVoices();
            }

            return;
        }

        var fade = _fades.Add(from, target, duration, value => Step(bus, version, value));

        lock (_gate)
        {
            if (bus.Version == version)
            {
                bus.Fade = fade;
                return;
            }
        }

        _fades.Cancel(fade); // another thread has set the volume meanwhile
    }

    // A step of a fade. One that comes late, after the volume was set or faded anew, does nothing.
    private static void Step(BusState bus, int version, float value)
    {
        lock (_gate)
        {
            if (bus.Version != version)
            {
                return;
            }

            bus.Current = value;
            _changes++;
        }

        NotifyVoices();
    }

    private static void Mute(BusState bus, bool muted)
    {
        MusicFade? ended;

        lock (_gate)
        {
            if (bus.Muted == muted)
            {
                return;
            }

            bus.Muted = muted;
            bus.Version++;
            ended = bus.Fade;
            bus.Fade = null;
            bus.Current = bus.Setting;
            _changes++;
        }

        _fades.Cancel(ended);
        NotifyVoices();
    }

    // Snapshots the live voices under the lock, then applies OUTSIDE it: a voice's gain setter
    // reaches into the audio graph, and holding the mixer lock across that would put this lock
    // underneath the audio path's own locks in some orders and not others.
    //
    // Fades change volumes on a thread of their own. When another thread changes one while this one applies,
    // this one could write the older gain last, so it goes round once more.
    private static void NotifyVoices()
    {
        int changes;
        do
        {
            changes = ApplyToVoices();
        }
        while (changes != Volatile.Read(ref _changes));
    }

    // Returns the number of changes the voices know of at least.
    private static int ApplyToVoices()
    {
        List<IMixerVoice> live = new();
        int changes;

        lock (_gate)
        {
            changes = _changes;
            for (var i = _voices.Count - 1; i >= 0; i--)
            {
                if (_voices[i].TryGetTarget(out var voice))
                {
                    live.Add(voice);
                }
                else
                {
                    _voices.RemoveAt(i);
                }
            }
        }

        foreach (var voice in live)
        {
            try
            {
                voice.ApplyMixerVolume();
            }
            catch (Exception ex)
            {
                // A voice racing disposal must not break a volume change for every other voice.
                Engine.Logger.LogError(ex, "Failed to apply a mixer volume change to an audio voice.");
            }
        }

        return changes;
    }

    /// <summary>The volume of one bus. Everything in it is read and written under the lock of the mixer.</summary>
    private sealed class BusState(string name)
    {
        internal string Name { get; } = name;

        /// <summary>What was asked for: the slider, and the goal of a fade.</summary>
        internal float Setting = 1.0f;

        /// <summary>Where a fade stands; without one the same as <see cref="Setting"/>.</summary>
        internal float Current = 1.0f;

        internal bool Muted;

        internal MusicFade? Fade;

        /// <summary>Goes up with every change, so that a fade knows that it is no longer wanted.</summary>
        internal int Version;

        internal float Heard => Muted ? 0f : Current;

        internal void Reset()
        {
            Setting = 1.0f;
            Current = 1.0f;
            Muted = false;
            Fade = null;
            Version++;
        }
    }
}
