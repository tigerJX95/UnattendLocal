using System.Xml;
using Schneegans.Unattend;
using UnattendLocal.Localization;
namespace UnattendLocal.Core;

// Explicit opt-in to the pinned upstream PE engine. Existing Setup plans retain
// their original path. No command in this class runs on the configuration host.
public static class GeneratedPeSettings
{
    private const string Marker = "rem UnattendLocal generated PE v1";
    private static void Fail(string field, string key) => throw new ConfigurationValidationException(field, UiText.Source(key));
    public static void Validate(InstallPlan p)
    {
        if (!p.UseGeneratedPe) return;
        if (p.ImportedXml is { GeneratedPeEditable: false }) ImportedPeConversion.RequireConfirmation(p);
        if (p.PeUseBootEx && p.DiskLayout != "UEFI / GPT") Fail(nameof(p.PeUseBootEx), "v160.pe.bootexLayout");
        if (p.ImageSelection != UiText.Source("text.9cbbdbe44e5d"))
            Fail(nameof(p.ImageSelection), "v125.pe.image");
        if (InstallationSettings.MissingImageIndex(p))
            Fail(nameof(p.ImageIndex), "text.02ec7f74b065");
        if (p.Architecture != "amd64")
            Fail(nameof(p.Architecture), "v156.peValidation.architecture");
        if (p.DiskMode != InstallationSettings.Wipe)
            Fail(nameof(p.DiskMode), "v156.peValidation.diskMode");
        if (p.DiskLayout is not ("UEFI / GPT" or "BIOS / MBR" or PeDiskSafety.AutomaticLayout))
            Fail(nameof(p.DiskLayout), "v156.peValidation.diskLayout");
        PeDiskSafety.Validate(p);
        if (p.PeApplyOfflinePackages) PeOfflinePackageSettings.Validate(p);
        if (p.EditionMode != UiText.Source("text.5056d73b13ec"))
            Fail(nameof(p.EditionMode), "v125.pe.edition");
        if (HardwareSettings.Items.FirstOrDefault(item => HardwareSettings.Enabled(p, item)) is { } bypass)
            Fail(bypass.Property, "v125.pe.hardware");
        if (p.UseSetupDrivers) Fail(nameof(p.UseSetupDrivers), "v125.pe.conflict");
        if (p.UsePeLogPath) Fail(nameof(p.UsePeLogPath), "v125.pe.conflict");
        if (p.SetupDynamicUpdateMode != SetupDynamicUpdateSettings.Default)
            Fail(nameof(p.SetupDynamicUpdateMode), "v125.pe.conflict");
        if (p.SetupDynamicUpdateUi != SetupDynamicUpdateSettings.UiDefault)
            Fail(nameof(p.SetupDynamicUpdateUi), "v125.pe.conflict");
        if (p.XmlComponents.Any(e => e.Enabled && e.Pass == "windowsPE"))
            Fail(nameof(p.XmlComponents), "v125.pe.conflict");

    }
    public static IPESettings Build(InstallPlan p, IEditionSettings edition) => Build(p, edition, false);
    internal static IPESettings Build(InstallPlan p, IEditionSettings edition, bool legacyTargetChain, bool unguardedSelector = false, bool legacyPePaging = false, bool legacyMedia = false) => !p.UseGeneratedPe
        ? new DefaultPESettings(edition, HardwareSettings.AllEnabled(p))
        : new GeneratePESettings(
            new UnattendedPartitionSettings(new ScriptTargetDiskSettings(PeDiskSafety.Selector(p, legacyTargetChain, unguardedSelector, legacyMedia)), PeDiskSafety.Layout(p), p.PeCreateRecoveryPartition ? RecoveryMode.Partition : RecoveryMode.None, AutoPartitionSettings.SystemSize(p), p.RecoverySizeMB),
            new IndexInstallFromSettings(p.ImageIndex!.Value),
            BuildPagingFile(p, legacyTargetChain || unguardedSelector || legacyPePaging),
            DisableDefender: false, Disable8Dot3Names: false, PauseBeforeFormatting: p.PauseBeforeFormatting,
            PauseBeforeReboot: p.PauseBeforePeReboot, CompactOs: p.CompactOsMode == CompactOsSettings.Enabled, SkipIntegrityCheck: !p.PeCheckImageIntegrity);

