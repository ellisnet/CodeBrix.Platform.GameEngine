using System;
using System.Linq;
using CodeBrix.GameEngine.Input.Keyboard;
using SilverAssertions;
using Windows.System;
using Xunit;

namespace CodeBrix.GameEngine.Host.Tests;

/// <summary>
/// A saved control profile names its keys like <see cref="VirtualKey"/>. The table in the Core package cannot see that
/// type, so it is compared here.
/// </summary>
public class KeyProfileNamesTests
{
    [Fact]
    public void The_names_in_a_profile_are_those_of_the_platform_where_it_has_one()
    {
        //Arrange
        string[] platform = Enum.GetNames<VirtualKey>();

        //Act & Assert
        for (int code = 0; code < 512; code++)
        {
            if (KeyNames.GetProfileName(code) is not { } name)
                continue;

            if (Enum.IsDefined((VirtualKey)code))
                platform.Where(other => (int)Enum.Parse<VirtualKey>(other) == code).Should().Contain(name);
            else
                platform.Should().NotContain(name);
        }
    }
}
