using System;
using System.Collections.Generic;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Rendering.Backbuffers; //CodeBrix (not from Gondwana)

/// <summary>
/// Uploads the images a GPU frame draws, each once, and keeps them on the GPU within a memory budget.
/// </summary>
/// <remarks>
/// A <see cref="GfxGpuImageCache"/> holds a limited number of images and drops the oldest. A game that draws
/// more tiles than that in one frame would upload every one of them again in every frame, so this class
/// spreads the images over several of those caches ("pages") that are never filled up, and drops whole pages
/// that no recent frame has used.
/// </remarks>
internal sealed class GpuTextureCache : IDisposable
{
    /// <summary>The images one page takes. It must stay below what a <see cref="GfxGpuImageCache"/> holds.</summary>
    internal const int PageCapacity = 128;

    /// <summary>The memory the images may take before unused ones are dropped.</summary>
    internal const long DefaultBudgetBytes = 512L * 1024 * 1024;

    private sealed class Page
    {
        public readonly GfxGpuImageCache Cache = new();
        public readonly List<(uint Id, bool Mipmapped)> Keys = [];
        public long Bytes;
        public long LastUsedFrame;
    }

    private readonly Dictionary<(uint Id, bool Mipmapped), Page> _pageOf = [];
    private readonly List<Page> _pages = [];
    private readonly long _budgetBytes;
    private long _frame;

    public GpuTextureCache(long budgetBytes = DefaultBudgetBytes) => _budgetBytes = budgetBytes;

    /// <summary>The estimated memory of the images, in bytes.</summary>
    internal long Bytes { get; private set; }

    /// <summary>The number of pages.</summary>
    internal int PageCount => _pages.Count;

    /// <summary>The recorder's image provider. Skia calls it while a frame is drawn.</summary>
    /// <param name="recorder">The recorder.</param>
    /// <param name="image">The raster image, which is only lent.</param>
    /// <param name="mipmapped">Whether the smaller versions are needed too.</param>
    /// <returns>The image on the GPU, or <see langword="null"/>; Skia then leaves it out.</returns>
    public GfxImage Provide(GfxGpuRecorder recorder, GfxImage image, bool mipmapped)
    {
        try
        {
            return PageFor(image.UniqueId, image.Width, image.Height, mipmapped).Cache.FindOrCreate(recorder, image, mipmapped);
        }
        catch (Exception)
        {
            // Skia called this, and an exception must not cross its code.
            return null!;
        }
    }

    /// <summary>
    /// Finds the page an image is on, or gives it a place on one, and marks the page as used in this frame.
    /// </summary>
    internal GfxGpuImageCache PageCacheFor(uint id, int width, int height, bool mipmapped)
        => PageFor(id, width, height, mipmapped).Cache;

    private Page PageFor(uint id, int width, int height, bool mipmapped)
    {
        var key = (id, mipmapped);

        if (!_pageOf.TryGetValue(key, out var page))
        {
            page = _pages.Count > 0 && _pages[^1].Keys.Count < PageCapacity ? _pages[^1] : null;

            if (page is null)
            {
                page = new Page();
                _pages.Add(page);
            }

            var bytes = (long)width * height * 4;

            if (mipmapped)
                bytes = bytes * 4 / 3;

            page.Keys.Add(key);
            page.Bytes += bytes;
            Bytes += bytes;
            _pageOf.Add(key, page);
        }

        page.LastUsedFrame = _frame;
        return page;
    }

    /// <summary>
    /// Starts a new frame. When the images take more than they may, this drops the pages the previous frame
    /// did not use, and further ones when that is not enough. What a submitted frame still draws lives until
    /// the GPU is done with it.
    /// </summary>
    public void BeginFrame()
    {
        if (Bytes > _budgetBytes)
        {
            for (int i = _pages.Count - 1; i >= 0; i--)
            {
                if (_pages[i].LastUsedFrame < _frame)
                    Drop(i);
            }

            while (Bytes > _budgetBytes && _pages.Count > 0)
                Drop(_pages.Count - 1);
        }

        _frame++;
    }

    private void Drop(int index)
    {
        var page = _pages[index];
        _pages.RemoveAt(index);

        foreach (var key in page.Keys)
            _pageOf.Remove(key);

        Bytes -= page.Bytes;
        page.Cache.Dispose();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        while (_pages.Count > 0)
            Drop(_pages.Count - 1);
    }
}
