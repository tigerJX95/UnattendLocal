using System.Globalization;
using UnattendLocal.Core;
using static UnattendLocal.Localization.UiText;

namespace UnattendLocal.Desktop;

// A projection is transient. Only safe display labels and flags reach the
// search result. Never format or index raw text from a plan or imported XML.
public sealed class SearchSetting
{
    private readonly object? comparison;
    private readonly string label;
    private readonly bool configured;

    private SearchSetting(object? comparison, string label, bool configured, bool active)
    {
        this.comparison = comparison;
        this.label = active ? label : Source("v163.search.inactive");
        this.configured = active && configured;
    }

    public static SearchSetting Toggle(bool value, bool active = true) =>
        new(value, Source(value ? "v163.search.on" : "v163.search.off"), value, active);

    public static SearchSetting Number(int? value, bool active = true, string unit = "") =>
        new(value, value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) + unit : Source("v135.summary.notSet"), value.HasValue, active);

    public static SearchSetting Text(string? value, bool active = true)
    {
        bool present = !string.IsNullOrWhiteSpace(value);
        return new(value, Source(present ? "v163.search.set" : "v135.summary.notSet"), present, active);
    }

    public static SearchSetting Choice(string? value, bool configured, IEnumerable<string> options, bool active = true) =>
        Option(value, options.FirstOrDefault(option => option == value), configured, active);

    public static SearchSetting LabeledChoice(string? value, bool configured, IEnumerable<(string Id, string Label)> options, bool active = true) =>
        Option(value, options.FirstOrDefault(option => option.Id == value).Label, configured, active);

    private static SearchSetting Option(string? value, string? display, bool configured, bool active) =>
        new(value, display ?? Source(string.IsNullOrEmpty(value) ? "v135.summary.notSet" : "v163.search.unrecognized"),
            configured && display != null, active);

    private static SearchSetting Color(string? value, bool active) =>
        ColorSettings.TryNormalize(value, out var color) ? new(value, color, true, active) : Text(value, active);

    private static SearchSetting Count(int enabled, int total, bool active = true) =>
        new(total, enabled == total ? $"{total}" : $"{enabled} / {total}", enabled > 0, active);

    internal static IReadOnlyList<SettingSearchResult> Snapshot(InstallPlan current, GeneratorService service)
    {
        var defaults = InstallPlan.New();
        var choices = new Choices(service);
        var changed = PlanComparison.FindChangedFields(current, defaults);
        return SettingsSearchCatalog.All.Select(row =>
        {
            var state = choices.Read(row, current);
            if (state == null) return row; // actions and section headers
            // Compare saved fields, including dormant inputs, independently
            // of the enabled filter. Counts alone miss same-size edits.
            bool different = row.Target switch
            {
                "LocalUsersList" => changed.Contains(nameof(InstallPlan.Users)),
                "SettingAnchor231" => changed.Contains(nameof(InstallPlan.Scripts)),
                "AdditionalXmlSection" => changed.Contains(nameof(InstallPlan.XmlComponents)),
                _ => !Equals(state.comparison, choices.Read(row, defaults)?.comparison)
            };
            return row with { CurrentValue = state.label, IsConfigured = state.configured, IsChanged = different };
        }).ToArray();
    }

    private sealed class Choices(GeneratorService service)
    {
        // Generator lists are built on demand. Resolve them once per dialog.
        private readonly List<GeneratorService.Choice> languages = service.Languages;
        private readonly List<GeneratorService.Choice> locales = service.Locales;
        private readonly List<GeneratorService.Choice> keyboards = service.Keyboards;
        private readonly List<GeneratorService.Choice> regions = service.Regions;
        private readonly List<GeneratorService.Choice> timeZones = service.TimeZones;
        private readonly List<GeneratorService.Choice> editions = service.Editions;

        private static SearchSetting Pick(string value, List<GeneratorService.Choice> choices, bool active) =>
            Option(value, choices.FirstOrDefault(c => string.Equals(c.Id, value, StringComparison.OrdinalIgnoreCase))?.Label, true, active);

        public SearchSetting? Read(SettingSearchResult row, InstallPlan p)
        {
            if (row.State != null) return row.State(p);
            if (row.AppId.Length > 0) return Toggle(p.RemovedApps.Contains(row.AppId));
            bool wipe = p.DiskMode == InstallationSettings.Wipe;
            bool existing = p.DiskMode == InstallationSettings.Existing;
            bool scripted = p.DiskMode == DiskScriptSettings.Mode;
            bool automatic = p.AccountMode == Source("text.cdaa9a6700f6");
            bool fixedLanguage = !p.InteractiveLanguage;
            bool peMatch = p.UseGeneratedPe && p.PeTargetMode == "match";

            return row.Target switch
            {
                "SettingAnchor000" => Toggle(p.ImportedXml != null),
                "LocalUsersList" => Count(p.Users.Count, p.Users.Count, automatic),
                "SettingAnchor073" => Choice(FirstLogonSettings.Mode(p), p.AutoLogon, FirstLogonSettings.Modes, automatic),
                "BuiltinAdministratorPassword" => Text(p.BuiltinAdministratorPassword, FirstLogonSettings.IsBuiltin(p)),
                "WifiPassword" => Text(p.WifiPassword, WifiSettings.NeedsPassword(p)),
                "StaticIPv4SubnetEditor" => p.UseStaticIPv4SubnetMask ? Text(p.StaticIPv4SubnetMask, p.UseStaticIPv4) : Number(p.StaticIPv4Prefix, p.UseStaticIPv4),
                "SettingAnchor231" => Count(p.Scripts.Count(s => s.Enabled), p.Scripts.Count),
                "AdditionalXmlSection" => Count(p.XmlComponents.Count(x => x.Enabled), p.XmlComponents.Count),
                "PeDiskSelectionMode" => LabeledChoice(p.PeTargetMode, true,
                    [("fixed", Source("v127.mode.fixed")), ("match", Source("v127.mode.match")), ("interactive", Source("v127.mode.interactive")), ("script", Source("v127.mode.script"))], p.UseGeneratedPe),
                "PeMinCapacityEditor" => Number(p.PeMinDiskGiB, peMatch, " GiB"),
                "PeMaxCapacityEditor" => Number(p.PeMaxDiskGiB, peMatch, " GiB"),
                "PeMatchIndexEditor" => Number(p.PeMatchDiskIndex, peMatch),
                "PeTargetScriptEditor" => Text(p.PeTargetScript, p.UseGeneratedPe && p.PeTargetMode == "script"),
                "PeImageIntegrityCheck" => Toggle(p.PeCheckImageIntegrity, p.UseGeneratedPe),
                "ConfirmPeModeConversionCheck" => Toggle(p.ConfirmPeModeConversion),
                "PeUseBootExCheck" => Toggle(p.PeUseBootEx, p.UseGeneratedPe),
                "PeOfflinePackagesCheck" => Toggle(p.PeApplyOfflinePackages, p.UseGeneratedPe),
                "PeDisablePageFileCheck" => Toggle(p.PeDisablePageFile, p.UseGeneratedPe),
                "GeneratedPeMode" => Toggle(p.UseGeneratedPe),
                "SettingAnchor006" => LabeledChoice(p.ComputerNameMode, p.ComputerNameMode != ComputerNamingSettings.Existing || !string.IsNullOrWhiteSpace(p.ComputerName),
                    [("Existing", Source("text.d6fa19be5a88")), ("Prompt", Source("text.8399a2652cbe")), ("Mac", Source("v124.mac.name")), ("Ipv4", Source("naming.ipv4.name")), ("Script", Source("text.202f70c9a8af"))]),
                "WorkgroupCheck" => Toggle(p.UseWorkgroup),
                "WorkgroupEditor" => Text(p.WorkgroupName, p.UseWorkgroup),
                "PeLogCheck" => Toggle(p.UsePeLogPath),
                "PeLogEditor" => Text(p.PeLogPath, p.UsePeLogPath),
                "LegacyUpgradeCheck" => Toggle(p.AllowUnsupportedUpgrade),
                "PowerPlanModeEditor" => Choice(p.PowerPlanMode, p.PowerPlanMode != NativePreferences.Default, NativePreferences.PowerModes),
                "PowerPlanGuidEditor" => Text(p.CustomPowerPlanGuid, p.PowerPlanMode == NativePreferences.Custom),
                "ErrorReportingModeEditor" => Choice(p.ErrorReportingMode, p.ErrorReportingMode != NativePreferences.Default, NativePreferences.WerModes),
                "ConfirmImportedXmlRiskCheck" => Toggle(p.ConfirmImportedXmlRisk),
                "SettingAnchor002" => Choice(p.ConfigurationMode, true,
                    [Source("text.933c2fd10345"), Source("text.cb1e0e22c7de")]),
                "RegisteredOwnerCheck" => Toggle(p.UseRegisteredOwner),
                "RegisteredOwnerEditor" => Text(p.RegisteredOwner, p.UseRegisteredOwner),
                "RegisteredOrganizationCheck" => Toggle(p.UseRegisteredOrganization),
                "RegisteredOrganizationEditor" => Text(p.RegisteredOrganization, p.UseRegisteredOrganization),
                "SettingAnchor007" => Text(p.ComputerName, p.ComputerNameMode == ComputerNamingSettings.Existing),
                "ComputerNameScriptEditor" => Text(p.ComputerNameScript, p.ComputerNameMode == ComputerNamingSettings.Script),
                "SettingAnchor009" => LabeledChoice(p.Architecture, true,
                    [("amd64", Source("text.75db507b76f1")), ("arm64", Source("text.2bb29b0a25c7")), ("x86", Source("text.cb3db7d4b84b"))]),
                "SettingAnchor010" => Toggle(p.InteractiveLanguage),
                "SettingAnchor011" => Pick(p.ImageLanguage, languages, fixedLanguage),
                "SettingAnchor012" => Pick(p.Locale, locales, fixedLanguage),
                "SettingAnchor013" => Pick(p.Keyboard, keyboards, fixedLanguage),
                "JapaneseKeyboardLayoutEditor" => LabeledChoice(p.JapaneseKeyboardLayout, p.JapaneseKeyboardLayout != "default",
                    [("default", Source("text.54a8207458f7")), ("1", Source("v160.keyboard.us")), ("6", Source("v160.keyboard.jis"))], fixedLanguage && !p.UseGeneratedPe),
                "SettingAnchor014" => Toggle(p.UseSecondLanguage, fixedLanguage),
                "SettingAnchor015" => Pick(p.SecondLocale, locales, fixedLanguage && p.UseSecondLanguage),
                "SettingAnchor016" => Pick(p.SecondKeyboard, keyboards, fixedLanguage && p.UseSecondLanguage),
                "SettingAnchor017" => Toggle(p.UseThirdLanguage, fixedLanguage),
                "SettingAnchor018" => Pick(p.ThirdLocale, locales, fixedLanguage && p.UseThirdLanguage),
                "SettingAnchor019" => Pick(p.ThirdKeyboard, keyboards, fixedLanguage && p.UseThirdLanguage),
                "SettingAnchor020" => Pick(p.GeoId, regions, fixedLanguage),
                "SettingAnchor021" => Choice(p.TimeZoneMode, p.TimeZoneMode != Source("text.499ff33c1078"),
                    [Source("text.499ff33c1078"), Source("text.980f34c4425d")]),
                "SettingAnchor022" => Pick(p.TimeZone, timeZones, p.TimeZoneMode == Source("text.980f34c4425d")),
                "SettingAnchor024" => LabeledChoice(p.LockKeyMode, p.LockKeyMode != Source("text.2fcbfc380543"),
                    [(Source("text.2fcbfc380543"), Source("text.2fcbfc380543")), (Source("text.1167735947fc"), Source("text.a9581e97fc15"))]),
                "SettingAnchor025" => Toggle(p.InitialNumLockOn, p.LockKeyMode == KeyboardLockSettings.Custom),
                "SettingAnchor026" => Toggle(p.IgnoreNumLock, p.LockKeyMode == KeyboardLockSettings.Custom),
                "SettingAnchor027" => Toggle(p.InitialCapsLockOn, p.LockKeyMode == KeyboardLockSettings.Custom),
                "SettingAnchor028" => Toggle(p.IgnoreCapsLock, p.LockKeyMode == KeyboardLockSettings.Custom),
                "SettingAnchor029" => Toggle(p.InitialScrollLockOn, p.LockKeyMode == KeyboardLockSettings.Custom),
                "SettingAnchor030" => Toggle(p.IgnoreScrollLock, p.LockKeyMode == KeyboardLockSettings.Custom),
                "SettingAnchor032" => Choice(p.StickyKeysMode, p.StickyKeysMode != Source("text.54a8207458f7"),
                    [Source("text.54a8207458f7"), Source("text.d7ef7433d30c"), Source("text.0b7a87db642f")]),
                "SettingAnchor033" => Toggle(p.StickyHotKeyActive, p.StickyKeysMode == StickyKeySettings.Custom),
                "SettingAnchor034" => Toggle(p.StickyHotKeySound, p.StickyKeysMode == StickyKeySettings.Custom),
                "SettingAnchor035" => Toggle(p.StickyIndicator, p.StickyKeysMode == StickyKeySettings.Custom),
                "SettingAnchor036" => Toggle(p.StickyAudibleFeedback, p.StickyKeysMode == StickyKeySettings.Custom),
                "SettingAnchor037" => Toggle(p.StickyTriState, p.StickyKeysMode == StickyKeySettings.Custom),
                "SettingAnchor038" => Toggle(p.StickyTwoKeysOff, p.StickyKeysMode == StickyKeySettings.Custom),
                "SettingAnchor040" => Toggle(p.DisablePointerPrecision),
                "SettingAnchor042" => Choice(p.EditionMode, p.EditionMode != Source("text.5056d73b13ec"),
                    [Source("text.cc706914a2ad"), Source("text.2a5194b6a242"), Source("text.5056d73b13ec"), Source("text.42a0cbd1b22f")]),
                "SettingAnchor043" => Pick(p.EditionId, editions, p.EditionMode == Source("text.cc706914a2ad")),
                "SettingAnchor044" => Text(p.CustomProductKey, p.EditionMode == Source("text.2a5194b6a242")),
                "SettingAnchor046" => Toggle(p.UseActivationKey),
                "SettingAnchor047" => Text(p.ActivationProductKey, p.UseActivationKey),
                "SettingAnchor049" => Toggle(p.BypassTPMCheck),
                "SettingAnchor050" => Toggle(p.BypassSecureBootCheck),
                "SettingAnchor051" => Toggle(p.BypassRAMCheck),
                "SettingAnchor053" => Toggle(p.UseConfigurationSet),
                "SetupDynamicUpdateModeSelector" => Choice(p.SetupDynamicUpdateMode, p.SetupDynamicUpdateMode != SetupDynamicUpdateSettings.Default, SetupDynamicUpdateSettings.Modes),
                "SetupDynamicUpdateUiSelector" => Choice(p.SetupDynamicUpdateUi, p.SetupDynamicUpdateUi != SetupDynamicUpdateSettings.UiDefault, SetupDynamicUpdateSettings.UiModes),
                "SetupDriversCheck" => Toggle(p.UseSetupDrivers),
                "SetupDriverPathsEditor" => Text(p.SetupDriverPaths, p.UseSetupDrivers),
                "SettingAnchor055" => Choice(p.ImageSelection, p.ImageSelection != Source("text.cc65b6582544"),
                    [Source("text.cc65b6582544"), Source("text.5965e61aee4c"), Source("text.9cbbdbe44e5d")], !p.UseGeneratedPe),
                "SettingAnchor056" => Text(p.ImageName, !p.UseGeneratedPe && p.ImageSelection == Source("text.5965e61aee4c")),
                "SettingAnchor057" => Number(p.ImageIndex, !p.UseGeneratedPe && p.ImageSelection == Source("text.9cbbdbe44e5d")),
                "SettingAnchor059" => Choice(p.CompactOsMode, p.CompactOsMode != Source("text.54a8207458f7"),
                    [Source("text.54a8207458f7"), Source("text.cdfe457406eb"), Source("text.3e0e190a761d")]),
                "SettingAnchor061" => Choice(p.DiskMode, p.DiskMode != Source("text.4a9df1058984"),
                    [Source("text.4a9df1058984"), Source("text.75134d9ce045"), Source("text.208c78ac056d"), Source("text.c74c19056e32")]),
                "SettingAnchor062" => Number(p.TargetDiskId, existing || scripted || (wipe && (!p.UseGeneratedPe || p.PeTargetMode == "fixed"))),
                "SettingAnchor063" => Number(p.TargetPartitionId, existing || scripted),
                "SettingAnchor064" => Toggle(p.FormatExistingPartition, existing),
                "DiskPartExampleEditor" => Text(p.DiskPartScript, scripted),
                "SettingAnchor066" => Choice(p.DiskLayout, true,
                    ["UEFI / GPT", "BIOS / MBR", Source("v127.layout.auto")], wipe),
                "SystemPartitionSizeEditor" => Number(p.SystemPartitionSizeMB, wipe, " MB"),
                "PauseBeforeFormattingCheck" => Toggle(p.PauseBeforeFormatting, wipe),
                "PeRecoveryPartitionCheck" => Toggle(p.PeCreateRecoveryPartition, wipe && p.UseGeneratedPe),
                "SettingAnchor067" => Number(p.RecoverySizeMB, wipe && (!p.UseGeneratedPe || p.PeCreateRecoveryPartition), " MB"),
                "ConfirmWipeDiskCheck" => Toggle(p.ConfirmWipeDisk, wipe),
                "ConfirmFormatPartitionCheck" => Toggle(p.ConfirmFormatPartition, existing && p.FormatExistingPartition),
                "ConfirmDiskScriptCheck" => Toggle(p.ConfirmDiskScript, scripted),
                "SettingAnchor070" => Choice(p.AccountMode, p.AccountMode != Source("text.5f217bcef903"),
                    [Source("text.5f217bcef903"), Source("text.cdaa9a6700f6"), Source("text.189b388c95be"), Source("text.5f78e95b6bd9")]),
                "AllowEmptyBuiltinPassword" => Toggle(p.AllowEmptyBuiltinAdministratorPassword, FirstLogonSettings.IsBuiltin(p)),
                "SettingAnchor074" => Choice(p.PasswordExpiration, p.PasswordExpiration != Source("text.1823400b7251"),
                    [Source("text.2c60316d5ea6"), Source("text.1823400b7251"), Source("text.5fb01e314f6b")], automatic),
                "SettingAnchor075" => Number(p.PasswordDays, automatic && p.PasswordExpiration == Source("text.5fb01e314f6b")),
                "SettingAnchor076" => Toggle(p.ObscurePasswords, automatic),
                "SettingAnchor078" => Choice(p.AccountLockoutMode, p.AccountLockoutMode != Source("text.a6b22befbb21"),
                    [Source("text.a6b22befbb21"), Source("text.c403e3be4e94"), Source("text.32dc006e3c25")]),
                "SettingAnchor079" => Number(p.LockoutThreshold, p.AccountLockoutMode == AccountLockoutPolicy.Custom),
                "SettingAnchor080" => Number(p.LockoutResetMinutes, p.AccountLockoutMode == AccountLockoutPolicy.Custom),
                "SettingAnchor081" => Number(p.LockoutDurationMinutes, p.AccountLockoutMode == AccountLockoutPolicy.Custom),
                "StaticIPv6Enabled" => Toggle(p.UseStaticIPv6),
                "StaticIPv6AddressEditor" => Text(p.StaticIPv6Address, p.UseStaticIPv6),
                "StaticIPv6PrefixEditor" => Number(p.StaticIPv6Prefix, p.UseStaticIPv6),
                "StaticIPv6GatewayEditor" => Text(p.StaticIPv6Gateway, p.UseStaticIPv6),
                "StaticIPv6DnsEditor" => Text(p.StaticIPv6Dns, p.UseStaticIPv6),
                "StaticIPv4Enabled" => Toggle(p.UseStaticIPv4),
                "StaticIPv4MacEditor" => Text(p.StaticIPv4Mac, p.UseStaticIPv4 || p.UseStaticIPv6),
                "StaticIPv4AddressEditor" => Text(p.StaticIPv4Address, p.UseStaticIPv4),
                "StaticIPv4GatewayEditor" => Text(p.StaticIPv4Gateway, p.UseStaticIPv4),
                "StaticIPv4DnsEditor" => Text(p.StaticIPv4Dns, p.UseStaticIPv4),
                "SettingAnchor083" => LabeledChoice(p.WifiMode, p.WifiMode != Source("text.fd17c35ec3cc"),
                    [(Source("text.307f498ede07"), Source("text.4b9816f67464")), (Source("text.fd17c35ec3cc"), Source("text.fd17c35ec3cc")), (Source("text.7f988900440d"), "WPA2-Personal（AES）"), (Source("text.df1ec7326dd7"), Source("text.d0edf1b7ef5e")), (Source("text.746505051e1e"), Source("text.0593ea9a4658")), (Source("text.3f8263c4c1b3"), Source("text.3f8263c4c1b3"))]),
                "SettingAnchor084" => Text(p.Ssid, WifiSettings.IsPreset(p)),
                "SettingAnchor085" => Toggle(p.HiddenWifi, WifiSettings.IsPreset(p)),
                "SettingAnchor086" => Toggle(p.ConnectWifi, WifiSettings.IsPreset(p)),
                "SettingAnchor088" => Text(p.WifiProfileXml, p.WifiMode == WifiSettings.Profile),
                "SettingAnchor089" => Toggle(p.BypassNetwork, p.AccountMode != Source("text.5f78e95b6bd9")),
                "SettingAnchor091" => LabeledChoice(p.PrivacyMode, p.PrivacyMode != Source("text.fd17c35ec3cc"),
                    [(Source("text.9d9c1d7fb13c"), Source("text.cf0b5e3ca189")), (Source("text.fd17c35ec3cc"), Source("text.fd17c35ec3cc")), (Source("text.cb6a542df169"), Source("text.ec9886e657bf"))]),
                "SettingAnchor092" => Toggle(p.HideOnlineAccount, p.AccountMode != Source("text.5f78e95b6bd9")),
                "SettingAnchor093" => Toggle(p.HideEula),
                "SettingAnchor094" => Toggle(p.HideOEMRegistration),
                "SettingAnchor096" => Toggle(p.PreventDeviceEncryption),
                "SettingAnchor098" => Toggle(p.VMwareTools),
                "SettingAnchor099" => Toggle(p.VBoxGuestAdditions),
                "SettingAnchor100" => Toggle(p.VirtIoGuestTools),
                "SettingAnchor101" => Toggle(p.ParallelsTools),
                "SettingAnchor103" => Toggle(p.DisableUac),
                "SettingAnchor104" => Toggle(p.DisableWpbt),
                "SettingAnchor106" => Toggle(p.UseAppLocker),
                "SettingAnchor107" => Text(p.AppLockerPolicyXml, p.UseAppLocker),
                "SettingAnchor109" => Toggle(p.DisableSac),
                "SettingAnchor110" => Toggle(p.DisableSmartScreen),
                "SettingAnchor111" => Toggle(p.DisableCoreIsolation),
                "SettingAnchor112" => Toggle(p.HardenSystemDriveAcl),
                "SettingAnchor114" => Choice(p.ProcessAuditMode, p.ProcessAuditMode != ProcessAuditSettings.Default, ProcessAuditSettings.Modes),
                "SettingAnchor116" => Toggle(p.EnableRemoteDesktop),
                "SettingAnchor117" => Toggle(p.AllowPowerShellScripts),
                "SettingAnchor119" => Toggle(p.DisableFastStartup),
                "SettingAnchor120" => Toggle(p.DisableLastAccess),
                "SettingAnchor121" => Toggle(p.DeleteJunctions),
                "SettingAnchor122" => Toggle(p.EnableLongPaths),
                "NtfsShortNamesEditor" => Toggle(p.DisableNewNtfsShortNames),
                "CustomPageFileEditor" => Toggle(p.UseCustomPageFile),
                "PageFileInitialEditor" => Number(p.PageFileInitialMiB, p.UseCustomPageFile, " MiB"),
                "PageFileMaximumEditor" => Number(p.PageFileMaximumMiB, p.UseCustomPageFile, " MiB"),
                "SettingAnchor123" => Toggle(p.TurnOffSystemSounds),
                "SettingAnchor124" => Toggle(p.DisableAutomaticRestartSignOn),
                "DisableFirstLogonAnimation" => Toggle(p.DisableFirstLogonAnimation),
                "SettingAnchor125" => Toggle(p.PreventDeviceMetadataFromNetwork),
                "DeviceCoInstallers" => Toggle(p.DisableCoInstallers),
                "SettingAnchor126" => Toggle(p.DeleteWindowsOld),
                "SettingAnchor127" => Toggle(p.DisableAppSuggestions),
                "SettingAnchor129" => Toggle(p.PreventAutomaticReboot),
                "SettingAnchor130" => Toggle(p.DisableWindowsUpdate),
                "DisableDeliveryOptimizationPeers" => Toggle(p.DisableDeliveryOptimizationPeers),
                "SettingAnchor132" => Toggle(p.HideEdgeFre),
                "SettingAnchor133" => Toggle(p.MakeEdgeUninstallable),
                "SettingAnchor134" => Toggle(p.DisableEdgeStartupBoost),
                "SettingAnchor136" => Toggle(p.UseNarrator),
                "SettingAnchor137" => Toggle(p.DisableSystemRestore),
                "SettingAnchor139" => Toggle(p.HidePowerShellWindows),
                "SettingAnchor140" => Toggle(p.KeepSensitiveFiles),
                "SettingAnchor143" => Choice(p.HideFilesMode, p.HideFilesMode != Source("text.54a8207458f7"),
                    [Source("text.54a8207458f7"), Source("text.6e430b9a678d"), Source("text.dc1dbc01abd4")]),
                "SettingAnchor144" => Toggle(p.ShowFileExtensions),
                "SettingAnchor146" => Toggle(p.ClassicContextMenu),
                "SettingAnchor147" => Toggle(p.HideInfoTip),
                "SettingAnchor149" => Toggle(p.LaunchToThisPC),
                "SettingAnchor151" => Choice(p.TaskbarSearch, true,
                    [Source("text.f2e4f338f5b2"), Source("text.f849cf64210f"), Source("text.aa7a29114a77"), Source("text.145219e726b8")]),
                "SettingAnchor154" => Choice(p.TaskbarIconsMode, p.TaskbarIconsMode != Source("text.b71c73b95540"),
                    [Source("text.b71c73b95540"), Source("text.2e47eec2d1cb"), Source("text.4ae75f74d000")]),
                "TaskbarExampleEditor" => Text(p.TaskbarIconsXml, p.TaskbarIconsMode == ShellSettings.CustomXml),
                "SettingAnchor157" => Toggle(p.DisableWidgets),
                "SettingAnchor158" => Toggle(p.LeftTaskbar),
                "SettingAnchor159" => Toggle(p.HideTaskViewButton),
                "SettingAnchor160" => Toggle(p.ShowEndTask),
                "SettingAnchor161" => Toggle(p.ShowAllTrayIcons),
                "SettingAnchor162" => Toggle(p.DisableBingResults),
                "SettingAnchor164" => Choice(p.StartTilesMode, p.StartTilesMode != Source("text.ea371476026f"),
                    [Source("text.ea371476026f"), Source("text.b3b00df3cdfb"), Source("text.4ae75f74d000")]),
                "TilesExampleEditor" => Text(p.StartTilesXml, p.StartTilesMode == ShellSettings.CustomXml),
                "SettingAnchor167" => Choice(p.StartPinsMode, p.StartPinsMode != Source("text.0b6ea014b2f6"),
                    [Source("text.0b6ea014b2f6"), Source("text.3b7c66281c7d"), Source("text.a1f94fed5e17")]),
                "PinsExampleEditor" => Text(p.StartPinsJson, p.StartPinsMode == ShellSettings.CustomJson),
                "SettingAnchor170" => Choice(p.DesktopIconsMode, p.DesktopIconsMode != Source("text.86db4171d7fb"),
                    [Source("text.86db4171d7fb"), Source("text.4faf6dc38dda")]),
                "SettingAnchor171" => Toggle(p.DesktopControlPanel, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor172" => Toggle(p.DesktopDesktop, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor173" => Toggle(p.DesktopDocuments, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor174" => Toggle(p.DesktopDownloads, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor175" => Toggle(p.DesktopGallery, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor176" => Toggle(p.DesktopHome, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor177" => Toggle(p.DesktopMusic, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor178" => Toggle(p.DesktopNetwork, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor179" => Toggle(p.DesktopPictures, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor180" => Toggle(p.DesktopRecycleBin, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor181" => Toggle(p.DesktopThisPC, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor182" => Toggle(p.DesktopUserFiles, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor183" => Toggle(p.DesktopVideos, p.DesktopIconsMode == DesktopSettings.CustomIcons),
                "SettingAnchor184" => Toggle(p.DeleteEdgeDesktopIcon),
                "EdgeInstallShortcut" => Toggle(p.PreventEdgeDesktopShortcut),
                "SettingAnchor186" => Choice(p.StartFoldersMode, p.StartFoldersMode != Source("text.0b8312769b1d"),
                    [Source("text.0b8312769b1d"), Source("text.2f5da1189a84")]),
                "SettingAnchor187" => Toggle(p.StartFolderDocuments, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor188" => Toggle(p.StartFolderDownloads, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor189" => Toggle(p.StartFolderFileExplorer, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor190" => Toggle(p.StartFolderMusic, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor191" => Toggle(p.StartFolderNetwork, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor192" => Toggle(p.StartFolderPersonalFolder, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor193" => Toggle(p.StartFolderPictures, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor194" => Toggle(p.StartFolderSettings, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor195" => Toggle(p.StartFolderVideos, p.StartFoldersMode == DesktopSettings.CustomFolders),
                "SettingAnchor197" => Choice(p.VisualEffectsMode, p.VisualEffectsMode != Source("text.54a8207458f7"),
                    [Source("text.54a8207458f7"), Source("text.0d99c61e9aac"), Source("text.43429bacff9b"), Source("text.b1e90f82912d")]),
                "SettingAnchor199" => Toggle(p.EffectControlAnimations, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor200" => Toggle(p.EffectAnimateMinMax, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor201" => Toggle(p.EffectTaskbarAnimations, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor202" => Toggle(p.EffectDWMAeroPeekEnabled, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor203" => Toggle(p.EffectMenuAnimation, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor204" => Toggle(p.EffectTooltipAnimation, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor205" => Toggle(p.EffectSelectionFade, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor206" => Toggle(p.EffectDWMSaveThumbnailEnabled, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor207" => Toggle(p.EffectCursorShadow, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor208" => Toggle(p.EffectListviewShadow, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor209" => Toggle(p.EffectThumbnailsOrIcon, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor210" => Toggle(p.EffectListviewAlphaSelect, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor211" => Toggle(p.EffectDragFullWindows, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor212" => Toggle(p.EffectComboBoxAnimation, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor213" => Toggle(p.EffectFontSmoothing, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor214" => Toggle(p.EffectListBoxSmoothScrolling, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor215" => Toggle(p.EffectDropShadow, p.VisualEffectsMode == VisualEffectsSettings.Custom),
                "SettingAnchor217" => Choice(p.ColorSettingsMode, p.ColorSettingsMode != Source("text.6c8cb4a632da"),
                    [Source("text.6c8cb4a632da"), Source("text.7d8ba5147397")]),
                "SettingAnchor219" => Choice(p.WindowsColorTheme, true,
                    [Source("text.aa0819dfc4d8"), Source("text.a6b75d068032")], ColorSettings.IsCustom(p)),
                "SettingAnchor220" => Choice(p.AppsColorTheme, true,
                    [Source("text.aa0819dfc4d8"), Source("text.a6b75d068032")], ColorSettings.IsCustom(p)),
                "SettingAnchor221" => Color(p.AccentColorHex, ColorSettings.IsCustom(p)),
                "SettingAnchor222" => Toggle(p.EnableColorTransparency, ColorSettings.IsCustom(p)),
                "SettingAnchor223" => Toggle(p.AccentColorOnBorders, ColorSettings.IsCustom(p)),
                "SettingAnchor225" => Choice(p.WallpaperMode, p.WallpaperMode != Source("text.5adaebfcffd9"),
                    [Source("text.5adaebfcffd9"), Source("text.2c2952107a47"), Source("text.3e2018867839")]),
                "SettingAnchor226" => Color(p.WallpaperColorHex, WallpaperSettings.IsSolid(p)),
                "WallpaperImageEditor" => Text(p.WallpaperImageScript, WallpaperSettings.IsScript(p)),
                "SettingAnchor229" => Choice(p.LockScreenMode, p.LockScreenMode != Source("text.c53ce0b8874c"),
                    [Source("text.c53ce0b8874c"), Source("text.082cb2ddf7ad")]),
                "LockScreenImageEditor" => Text(p.LockScreenImageScript, ImageBackgroundSettings.IsLockScript(p)),
                "SettingAnchor232" => Toggle(p.RestartExplorerAfterScripts),
                "ExportManualFilename" => Toggle(p.ExportNonAutomaticFilename),
                _ => null
            };
        }
    }
}
