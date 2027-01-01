using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Assets; //was previously: Gondwana.Assets;
/// <summary>
/// Defines the types of assets that can be stored and managed by the engine.
/// </summary>
/// <remarks>This enumeration is used to categorize assets in <see cref="AssetsFile"/> and related asset management components.</remarks>
public enum AssetTypes
{
    /// <summary>
    /// Represents an image file type
    /// </summary>
    Image = 0,

    /// <summary>
    /// Represents the audio media type for <see cref="CodeBrix.Platform.GameEngine.Audio.AudioResourceManager"/>
    /// </summary>
    Audio = 1,

    /// <summary>
    /// Video; supported via platform-specific media players
    /// </summary>
    Video = 2,

    // 3 stays unused: it was the type "Cursor", which the engine never read. Bundles made with it
    // still load, see AssetsFileEntry.FromString.

    /// <summary>
    /// Specifies that the content type is a font.
    /// </summary>
    Font = 4,

    /// <summary>
    /// not currently supported
    /// </summary>
    Misc = 5,

    /// <summary>
    /// Represents a scalable vector graphic (SVG) asset.
    /// </summary>
    Svg = 6,

    /// <summary>
    /// Represents a tilesheet definition file (.gts) for <see cref="CodeBrix.Platform.GameEngine.Drawing.Tilesheets.GTS.TilesheetDefinition"/>.
    /// </summary>
    TilesheetDefinition = 7,

    /// <summary>
    /// A scene definition file; not currently supported. A bundle may carry such entries: they load
    /// and can be read back by type, but the engine does not interpret them.
    /// </summary>
    SceneDefinition = 8,

    /// <summary>
    /// An animation definition file; not currently supported. A bundle may carry such entries: they
    /// load and can be read back by type, but the engine does not interpret them.
    /// </summary>
    AnimationDefinition = 9,

    /// <summary>
    /// A sound definition file; not currently supported. A bundle may carry such entries: they load
    /// and can be read back by type, but the engine does not interpret them.
    /// </summary>
    AudioDefinition = 10,

    /// <summary>
    /// A sprite definition file; not currently supported. A bundle may carry such entries: they load
    /// and can be read back by type, but the engine does not interpret them.
    /// </summary>
    SpriteDefinition = 11
}
