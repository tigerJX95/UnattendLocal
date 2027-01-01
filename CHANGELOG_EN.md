# Version history

[Back to the README](README_EN.md) · [简体中文](CHANGELOG.md)

## V1.71 Answer file import and file replacement

### Edition and product keys

- Restore the manual prompt when an XML file has an all-zero installation key and `WillShowUI=Always` without a recovery comment. (#100)
- Match public installation keys regardless of case or surrounding whitespace. Changing the SKU leaves the selected image name or index intact. Correct legacy imports only when the original XML, baseline and current fields match a known misclassification. (#101)
- Read installation and activation keys from their respective setup passes. Flag conflicts with recovery metadata and retain explicit activation settings as well as automatic reuse of custom keys. (#102)
- Block ambiguous or nested key fields without including keys in error messages. Preserve identical copies of an entire Setup component on unedited imports and reject ambiguous changes. (#103)

### Saving files

- Apply the existing access rules to the temporary file before writing on ACL-capable Windows volumes. Require replacement to preserve access controls, retain support for ordinary FAT-family installation media and restrict temporary file permissions on Unix. (#104)
- Report a collision if a file appears during a new save. Refuse to overwrite reparse points and clean up only temporary files created by the current operation. (#105)

See [import and save behavior](docs/V171.md#english).

## V1.70 Device installation and Edge desktop shortcuts

### Deployment settings

- Desktop and folders now separates cleanup of existing Edge shortcuts on public and user desktops from a new policy for later installations. The policy is off by default. The script skips the write and logs a warning if it finds a default or channel-specific shortcut policy or cannot read the policy settings. The export check flags references to the same policy in other scripts. (#91)
- OOBE now has separate controls for blocking network downloads of device metadata and disabling device co-installers. Both are off in new plans. Blocking metadata downloads alone leaves vendor co-installers available. Disabling co-installers can affect optional features in older driver packages. (#92)

### Compatibility and interface

- [Migration of older plans](docs/V170.md#english) maps the combined JSON field to both device settings. Explicit values for individual settings take precedence. XML import checks the execution stage and commands. A single recognized command restores only its matching option. When a merge is unsafe, the tool preserves the original content and prevents overwriting it.
- Updated search, help, plan comparisons and export checks in all six interface languages.
- Fixed a generic taskbar icon on startup by reloading the embedded icon once after the main window first renders.
- Added generation and import checks for all 16 combinations of the four settings on three target architectures. Build and release tests now cover three-part version numbers, release candidate tags and asset names.

## V1.69 Deployment checks, taskbar calendar and script previews

### Setup and deployment checks

- [Local WIM inspection](docs/V169.md#english) compares the generic installation key's SKU with the image Edition ID after a unique match by actual index or image name. A shortcut returns to edition selection without changing the index. Inconclusive matches stay unresolved. This check does not verify activation. (#85)
- [Setup logs](docs/SetupLogs.md#english) now include `Specialize.log`, `DefaultUser.log`, `FirstLogon.log` and `UserOnce.log`. Choose a log by stage, combine a keyword with the possible-error filter, then clear the filters to see the surrounding lines in order. (#86)
- A single folder icon beside the configuration set status opens the `$OEM$` preview and controls. Previewing a folder leaves the setting unchanged and saves no local path. Setup and export checks distinguish Windows Setup, generated PE scripts and imported scripts. They warn when Setup may copy other files from the media root. (#87)
- Filter app removals by impact, recovery method and selection. Bulk changes affect only visible items. Hidden selections stay checked and are counted. Recovery guidance updates when Microsoft Store is selected for removal. (#88)

### System preferences

- Disable hibernation on the target independently. Validation identifies conflicting lid actions on AC power or battery. Existing timers are retained, with guidance about fast startup and hybrid sleep. (#89)
- Four independent File Explorer options control compact view, recent files, frequent folders and Office.com files or account recommendations. All default to keeping existing settings. Hiding items leaves files, history and pins intact. (#90)
- Basic settings can keep the current taskbar calendar, show only the Gregorian calendar or add a Simplified or Traditional Chinese lunar calendar. This leaves the region, time zone and short date format unchanged. Windows provides holiday names. Check local announcements for days off and adjusted working days. (#94, #95)
- Start and taskbar settings now control notification center independently of app notifications. Disabling it may prevent the Windows 11 calendar from opening. The settings pages and export review warn about the conflict without clearing the calendar choice or blocking export. (#96, #97)

### Custom scripts and interface

- Read and copy a [template script](docs/ScriptTemplates.md) directly below the picker. The adjacent add icon creates an editable, disabled copy. Selecting another template preserves edits in the list.
- A separate pencil icon starts a blank script. The editor follows the list, with the name, phase and format below the script. Import and Save As instructions are collapsible.
- Directory and network examples have distinct icons and aligned descriptions. A check icon with a tooltip now opens offline update package review. All six interface languages include the new text.

## V1.68 Follow Windows display language and app theme

### Features and improvements

- The [language and theme menus](docs/Localization.md#english) now default to **Use system setting**. Pin one of the six interface languages or select Light or Dark. Each preference is saved independently, even when the selected value matches the current Windows setting.
- The tool matches the current user's Windows display language. For Chinese, an explicit script takes precedence over the region. If no built-in language matches, the interface uses English and stays in automatic mode.
- The theme follows the Windows app color mode. The palette and title bars refresh when Windows reports a change or the main window regains focus. Upgrades preserve valid preferences and reset only missing or invalid entries to automatic mode.
- Language loading and regression checks share the language manifest and menu resources. Expanded checks cover localized menu labels, commands, package identifiers, duplicate choices, UTC offsets and consistent JSON and XML output across interface languages and regional formats.

### Fixes

- Corrected English terms for installation images, answer files, Start tiles and app removal. Help in all six languages now describes read-only local WIM inspection and includes a DISM example with a replaceable path.
- Fixed spacing and argument errors in DISM and Windows Setup examples. Language pack validation and regression tests now check the command syntax.
- Restored the exact command `netsh wlan export profile key=clear` in the English Wi-Fi profile message and clarified that the exported key is stored in plain text. Language pack validation now protects the command.
- Clarified English descriptions of the Sticky Keys shortcut, modifier lock, taskbar icon and system sounds. Explained the machine-wide scope of the AutoRun policy and corrected the AppLocker rule collection count and script merge warnings.

## V1.67 Read-only WIM inspection and deployment options

### Features and improvements

- [Inspect local WIM files](docs/V167.md) without mounting them. The list shows each index, display name, image name, architecture, expanded size and creation date. Details include OS version, edition ID, languages, installation type, file and directory counts, and modification time. Open another file or copy a cell, row, property or full set of details.
- Match the plan by index or original image name. The list marks a unique match and reports missing or ambiguous matches and architecture or language differences. Browsing another row leaves the installation target unchanged.
- Check the generated XML for first sign-in commands. If the configuration does not confirm administrator privileges, the review warns about possible UAC prompts or command failures.
- Apply Windows 11 Start pins only once for an empty layout or valid custom JSON. Toggling the option preserves other properties and formatting.
- Configure separate lid actions for AC and battery power. Keep current settings by default, do nothing, sleep, hibernate or shut down.
- Updated messages and help in all six languages, including new plan prompts, OEM examples and terminology. Expanded localization checks for file filters, diagnostics and deployment options.

### Fixes

- Corrected the English save-plan title and clarified that omitting credential fields leaves custom script contents intact. [#76](https://github.com/tigerJX95/UnattendLocal/issues/76)
- Corrected the English MAC address example and aligned network scope, IPv6 prefix and CompactOS guidance with validation rules. [#77](https://github.com/tigerJX95/UnattendLocal/issues/77)
- Removed stray spaces from script file patterns in the English Save As dialog. Language pack loading and translation imports now validate filter labels and patterns. [#78](https://github.com/tigerJX95/UnattendLocal/issues/78)
- Restored specific validation messages for account lockout policies and Sticky Keys. Invalid lockout settings now point to the affected field. [#79](https://github.com/tigerJX95/UnattendLocal/issues/79)
- Check the final UTF-8 JSON size before saving. Plans over 128 MiB leave the existing file untouched. [#80](https://github.com/tigerJX95/UnattendLocal/issues/80)
- Show the file name and time of the last successful setup log read, with the full path on hover. Mark the previous preview if a subsequent read fails. [#81](https://github.com/tigerJX95/UnattendLocal/issues/81)
- Fixed a white flash in dark mode while typing, deleting characters or composing text in settings search. Old results remain unavailable during refresh.

## V1.66 Indonesian support and configuration summary fixes

Release date　2026-12-27

- Added Indonesian (Bahasa Indonesia). All six built-in languages cover settings, help, tooltips, search, validation errors, warnings, the installation log viewer and export summaries.
- Search settings by name or alias in Indonesian, Chinese or English when using the Indonesian interface. Switching the interface language preserves the target Windows language, regional format, keyboard, time zone and entered values.
- The computer name prompt during setup now supports Indonesian and follows the target Windows display language. Importing older answer files still recognizes the previous built-in prompt scripts.
- Fixed untranslated Wi-Fi configuration and Edge uninstall labels in the configuration summary. Corrected the Indonesian messages for default and read-only PE log directories while preserving custom paths.
- Clarified when Smart App Control (SAC) can be turned back on directly and when Windows may still require a reset or reinstall.

## V1.65 Japanese and Korean support, SKU display and safer imports

- Added Japanese and Korean across settings, help, tooltips, validation errors, warnings, the installation log viewer and export summaries. The language menu now shows all five names in the current interface language.
- Switching languages refreshes settings search, regional options, app removal filters and the redacted XML preview. It leaves the target Windows language and region, user input and script contents unchanged.
- The computer name prompt during setup now supports Traditional Chinese, Japanese and Korean based on the target Windows display language. Import still recognizes older built-in prompts.
- Fixed a blank SKU selection that could appear alongside a generic installation key. Saved SKU identifiers now match regardless of case. In generic key mode, a missing or unknown SKU hides the key and validation points to the edition selector.
- XML import checks both WinPE and non-WinPE driver credentials for redaction markers, even after a language change. This prevents a preview placeholder from being used as a password.
- External language packs and manifests reject unsafe control characters, reserved Windows device names and conflicting language codes that differ only in case. The preview escapes translated text for XML.
- Moved actions for the desktop background, lock screen and other settings next to their labels. Long labels wrap. The default app associations XML import button now appears in the script toolbar.

## V1.64 Storage Sense, date and time formats, and XML security fixes

- Under **OOBE → Storage Sense**, choose a cleanup schedule and configure temporary files, the Recycle Bin and Downloads. Existing policies remain in effect by default. If you set a retention period for Downloads, Windows may delete files that have not been opened for longer than that period.
- Under **Basic settings → Date and time formats**, choose one of four short date formats and a 12-hour or 24-hour clock. These options apply to the first user to sign in without changing the time zone, system language or other accounts. [Settings guide](docs/StorageAndRegionalFormats.md#english)
- Find both groups with Ctrl+F, save them in a plan, or import, edit and remove them in XML. Import preserves manually edited scripts and prevents overwriting scripts with conflicting names.
- Fixed XML previews that could expose passwords, product keys and embedded Wi-Fi keys in some nonstandard structures. Redaction leaves the original installation file unchanged. [#66](https://github.com/tigerJX95/UnattendLocal/issues/66)
- XML import now checks nesting depth, node counts and attributes before building the document tree. It rejects disallowed processing instructions and files that exceed the limits, including older files. [#67](https://github.com/tigerJX95/UnattendLocal/issues/67)

## V1.63 Sound, power, clipboard and settings search

- Control the Windows 11 startup sound and system event sounds separately under **OOBE → Sound and volume**. Older plans with the combined setting enabled retain both effects. Existing additional XML drafts remain editable. [#63](https://github.com/tigerJX95/UnattendLocal/issues/63)
- Set the default playback volume or mute the device at first sign-in. The rounded slider and percentage field stay in sync from 0% to 100%. Adjusting volume alone preserves the mute state.
- Configure screen, sleep, hibernation and idle disk timers separately for AC and battery power. For each of the eight timers, keep the existing value, select a preset or enter 1–1440 minutes. [Power and sound settings](docs/NativePreferences.md)
- Manage clipboard history and cross-device sync independently. Keep the existing policy, let users opt in or block the feature.
- Press Ctrl+F to see current settings. Filter by active or configured settings, changes from a new plan’s defaults, or both. Sensitive fields show only whether a value is present. [Settings search](docs/SettingsSearch.md)
- XML import checks the contents and execution stage of built-in scripts, preserves unrecognized custom scripts and flags conflicts for review.
- Enter static IP settings, the PE log path and custom layouts before enabling them. Copying an example now gives a paste-ready MAC address, subnet mask or PE log path. Read-only fields and guidance-only placeholders no longer advertise example copying.

## V1.62 Startup sound, Setup failure logs and default app associations

- Add a draft to disable the Windows 11 startup sound under Custom scripts → Additional XML. It starts disabled. Enabling and confirming it leaves other system sounds unchanged. [#63](https://github.com/tigerJX95/UnattendLocal/issues/63)
- The new **Log inspection** section under **Check and export** explains how to use the log viewer. The failure log command heading and instructions now follow the active theme.
- Open a log with the folder icon. Enter the answer file and log directory to preview a Windows Setup command with `/Unattend` and `/CopyLogs`. Right-click the preview and choose **Copy full command**. Setup collects logs on failure. Copying the command does not start Setup.
- Import a default app associations XML file exported by DISM. After validation, the editor creates a disabled system-phase PowerShell script for file and protocol associations at first sign-in for new accounts.
- Fix the PowerShell editor copying placeholder text as an example. Copy example is available only for built-in examples. Script content can still be copied separately.
- Update the upstream UnattendGenerator MIT copyright notice through 2026.

## V1.61 Computer name validation and answer file compatibility

- Validate script-generated computer names during Windows Setup. Names longer than 15 characters or containing invalid characters are rejected before registry writes. Recognized naming scripts in older answer files remain supported. [#59](https://github.com/tigerJX95/UnattendLocal/issues/59)
- New answer XML can record the GitHub repository and commit used for the build, including GitHub Actions builds of forks. Offline export works without Git, and re-export preserves existing generator provenance from imported answer files. [#60](https://github.com/tigerJX95/UnattendLocal/issues/60)
- Switching an imported answer file to PE installation reports a conflict if `ImageInstall` contains unrecognized settings. Switching back to Windows Setup preserves those settings on export. [#58](https://github.com/tigerJX95/UnattendLocal/issues/58)
- Move Copy example to the context menu of the relevant editors. The custom script editor also offers a command to copy the current script content. [#61](https://github.com/tigerJX95/UnattendLocal/issues/61)

## V1.60 Installation mode conversion and validation navigation

- Switch imported Windows Setup answer files to PE script installation. Export checks partitioning, image selection and PE commands, and asks for confirmation before replacing recognized Setup installation settings. If a setting cannot be converted safely, export stops and identifies the conflict. Conversion preserves the original generator commit information.
- Add an optional setting to request Windows UEFI CA 2023 boot files during PE deployment. It is off by default and applies to fixed UEFI / GPT layouts. A Secure Boot VM booted from its system disk with a 2023-signed boot manager after automated PE partitioning and installation. [#55](https://github.com/tigerJX95/UnattendLocal/issues/55)
- Offer Go to alongside OK for configuration errors in language and region, Wi-Fi, Start and taskbar layouts, and other editable settings.
- Select an English 101/102-key or Japanese JIS 106/109-key hardware layout for Windows Setup in Basic settings. Import an existing layout and export the edited XML or answer ISO. The default leaves the choice to Windows. [#56](https://github.com/tigerJX95/UnattendLocal/issues/56)
- Fix PE answer files generated by this tool being locked on reimport when `$OEM$` file copying was enabled. Custom PE commands remain protected. Validation now points to the imported XML when the installation mode is locked. [#54](https://github.com/tigerJX95/UnattendLocal/issues/54)
- Verified Start pins with `"applyOnce": true` on Windows 11 24H2 (26100.9711), 25H2 (26200.9974) and 26H2 (26300.9974). Apps unpinned by the user stay unpinned after signing in again. [#48](https://github.com/tigerJX95/UnattendLocal/issues/48) [#49](https://github.com/tigerJX95/UnattendLocal/issues/49)

## V1.59.1 Traditional Chinese and settings search improvements

- Add a Traditional Chinese interface. Select 繁體中文 from the language menu to switch immediately.
- Keep settings search open when changing categories. The query stays in place and filters the new category. Confirm a result to close search and go to that setting.
- Place the category selector before the search field. The eraser clears keywords while keeping the category. Reopening starts with an empty field and all categories. The footer shows the keyboard shortcuts.
- Remove duplicate close buttons from the Start folders illustration and deployment review windows. Use Esc or the title bar’s close button to dismiss them.

## V1.59 setup options and Windows 11 Start menu improvements (release date TBD)

- Add an option under OOBE → Windows Update to disable Delivery Optimization peering. It is off by default. Windows Update can still download from HTTP sources when enabled. [#46](https://github.com/tigerJX95/UnattendLocal/issues/46)
- Add an OOBE option to turn off the first sign-in animation. It is off by default. Enabling it also hides the Microsoft account service opt-in prompt at first sign-in. [#47](https://github.com/tigerJX95/UnattendLocal/issues/47)
- Check Windows 11 Start layout JSON both in the editor and before export. Duplicate properties or a non-boolean `applyOnce` value trigger an error. If export is blocked, Go to opens the layout editor. [#48](https://github.com/tigerJX95/UnattendLocal/issues/48)
- Improve Start pin deployment on Windows 11 26H2. New users see either no pins or the specified apps in the configured order at first sign-in. Export upgrades recognized legacy Start pin scripts. [#49](https://github.com/tigerJX95/UnattendLocal/issues/49)
- Improve classic context menu compatibility on Windows 11 26H2. Export adds the required settings to recognized single-entry configurations imported from older versions. [#50](https://github.com/tigerJX95/UnattendLocal/issues/50)
- Improve navigation from export errors. When the setting card fits in the window, Go to shows its instructions, controls and editor together. In a smaller window, it brings the affected field into view.

## V1.58.2 fixes XML import and password merging

- Fix XML export retaining the old plaintext account password when only leading or trailing spaces were changed. The matching automatic logon password is updated as well.
- Preserve legacy account lockout, keyboard lock, and Sticky Keys commands with out-of-range numeric values. Other recognized settings remain editable and exportable.
- Widen Help and About and fit the initial height to the About content. When space is limited, the page scrolls and keeps partially visible text out of the opening view.

## V1.58.1 Fixes XML import and pre-export review

- Recognize `zh-CN` as a first-group regional format and `zh-CN`, `en-US`, and `en-GB` as input-profile shorthand. Preserve their original spelling on export when left unchanged.
- Refresh imported XML review as settings change and clear issues individually as they are resolved. Preview and export validate the current plan and the merged XML.
- Improve editing and merging after importing XML. Export applies edits that can be merged safely and preserves untouched content in the source. For supported legacy script commands, the option shows the script and line number when an edit cannot be isolated. Undo that edit to keep the original command and export the other changes.
- Export imported XML as a draft for manual editing even when settings are invalid. The draft includes mergeable edits and identifies original commands kept because of conflicts. If generation cannot produce a merge, export a copy of the source.
- Flag invalid image indexes before generation. For PE disk selection by matching criteria, at runtime, or by script, the review follows the selected mode.

[XML import](docs/XmlImport.md) · [PE script installation](docs/GeneratedPe.md)

## V1.58 Updates sidebar navigation, offline update review, and PE deployment · 2026-11-29

- Sidebar categories use consistently sized vector icons. The folded sidebar retains clickable icons and the selected-page highlight, with category names shown on hover.
- The main window opens wider and taller to make room for the recommendations. The opening view displays complete recommendation paragraphs. The sidebar shows a scrollbar only when categories overflow. A GitHub link sits directly below the category list, with a label and an external-link arrow when expanded and an icon when folded.
- Review the update folder from the offline package list. The review checks for missing, empty, or unreadable files, verifies declared SHA-256 hashes in plan order, and reports unlisted updates.
- PE stages the answer file on its RAM drive before wiping the target disk. Missing or empty files and failed copies stop setup.
- After applying the image, PE installs the staged answer file into the target Windows installation before writing boot files.
- Check and export validate the supported synchronous command lists in `windowsPE`, `specialize`, and `auditUser`, rejecting missing, out-of-range, or duplicate `Order` values.
- V1.57 PE answer files remain editable on import and use the new copy procedure when exported again.

[PE script installation](docs/GeneratedPe.md)

## V1.57 Strengthens PE media discovery and offline update checks · 2026-11-27

- PE requires a unique installation image and stops before wiping the disk if multiple images are found. Split image segments and media support directories follow the selected image.
- Before wiping the disk, PE reads the listed offline updates and rejects missing, empty, or unlisted packages. Each package can optionally have a SHA-256 hash. The export review lists packages in installation order.
- PE installation enforces the 500-command `RunSynchronous` limit even when offline updates are disabled.

[PE script installation](docs/GeneratedPe.md)

## V1.56 Improves the Setup log viewer and adds offline updates in PE · 2026-11-25

- The keyword field, reload button, and open button share the top row. The file name appears after a log opens.
- Reload the current log while keeping the keyword. The viewer shows the number of matching lines in the current preview.
- Open and filter `DISM.log` and `CBS.log` to troubleshoot driver, language pack, and servicing problems.
- Read log files in the background. Preview complete records in large CR-delimited logs and skip the extra blank line when the preview starts inside a CRLF delimiter.
- PE script installation can apply selected `.msu` and `.cab` updates offline before creating boot files. This option is off by default. PE checks the files before wiping the disk, and servicing failures halt installation with a retained DISM log. [PE script installation](docs/GeneratedPe.md)

## V1.55.1 Redacted XML export and detailed deployment review

- Export redacted XML from the XML or ISO deployment review. The diagnostic file retains setup passes, disk and partition targets, image indexes, and command order. It uses sample account and computer names and removes passwords, script bodies, and the configuration snapshot.
- Reimport redacted XML through Open configuration. Review the sample values, resolve placeholders, and set account passwords or explicitly allow empty passwords. Use the regular export for installation media.
- Review disk wipe and partition creation requests, synchronous and asynchronous command counts, local account groups, and the configured automatic sign-in count by setup pass.

## V1.55 Updated Windows time zones and deployment review

- Add Windows Fax and Scan and XPS Viewer to application removal. Both are unchecked by default and are removed only if the corresponding optional feature is installed on the target Windows system.
- Remove redundant hover text from labeled buttons in confirmation, import, and error dialogs. Icon tooltips display each action name once.
- New configurations let Windows choose the time zone by default. Choosing to specify a time zone requires an explicit selection.
- Add Windows time zones for British Columbia, Alberta, Manitoba, and two legacy entries. Update labels for Paraguay, Greenland, and other zones. Existing configurations retain their time zone IDs.
- Search time zones using offsets such as `UTC-7` and `UTC+5:30`, Chinese or English names, or Windows time zone IDs.
- Show an update compatibility notice when one of the new Canadian time zones is selected.
- Optionally copy a redacted summary in the XML or ISO deployment review dialog. It lists setup passes, disk review status, local accounts, and script counts, with credentials, addresses, paths, and script text omitted.
- Restore recognized time zones, regular Windows Setup image selection, and OOBE settings from the answer XML, with a notice when editing metadata differs.
- Keep invalid credentials in imported answer XML, report the affected fields, and block export. An imported empty account password requires entry or explicit approval.
- Protect files that appear while saving under a new name. Ignore attribute order and equivalent namespace prefixes in answer XML comparisons. Reuse parsed source XML when loading JSON plans.

## V1.54 Unified configuration controls and answer file comparison

- New configuration and Open configuration sit in the upper-right toolbar. Open configuration shows Windows answer XML and JSON plans under one file filter.
- Increase the size of the Navigation heading and the sidebar toggle icon.
- Save a JSON plan or compare configurations from the two-document icon on the Configuration plans page. The tooltip follows the interface language.
- Compare with a saved configuration accepts answer XML and lists differing setup passes and other XML content against the answer file generated from the current configuration.

## V1.53.1 Interface and configuration fixes

- Fix dark-theme colors for headings, instructions, and field labels in OEM support information and offline driver directories.
- Fix dark backgrounds in the Windows Setup log and deployment review windows. Close the Setup log window using its title-bar close button or Esc.
- Remove first-line indentation from the Check and export instructions.
- The minimal configuration defaults to creating a local account during Setup. You can switch to a Microsoft account under Users and passwords.

## V1.53 Plan creation and deployment review

- Combine the two toolbar buttons into a New plan menu with recommended, custom, and minimal configurations.
- Remove the duplicate custom-configuration button from the plan page. Keep the minimal configuration and local account quick presets.
- The export phase summary reports whether Windows Setup selects the image by index, name, or description. It shows the index number and flags unclear selection rules for review.
- The export phase summary shows requests to hide the OOBE network and online sign-in pages.
- Check answer XML depth and element count before loading the document. Use the same XML parser limits for redacted previews.
- Preserve imported image selection by description and unrecognized rules as read-only. Prevent an additional selector from conflicting with the original.
- Mark `$OEM$` paths with reserved Windows names or trailing spaces or periods as unmapped.

## V1.52 Plan comparison and deployment guidance · 2026-11-19

- Move the labeled “Compare with a saved plan” button to the top of the plan page and remove its standalone icon card.
- Show the current plan’s installation path and configuration-set state in the `$OEM$` folder review, distinguishing regular Windows Setup, a generated PE script, and an imported answer file.
- Document Windows 11 classic context menu limitations and ADK selection for 24H2, 25H2, 26H2, and 26H1.

## V1.51 Deployment review and import fixes · 2026-11-18

- Preview `$OEM$` file copy destinations under **Image and partitions**, distinguishing the system drive, Windows directory, explicit drive letters, and unmapped paths.
- Review event XML under **OOBE → AppLocker**, with separate counts for allowed events, audit findings, actual blocks, and policy errors, plus event times and file paths.
- Fixed imports treating `UseConfigurationSet` boolean values with valid surrounding whitespace as ambiguous.
- Replaced the standalone sidebar toggle with a compact navigation header and a small outline icon, with hover and keyboard-focus feedback.

## V1.50 Import compatibility and interface improvements · 2026-11-18

- Fixed XML import incorrectly reporting the supported core isolation parameter `CoreIsolationMode` as unrecognized.
- Increased the font size of script content and Additional XML editors for easier reading.
- Added pinned and auto-hide sidebar modes with a button at the top-right of the navigation pane. Reveal a hidden sidebar from the left window edge, then use the button to pin it.

## V1.49 Offline driver directories and Setup logs · 2026-11-17

- Under Custom scripts → Additional XML, create an `offlineServicing` draft from a list of driver directories for regular Windows Setup.
- Under Check and export, open Windows Setup, driver, or unattended servicing logs and filter lines by keyword.

## V1.48 Plan comparison and export review · 2026-11-16

- Under Plans, compare the current configuration with a saved JSON plan. See which settings, accounts, scripts, and additional XML differ without changing the current plan.
- Preview and review effective answer-file settings by phase before exporting XML or ISO. See disk operations, image and driver dependencies, custom commands, and AppLocker.
- Fixed the local accounts list turning white in dark mode when the selected account creation mode disables it.

## V1.47 Batch script import and XML pass filtering · 2026-11-16

- Import multiple PS1, CMD, REG, or VBS files in Custom scripts. The app adds disabled entries after validating every file. If a file fails, the app identifies it and leaves the list intact.
- The Additional XML editor shows only passes supported by the selected component. Changing components preserves a compatible pass and leaves the field blank when a new pass must be selected.

## V1.46 Duplicate and reorder XML fragments · 2026-11-15

- Under **Custom scripts → Additional XML**, duplicate the selected entry. The copy appears immediately after the original and retains its component, pass, and XML text.
- The copy starts disabled and can be edited independently.
- Move the selected XML fragment up or down. Saving the plan preserves the list order. After duplication or reordering, confirm the enabled additional XML again before exporting.

## V1.45 Save XML fragments · 2026-11-13

- Under **Custom scripts → Additional XML**, save the selected entry as a UTF-8 XML fragment for reuse in other plans.
- The tool validates the fragment before saving and preserves its text and line endings.
- Choose the component and pass when importing a fragment. The pass list shows only the options supported by the selected component. Imported drafts start disabled.

## V1.44 OEM support information · 2026-11-12

- Enter a support name and website under **Custom scripts → Additional XML** to generate Windows `OEMInformation`. The support name is optional and the website requires a full HTTP or HTTPS URL.
- Generated entries start disabled. Review, enable, and confirm the entry to include it in the `specialize` pass of the exported answer file.

## V1.43 Translation contributions and IPv4 naming · 2026-11-11

- Provide a guide for contributing translations in any language, covering language setup, partial translation, UI preview, and pull requests, with an example glossary.
- Initialize language packs, import completed translations in batches, and prefill technical examples. Report current, pending-review, and missing translations. When the source of a translatable entry changes, keep the previous translation as a reference and leave the target field blank for review.
- Generate computer names from the final two octets of a single usable Ethernet IPv4 address. Cache built-in naming script signatures during XML import.
- Fix PowerShell window-setting detection when importing dynamic naming XML without a tool snapshot, preventing merge conflicts when switching back to a fixed computer name.

## V1.42 Localized dialogs and setup prompts · 2026-11-10

- Unify error dialogs for imports, saving plans and scripts, and exports. XML and JSON parsing errors use the app language and retain available line, column, or byte positions.
- Display the installation-time computer name prompt in Simplified Chinese or English based on the target Windows UI language. Re-export to update the old built-in prompt. Custom naming scripts are preserved.
- In Colors and backgrounds, select a local PNG or JPEG as the desktop wallpaper or lock screen image, up to 1 MiB per image. The answer XML includes the images for offline use during Setup.

## V1.41.1 Security and reliability fixes · 2026-11-09

- The XML preview recognizes embedded WLAN profiles by their root element and redacts their keys even when the files have been renamed.
- WinPE review exempts only exact matches for known hardware-check commands. Loading a legacy JSON plan rechecks the retained source XML to determine whether review is required.
- AppLocker import and export review recognize legacy paths consistently and distinguish audit-only policies from enforced policies.
- XML import accepts files with out-of-range recovery partition sizes. The original command is kept read-only and must be reviewed before export. Recovery size and other numeric overflow notices are available in Chinese and English.
- Localize validation details for AppLocker, layouts, and additional XML. Account and computer name validation still links to the affected settings.
- Use the app language for custom configuration buttons, file dialog titles, file replacement confirmation, and project link errors.

## V1.41 AppLocker review before exporting answer files · 2026-11-09

- The preview shows AppLocker rule collections, enforcement modes, and warnings from the generated answer file.
- XML and ISO export ask for review when the policy has warnings or when retained AppLocker commands cannot be fully recognized. An audit-only policy without warnings goes directly to the save dialog.

See [Configuration sets and AppLocker](docs/DeploymentOptions.md).

## V1.40 AppLocker policy review · 2026-11-07

- Show each AppLocker rule collection's enforcement mode and allow/deny counts in the policy check dialog.
- Flag collections that may enforce rules, including unconfigured collections with rules and collections containing only deny rules.

See [Configuration sets and AppLocker](docs/DeploymentOptions.md).

## V1.39 Import additional XML fragments · 2026-11-05

- Import component settings from a local file. The new draft uses the selected component and pass, starts disabled, and leaves the existing entry intact.
- Import checks encoding, size, and fragment structure. Exporting an enabled draft still requires confirmation and checks for conflicting settings.

See [Quick presets and additional XML](docs/AdvancedXml.md).

## V1.38 Import hardening and source verification · 2026-11-04

- Read external language packs and manifests through one size-limited file handle. Invalid Unicode and duplicate properties are rejected, preserving the active translations and language list.
- Bound the context-matching work when merging edits into scripts from imported XML. Export stops when the context is ambiguous or the work exceeds the limit.
- Remove generated WPF compilation projects from source control and check for them before verification builds.

## V1.37 PE paging-file settings · 2026-11-04

- Add an opt-in option under Image and partition to disable paging files in the installed Windows when using PE script installation.
- After image application, the option clears the target paging-file list. Custom sizes are kept as a draft and apply again when the option is cleared.
- The summary shows the effective mode. Changing it requires a fresh disk-erasure confirmation.

See [Deployment settings](docs/DeploymentTuning.md#v137-pe-无分页文件--no-paging-file-in-pe).

## V1.36 PE interaction summaries and pause notices · 2026-11-03

- Describe the actual PE disk selector, partition layout and image index instead of using the regular Windows Setup fixed-partition description.
- Stop incorrectly listing manual disk selection for fixed-number and unique-match selectors. Retain review notices for interactive selection, custom VBScript and unrecognized imported flows.
- Omit the Windows Setup product-key prompt from the PE interaction summary while retaining it for regular installation.
- List enabled pauses before automatic partitioning and before restarting at the end of the PE stage. Omit disabled pauses and those not used by the selected installation mode.
- Preserve disk operations, WinRE, image-index handling and existing safety checks. Reading a summary never grants disk-erasure consent.

See [PE script installation](docs/GeneratedPe.md).

## V1.35 PE firmware and partition-layout preflight · 2026-11-03

- Before disk selection or partitioning, reject fixed UEFI/GPT or BIOS/MBR layouts when the actual Windows PE boot firmware does not match, with an explicit error message.
- Keep the automatic layout option adaptive to the detected firmware without imposing fixed-layout restrictions.
- Preserve existing image-index, disk-selection, pre-format recheck, WinRE, and ordinary Windows Setup behavior.

See [PE script installation](docs/GeneratedPe.md).

## V1.34 PE failure handling and preflight checks · 2026-11-03

- Confirm that the selected installation image exists before DISM inspection; stop before disk discovery and partitioning when it is missing.
- Require an exact zero exit status after DiskPart; any other return stops deployment before applying the Windows image.
- Retain the V1.33 recovery-partition, WinRE, and prerequisite-aware search behavior without changing the selected disk mode.

See [PE script installation](docs/GeneratedPe.md).



## V1.33 PE recovery partition option · 2026-11-02

- Add Create a recovery partition and retain Windows RE (PE, recommended) to automatic partitioning under Image & partitions. It appears when PE script installation is enabled and defaults to checked.
- When unchecked, no recovery space is reserved and no recovery partition is created. The applied image's winre.wim is removed, making Windows RE unavailable after installation. Prepare external installation or recovery media.
- Hide the inactive recovery-size editor while retaining its value. Partition summaries, warnings and the basic capacity floor follow the actual layout. Changing this option requires renewed disk-erasure confirmation.
- Older JSON and known XML without the new field retain the recovery partition. Support persistence, import and direct checkbox search navigation; unknown or modified PE XML remains protected.
- Regular Windows Setup retains its existing behavior. PE image verification, CompactOS, paging and disk rechecks remain in effect.
- Preserve dedicated search-result descriptions instead of replacing them with generic guidance.
- Fix recovery-option navigation when PE is enabled but automatic erasure/partitioning is not selected: locate the disk-mode selector instead of the reboot-pause checkbox. Locate the PE toggle when PE is off, and the actual editor when its prerequisites are met. A hidden recovery-size editor resolves to its recovery toggle. Navigation never changes configuration.
- Resolve recovery-related search destinations from configuration before checking visibility, without falling back to adjacent controls. Status messages identify the required PE switch, partitioning mode, or recovery switch. An unavailable explicit destination reports a navigation failure.

See [PE script installation](docs/GeneratedPe.md).



## V1.32 PE image integrity verification option · 2026-11-01

- Add Check installation image integrity (PE, recommended) to the PE installation area. It defaults to enabled, including for older plans.
- Enabled retains DISM `/CheckIntegrity /Verify` during image application. Disabled omits only those two options and displays guidance.
- Image-index, architecture, target-disk and pre-partition checks remain enabled. Regular installation is unaffected. Changes require renewed disk-erasure confirmation.
- Update deployment summaries, search navigation and JSON/XML persistence while retaining paging file and CompactOS settings.

Usage: [PE installation](docs/GeneratedPe.md). Consider disabling apply-stage checks only for a trusted image that you have independently verified.


## V1.31 Linked deployment settings and PE CompactOS · 2026-10-30

- Remove duplicate heading/editor search results. Individual settings navigate to their controls, while independent groups and summaries navigate to their full content areas; existing search keywords remain available.
- Show CompactOS status and Go to CompactOS settings in the PE area, linking to the shared selector on the same page without changing its selection.
- Show the current paging file status in the PE installation area, with Go to settings to open OOBE and focus/highlight the existing option without enabling it or changing sizes.
- Group the OOBE paging file option under System performance and storage. It configures virtual memory in the installed Windows system and is shared by regular and PE installation.
- Support the existing CompactOS option during PE image application. Enabled requests system-file compression; default and disabled omit the compression parameter and do not decompress files already compressed in the image.
- Allow CompactOS editing for imported PE XML that exactly matches this application's generated pipeline. External or modified scripts remain protected; regular installation keeps its existing behavior.

Usage: [Deployment settings](docs/DeploymentTuning.md) · [PE installation](docs/GeneratedPe.md).

## V1.30 PE paging file configuration · 2026-10-30

- Apply the existing custom C: paging file sizes through the PE generator after image application.
- Reuse existing controls, size validation and plan persistence. Regular installation retains System-phase configuration; PE installation omits the duplicate System paging script.
- Upgrade exact recognized older PE XML documents while preserving user scripts. Unknown or modified content remains protected.
- Clarify the scope difference: PE replaces the paging file list with the specified C: file rather than preserving other entries from the image.

Usage: [Deployment settings](docs/DeploymentTuning.md) · [PE installation](docs/GeneratedPe.md).

## V1.29 PE compatibility and configuration guidance · 2026-10-29

- Missing imported XML risk consent now offers Go to confirmation and scrolls to, focuses and highlights the exact checkbox without selecting it.
- Restore editing of disk selection, capacity limits and automatic partitioning when importing the recognized older PE XML format. Validate the complete old pipeline before unlocking, upgrade scripts on export and preserve protection for externally modified content.
- Require an exact zero exit status for PE disk selection and the immediate pre-partition recheck, including negative runtime errors. Stop with diagnostics on failure, clear stale target indices and reject empty results.
- Run custom disk-selection VBScript with the actual current script-host path instead of constructing it from SystemRoot. Keep interactive selection prompts visible.
- Left-align explanatory text, preservation notices and risk warnings in the imported XML panel for consistent reading and wrapping.
- Fix blank PE disk-capacity fields being treated as required. Leave either bound blank in VBScript, interactive and other selection modes; supplied bounds still enforce capacity conditions and ranges.
- Rename the key option to Enter manually in Windows Setup while preserving the persisted selection identity and ordinary Setup key behavior.
- Clarify that direct PE + DISM deployment does not use the Windows Setup key-entry step, including page guidance, tooltips and conflict messages.
- Deploy the explicitly selected image index and validate its index and architecture. Edition ID (SKU) is informational only: missing, duplicate or unrecognized edition metadata does not block installation. Do not match SKUs dynamically or change the selected index.
- Remove the findstr dependency from PE image validation, fixing false non-x64 errors in minimal PE environments. Parse English DISM image information with the existing cscript/VBScript dependency.
- Keep the x64 gate and distinguish DISM failures, unverifiable architecture and known incompatible architectures. Unverifiable images still stop installation.
- Avoid passing IME GUID profiles to the PE keyboard command. Retain the current PE layout for those profiles and report failures for basic layouts without changing the target Windows input settings.
- Clarify that PE installation selects the Windows edition by the actual image index, not by SKU or installation key.
- Explain the compatibility role of Enter a product key during setup and the key restrictions in the PE path. Preserve existing SKU, key and draft values when switching installation paths.
- Clarify that a separate activation key must match the target edition; it does not select an image index or change the applied edition.
- Navigate to and highlight missing disk-wipe, format and custom-partition-script risk confirmations. Users must still review and confirm them manually.
- Add setting destinations for image names and indices, target disks and partitions, partition layouts and sizes.
- Reuse the existing error-navigation and settings-search paths without relaxing validation or destructive-operation consent.
- Update Chinese and English page guidance, dynamic tooltips and export errors.

Usage: [PE installation](docs/GeneratedPe.md).


## V1.28 Deployment checks and configuration reliability

- Stop PE selection and pre-partition verification when mapped partition counts disagree with the disk report or a mapped volume has an invalid drive identifier.
- Omit inactive PE selector scripts from XML recovery metadata. Active scripts remain recoverable, and JSON plans retain editable drafts.
- Validate custom selector line limits consistently for CR, LF and CRLF line endings.
- Reject duplicate JSON members recursively and validate null string fields before compatibility migration.
- Reuse the validated JSON document to reduce repeated parsing during plan loading.
- Fix untranslated account destinations and tooltips in English export validation dialogs. Use “Go to” for the navigation button, explain its purpose and destination in the tooltip, and prevent clipped button labels.
- Localize tooltips consistently for search, theme switching, color selection and configuration summaries.
- Fix untranslated disk summaries, preview notices and redaction placeholders in the English XML preview. Existing previews follow UI language changes while preserving user text, scripts and actual export content.

Usage: [PE installation](docs/GeneratedPe.md).

## V1.27 Disk deployment safety and boot compatibility

- Add fixed, unique-match, interactive and custom-VBScript target selectors to PE installation. Older plans retain fixed numbering and their installation path.
- Support byte-exact capacity bounds, optional matching index, unpartitioned disks, IDE/SCSI interfaces and fixed media. Zero or multiple matches stop rather than selecting the first disk.
- Record and recheck disk index, device identity, capacity and firmware immediately before the destructive partition call, after any optional pause. Query failures, changed targets and failed conditions stop that call.
- Exclude disks mapped to identified installation-image, answer-file and PE system volumes. Retain erase consent and clear it when relevant settings change.
- Support x64 PE with UEFI/GPT, BIOS/MBR or firmware-matched layout. Conflicting fixed layouts stop; firmware-boot-manager bcdedit remains GPT-only.
- Require one valid index from custom scripts within 60 seconds, with exit code 0 and empty stderr. Extra output and failures stop selection. These scripts are trusted executable code, not sandboxed.
- Include bilingual UI, search, error locations, condition summaries, JSON persistence and original-XML restoration, with short-fragment export for PE command-length limits.
- Document disk selection for UEFI/GPT, BIOS/MBR and systems with multiple disks.

Usage: [PE installation](docs/GeneratedPe.md) · [PE deployment guidance](docs/PeDeploymentValidation.md).

## V1.26 MSI installation and Windows Sandbox

- Add a generic local MSI template, running during System and added disabled.
- Configure a full local MSI path and trusted SHA256. Copy and verify the package before invoking the system Windows Installer, without downloads or package discovery.
- Request silent installation with no automatic restart and wait for completion. Exit code 3010 warns that a later restart is required; other nonzero codes fail without automatic retry.
- Initially support single-file MSI packages with embedded resources. External CAB files, MST transforms, MSP patches, UNC paths and extra installer arguments are outside scope.
- Add a Windows Sandbox template for first administrator logon. Enable the component and dependencies, skip an enabled feature and only warn if enablement is pending.
- Add the Sandbox template disabled, suppress automatic restart and prevent Windows Update source fallback. Unsupported features, missing sources and unexpected states produce errors.
- Both templates include bilingual descriptions, settings search, JSON persistence and editable restoration from app-exported XML. Existing saved script bodies remain unchanged.
- Retain the V1.25 PE installation mode and bilingual layout fixes.

Usage: [Practical script templates](docs/ScriptTemplates.md).

## V1.25 Basic PE installation pipeline

- Add an opt-in PE script installation mode, initially supporting x64, UEFI/GPT, wiping one specified target disk and image selection by index.
- Use consistent, function-focused wording for PE option names, help, configuration summaries and search terms in both languages.
- Remove first-line-only indentation from multiline descriptions on Image and partitions for consistent left alignment.
- Left-align option summaries and short prompts across the interface, retain consistent paragraph indentation for Chinese prose, and keep English text left-aligned.
- Group disk warnings by risk, preparation and responsibility, with consistent paragraph indentation, tighter spacing and matching English content.
- Stretch IPv4/IPv6 content to align with shared network notes; center only protocol headers and keep selected-tab styling confined to the header.
- Reuse the pinned generation core for disk selection, partitioning, image application, boot files and restart, retaining image integrity checks.
- Check x64 PE, UEFI boot, image-index readability and image architecture before partitioning; stop on a mismatch.
- Support pauses before partitioning and before the final PE restart, erase consent, JSON persistence, editable restoration from original XML, and bilingual search and help.
- Keep the ordinary Setup path as the default. Reject unsupported combinations with Setup driver directories, Dynamic Update, a PE log directory, Compact OS, hardware-check bypass and extra windowsPE XML.
- Retain the confirmed third-party-notices baseline, with Project labels and complete copyright and licence texts.

Usage: [PE script installation](docs/GeneratedPe.md).

## V1.24 MAC-based naming, temporary update pause and security fix

- Add MAC-based computer naming using one physical Ethernet adapter, with explicit errors for missing or ambiguous candidates.
- Add an optional one-hour setup update-pause template that retains later existing expiry times, without disabling services or creating recurring tasks. Added disabled.
- Fix external language-pack placeholder backtracking using bounded non-backtracking matching and safe timeout rejection.
- Keep the project GitHub hyperlink on the About page, opening in the default browser. Retain generator attribution and keep upstream URLs and full licence texts in the licensing section and source documentation.
- Remove the shared bottom Close and Copy page buttons from About, Legal information and usage, and Open-source licences; retain the title-bar Close button.
- Improve paragraph spacing and sentence grouping in About and legal information, add bilingual component notices, and make URLs in component and licence documents clickable.
- Refresh English light/dark screenshots using the supplied V1.23 captures, labeled with their actual version.
- Remove the duplicate download link at the top. Keep the Release link in Download and usage, with all history preserved in the collapsed section.

Usage: [Computer naming](docs/ComputerNameAndLanguages.md), [Script templates](docs/ScriptTemplates.md).

## V1.23 Generic application installation and advanced diagnostics

- Place script actions directly above the script list, after the explanatory text, to reduce scrolling and searching.
- Size the navigation column to the longest label in the current language, keeping labels on one line and reserving selected-weight space to avoid width changes when switching pages.
- Organize installation by method: generic WinGet application installation and generic local EXE silent installation, rather than one template per application.
- Configure a package ID for WinGet, or an installer path, SHA256 and vendor arguments for EXE. Chrome and 7-Zip appear only as documentation examples.
- Retain optional advanced firewall dropped-packet logging, without changing filtering rules.
- Templates are added disabled. Existing script bodies in saved plans and XML remain unchanged when templates are reorganized.
- Retain template-name display and current-script clipboard fixes. Show the latest updates by default and preserve all history in a collapsed section.

Usage: [Practical script templates](docs/ScriptTemplates.md).

## V1.22 System volume label and Ultimate Performance templates

- Fix the custom script template dropdown displaying complete template objects and script bodies. Show only template names, wrap long labels and keep the popup aligned with the selector width.
- Fix the script editor copy button copying placeholder instructions. Copy the complete current script text, disable copying for empty content and retain clipboard feedback.
- Add a system-volume label template with automatic drive detection and NTFS label validation, without formatting or repartitioning.
- Add an Ultimate Performance template that creates and activates its managed plan, reuses it on repeat runs and reports unsupported configurations.
- Both templates are added disabled and support editing, naming, plan persistence and restoration from this app's original XML exports, with Chinese and English help.
- Check attachments when a Release is published. Skip automatic compilation if any EXE is already attached; otherwise build and attach both executables. Ordinary commits and standalone tag creation do not build EXEs.
- Recheck before upload, preserve existing assets and Release text, and keep manual builds as Actions-only outputs.

## V1.21 Deployment settings and language-menu fix

- Prevent transient double check marks when switching interface languages.
- Add an optional policy to disable creation of new NTFS 8.3 names without removing existing short names.
- Add optional initial/maximum sizes for the C: page file, applied during system setup while preserving page files on other drives. Existing settings remain unchanged by default.
- Include bilingual help, settings search, configuration summaries, JSON persistence and editable restoration from XML exported by this application.
- Build both EXEs automatically only for version tag pushes (for example v1.21), with manual builds also available. Ordinary commits do not trigger EXE builds. Releases are published manually.

Usage: [Deployment settings](docs/DeploymentTuning.md#english).

## V1.20 Chinese and English interface

- Switch instantly between Simplified Chinese and English, with the choice remembered separately from the target Windows installation language.
- Localize titles, options, help, summaries, diagnostics and confirmation dialogs through independent JSON resources, with wrapped and paragraphed explanations.
- Update translations in the adjacent `Languages` folder. Embedded resources provide a fallback; invalid packs are rejected without replacing valid translations.
- Add stable resource keys, translation-state checks and provider-neutral job export/import for incremental maintenance and future automated translation.
- Preserve existing plan values, original IDs, scripts, user input and generated XML. Program archives include editable language files.

Usage and maintenance: [Internationalization and language packs](docs/Localization.md).

## V1.19 application installation and desktop shortcut templates

- Add a Google Chrome installation template using WinGet at FirstLogon. It waits for the executable, installs by exact ID from the community source, preserves hash checks, skips automatic upgrades and checks the exit code.
- Add a public desktop shortcut template at System for program and web links. Editable defaults link to System Properties and the project release page. The desktop path is resolved by Windows rather than a fixed drive letter.
- Validate the entire shortcut list before writing. Preserve existing files and folders, generate through temporary files and clean temporary data on failure.
- Both templates start disabled, remain editable, and support plan saving and XML import and export.

Requirements and examples: [Practical script templates](docs/ScriptTemplates.md).

## V1.18 network diagnostics templates and script names

- Add a local Ping template allowing IPv4/IPv6 echo requests from the local subnet on Private and Domain profiles. It keeps the firewall enabled and adds no Public-profile exception. Reruns update owned rules; conflicting names belonging to another application stop the script.
- Add a template to turn off solicited Windows Remote Assistance during System. It preserves existing RDP, Quick Assist and third-party remote access settings.
- Add editable script names. Templates supply a name, lists show name, stage and format, and duplication preserves the name. Plans and valid local XML restoration records retain names without changing executable commands or script filenames.

Details: [Practical script templates](docs/ScriptTemplates.md).

## V1.17 practical script templates

- Add a template selector for offline .NET Framework 3.5 installation, Microsoft Visual C++ v14 Redistributables, and disabling AutoRun on all drives. Each template shows its purpose, execution stage and requirements, and is discoverable through settings search.
- Added scripts are disabled and selected for review. They remain editable ordinary scripts, with duplicate protection, plan persistence and XML export/reimport support.
- The .NET 3.5 template uses local installation media only, with no Windows Update fallback. It stops on build 28000 and newer, which require a standalone installer.
- The VC++ template chooses packages by target architecture and includes x86 on 64-bit systems. It checks a valid Microsoft Authenticode signature before installation, waits for completion, validates exit codes and cleans temporary files without restarting.
- Fix equivalent version comparisons in publishing. Manual builds include version, source commit and file hashes; packaging remains manually triggered only.

Details: [Practical script templates](docs/ScriptTemplates.md).

## V1.16 file import and save improvements

- Share bounded reading across answer XML, JSON plans, Wi-Fi profiles, AppLocker policies, and Start / taskbar layouts. Byte limits are enforced throughout reading.
- Reject malformed UTF-8 and BOM-marked UTF-16 / UTF-32 instead of silently replacing invalid bytes. Valid text and line breaks are preserved. Convert ANSI / GBK files before importing.
- Reuse staged saving for scripts and theme preferences: write and flush a temporary file before replacing the destination. Failed saves preserve the destination and attempt temporary-file cleanup.

## V1.15 power plans and Windows Error Reporting

- Add a preferred power-plan option: keep Windows defaults, select Balanced, High performance or Power saver, or specify an existing plan GUID. The setting is applied in specialize; plans are not created or imported.
- Add native Windows Error Reporting controls: unspecified, enabled or disabled via DisableWER. This does not disable services or all diagnostic collection.
- Support JSON saving, native XML import/editing, summaries, settings search and error navigation. Both options remain unspecified by default.
- Preserve unrecognized values, duplicate entries and other passes as read-only. Editing recognized scalar settings retains unrelated component content.
- Preserve V1.14 extra-XML ownership and pending changes while migrating older JSON baselines.
- Share inspection and migration logic and improve concise paragraph-based help.

See [Power plans and error reporting](docs/NativePreferences.md) for usage and official references.

## V1.14 quick presets and advanced XML components

- Add a minimal preset that leaves language, edition, partitioning and accounts to Windows Setup, retaining installation-sensitive files by default.
- Add a local-account preset with an Example administrator account, an empty password, and one automatic logon. Review or change its credentials before export.
- Add up to 15 extra XML entries with component and configuration-pass selection. Independent child settings are added without replacing generated content; duplicate top-level settings stop export.
- Include a disabled OEM support-information example, fragment checks, settings search and error navigation.
- Support JSON saving and round-trip editing of this application's XML exports. Preview redacts custom XML; saving without sensitive content omits fragments and requires re-entry.
- Improve paragraph-based on-page guidance and tooltip line spacing.

See [Quick presets and advanced XML](docs/AdvancedXml.md). Structural checks do not validate setting values against the target Windows image.

## V1.13 answer-file export improvements

- Improve ISO export with a disc icon, concise paragraph-based on-page guidance and complementary tooltip details.
- Choose `notautounattend.xml` for explicit `setup.exe /Unattend:path` invocation. The filename preference is saved in JSON plans; older plans retain the automatic filename by default.
- Export a non-bootable ISO with one complete answer file at its root, suitable for mounting as a second virtual CD/DVD drive alongside Windows installation media.
- XML and ISO share configuration validation, disk-risk confirmation and atomic saving. The filename choice does not change installation settings or imported XML merging.
- Add help, settings search and offline licensing for the ISO component. Both output formats may contain installation credentials.

For media preparation and explicit invocation, see [XML and ISO export](docs/AnswerFileExport.md).
