namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>How the commands of a draw list are blended with what is under them.</summary>
public enum DrawBlendMode
{
    /// <summary>A command covers what is under it, as far as its alpha says. Every list starts with it.</summary>
    Alpha = 0,

    /// <summary>The color, times its alpha, is added: light and glow.</summary>
    Additive = 1,

    /// <summary>
    /// What is under a command is multiplied by its color: darkness and shade. The alpha of a color and of a command does not
    /// weaken it (use a lighter color); where a picture is transparent, what is under it stays. A command with alpha 0 draws
    /// nothing, as in the other modes.
    /// </summary>
    Multiply = 2,
}
