namespace Campfire.Brix.Game.Play;

/// <summary>Something that happened in a step and is worth a sound or a line of text.</summary>
public enum GameEventKind
{
    /// <summary>A new game began.</summary>
    Started,

    /// <summary>A screen was opened or closed.</summary>
    ScreenChanged,

    /// <summary>The fox set down a paw.</summary>
    Step,

    /// <summary>The fox called its friends.</summary>
    Called,

    /// <summary>A lost friend answered the call.</summary>
    Answered,

    /// <summary>A lost friend heard the fox and made a sound by itself.</summary>
    Whimpered,

    /// <summary>A friend was found and follows the fox now.</summary>
    Found,

    /// <summary>A friend came home.</summary>
    CameHome,

    /// <summary>The fox took a piece of wood.</summary>
    WoodTaken,

    /// <summary>The fox put a piece of wood on the ground.</summary>
    WoodDropped,

    /// <summary>Wood was put on the fire.</summary>
    FireFed,

    /// <summary>The button for the wood was pressed, but there was nothing to do.</summary>
    NothingToDo,

    /// <summary>The fire is low.</summary>
    FireLow,

    /// <summary>All friends are home.</summary>
    Won,

    /// <summary>The fire went out.</summary>
    Lost,
}
