using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using CodeBrix.Platform.GameEngine.Extensibility;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers <see cref="Engine.SimulationUpdating"/>: the time it carries in both loop modes, its place
/// in the cycle, and that paused time is not part of it.
/// </summary>
public class EngineSimulationUpdatingTests : IDisposable
{
    private readonly double _originalSampling = Engine.Instance.Configuration.SamplingTimeForCPS;

    /// <summary>Leaves the engine stopped for the other tests.</summary>
    public void Dispose()
    {
        if (Engine.Instance.IsPaused)
            Engine.Instance.Resume();
        if (Engine.Instance.IsRunning)
            Engine.Instance.StopAndWait();

        Engine.Instance.Configuration.SamplingTimeForCPS = _originalSampling;
        GC.SuppressFinalize(this);
    }

    private static void StartTimerDriven()
    {
        // The configuration is set after the start, because the first start replaces it.
        Engine.Instance.StartTimerDriven(new SynchronizationContext());
        Engine.Instance.Configuration.SamplingTimeForCPS = 0;
    }

    private static void TickFor(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Thread.Sleep(20);
            Engine.Instance.Tick();
        }
    }

    [Fact]
    public void Timer_driven_ticks_raise_it_once_for_every_step_with_the_length_of_the_step()
    {
        //Arrange
        var deltas = new ConcurrentQueue<double>();
        int cycles = 0;
        Action onCycle = () => cycles++;
        Engine.Instance.SimulationUpdating += deltas.Enqueue;
        Engine.Instance.BeforeBackgroundTasksExecute += onCycle;

        try
        {
            //Act
            StartTimerDriven();
            double stepSeconds = 1.0 / Engine.Instance.Configuration.TimerDrivenSimulationRate;
            TickFor(10);

            //Assert
            deltas.Should().NotBeEmpty();
            deltas.Count.Should().Be(cycles);
            deltas.Should().OnlyContain(delta => Math.Abs(delta - stepSeconds) < 0.0001);
        }
        finally
        {
            Engine.Instance.SimulationUpdating -= deltas.Enqueue;
            Engine.Instance.BeforeBackgroundTasksExecute -= onCycle;
        }
    }

    [Fact]
    public void It_comes_before_the_plugins_and_the_background_tasks_with_the_time_the_plugins_get()
    {
        //Arrange
        var order = new ConcurrentQueue<(string Name, double Delta)>();
        Action<double> onUpdating = delta => order.Enqueue(("updating", delta));
        Action onBackground = () => order.Enqueue(("background", 0));
        var plugin = new RecordingPlugin(delta => order.Enqueue(("plugin", delta)));
        EnginePluginRegistry.Register(plugin);
        Engine.Instance.SimulationUpdating += onUpdating;
        Engine.Instance.BeforeBackgroundTasksExecute += onBackground;

        try
        {
            //Act
            StartTimerDriven();
            TickFor(5);

            //Assert
            var first = order.Take(3).ToArray();
            first.Select(entry => entry.Name).Should().Equal("updating", "plugin", "background");
            first[1].Delta.Should().Be(first[0].Delta);
        }
        finally
        {
            Engine.Instance.SimulationUpdating -= onUpdating;
            Engine.Instance.BeforeBackgroundTasksExecute -= onBackground;
            EnginePluginRegistry.Unregister(plugin);
        }
    }

    [Fact]
    public void The_times_of_the_engine_loop_add_up_to_the_running_time_without_the_paused_time()
    {
        //Arrange
        double total = 0;
        Action<double> onUpdating = delta => total += delta;
        Engine.Instance.SimulationUpdating += onUpdating;

        try
        {
            //Act
            var running = Stopwatch.StartNew();
            Engine.Instance.Start(new SynchronizationContext());
            Thread.Sleep(200);
            Engine.Instance.Pause();
            Thread.Sleep(1500);
            Engine.Instance.Resume();
            Thread.Sleep(200);
            Engine.Instance.StopAndWait();
            running.Stop();

            //Assert
            total.Should().BeGreaterThan(0.2);
            total.Should().BeLessThan(running.Elapsed.TotalSeconds - 1.2);
        }
        finally
        {
            Engine.Instance.SimulationUpdating -= onUpdating;
        }
    }

    private sealed class RecordingPlugin(Action<double> onPreCycle) : IEnginePlugin
    {
        public string Name => "Recording";

        public string Version => "test";

        public void OnInitialize(Engine engine)
        {
        }

        public void OnPreCycle(Engine engine, double deltaSeconds) => onPreCycle(deltaSeconds);

        public void OnPreFrameRender(Engine engine, double deltaSeconds)
        {
        }

        public void OnPostFrameRender(Engine engine, double deltaSeconds)
        {
        }

        public void OnPostCycle(Engine engine, double deltaSeconds)
        {
        }

        public void OnShutdown(Engine engine)
        {
        }
    }
}
