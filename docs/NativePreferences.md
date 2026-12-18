# 电源、声音、剪贴板与 Windows 错误报告

这些设置均位于 **OOBE** 页，可通过设置搜索定位。新建方案默认沿用目标系统设置。编辑方案不会修改当前电脑。

另见[存储感知与日期时间格式](StorageAndRegionalFormats.md)。

## 首选电源计划

选择平衡、高性能、节能，或填写已有电源计划的 GUID。本功能生成 `specialize` 阶段的 `Microsoft-Windows-powercpl/PreferredPlan`。

| 计划 | GUID |
| --- | --- |
| 平衡 | `381b4222-f694-41f0-9685-ff5bb260df2e` |
| 高性能 | `8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c` |
| 节能 | `a1841308-3541-4fab-bc81-f71556f20b4a` |

自定义值须为 36 个字符的 GUID，不带大括号、空格或命令参数，不接受全零值。可用目标系统的 `powercfg /list` 查询计划标识；当前电脑有此计划不代表目标安装镜像也有。

指定计划须已经存在于目标镜像中，不会自动导入 `.pow` 文件，也不会创建缺失计划。不存在时可能无法应用或导致安装错误。高性能可能增加耗电与发热，节能可能降低性能。Modern Standby 设备通常仅允许平衡或基于平衡的计划；实际能力受硬件、镜像和厂商策略影响。

仅选择首选计划时，计时方式沿用该计划的设置。首次登录时的计时设置可单独启用，不会改变 Windows 的“电源模式”滑块或合盖动作。

## 屏幕、睡眠与休眠

“接通电源”和“使用电池”可分别设置关闭屏幕、进入睡眠、睡眠后转入休眠、关闭空闲硬盘的时间。首次登录时，`powercfg /change` 只会修改活动电源计划中已指定的项目。自定义值为 1–1440 分钟。

| 选择 | 结果 |
| --- | --- |
| 保持原设置 | 跳过该项，保留目标电源计划原有的时间 |
| 从不 | 将关屏、睡眠或硬盘的相应空闲计时设为 0 |
| 不固定计时 | 将睡眠转休眠的固定计时设为 0，电池供电时 Windows 仍可能按自适应阈值休眠 |

例如，接通电源时希望屏幕在 20 分钟后关闭且电脑保持唤醒，可将“关闭屏幕”设为 20 分钟、“进入睡眠”设为“从不”，其他项保持原设置。安装后用 `powercfg /getactivescheme` 确认活动计划，用 `powercfg /query` 核对计时值。此设置不会强制开启休眠，硬件、驱动或组织策略可能影响实际效果。

## 声音与音量

[开机音](AdvancedXml.md#Windows-11-开机音)和系统事件提示音分别控制。首次登录时还可以设置默认播放设备的主音量（0–100%）或静音。仅设置音量会保留静音状态。仅选择静音会保留原音量。两项同时启用时，取消静音后使用指定音量。没有可用设备时，短暂重试后跳过。

## 剪贴板策略

历史记录和跨设备同步分别提供“不更改策略”“允许用户启用”和“禁止使用”。允许用户启用时仍由用户决定是否开启。目标系统需支持相应策略。Windows 10 1809 及以上专业版、企业版、教育版和 IoT 企业版支持这两项策略。

## Windows 错误报告（WER）

本功能生成 `specialize` 阶段的 `Microsoft-Windows-ErrorReportingCore/DisableWER`。

| 界面选项 | XML |
| --- | --- |
| 不指定 | 不添加 DisableWER |
| 启用 Windows 错误报告 | `<DisableWER>0</DisableWER>` |
| 禁用 Windows 错误报告 | `<DisableWER>1</DisableWER>` |

启用不意味着强制上传所有报告，实际收集及发送仍受 Windows、组织策略和用户设置影响。禁用可能减少故障报告和相关解决方案信息，不等于关闭事件日志、全部诊断数据或第三方应用报告。

本功能不停止或卸载服务；不要仅以 WerSvc 是否运行判断设置是否应用。实际效果需使用目标 Windows 镜像验证。

## XML 导入与原文保留

- 完整识别的 specialize 阶段设置可以修改或取消；电源计划 GUID 大小写保留，避免无意义变更。
- 不认识的值、重复字段、额外属性、嵌套结构、错误命名空间及其他执行阶段只读保留，不使用界面默认值覆盖。PreferredPlan 官方也支持 generalize，但本页仅编辑 specialize，不转换原文件阶段。
- 同组件其他未识别的子元素继续保留。取消已识别设置只移除相应标量项，不删除整个组件的其他内容。
- V1.14 额外 XML 中已配置的组件继续由原条目管理，不自动转换为专用控件。需要切换编辑方式时，先停用相应额外 XML 条目，再在本页选择目标设置。
- 同一组件存在已启用额外 XML 与非默认专用设置时，阻止导出。可将专用选项改为“不指定”，或停用相应额外 XML 条目。

## JSON 与旧方案

普通 JSON 保存保留电源计划和 WER 选择，不将 GUID 当作密码省略。导入 XML 的完整原文仍受原有敏感内容保存选择控制；原文未保存时，需要重新导入才能继续导出。

旧 JSON 中原本只读保留、现在可完整识别的设置会迁移编辑基准。额外 XML 的编辑来源和已停用状态继续保留；无法确定待处理修改的迁移停止导出并要求重新导入原 XML，不静默替换当前修改。

## 安装后查看设置

安装后可用 `powercfg /getactivescheme` 查看活动电源计划。自定义 GUID 必须对应目标系统上已有的计划。Modern Standby 和组织策略也可能影响可用选项。

## 微软官方文档

- [Powercfg](https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options)
- [休眠计时](https://learn.microsoft.com/windows-hardware/customize/power-settings/sleep-settings-hibernate-idle-timeout)
- [剪贴板历史记录](https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience#allowclipboardhistory)
- [跨设备剪贴板](https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy#allowcrossdeviceclipboard)

- [PreferredPlan](https://learn.microsoft.com/windows-hardware/customize/desktop/unattend/microsoft-windows-powercpl-preferredplan)
- [DisableWER](https://learn.microsoft.com/windows-hardware/customize/desktop/unattend/microsoft-windows-errorreportingcore-disablewer)
- [Power policy settings / Modern Standby](https://learn.microsoft.com/windows/win32/power/power-policy-settings)

## English

See also [Storage Sense and regional formats](StorageAndRegionalFormats.md#english).

Under **OOBE**, set screen, sleep, hibernation and idle disk timers independently for AC and battery power. At first sign-in, only selected timers change on the active plan. Choose a preset or enter 1–1440 minutes. **No change** skips the setting. **Never** sets the corresponding idle timeout to zero. **No fixed timer** permits adaptive hibernation on battery power. The settings do not enable hibernation.

Startup sound and system event sounds have separate switches. Master volume (0–100%) and mute apply once at first sign-in to the default playback device. Setting volume alone preserves mute. A missing device is skipped after brief retries.

Clipboard history and cross-device sync have independent policies. Allowing a feature lets users opt in. Leaving a policy unchanged preserves the device configuration.

The OOBE page provides optional native power-plan and WER settings. Neither overrides Windows defaults unless explicitly selected. PreferredPlan requires an existing target plan GUID and does not import plans or change the Windows Power mode slider. DisableWER uses 0 for enabled and 1 for disabled; it does not disable all diagnostics or stop services.

Recognized specialize settings can be edited or cleared while preserving unrelated component content. Unknown or duplicate settings remain read-only. Existing V1.14 extra-XML owners and pending disabled entries retain their original editing source. Validate target-image support and actual deployment behavior.