    private static IPagingFileSettings BuildPagingFile(InstallPlan plan, bool legacy)
    {
        if (legacy) return new AutomaticPagingFileSettings();
        if (DeploymentTuningSettings.DisablesPageFile(plan)) return new NoPagingFileSettings();
        return plan.UseCustomPageFile
            ? new CustomPagingFileSettings(plan.PageFileInitialMiB, plan.PageFileMaximumMiB)
            : new AutomaticPagingFileSettings();
    }

    public static XmlDocument Generate(Schneegans.Unattend.UnattendGenerator engine, Configuration config, InstallPlan p) => Generate(engine, config, p, false);
    internal static XmlDocument Generate(Schneegans.Unattend.UnattendGenerator engine, Configuration config, InstallPlan p, bool legacyTargetChain, bool previousFirmwareGuard = false, bool legacyMedia = false, bool legacyAnswerCopy = false, bool legacyBootExGuard = false)
    {
        var doc = engine.GenerateXml(config);
        if (!p.UseGeneratedPe) return doc;
        var script = doc.SelectSingleNode("//*[local-name()='PEScriptCopy']")?.InnerText ?? throw new InvalidOperationException("Missing PE installation script.");
        script = PePreflight.Keyboard(script);
        if (!legacyMedia)
        {
            script = PeMediaDiscovery.Bind(script, config.VirtIoGuestTools);
            if (!legacyAnswerCopy) script = PeAnswerStaging.MoveBeforeBoot(script);
        }
        if (p.PeApplyOfflinePackages) script = PeOfflinePackageSettings.InsertServicing(script, p, legacyMedia);
        if (p.PeUseBootEx)
        {
            const string bootCommand = @"bcdboot.exe W:\Windows /s S:";
            int bootAt = script.IndexOf(bootCommand, StringComparison.Ordinal);
            if (bootAt < 0 || bootAt != script.LastIndexOf(bootCommand, StringComparison.Ordinal))
                throw new InvalidOperationException("Unexpected BCDBoot command in generated PE script.");
            script = script.Replace(bootCommand, bootCommand + " /f UEFI /bootex", StringComparison.Ordinal);
        }
        const string anchor = "set \"OS_VERSION=11\"";
        int at = script.IndexOf(anchor, StringComparison.Ordinal);
        if (at < 0 || script.IndexOf(anchor, at + anchor.Length, StringComparison.Ordinal) >= 0) throw new InvalidOperationException("Unexpected PE installation script.");
        // Validate boot environment and the selected image before target discovery
        // and DiskPart. Re-emit the complete script through the upstream writer so
        // PEScriptCopy and every encoded RunSynchronous command stay consistent.
        string guard = $"""
            {Marker}
            if /I not "%PROCESSOR_ARCHITECTURE%"=="AMD64" call :fail "This PE installation mode requires x64 Windows PE."
            wpeutil.exe UpdateBootInfo || call :fail "Could not determine the firmware mode."
            set "UL_PE_FIRMWARE="
            for /f "tokens=3" %%t in ('reg.exe query HKLM\System\CurrentControlSet\Control /v PEFirmwareType 2^>nul') do set "UL_PE_FIRMWARE=%%t"
            if /I not "%UL_PE_FIRMWARE%"=="0x1" if /I not "%UL_PE_FIRMWARE%"=="0x2" call :fail "Cannot identify BIOS or UEFI. No disk was formatted."
            set "LAYOUT="
            set "FIRMWARE="
            {FirmwareLayoutPreflight(p)}
            if not exist "%IMAGE_FILE%" call :fail "Selected installation image is missing. No disk was formatted."
            dism.exe /English /Get-ImageInfo /ImageFile:"%IMAGE_FILE%" /Index:{p.ImageIndex!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} >X:\UL-imageinfo.txt 2>&1
            set "UL_IMAGEINFO_EXIT=%errorlevel%"
            if not "%UL_IMAGEINFO_EXIT%"=="0" (
                type X:\UL-imageinfo.txt
                call :fail "Cannot read selected image. No disk was formatted."
            )
            {PePreflight.ImageCheckerWriter()}
            set "ERRORLEVEL="
            cscript.exe //E:vbscript //Nologo X:\UL-imagecheck.vbs X:\UL-imageinfo.txt {p.ImageIndex.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} >X:\UL-imagecheck.out 2>&1
            set "UL_IMAGE_CHECK_EXIT=%errorlevel%"
            type X:\UL-imagecheck.out
            if "%UL_IMAGE_CHECK_EXIT%"=="42" call :fail "Selected image is not x64. No disk was formatted."
            if not "%UL_IMAGE_CHECK_EXIT%"=="0" call :fail "Cannot verify selected image information. No disk was formatted."

            """;
        // Recognition-only predecessor for safe import of exact V1.34 PE XML.
        // This path is not exposed to user exports.
        if (previousFirmwareGuard)
            guard = RemoveKnownFirmwarePreflight(guard, FirmwareLayoutPreflight(p));
        if (p.PeUseBootEx)
            guard += "\r\n" + (legacyBootExGuard ? LegacyBootExGuard : PePreflight.BootExGuard()).ReplaceLineEndings("\r\n");
        if (!legacyMedia && !legacyAnswerCopy)
            guard += "\r\n" + PeAnswerStaging.Preflight.ReplaceLineEndings("\r\n") + "\r\n";
        if (p.PeApplyOfflinePackages)
            guard += "\r\n" + PeOfflinePackageSettings.Preflight(p, legacyMedia) + "\r\n";
        return engine.GenerateXml(config with { PESettings = new ScriptPESetttings(PeDiskSafety.Guard(script.Insert(at, guard + "\r\n"), p, legacyTargetChain)) });
    }

