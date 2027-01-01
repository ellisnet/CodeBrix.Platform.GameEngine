using System.IO;

namespace Slider.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// Writes files so that a failure half way through does not destroy the file that was there.
/// </summary>
internal static class SafeFile
{
    /// <summary>
    /// Writes a text beside the file first, and puts it in the place of the file when it is complete.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="text">The text.</param>
    public static void WriteAllText(string path, string text)
    {
        string unfinished = path + ".tmp";

        try
        {
            File.WriteAllText(unfinished, text);
            File.Move(unfinished, path, overwrite: true);
        }
        catch
        {
            File.Delete(unfinished);
            throw;
        }
    }
}
