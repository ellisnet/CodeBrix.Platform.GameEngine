using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// Loads files into memory while the game goes on, and tells how far it is: for a loading screen with a bar, and for files
/// that do not come with the game but from a server of its own. Afterwards <see cref="GameFiles"/> finds them by name.
/// </summary>
/// <remarks>
/// <para>
/// A game that wants it makes one; nothing uses it by itself. The engine never contacts a server: a function of the game
/// fetches, with what the game uses for it. Nothing is written to the disk.
/// </para>
/// <para>
/// Add the items, call <see cref="Start"/>, read <see cref="Progress"/> in every frame. An item that fails does not throw
/// and does not stop the others: see <see cref="Failures"/>, and <see cref="Retry()"/> them.
/// </para>
/// <para>
/// A loaded file stands IN FRONT of a file of the same name that came with the game, so a newer one from the server
/// replaces it. Of two loaders the one that was started last comes first. <see cref="Remove"/>, <see cref="Clear"/> and
/// <see cref="Dispose"/> free the memory.
/// </para>
/// <para>Every member can be used from every thread, and none of them waits.</para>
/// </remarks>
public sealed class GameFileLoader : IDisposable
{
    /// <summary>How many items are fetched at the same time if the game does not say it.</summary>
    public const int DefaultMaximumAtOnce = 6;

    private const int BufferBytes = 81920;

    // A size that someone announces is only trusted so far before the bytes are there.
    private const int LargestFirstBuffer = 16 * 1024 * 1024;

    // A bar need not be told of every piece of a download.
    private const long MillisecondsBetweenReports = 50;

    private readonly object _gate = new();
    private readonly List<Item> _items = [];
    private readonly Dictionary<string, Item> _byName = new(StringComparer.Ordinal);
    private readonly LoadedGameFiles _files = new();
    private Run? _run;
    private int _maximumAtOnce = DefaultMaximumAtOnce;
    private bool _isDisposed;

    /// <summary>
    /// Raised when every item is loaded or has failed, once for each time the loader ran. It comes on a thread of the loader and
    /// not on that of the game: use <c>Engine.Instance.EngineDispatcher.Post</c> there, or look at <see cref="Progress"/> in the frame instead.
    /// </summary>
    public event EventHandler<GameFileLoadProgress>? Completed;

