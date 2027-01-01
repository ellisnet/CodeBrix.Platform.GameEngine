using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("CodeBrix.Platform.GameEngine.Host")]
[assembly: InternalsVisibleTo("CodeBrix.Platform.GameEngine.Host.Tests")]
[assembly: InternalsVisibleTo("CodeBrix.GameEngine.Tests")]
[assembly: InternalsVisibleTo("CodeBrix.Platform.GameEngine.GeneratedMusic.Tests")]

// The Host of the engine on Android, which is built in a repository of its own.
[assembly: InternalsVisibleTo("CodeBrix.Android.GameEngine")]
