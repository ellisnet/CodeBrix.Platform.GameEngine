using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Drawing.Direct;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Sprites;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Rendering.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine; //was previously: Gondwana;
/// <summary>
/// Provides centralized access to all engine resource managers.
/// </summary>
public sealed class EngineManagers
{
    internal EngineManagers() { }

    /// <summary>
    /// Gets the registry of game asset providers, which supply assets from bundles, archives or
    /// folders and materialize them into the engine's own resource managers.
    /// </summary>
    public GameAssetProviderRegistry AssetProviders { get; } = GameAssetProviderRegistry.Instance;

    /// <summary>
    /// Gets the audio resource manager for loading and managing audio assets.
    /// </summary>
    public AudioResourceManager AudioResources { get; } = AudioResourceManager.Instance;

    /// <summary>
    /// Gets the registry holding the game's one active streaming music provider — the endless source
    /// <see cref="MusicManager.PlayStreaming"/> plays from.
    /// </summary>
    public StreamingMusicRegistry StreamingMusic { get; } = StreamingMusicRegistry.Instance;

    /// <summary>
    /// Gets the contacts of the collision step: which colliders touched.
    /// </summary>
    public CollisionManager Collisions { get; } = CollisionManager.Instance;

    /// <summary>
    /// Gets the direct drawing manager for immediate-mode rendering operations.
    /// </summary>
    public DirectDrawingManager DirectDrawings { get; } = DirectDrawingManager.Instance;

    /// <summary>
    /// Gets the font manager for loading and managing font resources.
    /// </summary>
    public FontManager Fonts { get; } = FontManager.Instance;

    /// <summary>
    /// Gets the sprite manager for managing sprite assets and rendering.
    /// </summary>
    public SpriteManager Sprites { get; } = SpriteManager.Instance;

    /// <summary>
    /// Gets the tilesheet registry for managing tilesheet resources.
    /// </summary>
    public TilesheetRegistry Tilesheets { get; } = TilesheetRegistry.Instance;

    /// <summary>
    /// Gets the SVG resource manager for loading and managing SVG assets.
    /// </summary>
    public SvgResourceManager SvgResources { get; } = SvgResourceManager.Instance;
}