    /// <summary>Gets or sets how many items are fetched at the same time, at least 1. At first <see cref="DefaultMaximumAtOnce"/>.</summary>
    public int MaximumAtOnce
    {
        get { lock (_gate) return _maximumAtOnce; }
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            lock (_gate)
            {
                _maximumAtOnce = value;
                Pump();
            }
        }
    }

    /// <summary>Gets whether it is loading now.</summary>
    public bool IsRunning
    {
        get { lock (_gate) return _run is not null; }
    }

    /// <summary>Gets where the loading stands at this moment.</summary>
    public GameFileLoadProgress Progress
    {
        get { lock (_gate) return Measure(); }
    }

    /// <summary>Gets all items in the order in which they were added: a copy.</summary>
    public IReadOnlyList<GameFileLoadItem> Items
    {
        get { lock (_gate) return _items.ConvertAll(static item => item.ToPublic()); }
    }

    /// <summary>Gets the items that failed, each with its reason: a copy.</summary>
    public IReadOnlyList<GameFileLoadItem> Failures
    {
        get
        {
            lock (_gate)
                return _items.FindAll(static item => item.State == GameFileLoadState.Failed).ConvertAll(static item => item.ToPublic());
        }
    }

    /// <summary>Adds a file that comes with the game. It is then read from memory, and not from the disk in the middle of the game.</summary>
    /// <param name="name">The name as <see cref="GameFiles"/> takes it.</param>
    /// <returns><see langword="false"/> if there is an item of that name already; then nothing changes.</returns>
    public bool Add(string name) => AddStream(name, static request => new ValueTask<Stream>(GameFiles.OpenRead(request.Name)));

    /// <summary>Adds a file that a function of the game fetches as a whole.</summary>
    /// <param name="name">The name under which it is found afterwards, with the rules of <see cref="GameFiles"/>.</param>
    /// <param name="fetch">
    /// Fetches the bytes. It is called on another thread than that of the game. What it throws is the reason of the failure.
    /// The array is kept, not copied.
    /// </param>
    /// <param name="bytesExpected">The size, if the game knows it. With the sizes of all items the progress is even.</param>
    /// <returns><see langword="false"/> if there is an item of that name already; then nothing changes.</returns>
    public bool Add(string name, Func<GameFileRequest, ValueTask<byte[]>> fetch, long? bytesExpected = null)
    {
        ArgumentNullException.ThrowIfNull(fetch);
        return AddItem(name, fetch, bytesExpected);
    }

    /// <summary>Adds a file that a function of the game opens as a stream. The loader reads it, counts its bytes and closes it.</summary>
    /// <param name="name">The name under which it is found afterwards, with the rules of <see cref="GameFiles"/>.</param>
    /// <param name="open">
    /// Opens the stream. It is called on another thread than that of the game. What it throws is the reason of the failure.
    /// </param>
    /// <param name="bytesExpected">The size, if the game knows it. With the sizes of all items the progress is even.</param>
    /// <returns><see langword="false"/> if there is an item of that name already; then nothing changes.</returns>
    public bool AddStream(string name, Func<GameFileRequest, ValueTask<Stream>> open, long? bytesExpected = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        return AddItem(name, request => ReadAsync(open, request), bytesExpected);
    }

    /// <summary>
    /// Begins to load what waits. Items that are added while it runs are loaded too. Does nothing when nothing waits.
    /// </summary>
    public void Start() => Begin(null);

    /// <summary>Begins to load what waits, as <see cref="Start"/> does, for code that wants to wait for the end.</summary>
    /// <param name="progress">
    /// Is told where the loading stands: at the start, after each item and now and then between. A <see cref="Progress{T}"/>
    /// brings it to the thread it was made on.
    /// </param>
    /// <param name="cancellationToken">Cancels as <see cref="Cancel"/> does, also for others that wait.</param>
    /// <returns>Where the loading stands at its end. Items that failed do not throw; see <see cref="Failures"/>.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    public async Task<GameFileLoadProgress> LoadAsync(IProgress<GameFileLoadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Begin(progress) is not { } run)
            return Progress;

        using CancellationTokenRegistration registration = cancellationToken.Register(static loader => ((GameFileLoader)loader!).Cancel(), this);
        return await run.End.Task.ConfigureAwait(false);
    }

    /// <summary>Lets every item that failed wait again, and starts.</summary>
    /// <returns>How many there were.</returns>
    public int Retry()
    {
        int count = 0;
        lock (_gate)
        {
            foreach (Item item in _items)
            {
                if (item.State == GameFileLoadState.Failed)
                {
                    item.Reset();
                    count++;
                }
            }
        }

        if (count > 0)
            Start();
        return count;
    }

    /// <summary>Lets one item that failed wait again, and starts.</summary>
    /// <param name="name">The name of the item.</param>
    /// <returns><see langword="false"/> if there is no such item, or if it did not fail.</returns>
    public bool Retry(string name)
    {
        lock (_gate)
        {
            if (Find(name) is not { State: GameFileLoadState.Failed } item)
                return false;

            item.Reset();
        }

        Start();
        return true;
    }

    /// <summary>
    /// Stops loading. What is loaded stays; what is not waits again, from its beginning, for the next <see cref="Start"/>.
    /// <see cref="Completed"/> is not raised.
    /// </summary>
    public void Cancel()
    {
        Run? run;
        lock (_gate)
            run = CancelCore();

        run?.End.TrySetCanceled();
    }

    /// <summary>
    /// Takes an item out, in whatever state it is: it is no longer fetched, counted or found, and its memory is free as soon as
    /// nobody reads from it.
    /// </summary>
    /// <param name="name">The name of the item.</param>
    /// <returns><see langword="false"/> if there is no such item.</returns>
    public bool Remove(string name)
    {
        Run? ended;
        lock (_gate)
        {
            if (Find(name) is not { } item)
                return false;

            item.Reset();
            _items.Remove(item);
            _byName.Remove(item.Key);
            _files.Take(name);
            Pump();
            ended = TakeEndedRun();
        }

        Finish(ended);
        return true;
    }

    /// <summary>
    /// Gives the bytes of a loaded item to the game, which frees them here: <see cref="GameFiles"/> does not find them any more.
    /// The item still counts as loaded.
    /// </summary>
    /// <param name="name">The name of the item.</param>
    /// <returns>The bytes; <see langword="null"/> if they are not here.</returns>
    public byte[]? TakeBytes(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return _files.Take(name);
    }

    /// <summary>Stops loading and takes every item out, which frees the memory. The loader can be used again.</summary>
    public void Clear()
    {
        Run? run;
        lock (_gate)
        {
            run = CancelCore();
            _items.Clear();
            _byName.Clear();
            _files.Clear();
            GameFiles.TakeAway(_files);
        }

        run?.End.TrySetCanceled();
    }

    /// <summary>Does what <see cref="Clear"/> does, for good. Keep the loader as long as its files are needed.</summary>
    public void Dispose()
    {
        lock (_gate)
            _isDisposed = true;
        Clear();
    }

    // Callers hold _gate, and tell those that wait for the run afterwards.
    private Run? CancelCore()
    {
        Run? run = _run;
        _run = null;
        foreach (Item item in _items)
        {
            if (item.State == GameFileLoadState.Loading)
                item.Reset();
        }

        return run;
    }

    private bool AddItem(string name, Func<GameFileRequest, ValueTask<byte[]>> fetch, long? bytesExpected)
    {
        GameFileName.Check(name, nameof(name));
        if (bytesExpected is < 0)
            throw new ArgumentOutOfRangeException(nameof(bytesExpected), bytesExpected, "The size must not be negative.");

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            var item = new Item(name, fetch, bytesExpected);
            if (!_byName.TryAdd(item.Key, item))
                return false;

            _items.Add(item);
            Pump();
            return true;
        }
    }

    // The run that loads now or begins; null if nothing waits.
    private Run? Begin(IProgress<GameFileLoadProgress>? progress)
    {
        Run? run;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_run is null && !Measure().IsComplete)
            {
                _run = new Run();
                GameFiles.PutInFront(_files);
            }

            run = _run;
            if (progress is not null)
                run?.Listeners.Add(progress);
            Pump();
        }

        if (run is null)
            progress?.Report(Progress);
        else if (progress is not null)
            Tell(run);
        return run;
    }

    // Callers hold _gate. Gives the next waiting items to the thread pool, as many as may run at once.
    private void Pump()
    {
        if (_run is null)
            return;

        int count = _items.FindAll(static item => item.State == GameFileLoadState.Loading).Count;
        foreach (Item item in _items)
        {
            if (count >= _maximumAtOnce)
                return;

            if (item.State != GameFileLoadState.Waiting)
                continue;

            CancellationTokenSource attempt = item.Begin();
            _ = Task.Run(() => LoadAsync(item, attempt), CancellationToken.None);
            count++;
        }
    }

    private async Task LoadAsync(Item item, CancellationTokenSource attempt)
    {
        byte[]? bytes = null;
        Exception? error = null;
        try
        {
            var request = new GameFileRequest(item.Name, (received, expected) => Report(item, attempt, received, expected), attempt.Token);
            bytes = await item.Fetch(request).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"The game gave nothing for the file \"{item.Name}\".");
        }
        catch (Exception ex)
        {
            error = ex;
        }

        Run? run;
        Run? ended;
        lock (_gate)
        {
            // Cancelled or taken out meanwhile; the item can even be loading anew.
            if (item.Attempt != attempt)
                return;

            if (bytes is not null)
                _files.Put(item.Name, bytes);
            item.End(bytes, error);
            Pump();
            run = _run;
            ended = TakeEndedRun();
        }

        if (error is not null)
            Engine.Logger.LogWarning("The file {Name} could not be loaded: {Reason}", item.Name, error.Message);
        Tell(run);
        Finish(ended);
    }

    private void Report(Item item, CancellationTokenSource attempt, long received, long? expected)
    {
        Run? run;
        lock (_gate)
        {
            if (item.Attempt != attempt)
                return;

            item.Received = Math.Max(0, received);
            if (expected is >= 0)
                item.Expected = expected;

            long now = Environment.TickCount64;
            run = _run;
            if (run is null || now - run.LastReport < MillisecondsBetweenReports)
                return;

            run.LastReport = now;
        }

        Tell(run);
    }

    // Callers hold _gate. The run that has nothing left to do, once.
    private Run? TakeEndedRun()
    {
        if (_run is not { } run || !Measure().IsComplete)
            return null;

        _run = null;
        return run;
    }

    private void Finish(Run? ended)
    {
        if (ended is null)
            return;

        GameFileLoadProgress progress = Progress;
        try
        {
            Completed?.Invoke(this, progress);
        }
        catch (Exception ex)
        {
            Engine.Logger.LogError(ex, "A handler for the end of loading failed.");
        }

        ended.End.TrySetResult(progress);
    }

    // One after the other, and measured then: a listener is never told something older than before.
    private void Tell(Run? run)
    {
        if (run is null)
            return;

        lock (run.TellGate)
        {
            IProgress<GameFileLoadProgress>[] listeners;
            GameFileLoadProgress progress;
            lock (_gate)
            {
                listeners = [.. run.Listeners];
                progress = Measure();
            }

            foreach (IProgress<GameFileLoadProgress> listener in listeners)
            {
                try
                {
                    listener.Report(progress);
                }
                catch (Exception ex)
                {
                    Engine.Logger.LogError(ex, "A listener for the progress of loading failed.");
                }
            }
        }
    }

    // Callers hold _gate.
    private Item? Find(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return _byName.GetValueOrDefault(name.Normalize());
    }

    // Callers hold _gate. The sizes come from others, so that the sums must not run over.
    private GameFileLoadProgress Measure()
    {
        int done = 0;
        int failed = 0;
        double received = 0;
        double expected = 0;
        double finishedBytes = 0;
        double finishedItems = 0;
        bool isKnown = true;
        foreach (Item item in _items)
        {
            bool isFinished = item.State is GameFileLoadState.Loaded or GameFileLoadState.Failed;
            done += item.State == GameFileLoadState.Loaded ? 1 : 0;
            failed += item.State == GameFileLoadState.Failed ? 1 : 0;
            received += item.Received;
            if (item.Expected is not { } size)
            {
                isKnown = false;
                finishedItems += isFinished ? 1 : 0;
                continue;
            }

            double part = isFinished ? size : Math.Min(item.Received, size);
            expected += size;
            finishedBytes += part;
            finishedItems += isFinished ? 1 : size > 0 ? part / size : 0;
        }

        double fraction = _items.Count == 0 ? 1
            : isKnown && expected > 0 ? finishedBytes / expected
            : finishedItems / _items.Count;
        return new GameFileLoadProgress(done, failed, _items.Count, Math.Clamp(fraction, 0, 1), ToLong(received), isKnown ? ToLong(expected) : null);
    }

    private static long ToLong(double value) => value >= long.MaxValue ? long.MaxValue : (long)value;

    private static async ValueTask<byte[]> ReadAsync(Func<GameFileRequest, ValueTask<Stream>> open, GameFileRequest request)
    {
        Stream stream = await open(request).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The game gave no stream for the file \"{request.Name}\".");
        await using (stream.ConfigureAwait(false))
        {
            long? length = stream.CanSeek ? stream.Length - stream.Position : null;
            if (length is not null)
                request.Report(0, length);

            using var bytes = new MemoryStream((int)Math.Clamp(length ?? 0, 0, LargestFirstBuffer));
            var buffer = new byte[BufferBytes];
            int count;
            while ((count = await stream.ReadAsync(buffer, request.CancellationToken).ConfigureAwait(false)) > 0)
            {
                bytes.Write(buffer, 0, count);
                request.Report(bytes.Length);
            }

            return bytes.Length == bytes.Capacity ? bytes.GetBuffer() : bytes.ToArray();
        }
    }

    /// <summary>One time of loading, from a start to its end.</summary>
    private sealed class Run
    {
        internal TaskCompletionSource<GameFileLoadProgress> End { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal List<IProgress<GameFileLoadProgress>> Listeners { get; } = [];

        internal long LastReport { get; set; }

        internal Lock TellGate { get; } = new();
    }

    /// <summary>One file. Everything that changes is read and written under the lock of the loader.</summary>
    private sealed class Item(string name, Func<GameFileRequest, ValueTask<byte[]>> fetch, long? expected)
    {
        private Exception? _error;

        internal string Name { get; } = name;

        /// <summary>The name in the one form that compares equal on every system.</summary>
        internal string Key { get; } = name.Normalize();

        internal Func<GameFileRequest, ValueTask<byte[]>> Fetch { get; } = fetch;

        internal GameFileLoadState State { get; private set; }

        internal long Received { get; set; }

        internal long? Expected { get; set; } = expected;

        /// <summary>Stands for the running call of <see cref="Fetch"/>. What comes from an older one does not count.</summary>
        internal CancellationTokenSource? Attempt { get; private set; }

        internal CancellationTokenSource Begin()
        {
            State = GameFileLoadState.Loading;
            Attempt = new CancellationTokenSource();
            return Attempt;
        }

        internal void End(byte[]? bytes, Exception? error)
        {
            State = error is null ? GameFileLoadState.Loaded : GameFileLoadState.Failed;
            _error = error;
            Received = bytes?.LongLength ?? Received;
            Attempt = null;
        }

        /// <summary>Lets it wait again. A running call is told that nobody waits for it, without waiting for it.</summary>
        internal void Reset()
        {
            _ = Attempt?.CancelAsync();
            Attempt = null;
            State = GameFileLoadState.Waiting;
            _error = null;
            Received = 0;
        }

        internal GameFileLoadItem ToPublic() => new(Name, State, Received, Expected, _error);
    }
}
