using System.Linq;
using CodeBrix.GameEngine.Drawing.Direct.Particles;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>Validates <see cref="SeededRandom"/>, whose numbers must never change.</summary>
public class SeededRandomTests
{
    [Fact]
    public void the_numbers_of_a_seed_are_fixed()
    {
        //Arrange - values of the published SplitMix64 algorithm
        var random = new SeededRandom(42);

        //Act
        ulong[] numbers = [random.NextUInt64(), random.NextUInt64(), random.NextUInt64()];

        //Assert
        numbers.Should().Equal(0xbdd732262feb6e95, 0x28efe333b266f103, 0x47526757130f9f52);
        random.State.Should().Be(0xdaa66d2c7ddf7469);
        SeededRandom.FromInt32(-7).NextUInt64().Should().Be(0x5692161d100b05e5);
    }

    [Fact]
    public void the_kinds_of_numbers_are_taken_from_the_same_bits()
    {
        //Arrange
        var whole = new SeededRandom(42);
        var fraction = new SeededRandom(42);

        //Act
        int[] below = [whole.Below(10), whole.Below(10), whole.Below(10)];
        float single = fraction.NextSingle();
        double real = fraction.NextDouble();

        //Assert
        below.Should().Equal(3, 1, 8);
        single.Should().Be(0.7415648698806763f);
        real.Should().Be(0.1599103928769201);
    }

    [Fact]
    public void a_range_is_kept_and_odd_ends_are_allowed()
    {
        //Arrange
        var random = new SeededRandom();

        //Act
        var numbers = Enumerable.Range(0, 2000).Select(_ => random.Range(5f, -5f)).ToArray();
        var gaussian = Enumerable.Range(0, 2000).Select(_ => random.GaussianRange(10f, 20f, 0.45f)).ToArray();

        //Assert
        numbers.All(n => n is >= -5f and <= 5f).Should().BeTrue();
        gaussian.All(n => n is >= 10f and <= 20f).Should().BeTrue();
        random.Range(float.NaN, 2f).Should().Be(2f);
        random.Below(0).Should().Be(0);
        random.GaussianRange(1f, 3f, 0f).Should().Be(2f);
    }

    [Fact]
    public void a_generator_goes_on_from_a_saved_state()
    {
        //Arrange
        var random = new SeededRandom(5);
        random.NextUInt64();
        var loaded = new SeededRandom { State = random.State };

        //Act
        ulong next = loaded.NextUInt64();

        //Assert
        next.Should().Be(random.NextUInt64());
    }
}
