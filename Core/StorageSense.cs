using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private string storageSensePolicy = StorageSense.Default, storageSenseCadence = StorageSense.Default,
        storageSenseTemporaryFiles = StorageSense.Default, storageSenseRecycleBin = StorageSense.Default,
        storageSenseDownloads = StorageSense.Default;

    public string StorageSensePolicy { get => storageSensePolicy; set => Set(ref storageSensePolicy, value); }
    public string StorageSenseCadence { get => storageSenseCadence; set => Set(ref storageSenseCadence, value); }
    public string StorageSenseTemporaryFiles { get => storageSenseTemporaryFiles; set => Set(ref storageSenseTemporaryFiles, value); }
    public string StorageSenseRecycleBin { get => storageSenseRecycleBin; set => Set(ref storageSenseRecycleBin, value); }
    public string StorageSenseDownloads { get => storageSenseDownloads; set => Set(ref storageSenseDownloads, value); }
}

// StorageSense.admx device policy. Only emit the explicitly selected DWORDs.
// No direct cleanup, task invocation, or file enumeration during generation or installation.
public static class StorageSense
{
    public const string Default = "Default";
    private const string Key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\StorageSense";
    private const string Header = "$ErrorActionPreference = 'Stop';";
    public sealed record Choice(string Id, string Label, int Number);
    public sealed record Policy(string Property, string Title, string RegistryName, Func<InstallPlan,string> Read,
        Action<InstallPlan,string> Write, IReadOnlyList<Choice> Choices)
    {
        public bool Active(InstallPlan p) => Property == nameof(p.StorageSensePolicy) || p.StorageSensePolicy != "Disable";
        public IEnumerable<(string Id, string Label)> Labels() => Choices.Select(c => (c.Id,UiText.Source(c.Label)));
    }

    private static readonly Choice Keep = new(Default,"storage.keep",-1);
    private static readonly IReadOnlyList<Choice> Switch = Array.AsReadOnly<Choice>(
        [Keep, new("Enable","storage.enable",1), new("Disable","storage.disable",0)]);
    private static readonly IReadOnlyList<Choice> Cadence = Array.AsReadOnly<Choice>(
        [Keep, new("LowSpace","storage.low",0), new("Daily","storage.daily",1),
         new("Weekly","storage.weekly",7), new("Monthly","storage.monthly",30)]);
    private static readonly IReadOnlyList<Choice> Retention = Array.AsReadOnly<Choice>(
        [Keep, new("Never","storage.never",0), new("Days1","storage.days1",1), new("Days14","storage.days14",14),
         new("Days30","storage.days30",30), new("Days60","storage.days60",60)]);

    public static IReadOnlyList<Policy> Policies { get; } = Array.AsReadOnly<Policy>(
    [
        new(nameof(InstallPlan.StorageSensePolicy),"storage.master","AllowStorageSenseGlobal",
            p=>p.StorageSensePolicy,(p,v)=>p.StorageSensePolicy=v,Switch),
        new(nameof(InstallPlan.StorageSenseCadence),"storage.cadence","ConfigStorageSenseGlobalCadence",
            p=>p.StorageSenseCadence,(p,v)=>p.StorageSenseCadence=v,Cadence),
        new(nameof(InstallPlan.StorageSenseTemporaryFiles),"storage.temp","AllowStorageSenseTemporaryFilesCleanup",
            p=>p.StorageSenseTemporaryFiles,(p,v)=>p.StorageSenseTemporaryFiles=v,Switch),
        new(nameof(InstallPlan.StorageSenseRecycleBin),"storage.bin","ConfigStorageSenseRecycleBinCleanupThreshold",
            p=>p.StorageSenseRecycleBin,(p,v)=>p.StorageSenseRecycleBin=v,Retention),
        new(nameof(InstallPlan.StorageSenseDownloads),"storage.downloads","ConfigStorageSenseDownloadsCleanupThreshold",
            p=>p.StorageSenseDownloads,(p,v)=>p.StorageSenseDownloads=v,Retention)
    ]);

    private static string Line(Policy policy, Choice choice) =>
        FormattableString.Invariant($"[Microsoft.Win32.Registry]::SetValue('{Key}', '{policy.RegistryName}', {choice.Number}, [Microsoft.Win32.RegistryValueKind]::DWord);");

    public static string? BuildScript(InstallPlan plan)
    {
        var lines = new List<string> { Header };
        foreach (var policy in Policies.Where(p => p.Active(plan)))
        {
            string id = policy.Read(plan);
            if (id == Default) continue;
            var choice = policy.Choices.SingleOrDefault(c => c.Id == id)
                ?? throw new ConfigurationValidationException(policy.Property, UiText.Source("storage.invalid"));
            lines.Add(Line(policy, choice));
        }
        return lines.Count == 1 ? null : string.Join('\n', lines);
    }

    internal static void Clear(InstallPlan plan)
    {
        foreach (var policy in Policies) policy.Write(plan,Default);
    }

    internal static void ClearInactive(InstallPlan plan)
    {
        foreach (var policy in Policies.Where(p => !p.Active(plan))) policy.Write(plan,Default);
    }

    public static bool TryImport(InstallPlan plan, string script)
    {
        var candidate = new InstallPlan();
        string body = script.Replace("\r\n","\n");
        // Match complete statements and reconstruct in canonical order. Never evaluate imported text.
        if (body.Length > 2048) return false;
        var lines = body.Split('\n');
        foreach (var policy in Policies)
            foreach (var choice in policy.Choices.Where(c => c.Id != Default))
                if (lines.Contains(Line(policy,choice))) policy.Write(candidate,choice.Id);
        if (BuildScript(candidate) != body) return false;
        foreach (var policy in Policies) policy.Write(plan,policy.Read(candidate));
        return true;
    }

    internal static IEnumerable<string> Describe(InstallPlan p)
    {
        foreach (var policy in Policies.Where(s => s.Active(p) && s.Read(p) != Default))
        {
            var option = policy.Choices.FirstOrDefault(c => c.Id == policy.Read(p));
            yield return UiText.Format("v163.clipboard.summary",UiText.Source(policy.Title),
                UiText.Source(option?.Label ?? "v163.search.unrecognized"));
        }
    }
}
