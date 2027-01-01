using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>Logs each kind of mistake in a draw list once: a list is built many times a second.</summary>
internal static class DrawListWarnings
{
    private static readonly ConcurrentDictionary<string, byte> Said = new();

    public static void Once(string message)
    {
        if (Said.TryAdd(message, 0))
            Engine.Logger.LogWarning("{Message}", message);
    }
}
