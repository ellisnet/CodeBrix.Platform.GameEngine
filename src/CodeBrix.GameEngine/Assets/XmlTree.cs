using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace CodeBrix.GameEngine.Assets; //CodeBrix (not from Gondwana)
/// <summary>
/// Reads an XML document of a game into elements, without comments and namespaces. Nothing outside of the document
/// is ever opened, and a document that is made to keep the reader busy is refused.
/// </summary>
/// <remarks>
/// The time <c>XDocument.Load</c> takes grows much faster than the depth of a document, so a small file could stop a
/// game for minutes. No document of a game is as deep as <see cref="MaxDepth"/>.
/// </remarks>
internal static class XmlTree
{
    /// <summary>How many elements may stand in each other.</summary>
    public const int MaxDepth = 256;

    private const int MaxAttributes = 256;

    // A document type definition is skipped.
    private static readonly XmlReaderSettings Settings = new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };

    /// <summary>Reads a document from its text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The root element.</returns>
    /// <exception cref="XmlException">The text is not valid XML.</exception>
    public static XElement Parse(string text)
    {
        using var source = new StringReader(text);
        using var reader = XmlReader.Create(source, Settings);
        return Load(reader);
    }

    /// <summary>Reads a document from a stream, which stays open.</summary>
    /// <param name="document">The stream.</param>
    /// <returns>The root element.</returns>
    /// <exception cref="XmlException">The document is not valid XML.</exception>
    public static XElement Read(Stream document)
    {
        using var reader = XmlReader.Create(document, Settings);
        return Load(reader);
    }

    private static XElement Load(XmlReader reader)
    {
        XElement? root = null;
        var open = new Stack<XElement>();
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    bool empty = reader.IsEmptyElement;
                    var element = new XElement(reader.LocalName);
                    if (reader.AttributeCount > MaxAttributes)
                        throw new XmlException($"An element has more than {MaxAttributes} attributes.");
                    while (reader.MoveToNextAttribute())
                    {
                        if (reader.Prefix.Length == 0)
                            element.SetAttributeValue(reader.LocalName, reader.Value);
                    }

                    if (open.TryPeek(out var parent))
                        parent.Add(element);
                    else
                        root = element;
                    if (empty)
                        break;

                    open.Push(element);
                    if (open.Count > MaxDepth)
                        throw new XmlException($"More than {MaxDepth} elements stand in each other; the document is too deep.");
                    break;

                case XmlNodeType.EndElement:
                    open.Pop();
                    break;

                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace:
                    // As nodes of their own: joining many short texts one by one would take long.
                    open.Peek().Add(new XText(reader.Value));
                    break;
            }
        }

        return root!; // the reader does not accept a document without one
    }
}
