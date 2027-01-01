using System;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="StepFeed{T}"/> and <see cref="StepPair{T}"/>.</summary>
public class StepFeedTests
{
    private sealed record State(int Number);

    [Fact]
    public void the_newest_pair_has_the_last_two_steps()
    {
        //Arrange
        var feed = new StepFeed<State>();
        feed.Newest.Should().BeNull();

        //Act
        feed.Publish(new State(1), 100, 0.02);
        feed.Publish(new State(2), new FixedUpdateStep(2, 0.02, 200, 0, 1));

        //Assert
        feed.Newest.Should().Be(new StepPair<State>(new State(1), new State(2), 200, 0.02));
    }

    [Fact]
    public void nothing_is_drawn_between_a_jump_and_the_step_before_it()
    {
        //Arrange
        var feed = new StepFeed<State>();
        feed.Publish(new State(1), 100, 0.02);

        //Act
        feed.Publish(new State(2), 200, 0.02, isJump: true);
        StepPair<State> jump = feed.Newest!;
        feed.Publish(new State(3), 300, 0.02);

        //Assert
        jump.Previous.Should().BeSameAs(jump.Current);
        feed.Newest!.Previous.Should().Be(new State(2));
    }

    [Fact]
    public void the_amount_goes_from_zero_to_one_in_one_step_and_stays_there()
    {
        //Arrange
        long second = HighResTimer.TicksPerSecond;
        var pair = new StepPair<State>(new State(1), new State(2), 1000, 0.5);

        //Act
        float[] amounts = [pair.AmountAt(0), pair.AmountAt(1000), pair.AmountAt(1000 + (second / 4)), pair.AmountAt(1000 + (second * 9))];

        //Assert
        amounts[0].Should().Be(0f);
        amounts[1].Should().Be(0f);
        amounts[2].Should().BeApproximately(0.5f, 1e-4f);
        amounts[3].Should().Be(1f);
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    public void a_step_without_a_length_is_shown_at_once(double length)
    {
        //Act
        float amount = new StepPair<State>(new State(1), new State(2), 1000, length).AmountAt(1000);

        //Assert
        amount.Should().Be(1f);
    }

    [Fact]
    public void a_state_that_is_shown_outside_the_steps_is_there_at_once()
    {
        //Arrange
        var feed = new StepFeed<State>();
        feed.Publish(new State(1), 100, 0.02);

        //Act
        feed.Show(new State(2));

        //Assert
        feed.Newest!.Previous.Should().Be(new State(2));
        feed.Newest.AmountNow().Should().Be(1f);
    }

    [Fact]
    public async Task a_reader_on_another_thread_always_sees_two_steps_that_follow_each_other()
    {
        //Arrange
        var feed = new StepFeed<State>();
        feed.Publish(new State(0), 0, 0.02);
        Task writer = Task.Run(
            () =>
            {
                for (int step = 1; step <= 200_000; step++)
                    feed.Publish(new State(step), step, 0.02);
            },
            TestContext.Current.CancellationToken);

        //Act
        int wrong = 0;
        while (!writer.IsCompleted)
        {
            StepPair<State> pair = feed.Newest!;
            if (pair.Current.Number > 0 && (pair.Previous.Number != pair.Current.Number - 1 || pair.Tick != pair.Current.Number))
                wrong++;
        }

        await writer;

        //Assert
        wrong.Should().Be(0);
    }
}
