using System;
using System.IO;
using System.Text;

namespace CodeBrix.GameEngine.Serialization; //CodeBrix (not from Gondwana)

/// <summary>
/// Writes a file so that it is either complete or untouched: the new content goes into a second file in
/// the same folder, which takes the place of the old one only when it is written completely. When writing
/// fails, the old file is still there and the second one is deleted.
/// </summary>
internal static class AtomicFile
{
    /// <summary>
    /// Writes <paramref name="text"/> to the file at <paramref name="path"/> as UTF-8 without a byte order mark.
    /// </summary>
    /// <param name="path">The file to create or replace.</param>
    /// <param name="text">The complete new content.</param>
    internal static void WriteAllText(string path, string text) =>
        Write(path, stream => stream.Write(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text)));

    /// <summary>
    /// Creates or replaces the file at <paramref name="path"/> with what <paramref name="write"/> writes.
    /// </summary>
    /// <param name="path">The file to create or replace. The file a symbolic link points to is replaced, not the link.</param>
    /// <param name="write">Writes the complete new content. It must leave the stream open.</param>
    internal static void Write(string path, Action<Stream> write)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(write);

        var target = ResolveTarget(path);
        var temporary = Path.Combine(
            Path.GetDirectoryName(target) ?? string.Empty,
            $".{Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);

                // the content has to be on the disk before the name changes over to it
                stream.Flush(flushToDisk: true);
            }

            if (!OperatingSystem.IsWindows() && File.Exists(target))
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));

            File.Move(temporary, target, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    /// <summary>Says whether a file is a second file that was left behind when the program ended while writing.</summary>
    /// <param name="fileName">The name of the file, without its folder.</param>
    /// <returns><see langword="true"/> if it has the form of the names used here.</returns>
    internal static bool IsTemporary(string fileName) =>
        fileName.StartsWith('.') && fileName.EndsWith(".tmp", StringComparison.Ordinal);

    private static string ResolveTarget(string path)
    {
        var fullPath = Path.GetFullPath(path);

        // LinkTarget is null for a file that is no link and for one that does not exist yet
        return new FileInfo(fullPath).LinkTarget is null
            ? fullPath
            : File.ResolveLinkTarget(fullPath, returnFinalTarget: true)?.FullName ?? fullPath;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // the failure that led here is the one to report
        }
    }
}
