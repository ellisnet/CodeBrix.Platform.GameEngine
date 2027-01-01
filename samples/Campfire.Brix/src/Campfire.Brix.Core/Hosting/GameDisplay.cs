using Campfire.Brix.Game.Play;

namespace Campfire.Brix.Hosting;

/// <summary>
/// What the display over the picture shows. Two of them are equal when they look the same, so the page is told only
/// when something changed.
/// </summary>
/// <param name="Phase">What the game is doing.</param>
/// <param name="FirePercent">The strength of the fire, from 0 to 100.</param>
/// <param name="FireText">The strength of the fire in words.</param>
/// <param name="IsFireLow">Whether the fire needs wood soon.</param>
/// <param name="WoodCarried">How many pieces of wood the fox carries.</param>
/// <param name="Friends">Where the friends are in their story: the five friends as one number, two bits for each.</param>
/// <param name="FriendsHome">How many friends are at the camp.</param>
/// <param name="Hint">What the player can do now.</param>
/// <param name="Message">What just happened.</param>
/// <param name="HelpText">How to open the instructions.</param>
/// <param name="CampDistance">How far away the camp is, in metres.</param>
/// <param name="CampAngle">Where the camp is, in degrees clockwise from straight ahead.</param>
public sealed record GameDisplay(
    GamePhase Phase,
    int FirePercent,
    string FireText,
    bool IsFireLow,
    int WoodCarried,
    int Friends,
    int FriendsHome,
    string Hint,
    string Message,
    string HelpText,
    int CampDistance,
    int CampAngle)
{
    /// <summary>Gets where a friend is in its story.</summary>
    /// <param name="kind">The friend.</param>
    /// <returns>The state.</returns>
    public FriendState StateOf(AnimalKind kind) => (FriendState)((Friends >> ((int)kind * 2)) & 3);
}
