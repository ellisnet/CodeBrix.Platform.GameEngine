using System.Runtime.CompilerServices;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>The glow layer that all effects of one graphics device share, so that a new effect costs next to nothing.</summary>
internal sealed class SharedGlows
{
    private static readonly ConditionalWeakTable<GraphicsContext, SharedGlows> All = [];

    private readonly GraphicsContext _graphics;
    private int _users;

    private SharedGlows(GraphicsContext graphics)
    {
        _graphics = graphics;
        Layer = new GlowLayer(graphics, 1024) { NearFade = new GlowNearFade() };
    }

    /// <summary>Gets the layer. Each effect begins and ends it for itself.</summary>
    public GlowLayer Layer { get; }

    /// <summary>Gets the glows of a device. Each call needs a call of <see cref="Release"/>.</summary>
    public static SharedGlows Of(GraphicsContext graphics)
    {
        lock (All)
        {
            SharedGlows glows = All.GetValue(graphics, static owner => new SharedGlows(owner));
            glows._users++;
            return glows;
        }
    }

    /// <summary>Gives the glows back. The last user releases the layer.</summary>
    public void Release()
    {
        lock (All)
        {
            if (--_users > 0)
                return;

            All.Remove(_graphics);
            Layer.Dispose();
        }
    }
}
