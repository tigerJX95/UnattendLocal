# PE 部署与选盘 / PE deployment and disk selection

## 准备部署

按目标 Windows 版本选用 ADK。ADK `10.1.26100.9457` 和配套 WinPE 加载项支持 Windows 11 24H2、25H2 和 26H2。旧版 `10.1.26100.2454` 的工具补丁 KB5101684 包含 DISM 和 Windows SIM 的安全修复。微软说明已安装 `10.1.26100.9457` 时无需额外安装该补丁。26H1 使用单列的 ADK `10.1.28000.3481` 系列。[ADK 下载和版本支持](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-install) · [ADK 补丁说明](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-servicing)

分别挂载 Windows 安装 ISO 和应答文件 ISO，按安装介质填写镜像索引。自动分区会清空目标磁盘，请按实际磁盘编号和容量核对目标。使用虚拟机时，可先为可清空的虚拟磁盘创建快照。需要在分区或重启前查看状态时，启用相应的暂停选项。

## 选盘与分区

| 场景 | 配置与行为 |
| --- | --- |
| 单盘 UEFI/GPT | 例如 x64 Windows 11 使用 UEFI 启动及 GPT 布局，安装在目标盘上创建 EFI 系统分区。 |
| 单盘 BIOS/MBR | 对支持 BIOS 启动的系统（如相应的 x64 Windows 10 镜像），使用 MBR 布局及活动系统分区。 |
| 多盘唯一匹配 | 例如容量范围为 64–128 GiB 时，80 GiB 和 20 GiB 两盘中只有 80 GiB 盘符合条件。 |
| 多盘匹配或无匹配 | 两块 80 GiB 盘同时符合上述条件，或只有一块 20 GiB 盘时，脚本在分区前停止。 |
| 交互或自定义脚本选盘 | 只接受一个实际存在的磁盘编号。额外字符、多行输出、非零退出码或目标记录缺失都会在调用 DiskPart 前停止部署。 |

分区前会再次核对目标磁盘和启动方式。若安装源位于候选磁盘、所需磁盘属性无法读取，或暂停期间可选磁盘发生变化，请先核对介质与选盘条件。安装后可运行 `reagentc /info` 查看 Windows RE 的状态和位置。

## 停止后查看日志

记录 PE 版本、启动方式、磁盘布局、实际选中的编号和报错位置。重启前复制 `X:\pe.cmd`、`X:\target.vbs`、`X:\target.out`、`X:\UL-verify.out`、`X:\UL-imageinfo.txt`、`X:\UL-imagecheck.out` 及 DISM 输出。`X:` 是临时盘，分享日志前请遮蔽敏感信息。

## English

Match the ADK to the target Windows version. ADK `10.1.26100.9457` and its WinPE add-on support Windows 11 24H2, 25H2, and 26H2. KB5101684 includes security fixes for DISM and Windows SIM in the older `10.1.26100.2454` toolset. Microsoft says the patch is unnecessary if `10.1.26100.9457` is already installed. The separate ADK `10.1.28000.3481` series targets 26H1. [ADK downloads and version support](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-install) · [ADK patches](https://learn.microsoft.com/en-us/windows-hardware/get-started/adk-servicing)

Mount the Windows installation ISO and the answer-file ISO separately. Use the image index from the installation media. Automatic partitioning erases the selected disk. Check its actual number and capacity. For a VM, take a snapshot of the disposable target disk first. Enable the pre-partition or pre-restart pause if you need to inspect either step.

| Scenario | Selection and partitioning behavior |
| --- | --- |
| Single disk, UEFI/GPT | For example, Windows 11 x64 booted in UEFI mode uses a GPT layout with an EFI system partition. |
| Single disk, BIOS/MBR | For images that support BIOS boot, such as compatible Windows 10 x64 media, use an MBR layout and an active system partition. |
| One matching disk | With an allowed range of 64–128 GiB and disks of 80 and 20 GiB, only the 80 GiB disk matches. |
| Multiple matches or no match | Two matching 80 GiB disks, or a single 20 GiB disk, stop selection before partitioning. |
| Interactive or scripted selection | Supply one existing disk number. Extra characters, multiline output, a nonzero exit code or a missing target record stop deployment before DiskPart. |

Before partitioning, PE rechecks the target disk and boot mode. If the source is on a candidate disk, required disk properties are unavailable or the candidates change during a pause, review the media and selection criteria. After installation, run `reagentc /info` to see the Windows RE status and location.

If deployment stops, record the PE version, boot mode, disk layout, selected number and error location. Before restarting, copy `X:\pe.cmd`, `X:\target.vbs`, `X:\target.out`, `X:\UL-verify.out`, `X:\UL-imageinfo.txt`, `X:\UL-imagecheck.out` and the DISM output. The `X:` drive is temporary. Redact sensitive information before sharing logs.

[PE 脚本安装 / PE script installation](GeneratedPe.md)
