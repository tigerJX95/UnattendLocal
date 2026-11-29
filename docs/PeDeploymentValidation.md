# PE 部署验证 / Deployment validation

版本重点：PE 目标磁盘选择、分区前安全检查与启动兼容性。

## 当前状态

此前版本通过了 6 项虚拟机基础场景验证和 4 项 VBScript 异常返回值验证。异常返回值包括非数字 INVALID、不存在的编号 99、空输出和非零退出码。

Windows WPF 容量绑定专项覆盖两种语言、四种选盘方式和两个容量字段。测试先处理 Dispatcher 队列并确认绑定连接到目标方案，再验证合法输入、清空、空白、非法输入拦截、恢复及修改后撤销清盘确认；失败日志包含具体组合、绑定状态、文本、方案值和校验错误。其运行结果与 PE 部署及虚拟机验收分别记录。

`verify.ps1` 运行自动检查。新增 `Tests/PeSafety.Runtime.Tests.ps1` 在 Windows 存在 cscript 时运行实际 VBScript，但用模拟磁盘、启动模式及安装介质，不枚举或修改真实磁盘，不执行 DiskPart。在非 Windows 环境明确报告 NOT RUN，不将它记作实机通过。

`Tests/PeCommandChain.Runtime.Tests.ps1` 在 Windows 上执行实际生成的 CMD 检查段。用宿主替身验证返回码和旧编号残留，并在临时目录验证应答文件缺失、空文件、目录误用、二进制复制及目标写入失败。

扩展验证时，除检查原系统和校验文件保持完整外，还必须确认选盘失败后没有进入 DiskPart。仅看到清盘失败或原系统仍可启动，不能证明提前停止有效。分别验证 `WScript.Echo 99`（确保不存在磁盘 99）、`WScript.Echo "0abc"`、两行输出 `0` 与 `1`、`WScript.Quit 1`、`Err.Raise 53`。另用有效编号完成一次选择，在分区前暂停期间删除 `X:\UL-target.snapshot`；继续后应由复核停止，不进入 DiskPart。

V1.31 已完成 Release 构建、中英文检查及 31,049 项 C# 回归。

## 最小实机验收

按目标 Windows 版本选用 ADK。ADK `10.1.26100.9457` 和配套 WinPE 加载项支持 Windows 11 24H2、25H2 和 26H2。旧版 `10.1.26100.2454` 的工具补丁 KB5101684 包含 DISM 和 Windows SIM 的安全修复。微软说明已安装 `10.1.26100.9457` 时无需额外安装该补丁。26H1 使用单列的 ADK `10.1.28000.3481` 系列。[ADK 下载和版本支持](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-install) · [ADK 补丁说明](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-servicing)

只使用带快照的临时虚拟机和可丢弃虚拟磁盘。Windows 安装 ISO 与应答文件 ISO 分开挂载，首次开启分区前及重启前暂停。镜像索引以实际介质为准，不在宿主机或有重要数据的磁盘上验证。

| 场景 | 配置示例与预期 | 状态 |
|---|---|---|
| 单磁盘 UEFI/GPT | x64 Windows 11、UEFI、80 GiB 目标盘；完成分区、释放镜像、引导、重启及 OOBE | 通过（此前版本） |
| 单磁盘 BIOS/MBR | 兼容的 x64 Windows 10、BIOS、80 GiB 目标盘；完成安装，GPT 专用 bcdedit 不执行 | 通过（此前版本） |
| 多盘唯一匹配 | 80 GiB 与 20 GiB 两盘，范围 64–128 GiB；只选择 80 GiB 盘，另一盘保持完整 | 通过（此前版本） |
| 多盘同时匹配 | 两块 80 GiB 盘，同样容量范围；在分区前停止，两盘数据保持完整 | 通过（此前版本） |
| 无匹配磁盘 | 20 GiB 盘，范围 64–128 GiB；在分区前停止，不调用破坏性 DiskPart | 通过（此前版本） |
| 交互或脚本异常 | 不存在的编号、额外字符、脚本多行输出、非零退出码（包括负值运行错误）或缺失目标记录；均须在进入 DiskPart 前停止 | 此前版本通过基础脚本失败和四项异常输出验证 |

为需要保留的虚拟盘预先放置校验文件，停止或部署后核对分区表、文件及 SHA256。检查目标磁盘实际编号，不假定磁盘 0 正确。每个成功场景还应检查实际 EFI/活动系统分区、恢复分区和 Windows 启动结果。

补充安全检查：固定布局与启动方式不匹配；磁盘容量恰好处于边界或差一个字节；安装源位于候选目标；WMI 属性不可读；暂停期间更换或新增匹配盘。最后一种仅在可丢弃、带快照的环境中进行，预期重新检查失败并停止。

