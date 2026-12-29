# PE 脚本安装 / PE script installation

## 简体中文

在“镜像与分区”页启用“使用 PE 脚本安装”。默认关闭；已有方案保持原有安装方式，新字段缺省为固定磁盘编号。本程序只生成应答文件，不扫描、分区或格式化当前电脑。

已知旧版 PE XML 的完整生成流程与有效恢复记录一致时，可恢复选盘、容量及分区设置的编辑；再次导出使用当前修复后的脚本。恢复编辑不会授予清盘确认。未识别或被外部修改的流程继续保留原文并限制覆盖。

### 使用范围

支持 x64 PE 和 x64 Windows 镜像，按镜像索引安装，清空一个已确认的目标磁盘，并创建系统和 Windows 分区；默认另外创建独立恢复分区。可指定 UEFI/GPT、BIOS/MBR，或跟随实际启动方式。BIOS/MBR 主要用于兼容的 Windows 10 环境，不代表绕过 Windows 11 的平台要求。

常规 Setup 安装路径保持不变；以下动态选盘和安全检查仅作用于 PE 脚本安装。ARM64、x86、自定义完整 PE 流程及多目标磁盘安装不在本版范围内。

现有“自定义 C 盘分页文件”设置可用于 PE 路径，容量规则与常规安装一致；作用范围及保留条目的区别见[部署设置](DeploymentTuning.md)。

### Windows UEFI CA 2023

