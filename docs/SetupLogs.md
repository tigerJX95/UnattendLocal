# 查看 Windows 安装日志

在「检查与导出」的「日志检查」分区点击「查看安装日志」，点击窗口右上角的文件夹图标选择日志文件。输入关键词后，窗口显示当前预览范围内匹配的行和数量，匹配不区分大小写。勾选「仅看疑似错误」可按错误、异常及失败标记进一步筛选。取消勾选并清空关键词，可按原始行序查看上下文。没有匹配行并不能证明安装成功。

预览上方显示最近一次成功读取的时间与文件名。将鼠标停在文件名上可核对完整路径。打开或刷新失败后，原预览与筛选条件保留，窗口持续提示当前内容来自上一次成功读取。再次读取成功后提示消失。

| 文件 | 内容 | 常见位置 |
| --- | --- | --- |
| `setupact.log` | 安装过程 | `%WINDIR%\Panther` |
| `setuperr.log` | 安装错误 | `%WINDIR%\Panther` |
| `setupapi.dev.log` | 即插即用设备和驱动安装 | `%WINDIR%\INF` |
| `setupapi.offline.log` | 安装时的离线驱动操作 | `%WINDIR%\INF` |
| `cbs_unattend.log` | 无人值守组件服务 | `%WINDIR%\Panther` |
| `DISM.log` | 映像服务、驱动及语言包操作 | `%WINDIR%\Logs\DISM` |
| `CBS.log` | 组件服务操作 | `%WINDIR%\Logs\CBS` |
| `OfflineUpdates.log` | PE 脚本安装离线更新包 | 目标 Windows 分区的 `Windows\Logs\DISM` |
| `Specialize.log` | 系统安装阶段 | `C:\Windows\Setup\Scripts` |
| `DefaultUser.log` | 默认用户配置 | `C:\Windows\Setup\Scripts` |
| `FirstLogon.log` | 全机首次登录 | `C:\Windows\Setup\Scripts` |
| `UserOnce.log` | 每个用户首次登录 | 对应用户的 `%TEMP%` |

可在文件选择窗口按脚本执行阶段筛选文件。日志中可能包含账户、命令和路径。程序只在本地读取所选文件，分享片段前请检查敏感内容。

可打开从目标电脑复制出来的日志。窗口以只读方式打开文件，并显示文件名。支持 UTF-8 及带 BOM 的 UTF-16、UTF-32。较大的日志显示末尾 256 KiB 内的内容，筛选也仅作用于这个范围。点击「重新读取当前日志」可读取追加的记录，并保留筛选词。

## 收集安装失败日志

展开「Windows Setup 失败日志命令」，填写安装环境中的应答 XML 完整路径，以及安装失败后仍可访问的可写目录。可使用本地目录或 UNC 共享，避开 WinPE 的 `X:` 内存盘。

两个路径通过格式检查后，窗口会自动显示命令。右键单击命令框，选择「复制完整命令」，无需先选中文字。修改路径后，命令会随之更新。

在安装介质的 `setup.exe` 所在目录打开命令提示符，核对盘符和目录权限后运行。命令会启动 Windows Setup，安装失败时由 `/CopyLogs` 收集日志。从 WinPE 启动时使用 Windows 11 24H2 或更新的安装介质。

## English

Under **Check and export → Log inspection**, select **View setup logs** and click the folder icon in the top right to open a log file. Enter a keyword to show and count matching lines in the preview, ignoring case. Clear the filter to restore the preview.

Supported files include `setupact.log`, `setuperr.log`, and `cbs_unattend.log` from `%WINDIR%\Panther`, `setupapi.dev.log` and `setupapi.offline.log` from `%WINDIR%\INF`, `DISM.log` from `%WINDIR%\Logs\DISM`, and `CBS.log` from `%WINDIR%\Logs\CBS`. You can also open copies collected from the target computer.

PE script installation writes `OfflineUpdates.log` under `Windows\Logs\DISM` on the target Windows partition when applying offline updates. Open it in the same viewer.

The file picker can also filter by deployment stage. Look for `Specialize.log`, `DefaultUser.log` and `FirstLogon.log` in `C:\Windows\Setup\Scripts`. Each user's `UserOnce.log` is in their `%TEMP%` directory. Files copied from the target PC can be opened locally. Review account names, paths and commands before sharing excerpts.

The suspected-error filter and keyword filter can be combined. Clear both to see the original context. An empty result does not establish that the deployment succeeded.

The viewer opens files in read-only mode. It supports UTF-8 and BOM-marked UTF-16 and UTF-32. For larger files, the preview and keyword filter cover the final 256 KiB. Use **Reload current log** to read appended records and keep the current keyword.

[Microsoft Learn · Deployment Troubleshooting and Log Files](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/deployment-troubleshooting-and-log-files)

AppLocker 事件 XML 的复核入口位于“OOBE → AppLocker”，详见[配置集目录与 AppLocker 事件复核](DeploymentReview.md)。

### Collect logs on Setup failure

Expand the Windows Setup failure log command panel. Enter the full answer XML path and a writable local directory or UNC share that will survive installation. Avoid the WinPE RAM drive. Check drive letters and permissions in the installation environment. Once both paths are valid, right-click the command preview and choose **Copy full command**. The preview updates when either path changes. Run the copied command from Command Prompt in the directory containing `setup.exe`. This starts Setup with `/CopyLogs` for failure reporting. For WinPE, use Windows 11 24H2 or newer installation media.
