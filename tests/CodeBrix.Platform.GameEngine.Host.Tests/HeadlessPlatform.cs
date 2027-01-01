using System;
using System.Reflection;

namespace CodeBrix.GameEngine.Host.Tests;

//An application head normally registers the platform implementations and installs the dispatcher
//overrides at startup; a host-free test process has no head, so this does both, inertly. The recipe is
//the one CodeBrix.Platform's own add-in suites use (their DispatcherInitializer.cs). Reflection is used
//deliberately: a test-only concern should not widen the framework's internal surface.

/// <summary>
/// Lets the pointer-input tests build real elements (a panel and the surface inside it) and raise real
/// routed events on them in a test process with no application head.
/// </summary>
/// <remarks>
/// Every thread reports that it has dispatcher access, and dispatched work runs inline - the right
/// semantic for synchronous unit tests that assert on immediate effects.
/// </remarks>
internal static class HeadlessPlatform
{
    /// <summary>
    /// The test collection every class that builds elements belongs to. The framework's UI state is
    /// single-threaded by design, so those classes must not run in parallel with each other.
    /// </summary>
    internal const string CollectionName = "Headless platform UI";

    private static readonly object Gate = new();
    private static bool _initialized;
    private static bool _textLayoutInitialized;

    /// <summary>
    /// Registers the platform implementations and the inline dispatcher once per process.
    /// </summary>
    internal static void EnsureInitialized()
    {
        lock (Gate)
        {
            if (_initialized)
                return;

            var bootstrapType = Type.GetType("CodeBrix.Platform.UI.Desktop.DesktopPlatformBootstrap, CodeBrix.Platform.UI");
            var ensureRegistered = bootstrapType?.GetMethod("EnsureRegistered", BindingFlags.NonPublic | BindingFlags.Static);
            if (ensureRegistered is null)
            {
                throw new InvalidOperationException(
                    "Could not find DesktopPlatformBootstrap.EnsureRegistered in CodeBrix.Platform.UI. The test "
                    + "project's platform bootstrap needs updating to match the framework.");
            }

            ensureRegistered.Invoke(null, null);

            var dispatcherType = Type.GetType(
                "CodeBrix.Platform.UI.Dispatching.Desktop.DispatcherPumpDesktopPlatform, CodeBrix.Platform.UI.Dispatching");
            var hasAccessField = dispatcherType?.GetField(
                "HasThreadAccessOverride", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            var dispatchField = dispatcherType?.GetField(
                "DispatchOverride", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (hasAccessField is null || dispatchField is null)
            {
                throw new InvalidOperationException(
                    "Could not find DispatcherPumpDesktopPlatform.HasThreadAccessOverride/DispatchOverride in "
                    + "CodeBrix.Platform.UI.Dispatching. The test project's dispatcher bootstrap needs updating "
                    + "to match the framework.");
            }

            if (hasAccessField.GetValue(null) is null)
                hasAccessField.SetValue(null, (Func<bool>)(static () => true));

            if (dispatchField.GetValue(null) is null)
            {
                // DispatchOverride is Action<Action, NativeDispatcherPriority>; the enum is internal,
                // so the delegate is bound through a generic method instantiated with it.
                var priorityType = dispatchField.FieldType.GetGenericArguments()[1];
                var dispatchMethod = typeof(HeadlessPlatform)
                    .GetMethod(nameof(DispatchInline), BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(priorityType);
                dispatchField.SetValue(null, Delegate.CreateDelegate(dispatchField.FieldType, dispatchMethod));
            }

            _initialized = true;
        }
    }

    /// <summary>
    /// Loads the Unicode library that the text layout needs, which the application head does otherwise. Only tests
    /// that measure texts call it. On Linux it is the library of the system; elsewhere it comes with a head.
    /// </summary>
    internal static void EnsureTextLayout()
    {
        EnsureInitialized();
        lock (Gate)
        {
            if (_textLayoutInitialized)
                return;

            var icu = Type.GetType("Microsoft.UI.Xaml.Documents.UnicodeText+ICU, CodeBrix.Platform.UI");
            var setDataAssembly = icu?.GetMethod("SetDataAssembly", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (setDataAssembly is null)
            {
                throw new InvalidOperationException(
                    "Could not find UnicodeText+ICU.SetDataAssembly in CodeBrix.Platform.UI. The test project's text "
                    + "bootstrap needs updating to match the framework.");
            }

            setDataAssembly.Invoke(null, [typeof(HeadlessPlatform).Assembly]);
            _textLayoutInitialized = true;
        }
    }

    private static void DispatchInline<TPriority>(Action action, TPriority priority) => action();
}
