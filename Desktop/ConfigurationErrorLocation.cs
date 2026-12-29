using UnattendLocal.Core;

namespace UnattendLocal.Desktop;

public sealed record ConfigurationErrorLocation(SettingSearchResult Setting, int? UserIndex = null, int? ScriptIndex = null)
{
    public string Path => global::UnattendLocal.Localization.UiText.Concat([Setting.Page, " → ", Setting.Title], [false, false, false]);
    public string ActionText => Setting.Target == "ConfirmImportedXmlRiskCheck" ? global::UnattendLocal.Localization.UiText.Source("v129.importRisk.action") : Setting.Target == "SettingAnchor000" ? global::UnattendLocal.Localization.UiText.Source("text.555ac7a39a71") : global::UnattendLocal.Localization.UiText.Source("text.90e01acb5c9e");

    public static ConfigurationErrorLocation? FromException(Exception error) => error is ConfigurationValidationException known
        ? FromField(known.Field, known.UserIndex, known.ScriptIndex) : null;

    public static ConfigurationErrorLocation? FromField(string field, int? userIndex = null, int? scriptIndex = null)
    {
        if (field is "Users.Name" or "Users.Password" or nameof(InstallPlan.Users)) {
            string target = field == "Users.Name" ? "UserNameEditor" : field == "Users.Password" ? "UserPasswordEditor" : "AddUserButton";
            string title = field == "Users.Name" ? global::UnattendLocal.Localization.UiText.Source("text.077ee596fe81") : field == "Users.Password" ? global::UnattendLocal.Localization.UiText.Source("text.6d1b4fc22349") : global::UnattendLocal.Localization.UiText.Source("text.2115004781b1");
            if (userIndex.HasValue) title = global::UnattendLocal.Localization.UiText.Concat([title, global::UnattendLocal.Localization.UiText.Format("message.cada219637ac", new string[] { global::UnattendLocal.Localization.UiText.Arg((userIndex.Value + 1), 0, null) })], [false, false]);
            return new(new(title, global::UnattendLocal.Localization.UiText.Source("text.4e21977cff0f"), 4, target, "user", ""), userIndex);
        }
        string targetName = field switch {
            nameof(InstallPlan.WindowsColorTheme) => "SettingAnchor219",
            nameof(InstallPlan.AppsColorTheme) => "SettingAnchor220",
            nameof(InstallPlan.ProcessAuditMode) => "SettingAnchor114",
            nameof(InstallPlan.LockKeyMode) => "SettingAnchor024",
            nameof(InstallPlan.StickyKeysMode) => "SettingAnchor032",
            nameof(InstallPlan.ComputerNameMode) => "SettingAnchor006",
            nameof(InstallPlan.ComputerNameScript) => "ComputerNameScriptEditor",
            nameof(InstallPlan.BypassTPMCheck) => "SettingAnchor049",
            nameof(InstallPlan.BypassSecureBootCheck) => "SettingAnchor050",
            nameof(InstallPlan.BypassRAMCheck) => "SettingAnchor051",
            nameof(InstallPlan.ImageLanguage) => "SettingAnchor011",
            nameof(InstallPlan.Locale) => "SettingAnchor012",
            nameof(InstallPlan.JapaneseKeyboardLayout) => "JapaneseKeyboardLayoutEditor",
            nameof(InstallPlan.Keyboard) => "SettingAnchor013",
            nameof(InstallPlan.SecondLocale) => "SettingAnchor015",
            nameof(InstallPlan.SecondKeyboard) => "SettingAnchor016",
            nameof(InstallPlan.ThirdLocale) => "SettingAnchor018",
            nameof(InstallPlan.ThirdKeyboard) => "SettingAnchor019",
            nameof(InstallPlan.GeoId) => "SettingAnchor020",
            nameof(InstallPlan.RegisteredOwner) => "RegisteredOwnerEditor",
            nameof(InstallPlan.RegisteredOrganization) => "RegisteredOrganizationEditor",
            nameof(InstallPlan.Ssid) => "SettingAnchor084",
            nameof(InstallPlan.WifiPassword) => "WifiPassword",
            nameof(InstallPlan.WifiMode) => "SettingAnchor083",
            nameof(InstallPlan.WifiProfileXml) => "SettingAnchor088",
            nameof(InstallPlan.LockoutThreshold) => "SettingAnchor079",
            nameof(InstallPlan.LockoutDurationMinutes) => "SettingAnchor081",
            nameof(InstallPlan.LockoutResetMinutes) => "SettingAnchor080",
            nameof(InstallPlan.AccountLockoutMode) => "SettingAnchor078",
            nameof(InstallPlan.WorkgroupName) => "WorkgroupEditor",
            nameof(InstallPlan.PeLogPath) => "PeLogEditor",
            nameof(InstallPlan.SetupDynamicUpdateMode) => "SetupDynamicUpdateModeSelector",
            nameof(InstallPlan.SetupDynamicUpdateUi) => "SetupDynamicUpdateUiSelector",
            nameof(InstallPlan.TaskbarIconsXml) => "TaskbarExampleEditor",
            nameof(InstallPlan.StartTilesXml) => "TilesExampleEditor",
            nameof(InstallPlan.AppLockerPolicyXml) => "SettingAnchor107",
            nameof(InstallPlan.AccentColorHex) => "SettingAnchor221",
            nameof(InstallPlan.ColorSettingsMode) => "SettingAnchor217",
            nameof(InstallPlan.WallpaperColorHex) => "SettingAnchor226",
            nameof(InstallPlan.WallpaperMode) => "SettingAnchor225",
            nameof(InstallPlan.WallpaperImageScript) => "WallpaperImageEditor",
            nameof(InstallPlan.LockScreenImageScript) => "LockScreenImageEditor",
            nameof(InstallPlan.LockScreenMode) => "SettingAnchor229",
            nameof(InstallPlan.CompactOsMode) => "SettingAnchor059",
            nameof(InstallPlan.VisualEffectsMode) => "SettingAnchor197",
            nameof(InstallPlan.HideFilesMode) => "SettingAnchor143",
            nameof(InstallPlan.PreventDeviceEncryption) => "SettingAnchor096",
            nameof(InstallPlan.HideEdgeFre) => "SettingAnchor132",
            nameof(InstallPlan.DisableEdgeStartupBoost) => "SettingAnchor134",
            nameof(InstallPlan.DisableUac) => "SettingAnchor103",
            nameof(InstallPlan.DisableWpbt) => "SettingAnchor104",
            nameof(InstallPlan.PeUseBootEx) => "PeUseBootExCheck",
            nameof(InstallPlan.ConfirmPeModeConversion) => "ConfirmPeModeConversionCheck",
            nameof(InstallPlan.Scripts) => "ScriptExampleEditor",
            nameof(InstallPlan.TaskbarSearch) => "SettingAnchor151",
            nameof(InstallPlan.TaskbarIconsMode) => "SettingAnchor154",
            nameof(InstallPlan.StartTilesMode) => "SettingAnchor164",
            nameof(InstallPlan.StartPinsMode) => "SettingAnchor167",
            nameof(InstallPlan.PrivacyMode) => "SettingAnchor091",
            nameof(InstallPlan.TimeZoneMode) => "SettingAnchor021",
            nameof(InstallPlan.PasswordExpiration) => "SettingAnchor074",
            nameof(InstallPlan.UseSetupDrivers) => "SetupDriversCheck",
            nameof(InstallPlan.UsePeLogPath) => "PeLogCheck",
            nameof(InstallPlan.UseGeneratedPe) => "GeneratedPeMode",
            nameof(InstallPlan.PeTargetMode) => "PeDiskSelectionMode",
            nameof(InstallPlan.PeMinDiskGiB) or nameof(InstallPlan.PeMaxDiskGiB) => "PeMinCapacityEditor",
            nameof(InstallPlan.PeMatchDiskIndex) => "PeMatchIndexEditor",
            nameof(InstallPlan.PeTargetScript) => "PeTargetScriptEditor",
            nameof(InstallPlan.PeOfflinePackageNames) => "PeOfflinePackagesCheck",
            nameof(InstallPlan.ConfirmWipeDisk) => "ConfirmWipeDiskCheck",
            nameof(InstallPlan.ConfirmFormatPartition) => "ConfirmFormatPartitionCheck",
            nameof(InstallPlan.ConfirmDiskScript) => "ConfirmDiskScriptCheck",
            nameof(InstallPlan.ImageSelection) => "SettingAnchor055",
            nameof(InstallPlan.ImageName) => "SettingAnchor056",
            nameof(InstallPlan.DiskMode) => "SettingAnchor061",
            nameof(InstallPlan.TargetPartitionId) => "SettingAnchor063",
            nameof(InstallPlan.SystemPartitionSizeMB) => "SystemPartitionSizeEditor",
            nameof(InstallPlan.RecoverySizeMB) => "SettingAnchor067",
            nameof(InstallPlan.DiskPartScript) => "DiskPartExampleEditor",
            nameof(InstallPlan.TargetDiskId) => "SettingAnchor062",
            nameof(InstallPlan.DiskLayout) => "SettingAnchor066",
            nameof(InstallPlan.ImageIndex) => "SettingAnchor057",

            nameof(InstallPlan.PageFileInitialMiB) => "PageFileInitialEditor",
            nameof(InstallPlan.PageFileMaximumMiB) => "PageFileMaximumEditor",
            nameof(InstallPlan.InitialVolume) or "InitialVolumeEditor" or "InitialVolumeSlider" => "InitialVolumeToggle",
            nameof(InstallPlan.LidAc) or nameof(InstallPlan.LidDc) or
            nameof(InstallPlan.PowerDisplayAcMinutes) or nameof(InstallPlan.PowerDisplayDcMinutes) or
                nameof(InstallPlan.PowerSleepAcMinutes) or nameof(InstallPlan.PowerSleepDcMinutes) or
                nameof(InstallPlan.PowerHibernateAcMinutes) or nameof(InstallPlan.PowerHibernateDcMinutes) or
                nameof(InstallPlan.PowerDiskAcMinutes) or nameof(InstallPlan.PowerDiskDcMinutes) => "PowerTimeoutsPanel",
            nameof(InstallPlan.PowerPlanMode) => "PowerPlanModeEditor",
            nameof(InstallPlan.CustomPowerPlanGuid) => "PowerPlanGuidEditor",
            nameof(InstallPlan.ErrorReportingMode) => "ErrorReportingModeEditor",
            nameof(InstallPlan.XmlComponents) => "AdditionalXmlSection",
            nameof(InstallPlan.StaticIPv4Mac) => "StaticIPv4MacEditor",
            nameof(InstallPlan.StaticIPv4Address) => "StaticIPv4AddressEditor",
            nameof(InstallPlan.StaticIPv4SubnetMask) or nameof(InstallPlan.StaticIPv4Prefix) => "StaticIPv4SubnetEditor",
            nameof(InstallPlan.StaticIPv4Gateway) => "StaticIPv4GatewayEditor",
            nameof(InstallPlan.StaticIPv4Dns) => "StaticIPv4DnsEditor",
            nameof(InstallPlan.StaticIPv6Address) => "StaticIPv6AddressEditor",
            nameof(InstallPlan.StaticIPv6Prefix) => "StaticIPv6PrefixEditor",
            nameof(InstallPlan.StaticIPv6Gateway) => "StaticIPv6GatewayEditor",
            nameof(InstallPlan.StaticIPv6Dns) => "StaticIPv6DnsEditor",
            nameof(InstallPlan.SetupDriverPaths) => "SetupDriverPathsEditor",
            nameof(InstallPlan.ImportedXml) => "SettingAnchor000",
            nameof(InstallPlan.ConfirmImportedXmlRisk) => "ConfirmImportedXmlRiskCheck",
            nameof(InstallPlan.AccountMode) => "SettingAnchor070",
            nameof(InstallPlan.BuiltinAdministratorPassword) => "BuiltinAdministratorPassword",
            nameof(InstallPlan.ComputerName) => "SettingAnchor007",
            nameof(InstallPlan.CustomProductKey) => "SettingAnchor044",
            nameof(InstallPlan.ActivationProductKey) => "SettingAnchor047",
            nameof(InstallPlan.TaskbarCalendar) => "TaskbarCalendar",
            nameof(InstallPlan.NotificationCenter) => "NotificationCenter",
            nameof(InstallPlan.ExplorerCompact) => "ExplorerCompact",
            nameof(InstallPlan.ExplorerRecent) => "ExplorerRecent",
            nameof(InstallPlan.ExplorerFrequent) => "ExplorerFrequent",
            nameof(InstallPlan.ExplorerCloud) => "ExplorerCloud",
            nameof(InstallPlan.EditionId) => "SettingAnchor043",
            nameof(InstallPlan.EditionMode) => "SettingAnchor042",
            nameof(InstallPlan.PasswordDays) => "SettingAnchor075",
            nameof(InstallPlan.ClassicContextMenu) => "SettingAnchor146",
            nameof(InstallPlan.StartPinsJson) => "PinsExampleEditor",
            nameof(InstallPlan.KeepSensitiveFiles) => "SettingAnchor140",
            nameof(InstallPlan.TimeZone) => "SettingAnchor022",
            nameof(InstallPlan.Architecture) => "SettingAnchor009",
            _ => field // WPF binding validation supplies the actual named control.
        };
        var setting = SettingsSearchCatalog.All.FirstOrDefault(candidate => candidate.Target == targetName && candidate.AppId.Length == 0);
        if (setting?.Target == "InitialVolumeToggle" && field != "InitialVolumeToggle")
            setting = setting with { Target = "InitialVolumeEditor" };
        return setting is null ? null : new(setting, userIndex, scriptIndex);
    }
}