固定选择 UEFI / GPT 时可启用「请求写入 Windows UEFI CA 2023 引导文件」。该选项默认关闭。启用后，PE 在清盘前检查当前介质的 BCDBoot 是否支持 `/bootex`，并在写入系统盘引导文件时传入该参数。还需使用兼容的安装镜像和信任该证书的目标固件。安装介质的签名需单独准备。 [BCDBoot 参数](https://learn.microsoft.com/windows-hardware/manufacture/desktop/bcdboot-command-line-options-techref-di?view=windows-11)

### 配置步骤

1. 使用自定义配置，选择“按镜像索引”并填写介质中实际存在的索引。
2. 选择“清空指定磁盘后自动分区”，启用 PE 脚本安装，选择目标磁盘方式和布局，核对系统分区大小，以及启用恢复分区时的恢复容量。自动布局留空系统分区大小时使用 500 MiB，适用于两种布局。
3. 固定编号使用下方目标编号；条件匹配使用独立的可选匹配编号，留空不会自动套用固定编号。按需填写容量范围和勾选安全条件。所有选盘方式（包括自定义 VBScript 和安装时交互选择）的最小、最大容量均可独立留空；留空表示不限制对应方向，填写后仍对最终选中的磁盘进行检查。
4. PE 模式由实际镜像索引决定安装版本，不通过 SKU 或安装密钥选择版本。“版本与密钥方式”需选择“在 Windows 安装程序中手动输入”，这是当前 PE 路径的兼容选项，不会因此增加 PE 脚本的密钥输入步骤。原有选择与草稿保留，不自动修改。独立激活密钥仍可配置，但须与目标版本匹配，不用于选择镜像索引。
5. 若需在分区或重启前查看当前状态，可启用相应的暂停选项。核对目标磁盘并确认清盘后，导出 XML 或应答文件 ISO。

`autounattend.xml` 可放在安装介质根目录，也可用单独的应答文件 ISO。应答 ISO 只承载配置。PE 优先使用 Windows Setup 已记录的应答文件，其次使用镜像盘根目录的应答文件，再检查是否只有一个其他介质中的根目录应答文件。

PE 在可访问的卷上查找 `sources\install.wim`、`sources\install.esd` 和 `sources\install.swm`，只接受一个镜像入口。同一卷有多个入口或另一张安装介质也有镜像时，PE 在清盘前停止。`install*.swm` 分卷须同在所选介质；`$OEM$` 和 `$WinPEDriver$` 也从该镜像介质读取。启用 VirtIO 时，附加驱动介质也必须唯一，并从目标磁盘候选中排除。

清盘前，PE 将选中的应答文件二进制复制到内存盘。文件缺失、为空或无法复制时停止。应用镜像和所选离线更新后，PE 将暂存副本写入目标 Windows 的 `Windows\Panther\unattend.xml`。写入失败时停止，保留错误提示，等待处理。

PE 的 `windowsPE/RunSynchronous` 最多允许 500 条命令，包含安装脚本和并入的自定义命令。检查及导出时，同一列表中的 `Order` 必须是 1–500 之间互不重复的整数。

### 离线安装 Windows 更新包

在“镜像与分区”启用 PE 脚本安装后，可勾选“在 PE 中离线安装 Windows 更新包”。此项默认关闭。将适用于目标 Windows 版本和架构的 `.msu` 或 `.cab` 放在安装镜像所在介质根目录的 `WinPEUpdates` 文件夹，每行填写一个文件名，最多 32 个包，按所需顺序排列，依赖包排在前面。应答文件和应答 ISO 仅保存配置，更新包需单独放到安装介质上。

准备介质时，点击「更新包文件名」右侧的圆形对勾图标（悬停提示「核对离线更新包目录」），选择实际的 `WinPEUpdates`。程序在后台读取当前目录中列出的文件，核对已填写的 SHA-256，并逐项报告缺失、空文件、不可读、哈希不匹配及未列入清单的更新包。关闭窗口可取消核对。DISM 在安装时判断更新是否适用于目标系统。

导出复核按处理顺序列出包名。清盘前 PE 逐个读取更新包，缺失、空文件、无法读取或目录中有未列出的 `.msu`、`.cab` 时停止。可以使用 `文件名 | SHA-256` 格式提供 64 位十六进制哈希。指定哈希时，启动用 Windows PE 须包含 `certutil.exe`；PE 在清盘前以及应用镜像后核验哈希。大包的读取和哈希核验会增加清盘前等待时间。

镜像应用完成后，PE 再检查更新目录，按清单顺序逐个调用 DISM，然后生成启动文件。更新失败时停止安装，可在目标 Windows 分区的 `Windows\Logs\DISM\OfflineUpdates.log` 查看详情。

对于检查点累积更新，DISM 可在相同目录发现所需的检查点。清单须显式列出该目录内所有检查点和目标更新，依赖包在前。请按目标更新的 Microsoft 支持说明确定所需包。[DISM 更新包选项](https://learn.microsoft.com/windows-hardware/manufacture/desktop/dism-operating-system-package-servicing-command-line-options?view=windows-11)

### 四种选盘方式

| 方式 | 行为 |
|---|---|
| 固定编号 | 必须填写非负编号，按目标 PE 的编号核对，不假定磁盘 0 是内置硬盘 |
| 条件唯一匹配 | 在所有磁盘中筛选，必须恰好一个匹配；零个或多个匹配均停止，不选第一个 |
| 安装时交互 | 在 PE 控制台列出磁盘，输入一个非负整数编号；空输入、额外字符或不存在的编号停止 |
| 自定义 VBScript | 在目标 PE 执行可信脚本，只接收一个非负整数编号；退出码非零、错误输出、额外文字或超过 60 秒均停止 |

容量范围按实际字节比较：1 GiB = 1073741824 字节，边界包含在内，不将磁盘容量四舍五入。可留空，输入范围为 1–1048576 GiB。容量和“无分区”“IDE/SCSI 接口”“固定硬盘介质”条件适用于所有方式；可选匹配编号只用于条件匹配。

接口和介质条件采用 WMI 原始分类，不保证按接口名称排除所有 USB 桥接或虚拟磁盘。无法获取必需属性、映射分区数与磁盘报告不一致，或已映射卷盘符无法识别时停止。最低容量检查还为系统分区、启用时的恢复分区及 1 GiB 基本空间保留容量；它不估算镜像展开和安装后的全部空间需求，应自行设置足够的最小容量。

### 分区前安全检查

分区前从 DISM 实际输出读取 Edition ID（SKU），并确认报告索引与所选索引一致；输出写入 `X:\UL-imagecheck.out`。版本标识仅用于展示，缺失、重复或格式异常时提示无法识别，但不据此阻止安装，不根据镜像名称或固定索引猜测，也不尝试解析手动密钥所属 SKU。

镜像检查通过现有 cscript/VBScript 解析 DISM 英文输出，不依赖 findstr.exe。DISM 读取失败、架构字段缺失或重复、未知架构均停止；明确非 x64 时单独提示不兼容。日志保存在 `X:\UL-imageinfo.txt` 与 `X:\UL-imagecheck.out`。

PE 键盘命令仅接受普通键盘布局标识，输入法 GUID 配置保留当前 PE 布局；普通布局设置失败时给出警告，不修改目标 Windows 的输入配置。

先检查 x64 PE、镜像索引及镜像架构，识别 BIOS/UEFI。固定布局与启动方式不一致时停止；自动布局将 BIOS 对应到 MBR、UEFI 对应到 GPT。涉及 `{fwbootmgr}` 的 `bcdedit` 仅在 GPT 路径执行。

选盘后记录编号、设备 PNP 标识、容量和启动方式。每次调用破坏性 DiskPart 脚本前重新枚举并检查，复核位于可选暂停之后。目标变化、容量不符、条件改变、零/多匹配、身份无法确认或查询失败时停止，不调用该 DiskPart 脚本。包含已识别安装镜像、应答文件或 PE 系统盘的目标磁盘会被排除。

检查不是备份，也不能消除最后一次检查与实际分区之间设备再次变化的风险。不要在部署中插拔或重映射磁盘；安装介质、挂载文件与实际物理磁盘的关系仍须人工核对。镜像释放保留 `/CheckIntegrity /Verify`，不保证所有后续安装条件均满足。

### 自定义脚本的信任边界

只使用可信 VBScript。脚本本身可运行其他命令并操作磁盘，既不是安全沙盒，也不受后续清盘检查约束。该门禁保护的是工具生成的分区调用，不能使恶意脚本变安全。

脚本向标准输出写一个编号，标准错误为空，以退出码 0 结束，例如 `WScript.Echo 0`。允许末尾一个换行，不允许多个编号、额外说明、正负号、小数或命令字符。最多 65536 字符、1024 行，每行最多 400 字符；导出时按短片段写入，不改变脚本正文。不在配置电脑执行或预先验证脚本的实际选盘结果。

### 保存、恢复与兼容性

XML 恢复记录仅包含实际启用的自定义选盘脚本，不包含停用草稿。JSON 保存选盘方式、容量、安全条件和脚本；旧 JSON 不自动启用 PE，也不改成自动匹配。修改相关参数会取消清盘确认，保存或导入不会恢复确认状态。

本程序导出的原始 XML，只有有效恢复记录及完整匹配的 PE 流程才可恢复编辑。修改过的、无法识别的流程保留原文。较早版本 PE XML 可能因流程基准变化而无法恢复编辑或安全导出，原始内容仍保留在导入记录中；此时用原 JSON 方案继续编辑。切回常规 Setup 时，需要重新填写常规路径所需的固定目标和布局，不能沿用动态选盘的假定。

导入常规 Windows Setup XML 后，可以切换到 PE。导出前会报告相冲突的安装项。确认由 PE 接管后，已识别的常规安装项可被替换。无法可靠识别的安装命令会阻止安装文件导出，提示中会给出位置。取消勾选可恢复原 Setup 的磁盘与镜像设置。

安装驱动目录、动态更新、PE 日志目录、硬件检查绕过和 windowsPE 额外 XML 仍不能混用；导出时明确报错。PE 驱动可按介质要求放入 `$WinPEDriver$`。目标 PE 必须包含 CMD、DISM、DiskPart、WMI、cscript 与 VBScript 所需组件。

初次部署可使用带快照的临时虚拟机和可清空的磁盘。选盘条件与停止原因见 [PE 部署说明](PeDeploymentValidation.md)。

## English

### Windows UEFI CA 2023 and imported Setup files

For a fixed UEFI / GPT layout, the optional CA 2023 setting requests `BCDBoot /bootex` and checks that the Windows PE tool supports the option before disk erasure. Use a compatible Windows image and firmware that trusts the certificate. Prepare signed installation media separately. [BCDBoot options](https://learn.microsoft.com/windows-hardware/manufacture/desktop/bcdboot-command-line-options-techref-di?view=windows-11)

After importing a regular Windows Setup answer file, you can select PE and confirm replacement of recognized Setup installation settings. Unrecognized deployment commands block installation export and are named in the error. Turn off PE to restore the source file's Setup disk and image settings.


Enable **Install using a PE script** on Image and partitions. It is off by default. Existing plans retain their installation path, and missing selector fields default to fixed numbering. This application generates answer files; it does not inspect or modify disks on the configuration computer.

### Scope and configuration

Supports x64 PE, x64 images selected by index, one explicitly confirmed target and separate system and Windows partitions, plus a recovery partition by default. Choose UEFI/GPT, BIOS/MBR or follow firmware. BIOS/MBR primarily targets compatible Windows 10 installations and does not bypass Windows 11 platform requirements. The ordinary Setup path is unchanged; the dynamic selectors and gates described here apply only to PE script installation.

Use custom configuration, select an actual image index, choose automatic disk wiping, enable PE installation and review the selector, layout and partition sizes. Automatic layout defaults to a 500 MiB system partition when unspecified. The actual image index selects the edition; SKU and installation-key selection are not supported by this PE path. Keep the mode at Enter manually in Windows Setup, a compatibility setting that does not add a key prompt to the PE script. Existing inputs are preserved. A separate activation key must match the target edition and does not select the image index. Enable either pause if you need to inspect the target before partitioning or the system before restart. Confirm disk erasure before exporting the XML or answer-file ISO. The answer-file ISO holds configuration only. PE uses the answer file already recorded by Windows Setup, then the one at the image-volume root, then a unique root-level answer file on another volume.

PE looks for `sources\install.wim`, `sources\install.esd`, and `sources\install.swm` across accessible volumes. Multiple image entries, including entries on the same volume, stop installation before the disk is wiped. Keep all `install*.swm` segments on the selected volume. PE uses that volume for `$OEM$` and `$WinPEDriver$`. When VirtIO is enabled, a separate driver medium must be unique and is excluded from the target disks.

Before wiping the disk, PE copies the selected answer file to its RAM drive in binary mode. Missing or empty files and copy failures stop setup. After applying the image and any selected offline updates, PE copies the staged file to `Windows\Panther\unattend.xml` on the target Windows volume. If writing the file fails, setup stops and displays the error.

The PE `windowsPE/RunSynchronous` sequence permits up to 500 commands, including generated commands and merged custom commands. Check and export also require distinct integer `Order` values from 1 to 500 within the list.

Fixed mode requires the target PE disk number. Matching mode uses its own optional index filter and must find exactly one disk; zero or multiple matches stop. Interactive mode lists disks and accepts one unsigned number. Custom mode executes a trusted VBScript that must return exactly one unsigned index, optionally followed by one newline, with exit code 0 and empty stderr within 60 seconds.

Capacity bounds are inclusive, compared directly in bytes using 1 GiB = 1073741824 bytes, without rounding. Either field may remain blank in every selection mode, including custom VBScript and interactive selection. Blank means no corresponding bound; accepted input is 1–1048576 GiB. Capacity, unpartitioned, IDE/SCSI-interface and fixed-media conditions apply to all modes. Interface/media names are WMI classifications, not a guarantee of excluding all USB bridges or virtual disks. Required properties and existing partition mappings must be readable. Mapping counts must agree with the disk report, and mapped volume identifiers must be valid drive letters. A basic space floor reserves the system partition, the recovery partition when enabled, and 1 GiB, not the full expanded-image and operating-system requirement; configure a suitable minimum yourself.

### Install offline Windows updates

With PE script installation enabled, select **Install offline Windows updates in PE** on **Image and partitions**. This option is off by default. Put the `.msu` or `.cab` files for the target Windows release and architecture in the `WinPEUpdates` folder at the root of the drive containing the installation image. Enter one file name per line, up to 32 packages, in processing order with prerequisites first. The answer file and answer-file ISO store the configuration. Copy the update files to the installation media separately.

While preparing the media, select the circled check mark next to the package file names (tooltip **Check offline update folder**) and open the actual `WinPEUpdates` folder. The review reads listed files in the background, checks any declared SHA-256 hashes, and reports missing, empty, unreadable, mismatched, and unlisted packages. Close the window to cancel. DISM determines package applicability during setup.

The export review lists packages in processing order. Before wiping the disk, PE reads each listed package and rejects missing, empty, unreadable, or unlisted `.msu` and `.cab` files. Use `file name | SHA-256` to supply an optional 64-digit hexadecimal hash. Hash checking requires `certutil.exe` in the booted Windows PE image and runs before wiping the disk and again after the image is applied. Reading and hashing large packages increases preflight time.

After applying the image, PE checks the update directory again and calls DISM for each listed package in order before creating the boot files. A servicing failure halts installation. See `Windows\Logs\DISM\OfflineUpdates.log` on the target Windows partition for details.

For checkpoint cumulative updates, DISM can discover prerequisites in the same directory. Explicitly list all checkpoint packages and the target update, with prerequisites first. Follow Microsoft's support guidance for that update to identify the required packages. [DISM package options](https://learn.microsoft.com/windows-hardware/manufacture/desktop/dism-operating-system-package-servicing-command-line-options?view=windows-11)

### Safety and trust boundaries

Before partitioning, read the actual Edition ID (SKU) from DISM and confirm the reported index matches the selected index. Report both in X:\UL-imagecheck.out. Edition identifiers are informational only; missing, duplicate or malformed values are reported as unavailable and do not block deployment. Do not infer the edition from the image name or a fixed index mapping, and do not infer an arbitrary key's SKU.

Image validation parses English DISM output using cscript/VBScript, without findstr.exe. Missing, duplicated or unknown architecture fields fail closed; known non-x64 architectures have a separate incompatibility error. Keep X:\UL-imageinfo.txt and X:\UL-imagecheck.out for diagnosis. IME GUID profiles retain the current PE keyboard layout; ordinary layout failures produce a warning without changing the target Windows input configuration.

Check PE architecture, image readability and image architecture before selection. Determine BIOS or UEFI; reject a conflicting fixed layout or map automatic layout to MBR/GPT. Firmware-boot-manager `bcdedit` commands remain GPT-only.

Record index, PNP device identity, capacity and firmware, then re-enumerate and check immediately before the destructive DiskPart invocation, after any pause. Changed identities, invalid capacities, changed conditions, zero/multiple matches and query failures stop that invocation. Disks mapped to the identified image, answer-file or PE system volumes are excluded. Keep devices and mappings unchanged during deployment: checks are not backups and cannot eliminate a device change after the final check. Verify mounted installation media and physical-disk relationships manually. Image application retains `/CheckIntegrity /Verify`.

Custom scripts are executable trusted code, not sandboxed. They can run disk commands themselves, outside the protection of the generated partition gate. Review the entire script. Limits are 65,536 characters, 1,024 lines and 400 characters per line; short-fragment export preserves the original text. The application does not execute or validate the script’s actual selection on the configuration host.

### Persistence and validation

XML recovery metadata omits inactive selector scripts. JSON retains selector settings and drafts without restoring erasure consent. Older plans do not automatically switch installation paths or enable matching. Original app-exported XML is editable only with valid restoration metadata and a matching complete PE pipeline. Modified or unrecognized flows remain preserved. Older PE XML may no longer be editable or safely exportable when its pipeline no longer matches; its source remains retained in the import record. Use its original JSON plan. Switching to ordinary Setup requires a valid fixed target and supported ordinary layout.

Setup driver directories, Dynamic Update, PE log paths, hardware bypass and extra windowsPE XML remain incompatible. The target PE needs CMD, DISM, DiskPart, WMI, cscript and VBScript. Prepare PE drivers through `$WinPEDriver$` when appropriate. For disk selection and troubleshooting, see [PE deployment guidance](PeDeploymentValidation.md).

## 来源 / Sources

- [Dynamic selection, 8a362f0](https://github.com/cschneegans/unattend-generator/commit/8a362f03a8b97bc7e583643818be33444636bb43)
- [Removal of old assertions, 28c2d0f](https://github.com/cschneegans/unattend-generator/commit/28c2d0f951f69caa3b0099b5eaab4dc02fee514b)
- [GPT-only bcdedit, 22b7922](https://github.com/cschneegans/unattend-generator/commit/22b79226057e6fc522236ee99f133eafee1cf748)
- [Reviewed current Disk.cs](https://github.com/cschneegans/unattend-generator/blob/82d4ffdd11ea3266f8f3b29d4fcd80f66bfdbaf6/modifier/Disk.cs)

Recognized older PE XML remains editable when its complete generated pipeline matches its valid recovery metadata. Re-export upgrades it to the current scripts without granting erase consent. Unknown or externally modified pipelines remain protected.

## V1.31：分页文件定位与 CompactOS

“镜像与分区”的 PE 区域显示分页文件状态；点击“前往设置”会切换到 OOBE 的“系统性能与存储”，聚焦并高亮原来的复选框。跳转不会改变开关或容量。分页文件配置的是目标 Windows 的虚拟内存，常规安装与 PE 安装使用同一处设置。

PE 区域也显示 CompactOS 当前状态，点击“前往 CompactOS 设置”会定位并高亮本页的压缩方式下拉框，不改变当前选择。CompactOS 继续使用“镜像与分区”中的现有选项。PE 模式启用时，DISM 释放镜像使用 `/Compact`；默认和禁用均不添加该参数，不会主动解压镜像中已有的压缩文件。常规安装仍使用 Windows Setup 的 `Compact` 设置。

本程序生成且完整匹配已知流程的 PE XML 可导入并修改压缩方式。外部、自定义或被修改的安装脚本保持保护，不根据恢复注释单独解锁。

在目标 Windows 中以管理员身份运行 `compact.exe /CompactOS:query` 可查看当前 CompactOS 状态。

## V1.31: Paging file navigation and CompactOS

The PE area in Image and partition shows paging file status. Go to settings opens System performance and storage in OOBE and focuses/highlights the existing checkbox without changing it or its sizes. Both installation paths share this target-Windows virtual-memory setting.

The PE area also shows CompactOS status. Go to CompactOS settings focuses and highlights the shared selector on the same page without changing it. Use the existing CompactOS selector. PE installation adds `/Compact` to DISM image application when enabled. Default and disabled omit it without decompressing files already compressed in the image. Regular installation retains the Windows Setup `Compact` setting. Imported PE XML is editable only when it exactly matches this application's known generated pipeline; external or modified scripts remain protected.

Run `compact.exe /CompactOS:query` as administrator on the target Windows installation to see its current CompactOS state.

## V1.32：镜像完整性校验

在“镜像与分区”中启用“使用 PE 脚本安装”，可看到“校验安装镜像完整性（PE，推荐）”。默认勾选，保留 DISM Apply-Image 的 `/CheckIntegrity /Verify`；旧 JSON 和本程序已知旧 XML 缺少新字段时也保持开启。

取消只省略释放镜像命令中的两个参数，可能减少校验开销，但成功释放不代表镜像内容完整。仅用于来源可信且已自行核验的镜像；不替代安装介质或镜像文件的独立核验。DISM 读取映像信息、索引存在性、x64 架构、目标磁盘选择和分区前复核仍然执行。常规 Setup 不受此开关影响。变更开关会撤销部署确认，不会自动勾选风险确认。

## V1.32: Image integrity verification

Enable PE script installation in Image and partition to find Check installation image integrity (PE, recommended). It defaults to enabled and retains DISM Apply-Image `/CheckIntegrity /Verify`, including for older plans missing the new field.

Unchecking omits only those two apply-stage options. It may reduce verification overhead but successful application does not establish image integrity. Use only trusted, independently verified images. Image metadata, index, x64 architecture, target selection and pre-partition checks remain enabled; regular Setup is unaffected. Changes revoke deployment consent without granting it automatically.

## V1.33：恢复分区与 Windows RE

入口：“镜像与分区” → “清空指定磁盘后自动分区” → 启用“使用 PE 脚本安装” → 自动分区区域的“创建恢复分区并保留 Windows RE（PE，推荐）”。

默认勾选，按现有恢复分区容量预留独立分区。取消勾选后，GPT、MBR 及自动布局均不再预留恢复空间或创建恢复分区；固定生成核心会在释放镜像后删除 `W:\Windows\System32\Recovery\winre.wim`。安装后的 Windows RE 将不可用，修复或重装前须准备外部介质。这并不限制用户脚本或定制镜像中的其他安装逻辑。

关闭时容量输入隐藏，但保留原值；重新开启后恢复输入并继续校验 1024–65536 MB 范围。修改此项会撤销清盘和导入风险确认。常规安装不使用该选项，仍创建恢复分区并校验容量。

旧 JSON 和完整匹配的已知 XML 缺少字段时默认为开启。已知 XML 可以切换后重新导出；外部或被修改的 PE 执行流程继续只读保护。搜索 `PeCreateRecoveryPartition` 或“不创建恢复分区”可定位实际复选框；当前模式隐藏此项时，PE 未启用则定位 PE 开关；PE 已启用但未选择自动清盘则定位分区方式下拉框。条件满足时定位实际复选框，不自动开启 PE 或切换清盘方式。

安装后可在目标系统中运行 `reagentc /info` 查看 Windows RE 的状态和位置。

## V1.33: Recovery partition and Windows RE

Under Image & partitions, select automatic disk erasure and partitioning, enable PE script installation, then find Create a recovery partition and retain Windows RE (PE, recommended) in automatic partitioning.

Enabled by default. Unchecking it omits recovery-space reservation and recovery-partition creation for GPT, MBR and automatic layout. The pinned generator deletes `W:\Windows\System32\Recovery\winre.wim` after image application. Windows RE will be unavailable after installation; prepare external installation or recovery media. Custom images and user scripts may have additional installation behavior.

The inactive size editor is hidden while its value is retained. Reenabling validates the retained 1024–65536 MB size. Changing this option revokes disk-erasure and imported-XML consent. Regular Setup still creates its recovery partition and validates its size.

Old JSON and fully matched known XML default to enabled when the field is absent. Known PE XML remains editable; external or modified pipelines remain protected. Search targets the checkbox when visible. If PE is off, it locates the PE toggle; if automatic erasure/partitioning is not selected, it locates the disk-mode selector. It never enables PE or disk erasure automatically.

After installation, run `reagentc /info` on the target system to see the Windows RE status and location.

### V1.34 镜像索引选择 / Image index selection

启用“使用 PE 脚本安装（x64）”时，安装镜像选择会自动切换为“按镜像索引”，需人工填写安装镜像中的实际索引。PE 模式不允许“由安装程序决定”或“按镜像名称”，关闭 PE 后恢复其可选状态。导出时仍校验索引大于零；载入旧配置不会静默重写已保存的镜像选择。

When PE script installation is enabled, the image selection automatically switches to **By image index**. Enter the actual index in the installation image. Installer-determined and image-name options are unavailable while PE is enabled and become available again when PE is disabled. Export still validates the index; loading an older plan does not silently rewrite its saved choice.


### V1.35 PE 固定布局与启动方式 / Fixed-layout firmware check

选择固定 UEFI/GPT 时，必须以 UEFI 模式启动 Windows PE；选择固定 BIOS/MBR 时，必须以 BIOS 模式启动。若不匹配，脚本会在镜像检查、磁盘选择及 DiskPart 执行前停止，并说明原因。“跟随启动方式”会继续自动选择对应布局。此项检查不会替用户转换虚拟机的固件设置。

For fixed UEFI/GPT, boot Windows PE in UEFI mode; for fixed BIOS/MBR, boot it in BIOS mode. A mismatch fails before image inspection, target selection, or DiskPart. Automatic mode still follows the detected firmware. The check does not change VM firmware settings.


### V1.36 安装交互摘要 / Installation interaction review

配置摘要中的“安装时可能需要操作”按实际安装路径显示。PE 模式使用固定编号或条件唯一匹配时，不额外列出手动选择磁盘；使用交互选盘、自定义 VBScript 或无法完整识别的导入流程时，继续提示核对安装目标。自定义 VBScript 可自行请求输入，工具不会据此承诺全程无人值守。

PE 模式不会经过 Windows Setup 的产品密钥输入步骤，因此交互摘要不再列出该步骤。常规 Windows Setup 仍按原有密钥选项显示提示。已启用的自动分区前暂停会显示在交互摘要中；仅 PE 模式显示已启用的重启前暂停。停用的暂停选项以及不使用自动分区时保留的暂停草稿不显示。

这些说明仅用于配置核对，不执行磁盘探测或自定义脚本，不改变分区、WinRE、镜像索引及安全校验，也不会自动勾选风险确认。未识别、外部修改或省略原文的导入配置仍保留原有保护。

The installation-interaction review follows the selected installation path. Fixed-number and unique-match PE selectors do not add a manual disk-selection step. Interactive selectors, custom VBScript and unrecognized imported flows retain a target-review notice. A custom VBScript can request input itself, so it is not presented as guaranteed unattended selection.

PE installation does not pass through the Windows Setup product-key prompt; that step is therefore omitted from the PE interaction review. Regular Setup retains its existing key-mode notice. Enabled pre-partition pauses are listed, and the enabled pre-reboot pause is listed only for PE installation. Disabled or inactive pause settings are omitted.

The review is presentation only: it does not inspect disks, execute custom scripts, change partitioning, WinRE, image-index handling or safety checks, or grant risk consent. Unrecognized, externally modified or source-omitted imports retain their existing protection.
