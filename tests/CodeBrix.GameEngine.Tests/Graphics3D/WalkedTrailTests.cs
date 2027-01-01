using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="WalkedTrail"/>.</summary>
public class WalkedTrailTests
{
    [Fact]
    public void a_follower_walks_round_the_corner_the_leader_took()
    {
        //Arrange
        var trail = new WalkedTrail(20f);
        trail.Restart(Vector2.Zero);
        for (float way = 0f; way <= 5f; way += 0.1f)
            trail.Add(new Vector2(way, 0f));
        for (float way = 0f; way <= 3f; way += 0.1f)
            trail.Add(new Vector2(5f, way));
        Vector2 leader = new(5f, 3f);

        //Act
        Vector2 near = trail.Behind(leader, 2f);
        Vector2 far = trail.Behind(leader, 5f);

        //Assert
        Vector2.Distance(near, new Vector2(5f, 1f)).Should().BeLessThan(0.1f);
        Vector2.Distance(far, new Vector2(3f, 0f)).Should().BeLessThan(0.2f);
        trail.Behind(leader, 0f).Should().Be(leader);
    }

    [Fact]
    public void a_way_that_is_too_short_ends_at_its_start()
    {
        //Arrange
        var trail = new WalkedTrail(5f);

        //Act
        Vector2 none = trail.Behind(Vector2.One, 3f);
        trail.Restart(Vector2.Zero);
        Vector2 start = trail.Behind(Vector2.One, 30f);

        //Assert
        none.Should().Be(Vector2.One);
        start.Should().Be(Vector2.Zero);
    }

    [Fact]
    public void the_promised_length_is_remembered_however_far_the_leader_goes()
    {
        //Arrange
        var trail = new WalkedTrail(6f);

        //Act
        float worst = 0f;
        for (int step = 0; step < 5000; step++)
        {
            Vector2 leader = new(step * 0.07f, 0f);
            trail.Add(leader);
            if (leader.X > 6f)
                worst = MathF.Max(worst, MathF.Abs(leader.X - 5.8f - trail.Behind(leader, 5.8f).X));
        }

        trail.Add(new Vector2(float.NaN, 0f));

        //Assert
        worst.Should().BeLessThan(0.01f);
        float.IsFinite(trail.Behind(Vector2.Zero, 1f).X).Should().BeTrue();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(float.NaN)]
    public void a_trail_without_a_length_is_refused(float length)
    {
        //Act
        Action create = () => _ = new WalkedTrail(length);

        //Assert
        create.Should().Throw<ArgumentOutOfRangeException>();
    }
}
