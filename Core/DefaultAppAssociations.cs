using System.Xml;
using System.Xml.Linq;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public static class DefaultAppAssociations
{
    private const int MaxCharacters = AdditionalXmlSettings.MaxLength;
    private static readonly string[] AttributeNames = ["Identifier", "ProgId", "ApplicationName"];

    public static ScriptEntry ReadDraft(string path) =>
        CreateDraft(TextFileImport.Read(path, MaxCharacters * 4L + 4, UiText.Source("appAssociations.size")));

    public static ScriptEntry CreateDraft(string text)
    {
        if (text.Length > MaxCharacters) throw new ArgumentException(UiText.Source("appAssociations.size"));

        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreWhitespace = true,
                MaxCharactersInDocument = MaxCharacters
            });
            doc = XDocument.Load(reader);
        }
        catch (XmlException error)
        {
            throw new ArgumentException(UiText.Source("appAssociations.invalid"), error);
        }

        var root = doc.Root;
        if (root is null || root.Name != "DefaultAssociations" || root.HasAttributes ||
            doc.Nodes().Any(node => node is not (XElement or XComment)))
            throw new ArgumentException(UiText.Source("appAssociations.invalid"));

        var associations = new XElement("DefaultAssociations");
        var identifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in root.Nodes().Where(node => node is not XComment))
        {
            if (entry is not XElement association || association.Name != "Association" || association.Nodes().Any() ||
                association.Attributes().Count() != AttributeNames.Length)
                throw new ArgumentException(UiText.Source("appAssociations.invalid"));

            var normalized = new XElement("Association");
            foreach (string name in AttributeNames)
            {
                string? value = association.Attribute(name)?.Value;
                if (string.IsNullOrWhiteSpace(value) || value != value.Trim() || value.Any(char.IsControl))
                    throw new ArgumentException(UiText.Source("appAssociations.invalid"));
                normalized.SetAttributeValue(name, value);
            }
            if (!identifiers.Add(normalized.Attribute("Identifier")!.Value))
                throw new ArgumentException(UiText.Source("appAssociations.duplicate"));
            associations.Add(normalized);
        }
        if (!associations.HasElements) throw new ArgumentException(UiText.Source("appAssociations.invalid"));

        // Serialize only validated entries inside the literal PowerShell here-string.
        string script = $$"""
            $ErrorActionPreference = 'Stop'
            $associations = @'
            {{associations}}
            '@
            $file = Join-Path ([System.IO.Path]::GetTempPath()) ('UnattendLocal-AppAssociations-' + [guid]::NewGuid().ToString('N') + '.xml')
            try {
                [System.IO.File]::WriteAllText($file, $associations, [System.Text.UTF8Encoding]::new($false))
                $dism = Join-Path $env:SystemRoot 'System32\dism.exe'
                & $dism /Online "/Import-DefaultAppAssociations:$file"
                if ($LASTEXITCODE -ne 0) {
                    throw "DISM default application association import failed (exit code $LASTEXITCODE)."
                }
            }
            finally {
                Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue
            }
            """;
        ScriptFiles.ValidateContent(script);
        return new ScriptEntry
        {
            Name = UiText.Get("appAssociations.name"),
            Enabled = false,
            Phase = "System",
            Type = "Ps1",
            Content = script
        };
    }
}
