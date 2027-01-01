using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Rendering;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Validates who owns a recorded frame between the engine thread and the thread that draws it.
/// </summary>
public class RenderFrameMailboxTests
{
    [Fact]
    public void the_newest_frame_is_handed_over_and_an_untaken_one_is_disposed()
    {
        //Arrange
        using var mailbox = new RenderFrameMailbox();
        var older = NewFrame(1);
        var newer = NewFrame(2);

        //Act
        Publish(mailbox, older);
        Publish(mailbox, newer);
        var taken = mailbox.TryAcquire(null);

        //Assert
        taken!.Frame.Should().BeSameAs(newer);
        older.IsDisposed.Should().BeTrue();
        newer.IsDisposed.Should().BeFalse();
        mailbox.Counters.Should().Be((2L, 1L, 1));
        mailbox.Release(taken);
    }

    [Fact]
    public void the_consumer_keeps_its_frame_until_it_takes_a_newer_one()
    {
        //Arrange
        using var mailbox = new RenderFrameMailbox();
        var first = NewFrame(1);
        var second = NewFrame(2);
        Publish(mailbox, first);
        var held = mailbox.TryAcquire(null);

        //Act
        var nothingNewer = mailbox.TryAcquire(held);
        var firstStillAlive = !first.IsDisposed;
        Publish(mailbox, second);
        var next = mailbox.TryAcquire(held);

        //Assert
        nothingNewer.Should().BeNull();
        firstStillAlive.Should().BeTrue();
        next!.Frame.Should().BeSameAs(second);
        first.IsDisposed.Should().BeTrue();
        mailbox.Release(next);
        second.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void a_stalled_consumer_never_stops_the_producer()
    {
        //Arrange
        using var mailbox = new RenderFrameMailbox();
        Publish(mailbox, NewFrame(0));
        var held = mailbox.TryAcquire(null);

        //Act
        for (int i = 1; i <= 100; i++)
            Publish(mailbox, NewFrame(i));

        //Assert
        mailbox.Counters.Should().Be((101L, 99L, 2));
        mailbox.TryAcquire(held)!.Frame!.ProducedTick.Should().Be(100);
    }

    [Fact]
    public void a_retained_frame_outlives_its_replacement_and_the_mailbox()
    {
        //Arrange
        using var mailbox = new RenderFrameMailbox();
        var frame = NewFrame(1);
        Publish(mailbox, frame);

        //Act
        var retained = mailbox.RetainNewest();
        Publish(mailbox, NewFrame(2));
        mailbox.Dispose();

        //Assert
        retained.Should().BeSameAs(frame);
        frame.IsDisposed.Should().BeFalse();
        frame.Replay(NullCanvas());
        retained!.Dispose();
        frame.IsDisposed.Should().BeTrue();
        Action replay = () => frame.Replay(NullCanvas());
        replay.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void closing_disposes_the_waiting_frame_and_leaves_the_others_to_their_owners()
    {
        //Arrange
        var mailbox = new RenderFrameMailbox();
        var shown = NewFrame(1);
        var waiting = NewFrame(2);
        var recorded = NewFrame(3);
        Publish(mailbox, shown);
        var held = mailbox.TryAcquire(null);
        Publish(mailbox, waiting);
        var building = mailbox.TryBeginBuild();

        //Act
        mailbox.Dispose();
        var shownWhileClosed = !shown.IsDisposed;
        mailbox.Publish(building!, recorded);
        mailbox.Release(held!);

        //Assert
        waiting.IsDisposed.Should().BeTrue();
        shownWhileClosed.Should().BeTrue();
        recorded.IsDisposed.Should().BeTrue();
        shown.IsDisposed.Should().BeTrue();
        mailbox.TryBeginBuild().Should().BeNull();
        mailbox.Counters.InUse.Should().Be(0);
    }

    [Fact]
    public void a_second_producer_or_consumer_is_refused()
    {
        //Arrange
        using var mailbox = new RenderFrameMailbox();
        Publish(mailbox, NewFrame(1));
        var held = mailbox.TryAcquire(null);
        Publish(mailbox, NewFrame(2));
        mailbox.TryBeginBuild();

        //Act
        Action build = () => mailbox.TryBeginBuild();
        Action acquire = () => mailbox.TryAcquire(null);

        //Assert
        build.Should().Throw<InvalidOperationException>();
        acquire.Should().Throw<InvalidOperationException>();
        mailbox.Release(held!);
    }

    [Fact]
    public async Task no_frame_leaks_and_none_is_disposed_in_use_with_every_thread_at_full_speed()
    {
        //Arrange - a producer, a consumer that draws every frame it gets twice, and a third thread that
        //  retains the newest one, the way a pause does
        var mailbox = new RenderFrameMailbox();
        var frames = new ConcurrentBag<RenderFrameSnapshot>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        long taken = 0;
        long outOfOrder = 0;

        //Act
        var producer = Task.Run(() =>
        {
            for (long i = 1; !stop.IsCancellationRequested; i++)
            {
                var frame = NewFrame(i);
                frames.Add(frame);
                Publish(mailbox, frame);
            }
        }, TestContext.Current.CancellationToken);

        var consumer = Task.Run(() =>
        {
            using var target = NewTarget();
            RenderFrameMailbox.Slot? held = null;
            long last = 0;

            while (!stop.IsCancellationRequested)
            {
                if (mailbox.TryAcquire(held) is { } newer)
                {
                    held = newer;
                    taken++;

                    if (held.Frame!.ProducedTick <= last)
                        outOfOrder++;

                    last = held.Frame.ProducedTick;
                }

                held?.Frame!.Replay(target.Canvas);
                held?.Frame!.Replay(target.Canvas);
            }

            if (held is not null)
                mailbox.Release(held);
        }, TestContext.Current.CancellationToken);

        var capturer = Task.Run(() =>
        {
            using var target = NewTarget();

            while (!stop.IsCancellationRequested)
            {
                using var frame = mailbox.RetainNewest();
                frame?.Replay(target.Canvas);
            }
        }, TestContext.Current.CancellationToken);

        await Task.WhenAll(producer, consumer, capturer);
        mailbox.Dispose();

        //Assert - Replay throws on a disposed frame, so reaching this point means there was none.
        taken.Should().BeGreaterThan(0);
        outOfOrder.Should().Be(0);
        frames.Count(frame => !frame.IsDisposed).Should().Be(0);
        mailbox.Counters.InUse.Should().Be(0);
    }

    private static void Publish(RenderFrameMailbox mailbox, RenderFrameSnapshot frame)
        => mailbox.Publish(mailbox.TryBeginBuild()!, frame);

    private static RenderFrameSnapshot NewFrame(long tick)
    {
        using var recorder = new GfxPictureRecorder();
        recorder.BeginRecording(new GfxRect(0, 0, 4, 4)).Clear(GfxColors.Red);
        return new RenderFrameSnapshot(recorder.EndRecording(), tick, 4, 4);
    }

    private static GfxSurface NewTarget()
        => GfxSurface.Create(new GfxImageInfo(4, 4, GfxColorType.Bgra8888, GfxAlphaType.Premul));

    private static GfxCanvas NullCanvas() => new GfxPictureRecorder().BeginRecording(new GfxRect(0, 0, 4, 4));
}
