using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private string _clipboardHistoryPolicy = ClipboardPolicies.Default;
    private string _clipboardSyncPolicy = ClipboardPolicies.Default;

    public string ClipboardHistoryPolicy
    {
        get => _clipboardHistoryPolicy;
        set => Set(ref _clipboardHistoryPolicy, value);
    }

    public string ClipboardSyncPolicy
    {
        get => _clipboardSyncPolicy;
        set => Set(ref _clipboardSyncPolicy, value);
    }
}

// OSPolicy.admx governs availability on the device. Never opt a user in to cloud sync.
public static class ClipboardPolicies
{
    public const string Default = "Default", Allow = "Allow", Block = "Block";
    private const string Key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\System";
    private const string Header = "$ErrorActionPreference = 'Stop';";
    private static readonly string[] Modes = [Default, Allow, Block];

    public static void Validate(InstallPlan p)
    {
        if (!Modes.Contains(p.ClipboardHistoryPolicy))
            throw new ConfigurationValidationException(nameof(p.ClipboardHistoryPolicy), UiText.Source("v163.clipboard.invalidHistory"));
        if (!Modes.Contains(p.ClipboardSyncPolicy))
            throw new ConfigurationValidationException(nameof(p.ClipboardSyncPolicy), UiText.Source("v163.clipboard.invalidSync"));
    }

    public static string? BuildScript(InstallPlan p)
    {
        Validate(p);
        return Render(p.ClipboardHistoryPolicy, p.ClipboardSyncPolicy);
    }

    private static string? Render(string history, string sync)
    {
        if (history == Default && sync == Default) return null;
        var lines = new List<string> { Header };
        Add("AllowClipboardHistory", history);
        Add("AllowCrossDeviceClipboard", sync);
        return string.Join('\n', lines);

        void Add(string name, string mode)
        {
            if (mode == Default) return;
            int value = mode == Allow ? 1 : 0;
            lines.Add($"[Microsoft.Win32.Registry]::SetValue('{Key}', '{name}', {value}, [Microsoft.Win32.RegistryValueKind]::DWord);");
        }
    }

    public static bool TryImport(InstallPlan p, string script)
    {
        // A second script or a hand-edited body must remain available for review.
        if (p.ClipboardHistoryPolicy != Default || p.ClipboardSyncPolicy != Default ||
            !script.StartsWith(Header, StringComparison.Ordinal)) return false;
        string body = script.Replace("\r\n", "\n");
        foreach (string history in Modes)
        foreach (string sync in Modes)
        {
            if (Render(history, sync) != body) continue;
            p.ClipboardHistoryPolicy = history;
            p.ClipboardSyncPolicy = sync;
            return true;
        }
        return false;
    }
}
