using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Validates <see cref="EffectPlaces"/>.</summary>
public class EffectPlacesTests
{
    [Fact]
    public void places_can_be_replaced_moved_and_removed()
    {
        //Arrange
        var places = new EffectPlaces();
        places.Add(Vector3.One);

        //Act
        places.Set([Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);
        places[0] = Vector3.One;
        places.RemoveAt(1);

        //Assert
        places.Count.Should().Be(2);
        places.ToArray().Should().Equal(Vector3.One, Vector3.UnitZ);
    }

    [Fact]
    public void replacing_the_same_number_of_places_allocates_nothing()
    {
        //Arrange
        var places = new EffectPlaces();
        IReadOnlyList<Vector3> list = new List<Vector3> { Vector3.UnitX, Vector3.UnitY };
        places.Set(list);

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 50; round++)
            places.Set(list);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        //Assert
        allocated.Should().Be(0);
    }

    [Fact]
    public void replacing_the_places_with_themselves_keeps_them()
    {
        //Arrange
        var places = new EffectPlaces();
        places.Add(Vector3.UnitX);

        //Act
        places.Set(places);

        //Assert
        places.Count.Should().Be(1);
    }
}
