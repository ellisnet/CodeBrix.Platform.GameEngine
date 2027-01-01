namespace Campfire.Brix.Game.Play;

/// <summary>What the display suggests right now.</summary>
public enum GameHint
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>The fox stands at a piece of wood and can take it.</summary>
    TakeWood,

    /// <summary>The fox stands at a piece of wood but carries as much as it can.</summary>
    HandsFull,

    /// <summary>The fox stands at the fire with wood that the fire can use.</summary>
    FeedFire,

    /// <summary>The fox stands at the fire with wood, but the fire is as strong as it gets.</summary>
    FireIsStrong,

    /// <summary>The fire is low and the fox carries wood.</summary>
    BringWood,

    /// <summary>The fire is low and the fox carries no wood.</summary>
    FindWood,

    /// <summary>Friends follow the fox and should be led to the camp.</summary>
    LeadHome,

    /// <summary>The player has not called the friends for a while.</summary>
    CallFriends,
}
