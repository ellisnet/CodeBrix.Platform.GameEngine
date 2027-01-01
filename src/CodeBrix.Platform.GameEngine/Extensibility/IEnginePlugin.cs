using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.GraphicsCore.Skia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Extensibility; //was previously: Gondwana.Extensibility;
/// <summary>
/// Defines lifecycle hooks for extending engine startup, simulation, rendering, and shutdown behavior.
/// </summary>
/// <remarks>
/// <para>
/// Implementations can register with <see cref="EnginePluginRegistry"/> to observe engine events
/// and run custom logic before or after key phases of engine execution.
/// </para>
/// <para>
/// Cycle hooks correspond to simulation updates, while frame-render hooks correspond to presentation
/// frames. In timer-driven mode, a single external <see cref="Engine.Tick"/> may execute zero or more
/// simulation cycles but no more than one rendered frame.
/// </para>
/// </remarks>
public interface IEnginePlugin
{
    /// <summary>
    /// Gets the display name of the plugin.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the plugin version string.
    /// </summary>
    string Version { get; }

    /// <summary>
    /// Called when the engine is initializing.
    /// </summary>
    /// <param name="engine">The engine being initialized.</param>
    void OnInitialize(Engine engine);

    /// <summary>
    /// Called before each simulation cycle.
    /// </summary>
    /// <param name="engine">The engine running the simulation cycle.</param>
    /// <param name="deltaSeconds">
    /// The simulation delta for this cycle, in seconds. In timer-driven mode this is the fixed-step
    /// duration; in the normal desktop loop it is the elapsed wall-clock time since the previous cycle.
    /// </param>
    void OnPreCycle(Engine engine, double deltaSeconds);

    /// <summary>
    /// Called before a frame is rendered.
    /// </summary>
    /// <param name="engine">The engine preparing to render.</param>
    /// <param name="deltaSeconds">The elapsed wall-clock time since the previous frame render, in seconds.</param>
    void OnPreFrameRender(Engine engine, double deltaSeconds);

    /// <summary>
    /// Called after a frame has been rendered.
    /// </summary>
    /// <param name="engine">The engine that rendered the frame.</param>
    /// <param name="deltaSeconds">The elapsed wall-clock time since the previous frame render, in seconds.</param>
    void OnPostFrameRender(Engine engine, double deltaSeconds);

    /// <summary>
    /// Called after each simulation cycle completes.
    /// </summary>
    /// <param name="engine">The engine that completed the simulation cycle.</param>
    /// <param name="deltaSeconds">
    /// The simulation delta for this cycle, in seconds. In timer-driven mode this is the fixed-step
    /// duration; in the normal desktop loop it is the elapsed wall-clock time since the previous cycle.
    /// </param>
    void OnPostCycle(Engine engine, double deltaSeconds);

    /// <summary>
    /// Called after all scene content for a surface has been drawn to the backbuffer canvas,
    /// but before the frame is finalised and presented to the display adapter.
    /// </summary>
    /// <param name="engine">The engine that rendered the frame.</param>
    /// <param name="host">
    /// The render surface host whose backbuffer canvas has just been fully populated.
    /// Cast to <see cref="RenderSurfaceHost{TBackbuffer}"/> if you need access to typed
    /// backbuffer properties.
    /// </param>
    /// <param name="canvas">
    /// The <see cref="GfxCanvas"/> for the backbuffer, ready to receive post-scene drawing
    /// (overlay effects, color grading, debug annotations, etc.).
    /// The canvas matrix is reset to identity and the clip covers the full surface.
    /// Callers must save and restore canvas state around any operations that change the
    /// matrix or clip region.
    /// </param>
    /// <remarks>
    /// <para>
    /// This hook fires on the engine thread, for CPU and GPU surfaces alike. In the normal desktop loop this
    /// is the engine background thread; in timer-driven mode it is the thread driving <see cref="Engine.Tick"/>.
    /// </para>
    /// <para>
    /// On a GPU surface the canvas records the frame, which is drawn later on another thread: it has no
    /// <see cref="GfxCanvas.Surface"/>, no pixels can be read from it, and an image that exists on the GPU only
    /// cannot be drawn on it. Do not keep the canvas.
    /// </para>
    /// <para>
    /// This hook is not called when a frame is skipped (scene not dirty) or when the
    /// surface has no configured views.
    /// </para>
    /// </remarks>
    void OnPostRenderCanvas(Engine engine, RenderSurfaceHostBase host, GfxCanvas canvas)
    {
    }

    /// <summary>
    /// Called when the engine is shutting down.
    /// </summary>
    /// <param name="engine">The engine being shut down.</param>
    void OnShutdown(Engine engine);
}
