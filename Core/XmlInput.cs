using System.Xml;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

// Apply limits on the same immutable input before building a DOM or running XPath.
// Element counts alone do not account for comments, adjacent text nodes or attributes.
internal static class XmlInput
{
    internal static XmlReader Open(string text, int characters, int levels, int elements,
        string complexity = "text.ae59f5f618b6", string instruction = "text.e9ff59c64388",
        bool ignoreWhitespace = false, CancellationToken cancellation = default, int? maximumNodeDepth = null)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = characters, IgnoreWhitespace = ignoreWhitespace
        };
        cancellation.ThrowIfCancellationRequested();
        using (var reader = XmlReader.Create(new StringReader(text), settings))
        {
            int remaining = Math.Min(600_000, Math.Max(8192, elements * 12));
            while (reader.Read())
            {
                cancellation.ThrowIfCancellationRequested();
                if (reader.NodeType == XmlNodeType.ProcessingInstruction)
                    throw new ArgumentException(UiText.Source(instruction));
                remaining -= 1 + reader.AttributeCount;
                if (remaining < 0 || reader.AttributeCount > 128 || reader.Depth > maximumNodeDepth ||
                    (reader.NodeType == XmlNodeType.Element && (reader.Depth >= levels || --elements < 0)))
                    throw new ArgumentException(UiText.Source(complexity));
            }
        }
        return XmlReader.Create(new StringReader(text), settings);
    }
}
