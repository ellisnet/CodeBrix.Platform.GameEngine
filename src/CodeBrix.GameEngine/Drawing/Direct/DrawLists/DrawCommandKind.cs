namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>What a <see cref="DrawCommand"/> draws, or what it changes for the commands after it.</summary>
public enum DrawCommandKind
{
    /// <summary>A picture fitted into a box centred on a point.</summary>
    Image = 0,

    /// <summary>A rectangle centred on a point, filled and/or outlined, optionally with rounded corners.</summary>
    Rectangle = 1,

    /// <summary>A circle centred on a point, filled and/or outlined.</summary>
    Circle = 2,

    /// <summary>One line of text, anchored at a point.</summary>
    Text = 3,

    /// <summary>An ellipse centred on a point, filled and/or outlined.</summary>
    Ellipse = 4,

    /// <summary>A straight line between two points.</summary>
    Line = 5,

    /// <summary>One open line through several points.</summary>
    Polyline = 6,

    /// <summary>A polygon, filled and/or outlined.</summary>
    Polygon = 7,

    /// <summary>A paragraph wrapped in a box.</summary>
    TextBox = 8,

    /// <summary>Later commands are drawn through a transform, inside the ones already pushed.</summary>
    PushTransform = 9,

    /// <summary>Undoes the last <see cref="PushTransform"/>.</summary>
    PopTransform = 10,

    /// <summary>Later commands are clipped to a rectangle, and to the clips already pushed.</summary>
    PushClip = 11,

    /// <summary>Undoes the last <see cref="PushClip"/>.</summary>
    PopClip = 12,

    /// <summary>Later commands are blended in another way.</summary>
    SetBlend = 13,

    /// <summary>Later commands are drawn into a render target.</summary>
    BeginTarget = 14,

    /// <summary>Later commands are drawn where they were before the last <see cref="BeginTarget"/>.</summary>
    EndTarget = 15,
}