    internal static void ValidateCommandCount(InstallPlan plan, XmlDocument doc)
    {
        const string peCommands = "/*[local-name()='unattend']/*[local-name()='settings'][@pass='windowsPE']/*[local-name()='component'][@name='Microsoft-Windows-Setup']/*[local-name()='RunSynchronous']/*[local-name()='RunSynchronousCommand']";
        if (doc.SelectNodes(peCommands)!.Count <= UnattendedCommandOrder.Maximum) return;
        if (plan.PeApplyOfflinePackages)
            Fail(nameof(plan.PeOfflinePackageNames), "v156.pePackages.commandLimit");
        Fail(plan.PeTargetMode == "script" ? nameof(plan.PeTargetScript) : nameof(plan.UseGeneratedPe), "v157.pe.commandLimit");
    }
    // Reconstruct a known V1.34 import baseline without the V1.35 firmware
    // check. C# raw string literals preserve the checkout's line endings,
    // so do not assume LF when matching the line on Windows (CRLF).
    internal static string RemoveKnownFirmwarePreflight(string script, string firmwareLine)
    {
        int start = script.IndexOf(firmwareLine, StringComparison.Ordinal);
        if (start < 0 || (start > 0 && script[start - 1] != '\n') ||
            script.IndexOf(firmwareLine, start + firmwareLine.Length, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException("Unexpected PE preflight structure.");
        int end = start + firmwareLine.Length;
        int newlineLength = script.AsSpan(end).StartsWith("\r\n", StringComparison.Ordinal) ? 2
            : end < script.Length && script[end] == '\n' ? 1 : 0;
        if (newlineLength == 0)
            throw new InvalidOperationException("Unexpected PE preflight structure.");
        return script.Remove(start, firmwareLine.Length + newlineLength);
    }

    // A fixed partition layout must match how the installer actually booted.
    // Automatic mode already selects GPT or MBR at runtime; do not constrain it.
    // All checks run before target discovery and any destructive commands.
    internal static string FirmwareLayoutPreflight(InstallPlan p) => LayoutFirmwareGuard(PeDiskSafety.Layout(p));
    // Recognition only for XML exported by the first V1.60 test build.
    private const string LegacyBootExGuard = """

        bcdboot.exe /? 2>&1 | findstr.exe /I /L /C:"/bootex" >nul || call :fail "This Windows PE does not support BCDBoot /bootex. No disk was formatted."

        """;

    internal static string LayoutFirmwareGuard(PartitionLayout layout) => layout switch
    {
        PartitionLayout.GPT => "if /I not \"%UL_PE_FIRMWARE%\"==\"0x2\" call :fail \"Selected UEFI / GPT layout requires UEFI boot. No disk was formatted.\"",
        PartitionLayout.MBR => "if /I not \"%UL_PE_FIRMWARE%\"==\"0x1\" call :fail \"Selected BIOS / MBR layout requires BIOS boot. No disk was formatted.\"",
        PartitionLayout.Automatic => "rem Automatic layout follows the firmware detected in Windows PE.",
        _ => throw new ArgumentOutOfRangeException(nameof(layout))
    };

    private static string Pipeline(XmlDocument d)
    {
        var parts = d.SelectNodes("/*[local-name()='unattend']/*[local-name()='settings'][@pass='windowsPE'] | //*[local-name()='PEScriptCopy']")!.Cast<XmlElement>();
        return string.Join("\n", parts.Select(e => XmlMerge.Canonical(e)));
    }
    // A valid recovery note alone is insufficient: compare every PE command and
    // PEScriptCopy against an exact, known predecessor generated from that plan.
    // Retaining that predecessor as the baseline lets the ordinary three-way
    // merge upgrade it on export without discarding unrelated source content.
    internal static void RestoreLegacyImport(InstallPlan p, InstallPlan baselinePlan, GeneratorService service)
    {
        if (!p.UseGeneratedPe || OwnsImported(p) || p.ImportedXml is not { OriginalOmitted: false, Blockers.Length: 0 } data) return;
        var source = XmlMerge.Read(data.SourceXml);
        var sourcePipeline = Pipeline(source);
        XmlDocument? predecessor = null;
        for (int revision = p.PeUseBootEx ? -1 : 0; revision < (p.PeDisablePageFile ? 2 : 6); revision++)
        {
            var candidate = XmlMerge.Read(System.Text.Encoding.UTF8.GetString(revision switch
            {
                -1 => service.GenerateLegacyBootExBaseline(baselinePlan),
                0 => service.GenerateV157PeBaseline(baselinePlan),
                1 => service.GenerateV156PeBaseline(baselinePlan),
                2 => service.GeneratePrePagingPeBaseline(baselinePlan),
                3 => service.GeneratePreviousPeBaseline(baselinePlan),
                4 => service.GenerateLegacyPeBaseline(baselinePlan),
                _ => service.GenerateV134PeBaseline(baselinePlan)
            }));
            if (revision >= 2 && p.UseCustomPageFile)
            {
                // Migration also removes the old System-phase paging payload.
                // Require the whole known document before replacing that baseline.
                if (XmlMerge.Equal(source.DocumentElement, candidate.DocumentElement))
                {
                    data.BaselineXml = candidate.OuterXml;
                    return;
                }
            }
            else if (sourcePipeline == Pipeline(candidate)) { predecessor = candidate; break; }
        }
        if (predecessor == null) return;
        // Keep all non-PE baseline adjustments made by the other import readers.
        var baseline = XmlMerge.Read(data.BaselineXml);
        const string paths = "/*[local-name()='unattend']/*[local-name()='settings'][@pass='windowsPE'] | //*[local-name()='PEScriptCopy']";
        var currentParts = baseline.SelectNodes(paths)!.Cast<XmlElement>().ToArray();
        var oldParts = predecessor.SelectNodes(paths)!.Cast<XmlElement>().ToArray();
        if (currentParts.Length != oldParts.Length) return;
        for (int i = 0; i < currentParts.Length; i++)
            currentParts[i].ParentNode!.ReplaceChild(baseline.ImportNode(oldParts[i], true), currentParts[i]);
        data.BaselineXml = baseline.OuterXml;
    }
    public static bool OwnsImported(InstallPlan p)
    {
        if (p.ImportedXml is not { OriginalOmitted: false } data || data.SourceXml.Length == 0 || data.BaselineXml.Length == 0) return false;
        if (!data.BaselineXml.Contains(Marker, StringComparison.Ordinal)) return false;
        try
        {
            var source = XmlMerge.Read(data.SourceXml); var baseline = XmlMerge.Read(data.BaselineXml);
            return baseline.SelectSingleNode("//*[local-name()='PEScriptCopy']")?.InnerText.Contains(Marker, StringComparison.Ordinal) == true && Pipeline(source) == Pipeline(baseline);
        }
        catch (XmlException) { return false; }
    }
    public static void NormalizeLoaded(InstallPlan p)
    {
        bool owned = OwnsImported(p);
        if (p.ImportedXml != null)
        {
            p.ImportedXml.GeneratedPeEditable = owned;
            if (!owned) ImportedPeConversion.Describe(p, p.ImportedXml);
        }
        if (owned)
        {
            p.ImportedXml!.AutoPartitionReadOnly = false;
            p.ImportedXml.Notices = p.ImportedXml.Notices.Where(n => n != AutoPartitionSettings.ReadOnlyNotice &&
                !(p.ImportedXml.CompactOsSourceKnown && n.StartsWith(UiText.Source("text.ffca52313ae7"), StringComparison.Ordinal))).ToArray();
        }
    }
    public static string Summary(InstallPlan p) => UiText.Join("\n",
        new[] { PeDiskSafety.Summary(p), p.PeApplyOfflinePackages ? UiText.Source("v156.pePackages.review") : "",
            p.PeUseBootEx ? UiText.Source("v160.pe.bootex") : "" }.Where(value => value.Length > 0));
}
