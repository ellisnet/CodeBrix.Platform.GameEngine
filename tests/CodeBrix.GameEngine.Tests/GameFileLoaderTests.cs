using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="GameFileLoader"/> with a fetch function that the test answers itself: progress, failures, cancelling,
/// and that <see cref="GameFiles"/> finds what was loaded.
/// </summary>
public class GameFileLoaderTests : IDisposable
{
    private readonly IGameFileSource _before = GameFiles.Source;
    private readonly GameFileLoader _loader = new();
    private readonly Server _server = new();

    /// <summary>Gives the game one file of its own.</summary>
    public GameFileLoaderTests() => GameFiles.Source = new OwnFiles();

    /// <summary>Gives the game its own files back.</summary>
    public void Dispose()
    {
        _loader.Dispose();
        GameFiles.Source = _before;
        GC.SuppressFinalize(this);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static void Until(Func<bool> reached) =>
        SpinWait.SpinUntil(reached, TimeSpan.FromSeconds(20)).Should().BeTrue();

    [Fact]
    public async Task Loaded_files_are_found_by_name()
    {
        //Arrange
        _loader.Add("Levels/one.txt", _server.Fetch);
        _loader.Add("Levels/deep/two.txt", _ => new ValueTask<byte[]>("two"u8.ToArray()));

        //Act
        Task<GameFileLoadProgress> loading = _loader.LoadAsync(cancellationToken: Token);
        bool early = GameFiles.Exists("Levels/one.txt");
        _server.Answer("Levels/one.txt", "first");
        GameFileLoadProgress progress = await loading;

        //Assert
        early.Should().BeFalse();
        progress.Should().Be(new GameFileLoadProgress(2, 0, 2, 1, 8, null));
        GameFiles.ReadAllText("Levels/one.txt").Should().Be("first");
        GameFiles.ListFiles("Levels").Should().Equal("Levels/one.txt");
        GameFiles.ListFiles("").Should().Equal("own.txt");
        GameFiles.Exists("levels/one.txt").Should().BeFalse();
        using Stream stream = GameFiles.OpenRead("Levels/deep/two.txt");
        stream.CanSeek.Should().BeTrue();
        stream.CanWrite.Should().BeFalse();
    }

    [Fact]
    public async Task A_loaded_file_replaces_one_of_the_game_until_it_is_taken_out()
    {
        //Arrange
        _loader.Add("own.txt", _ => new ValueTask<byte[]>("newer"u8.ToArray()));

        //Act
        await _loader.LoadAsync(cancellationToken: Token);
        string loaded = GameFiles.ReadAllText("own.txt");
        IReadOnlyList<string> names = GameFiles.ListFiles("");
        bool removed = _loader.Remove("own.txt");

        //Assert
        loaded.Should().Be("newer");
        names.Should().Equal("own.txt");
        removed.Should().BeTrue();
        _loader.Remove("own.txt").Should().BeFalse();
        GameFiles.ReadAllText("own.txt").Should().Be("own");
        _loader.Progress.Total.Should().Be(0);
    }

    [Fact]
    public async Task A_file_of_the_game_can_be_loaded_by_its_name()
    {
        //Arrange
        _loader.Add("own.txt");
        _loader.Add("missing.txt");

        //Act
        await _loader.LoadAsync(cancellationToken: Token);
        GameFiles.Source = new NoFiles();

        //Assert
        GameFiles.ReadAllText("own.txt").Should().Be("own");
        _loader.Failures.Single().Name.Should().Be("missing.txt");
        _loader.Failures.Single().Error.Should().BeOfType<FileNotFoundException>();
        _loader.Items[0].Should().Be(new GameFileLoadItem("own.txt", GameFileLoadState.Loaded, 3, 3, null));
    }

    [Fact]
    public void Clear_and_dispose_leave_the_source_as_it_was()
    {
        //Arrange
        IGameFileSource own = GameFiles.Source;
        using var other = new GameFileLoader();
        foreach (GameFileLoader loader in new[] { _loader, other })
        {
            loader.Add("extra.txt", _ => new ValueTask<byte[]>(Encoding.UTF8.GetBytes(loader == other ? "b" : "a")));
            loader.Start();
            Until(() => !loader.IsRunning);
        }

        //Act
        IGameFileSource layered = GameFiles.Source;
        string first = GameFiles.ReadAllText("extra.txt");
        other.Dispose();
        string second = GameFiles.ReadAllText("extra.txt");
        GameFiles.Source = layered;
        _loader.Clear();

        //Assert
        first.Should().Be("b");
        second.Should().Be("a");
        GameFiles.Source.Should().BeSameAs(own);
        GameFiles.Exists("extra.txt").Should().BeFalse();
        ((Action)other.Start).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void The_progress_goes_by_bytes_when_all_sizes_are_known()
    {
        //Arrange
        _loader.Add("a", _server.Fetch, 300);
        _loader.Add("b", _server.Fetch, 100);

        //Act
        _loader.Start();
        _server.Wait("a").Report(150);
        GameFileLoadProgress half = _loader.Progress;
        _server.Answer("b", new byte[100]);
        Until(() => _loader.Progress.Done == 1);

        //Assert
        half.Should().Be(new GameFileLoadProgress(0, 0, 2, 150.0 / 400, 150, 400));
        _loader.Progress.Fraction.Should().Be(250.0 / 400);
        _loader.Progress.IsComplete.Should().BeFalse();
        _loader.IsRunning.Should().BeTrue();
    }

    [Fact]
    public void The_progress_goes_by_items_while_a_size_is_not_known()
    {
        //Arrange
        _loader.Add("a", _server.Fetch);
        _loader.Add("b", _server.Fetch);

        //Act
        _loader.Start();
        _server.Wait("a").Report(50);
        GameFileLoadProgress unknown = _loader.Progress;
        _server.Wait("a").Report(50, 100);
        GameFileLoadProgress oneKnown = _loader.Progress;
        _server.Wait("b").Report(900, 300);
        GameFileLoadProgress allKnown = _loader.Progress;

        //Assert
        unknown.Should().Be(new GameFileLoadProgress(0, 0, 2, 0, 50, null));
        oneKnown.Fraction.Should().Be(0.25);
        oneKnown.BytesExpected.Should().BeNull();
        allKnown.Fraction.Should().Be(350.0 / 400);
        allKnown.BytesExpected.Should().Be(400);
    }

    [Fact]
    public async Task A_stream_is_counted_and_closed()
    {
        //Arrange
        var content = new byte[300_000];
        new Random(1).NextBytes(content);
        var stream = new Download(content);
        _loader.AddStream("big.bin", request =>
        {
            request.Report(0, content.Length);
            return new ValueTask<Stream>(stream);
        });

        //Act
        GameFileLoadProgress progress = await _loader.LoadAsync(cancellationToken: Token);

        //Assert
        progress.BytesReceived.Should().Be(content.Length);
        progress.BytesExpected.Should().Be(content.Length);
        stream.IsClosed.Should().BeTrue();
        GameFiles.ReadAllBytes("big.bin").Should().Equal(content);
    }

    [Fact]
    public async Task A_web_server_is_read_through_the_client_of_the_game()
    {
        //Arrange
        using var http = new HttpClient(new WebServer()) { BaseAddress = new Uri("https://game.example/files/") };
        async ValueTask<Stream> Fetch(GameFileRequest request)
        {
            var answer = await http.GetAsync(request.Name, HttpCompletionOption.ResponseHeadersRead, request.CancellationToken);
            answer.EnsureSuccessStatusCode();
            request.Report(0, answer.Content.Headers.ContentLength);
            return await answer.Content.ReadAsStreamAsync(request.CancellationToken);
        }

        _loader.AddStream("Assets/there.bin", Fetch);
        _loader.AddStream("Assets/missing.bin", Fetch);

        //Act
        GameFileLoadProgress progress = await _loader.LoadAsync(cancellationToken: Token);

        //Assert
        progress.Done.Should().Be(1);
        GameFiles.ReadAllBytes("Assets/there.bin").Length.Should().Be(1000);
        _loader.Items[0].BytesExpected.Should().Be(1000);
        _loader.Failures.Single().Error.Should().BeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task Failures_are_collected_and_only_they_are_fetched_again()
    {
        //Arrange
        int completed = 0;
        _loader.Completed += (_, _) => Interlocked.Increment(ref completed);
        foreach (string name in new[] { "a", "b", "c" })
            _loader.Add(name, _server.Fetch);

        //Act
        Task<GameFileLoadProgress> loading = _loader.LoadAsync(cancellationToken: Token);
        _server.Fail("a", new IOException("404"));
        _server.Answer("b", "b");
        _server.Answer("c", (byte[])null!);
        GameFileLoadProgress first = await loading;
        IReadOnlyList<GameFileLoadItem> failures = _loader.Failures;
        int retried = _loader.Retry();
        _server.Answer("a", "a");
        _server.Answer("c", "c");
        Until(() => Volatile.Read(ref completed) == 2);

        //Assert
        first.Should().Be(new GameFileLoadProgress(1, 2, 3, 1, 1, null));
        first.IsComplete.Should().BeTrue();
        failures.Select(item => item.Name).Should().Equal("a", "c");
        failures[0].Error!.Message.Should().Be("404");
        retried.Should().Be(2);
        _server.Calls.Should().Be(5);
        _loader.Failures.Should().BeEmpty();
        _loader.Retry().Should().Be(0);
        _loader.Retry("a").Should().BeFalse();
        GameFiles.ReadAllText("a").Should().Be("a");
    }

    [Fact]
    public async Task Cancelling_keeps_what_is_loaded_and_a_start_goes_on_with_the_rest()
    {
        //Arrange
        _loader.Add("a", _server.Fetch);
        _loader.Add("b", _server.Fetch);
        Task<GameFileLoadProgress> loading = _loader.LoadAsync(cancellationToken: Token);
        _server.Answer("a", "a");
        GameFileRequest old = _server.Wait("b");
        old.Report(7);
        Until(() => _loader.Progress.Done == 1);

        //Act
        _loader.Cancel();
        GameFileLoadProgress cancelled = _loader.Progress;
        bool isRunning = _loader.IsRunning;
        Until(() => old.CancellationToken.IsCancellationRequested);
        _server.Answer("b", "too late");
        _loader.Start();
        _server.Answer("b", "b");
        Until(() => _loader.Progress.IsComplete);

        //Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => loading);
        cancelled.Should().Be(new GameFileLoadProgress(1, 0, 2, 0.5, 1, null));
        isRunning.Should().BeFalse();
        GameFiles.ReadAllText("b").Should().Be("b");
    }

    [Fact]
    public async Task The_token_of_the_caller_cancels()
    {
        //Arrange
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _loader.Add("a", _server.Fetch);
        Task<GameFileLoadProgress> loading = _loader.LoadAsync(cancellationToken: source.Token);
        GameFileRequest request = _server.Wait("a");

        //Act
        await source.CancelAsync();

        //Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => loading);
        Until(() => request.CancellationToken.IsCancellationRequested);
        _loader.Items[0].State.Should().Be(GameFileLoadState.Waiting);
    }

    [Fact]
    public void Only_so_many_are_fetched_at_the_same_time()
    {
        //Arrange
        _loader.MaximumAtOnce = 2;
        for (int i = 0; i < 5; i++)
            _loader.Add($"file{i}", _server.Fetch);

        //Act
        _loader.Start();
        _server.Wait("file1");
        int first = _loader.Items.Count(item => item.State == GameFileLoadState.Loading);
        _server.Answer("file0", "x");
        _server.Wait("file2");
        int next = _loader.Items.Count(item => item.State == GameFileLoadState.Loading);

        //Assert
        first.Should().Be(2);
        next.Should().Be(2);
        _loader.Items[3].State.Should().Be(GameFileLoadState.Waiting);
    }

    [Fact]
    public void An_item_that_is_taken_out_while_it_loads_ends_the_loading()
    {
        //Arrange
        _loader.Add("a", _server.Fetch);
        _loader.Start();
        GameFileRequest request = _server.Wait("a");

        //Act
        _loader.Remove("a");
        _server.Answer("a", "a");

        //Assert
        Until(() => request.CancellationToken.IsCancellationRequested);
        _loader.IsRunning.Should().BeFalse();
        GameFiles.Exists("a").Should().BeFalse();
    }

    [Fact]
    public async Task The_bytes_can_be_taken_over_by_the_game()
    {
        //Arrange
        _loader.Add("a", _ => new ValueTask<byte[]>([1, 2]));
        await _loader.LoadAsync(cancellationToken: Token);

        //Act
        byte[]? bytes = _loader.TakeBytes("a");

        //Assert
        bytes.Should().Equal(1, 2);
        _loader.TakeBytes("a").Should().BeNull();
        GameFiles.Exists("a").Should().BeFalse();
        _loader.Progress.Done.Should().Be(1);
    }

    [Fact]
    public async Task A_listener_is_told_the_start_and_the_end_and_never_something_older()
    {
        //Arrange
        var told = new Listener();
        for (int i = 0; i < 40; i++)
            _loader.Add($"file{i}", async request =>
            {
                await Task.Yield();
                return new byte[10];
            }, 10);

        //Act
        await _loader.LoadAsync(told, Token);

        //Assert
        told.Fractions.Should().BeInAscendingOrder();
        told.Fractions[^1].Should().Be(1);
    }

    [Fact]
    public async Task Without_anything_to_do_it_is_complete_at_once()
    {
        //Arrange
        var told = new Listener();

        //Act
        GameFileLoadProgress progress = await _loader.LoadAsync(told, Token);

        //Assert
        progress.Should().Be(new GameFileLoadProgress(0, 0, 0, 1, 0, 0));
        told.Fractions.Should().Equal(1.0);
    }

    [Fact]
    public void A_name_counts_once_and_follows_the_rules_for_files()
    {
        //Act
        bool first = _loader.Add("a", _server.Fetch);
        bool again = _loader.Add("a");
        Action outside = () => _loader.Add("../a", _server.Fetch);

        //Assert
        first.Should().BeTrue();
        again.Should().BeFalse();
        outside.Should().Throw<ArgumentException>();
        _server.Calls.Should().Be(0, "nothing is fetched before Start");
    }

    /// <summary>Answers a request when the test says so.</summary>
    private sealed class Server
    {
        private readonly ConcurrentDictionary<string, (GameFileRequest Request, TaskCompletionSource<byte[]> Answer)> _open = new();
        private int _calls;

        internal int Calls => Volatile.Read(ref _calls);

        internal ValueTask<byte[]> Fetch(GameFileRequest request)
        {
            var answer = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            Interlocked.Increment(ref _calls);
            _open[request.Name] = (request, answer);
            return new ValueTask<byte[]>(answer.Task);
        }

        internal GameFileRequest Wait(string name)
        {
            Until(() => _open.ContainsKey(name));
            return _open[name].Request;
        }

        internal void Answer(string name, string text) => Answer(name, Encoding.UTF8.GetBytes(text));

        internal void Answer(string name, byte[] bytes) => Take(name).SetResult(bytes);

        internal void Fail(string name, Exception error) => Take(name).SetException(error);

        private TaskCompletionSource<byte[]> Take(string name)
        {
            Wait(name);
            _open.TryRemove(name, out var open);
            return open.Answer;
        }
    }

    /// <summary>Has one file. Nothing goes through a network.</summary>
    private sealed class WebServer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(request.RequestUri!.AbsolutePath == "/files/Assets/there.bin"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[1000]) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    private sealed class Listener : IProgress<GameFileLoadProgress>
    {
        internal List<double> Fractions { get; } = [];

        public void Report(GameFileLoadProgress value) => Fractions.Add(value.Fraction);
    }

    private sealed class OwnFiles : IGameFileSource
    {
        public bool Exists(string name) => name == "own.txt";

        public Stream OpenRead(string name) =>
            Exists(name) ? new MemoryStream("own"u8.ToArray()) : throw new FileNotFoundException("No such file.", name);

        public IReadOnlyList<string> ListFiles(string folder) => folder.Length == 0 ? ["own.txt"] : [];
    }

    private sealed class NoFiles : IGameFileSource
    {
        public bool Exists(string name) => false;

        public Stream OpenRead(string name) => throw new FileNotFoundException("No such file.", name);
    }

    /// <summary>A stream as from a server: it cannot seek, does not know its length and gives what it has.</summary>
    private sealed class Download(byte[] content) : Stream
    {
        private int _position;

        internal bool IsClosed { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            count = Math.Min(Math.Min(count, 7_001), content.Length - _position);
            Array.Copy(content, _position, buffer, offset, count);
            _position += count;
            return count;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            IsClosed = true;
            base.Dispose(disposing);
        }
    }
}
