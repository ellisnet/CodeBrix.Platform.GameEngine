using System;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Host.Rendering;

/// <summary>
/// Keeps the newest CPU-rendered frame of a canvas as a texture on the GPU its window is drawn with.
/// </summary>
/// <remarks>
/// The window would upload an ordinary image by itself, but it keeps what it uploaded: it would fill its
/// image memory with the frames of the game, and it would never notice that the pixels of an image it knows
/// were overwritten. All members belong to the UI thread.
/// </remarks>
internal sealed class WindowTexture : IDisposable
{
    private GfxGpuRecorder? _recorder;
    private GfxImage? _texture;
    private long _frameId;

    /// <summary>
    /// Returns what to draw on the window for a frame.
    /// </summary>
    /// <param name="recorder">
    /// The recorder of the frame being painted, or <see langword="null"/> when the window is drawn on the CPU.
    /// </param>
    /// <param name="frame">The raster image of the frame.</param>
    /// <param name="frameId">A number that is different for every frame.</param>
    /// <returns>The texture, or <paramref name="frame"/> itself when there is no GPU.</returns>
    public GfxImage For(GfxGpuRecorder? recorder, GfxImage frame, long frameId)
    {
        if (recorder is null)
        {
            Dispose();
            return frame;
        }

        if (_texture is null || _frameId != frameId || !ReferenceEquals(_recorder, recorder))
        {
            Dispose();
            _texture = frame.ToTextureImage(recorder);
            _recorder = recorder;
            _frameId = frameId;
        }

        return _texture ?? frame;
    }

    /// <summary>Gives up the texture. The next frame gets a new one.</summary>
    public void Dispose()
    {
        _texture?.Dispose();
        _texture = null;
        _recorder = null;
    }
}
