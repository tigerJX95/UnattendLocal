using System.Xml;

namespace UnattendLocal.Core;

// Machine policy for installations after specialize. Never remove icons or take over
// an existing channel/default policy. An inaccessible key must fail closed.
internal static class EdgeShortcut
{
    private const string Body = """
        & {
            $key = 'HKLM:\SOFTWARE\Policies\Microsoft\EdgeUpdate'
            try {
                if (-not (Test-Path -LiteralPath $key -ErrorAction Stop)) {
                    New-Item -Path $key -ErrorAction Stop | Out-Null
                }
                $policy = Get-Item -LiteralPath $key -ErrorAction Stop
                if ($policy.GetValueNames() -like 'CreateDesktopShortcut*') {
                    Write-Warning 'Existing Edge desktop shortcut policy preserved.'
                    return
                }
                New-ItemProperty -LiteralPath $key -Name 'CreateDesktopShortcutDefault' -PropertyType DWord -Value 0 -ErrorAction Stop | Out-Null
            } catch {
                Write-Warning 'Unable to set Edge desktop shortcut policy. Review Edge Update policies.'
            }
        }
        """;

    private static readonly string Script = Body.Replace("\r\n", "\n");
    internal static string? Build(InstallPlan plan) => plan.PreventEdgeDesktopShortcut ? Script : null;
    internal static bool Read(InstallPlan plan, string body) => plan.PreventEdgeDesktopShortcut = body == Script;

    internal static bool NeedsReview(XmlDocument doc, bool builtIn)
    {
        foreach (XmlElement node in doc.SelectNodes("//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine' or local-name()='PEScriptCopy']")!)
        {
            string text = node.InnerText;
            if (!text.Contains("CreateDesktopShortcut", StringComparison.OrdinalIgnoreCase)) continue;
            if (builtIn && node.GetAttribute("path") == @"C:\Windows\Setup\Scripts\UL-EdgeShortcut.ps1"
                && text.Trim().Replace("\r\n", "\n") == Script) continue;
            return true;
        }
        return false;
    }
}