记录目标系统/PE 版本、固件、虚拟磁盘布局、选择条件、实际选中编号、停止位置、返回结果及分区前后校验。失败时保留 PE 中的 `X:\pe.cmd`、`X:\target.vbs`、`X:\target.out`、`X:\UL-verify.out`、`X:\UL-imageinfo.txt`、`X:\UL-imagecheck.out` 和 DISM 输出，分享前脱敏；X: 为临时盘，重启后通常不保留。

## English

Match the ADK to the target Windows version. ADK `10.1.26100.9457` and its WinPE add-on support Windows 11 24H2, 25H2, and 26H2. KB5101684 includes security fixes for DISM and Windows SIM in the older `10.1.26100.2454` toolset. Microsoft says the patch is unnecessary if `10.1.26100.9457` is already installed. The separate ADK `10.1.28000.3481` series targets 26H1. [ADK downloads and version support](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-install) · [ADK patches](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-servicing)

An earlier version passed six basic VM cases and four VBScript error-result cases. The VBScript cases cover nonnumeric INVALID, nonexistent index 99, empty output, and a nonzero exit code. Automated generation and persistence checks do not prove installation success. The Windows-only runtime test executes the production selector with mocked disk/firmware I/O, without DiskPart or real disk enumeration. Non-Windows runs explicitly report NOT RUN.

The Windows WPF capacity check drains Dispatcher work and verifies the resolved plan/property before testing both languages, all four selector modes and both capacity fields. It checks source-to-editor updates, valid edits, null/whitespace, blocked invalid edits, recovery and consent revocation. Failures include the case, binding status, text, plan value and validation details. Compilation alone does not count as a WPF runtime pass.

Use disposable snapshot VMs only. Cover UEFI/GPT Windows 11 success, compatible BIOS/MBR Windows 10 success, a unique match among multiple disks, ambiguous matches, no match, and invalid interactive/custom-script output. Verify that nontarget disks, partitions and checksum files remain intact. Check image application, boot files, restart, recovery and OOBE on successful installations. Also test firmware conflicts, exact capacity boundaries, installation-source exclusion, unreadable WMI properties and target changes during a pause. Record environment, selected disk, stop location and before/after integrity checks; preserve and redact PE logs before restarting.

For extended checks, an intact old OS alone is insufficient: confirm that no DiskPart invocation follows selection failure. Test a nonexistent index, malformed or multiline output, a positive exit code and an unhandled VBScript runtime error. Also delete the target snapshot during the pre-partition pause after a valid selection; the recheck must stop before DiskPart.

## V1.32 校验状态

本版以正式 V1.31 为基线，解决方案、最终桌面与 WPF 专项项目构建通过；全量 C# 回归 31,131 项，其中镜像完整性选项专项 55 项。中英文资源 3932/3932，工具测试 12 项通过。生成测试不替代实际 Windows PE 部署验收，新开关的最小验证见 [PE 脚本安装](GeneratedPe.md)。

## V1.33 校验状态

以正式 V1.32 为基线，解决方案与 WPF 专项项目编译通过，零警告、零错误。全量 C# 回归 31,247 项通过，其中恢复分区专项 85 项；搜索导航专项 979 项通过。中英文资源各 3939 项，i18n 检查无问题，Python 工具测试 12 项通过。固定 vendor 未修改。

建议在可清空的虚拟磁盘上，重点验证关闭恢复分区后的分区表、系统启动与 `reagentc /info`；开启时应保留指定容量的恢复分区。自动生成与编译检查不替代这些运行验收。

Based on formal V1.32. Release solution and WPF test-project compilation passed with zero warnings or errors. All 31,247 C# regression checks passed, including 85 recovery-option checks; 979 search-navigation checks and 12 Python tool tests passed. Both languages contain 3939 validated keys. The pinned vendor is unchanged.

### V1.33 搜索定位修正

修正隐藏的恢复分区和自动分区设置的前置条件定位。新增 105 项组合检查通过，覆盖 PE 开关、手动／自动／已有分区／自定义脚本方式、恢复开关及容量输入框；按实际 XAML 可见性条件核对目的控件，确认定位不改变方案或风险确认。原有搜索导航 979 项、恢复分区 85 项、Python 工具 12 项及 i18n 检查再次通过，Release 解决方案构建零警告、零错误。

Navigation correction: 105 new prerequisite-state checks, 979 existing search-navigation checks, 85 recovery checks, 12 Python tests and i18n validation passed. Release solution compilation passed with zero warnings or errors.
