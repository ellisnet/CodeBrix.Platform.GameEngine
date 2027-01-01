using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Sprites;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// The example of the guide for smooth 2D movement between the fixed steps with <see cref="StepFeed{T}"/>.
/// </summary>
public class SmoothStepMovementTests : IDisposable
{
    private readonly Scene _scene = new();

    /// <summary>Clears the registries.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private sealed record BallState(Vector2 Position, Vector2 Velocity)
    {
        public BallState Step(float seconds) => this with { Position = Position + (Velocity * seconds) };
    }

    private sealed class SmoothBall(Sprite sprite, BallState start)
    {
        private readonly StepFeed<BallState> _feed = new();
        private BallState _state = start;

        public void OnFixedUpdate(FixedUpdateStep step)
        {
            _state = _state.Step((float)step.DeltaSeconds);
            _feed.Publish(_state, step);
        }

        public void OnBeforeFrameRender()
        {
            if (_feed.Newest is { } steps)
                Show(steps, steps.AmountNow());
        }

        public void ShowAt(long tick)
        {
            if (_feed.Newest is { } steps)
                Show(steps, steps.AmountAt(tick));
        }

        private void Show(StepPair<BallState> steps, float amount) =>
            sprite.SetPosition(Vector2.Lerp(steps.Previous.Position, steps.Current.Position, amount));
    }

    [Fact]
    public void a_sprite_is_shown_between_the_last_two_steps()
    {
        //Arrange
        var sprite = SpriteManager.Instance.CreateSprite(new SpriteTemplate(), _scene.AddLayer(20, 20, 32, 32), Vector2.Zero);
        var ball = new SmoothBall(sprite, new BallState(Vector2.Zero, new Vector2(10, 0)));
        long second = HighResTimer.TicksPerSecond;
        ball.OnFixedUpdate(new FixedUpdateStep(1, 0.1, second, 0, 1));
        ball.OnFixedUpdate(new FixedUpdateStep(2, 0.1, second + (second / 10), 0, 1));
        var shown = new List<float>();

        //Act
        foreach (int part in new[] { 0, 5, 10, 30 })
        {
            ball.ShowAt(second + (second / 10) + (second * part / 100));
            shown.Add(MathF.Round(sprite.GetPosition().X, 3));
        }

        ball.OnBeforeFrameRender();

        //Assert
        shown.Should().Equal(1f, 1.5f, 2f, 2f);
    }
}
