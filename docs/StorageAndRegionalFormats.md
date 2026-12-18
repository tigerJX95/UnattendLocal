# 存储感知与日期时间格式

两组设置都默认沿用目标系统配置。全部保持原设置时不生成对应脚本。编辑方案或预览 XML 不会更改当前电脑。

## OOBE 页的存储感知

Windows 安装程序在 `specialize` 阶段运行 `UL-StorageSense.ps1`，只写入选定的设备策略。支持情况取决于目标 Windows 的版本和授权版本。域策略或设备管理策略可能覆盖这些设置。

| 设置 | 可选值（另可保持原策略） |
| --- | --- |
| 存储感知 | 启用、禁用 |
| 运行频率 | 磁盘空间不足时、每天、每周、每月 |
| 未使用的临时文件 | 允许清理、禁止清理 |
| 回收站、下载文件夹 | 分别选择从不、1 天、14 天、30 天、60 天 |

**下载文件夹中的文件可能被自动删除。** 设置天数后，存储感知运行时可删除超过该期限未打开的文件。需要保留所有下载文件时，选择“从不”。保持原策略会沿用目标设备已有的行为。安装脚本本身不执行清理。

禁用存储感知后，其他选项暂时不可用。保存为方案可以保留这些选择，生成的安装设置只会禁用存储感知。只设置子项不会自动开启总开关。

## 基础设置页的日期与时间

`UL-RegionalFormats.ps1` 在首次登录时通过 `SetLocaleInfoW` 调整该用户的格式。短日期可选 `yyyy-MM-dd`、`yyyy/MM/dd`、`dd/MM/yyyy`、`MM/dd/yyyy`。12 或 24 小时制会同时设置长时间和短时间。不修改时区、系统语言、日历或其他用户的格式。已运行的应用可能需要重新打开。

## 再次导入

导入时仅识别执行阶段、脚本路径、调用和正文均符合生成规则的配置。手工修改过的脚本会保留。出现同名冲突时，应先检查已有脚本再选择保留哪一项。取消选项仅影响后续生成的安装文件，无法撤销已部署的策略或恢复被删除的文件。

## English

All options default to leaving the target unchanged. When all fields in a group are unchanged, its script is omitted.

- **OOBE → Storage Sense** writes selected device policies during `specialize`. Configure the switch, cadence, temporary files, Recycle Bin and Downloads independently. Turning Storage Sense off suppresses the other selections in deployment. The saved plan keeps those choices. The script does not run cleanup.
- **Downloads** may be deleted by Windows after the selected number of days without being opened. Select **Never** to exclude Downloads from Storage Sense cleanup. Leaving the policy unchanged retains the target’s existing behavior.
- **Basic settings → Date and time** applies the short date and 12/24-hour clock only to the first user who signs in. The time zone, calendar, language and other accounts remain unchanged.
- Only matching deployment steps and script bodies are recognized as editable options. Preserve or review custom scripts before resolving a conflict. Removing a setting affects future deployments only.

## Microsoft Learn

- [Storage Policy CSP](https://learn.microsoft.com/windows/client-management/mdm/policy-csp-storage)
- [SetLocaleInfoW](https://learn.microsoft.com/windows/win32/api/winnls/nf-winnls-setlocaleinfow)
