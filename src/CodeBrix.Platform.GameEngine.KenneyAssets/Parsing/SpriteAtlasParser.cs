using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.KenneyAssets.Sources;

namespace CodeBrix.GameEngine.KenneyAssets.Parsing;

/// <summary>
/// Reads the <c>TextureAtlas</c> XML documents that accompany Kenney sprite sheet images, and
/// resolves the sheet image such a document points at. The document itself is read by
/// <see cref="TextureAtlas"/>; what is here is what is particular to a Kenney bundle.
/// </summary>
internal static class SpriteAtlasParser
{
    /// <summary>
    /// Attempts to parse a <c>TextureAtlas</c> XML document.
    /// </summary>
    /// <param name="xmlText">The full text of the XML document.</param>
    /// <param name="documentPath">The archive path of the XML document, used to name the atlas and to resolve its relative <c>imagePath</c>.</param>
    /// <param name="atlas">The parsed atlas, or <see langword="null"/> when the text is not an atlas document.</param>
    /// <returns>
    /// <see langword="true"/> when the text is a <c>TextureAtlas</c> document carrying at least one
    /// usable frame; otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    /// Bundles carry XML files that are not atlases, so failing to parse is an ordinary outcome and
    /// never an error. Whether the sheet image the document names actually exists is a separate
    /// question, answered by <see cref="TryResolveImagePath"/>.
    /// </remarks>
    public static bool TryParse(
        string? xmlText, string documentPath, [NotNullWhen(true)] out SpriteAtlasDocument? atlas)
    {
        atlas = null;
        if (string.IsNullOrWhiteSpace(xmlText)) { return false; }

        TextureAtlas document;
        try
        {
            document = TextureAtlas.Parse(xmlText, documentPath);
        }
        catch (InvalidDataException)
        {
            return false;
        }

        if (document.SubTextures.Count == 0) { return false; }

        string archivePath = KenneyArchivePath.ToArchivePath(documentPath);
        atlas = new SpriteAtlasDocument
        {
            Name = KenneyArchivePath.GetFileStem(archivePath),
            DocumentPath = archivePath,
            ImagePath = ResolveDeclaredImagePath(archivePath, document.ImagePath),
            DeclaredImagePath = document.ImagePath,
            //A few of Kenney's documents name a frame twice. Every frame that is declared counts; the
            //  first of a name is the one that is drawn
            Frames = [.. document.SubTextures, .. document.Repeated],
        };
        return true;
    }

    /// <summary>
    /// Finds the sheet image an atlas document belongs to, inside the archive that holds the document.
    /// </summary>
    /// <param name="atlas">The parsed atlas document.</param>
    /// <param name="archive">The archive the document came from.</param>
    /// <param name="imagePath">The archive path of the sheet image when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when a sheet image was found; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="atlas"/> or <paramref name="archive"/> is null.</exception>
    /// <remarks>
    /// Four steps, in order. The declared <c>imagePath</c> resolved against the document's folder is
    /// tried first, then - for a declared path that names a folder of its own - the same path read
    /// from the archive root. Some Kenney bundles declare a stale image name - <c>sprites.png</c>
    /// beside a sheet actually called <c>spritesheet_characters.png</c> - so the same-stem sibling
    /// image next to the document is tried third. Only then, as a last resort, is the declared name
    /// matched anywhere in the archive, which is a guess and the one place this library resolves a
    /// dependency loosely.
    /// </remarks>
    public static bool TryResolveImagePath(
        SpriteAtlasDocument atlas, IKenneyArchive archive, [NotNullWhen(true)] out string? imagePath)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        ArgumentNullException.ThrowIfNull(archive);

        imagePath = null;

        if (atlas.ImagePath.Length > 0 && archive.HasEntry(atlas.ImagePath))
        {
            imagePath = atlas.ImagePath;
            return true;
        }

        string rootRelativePath = KenneyArchivePath.Normalize(
            KenneyArchivePath.ToArchivePath(atlas.DeclaredImagePath));
        if (rootRelativePath.Contains('/') && archive.HasEntry(rootRelativePath))
        {
            imagePath = rootRelativePath;
            return true;
        }

        string siblingPath = KenneyArchivePath.RemoveExtension(atlas.DocumentPath) + ".png";
        if (archive.HasEntry(siblingPath))
        {
            imagePath = siblingPath;
            return true;
        }

        string? loose = archive.ResolveDependencyPath(
            atlas.DocumentPath, atlas.DeclaredImagePath, strict: false);
        if (loose is not null)
        {
            imagePath = loose;
            return true;
        }

        return false;
    }

    //The imagePath attribute is relative to the folder holding the XML document
    private static string ResolveDeclaredImagePath(string documentPath, string declaredImagePath)
    {
        if (declaredImagePath.Length == 0) { return string.Empty; }

        return KenneyArchivePath.Combine(
            KenneyArchivePath.GetFolder(documentPath), declaredImagePath);
    }
}
