# UnattendLocal — Windows 无人值守配置工具

**简体中文** | [English](README_EN.md) · [参与翻译](Localization/README.md)

## V1.59 安装设置与 Windows 11 开始菜单改进

发布日期待定。

- 在「OOBE → Windows 更新」新增「禁用传递优化的对等传输」，默认不勾选。启用后，Windows 更新仍可从 HTTP 源下载。 [#46](https://github.com/tigerJX95/UnattendLocal/issues/46)
- 在「OOBE」新增「关闭首次登录动画」，默认不勾选。启用后也会隐藏 Microsoft 账户首次登录时的服务加入提示。 [#47](https://github.com/tigerJX95/UnattendLocal/issues/47)
- 手动检查和导出时均校验 Windows 11 开始菜单布局 JSON。含有重复字段或 `applyOnce` 取值并非布尔值（`true` 或 `false`）时会提示错误。导出受阻时可定位到布局编辑框。 [#48](https://github.com/tigerJX95/UnattendLocal/issues/48)
- 改进 Windows 11 26H2 开始菜单固定项的部署。「移除全部固定应用」和自定义列表均在新用户首次登录时应用，自定义列表保留指定顺序。导出时会升级可识别的旧版固定项脚本。 [#49](https://github.com/tigerJX95/UnattendLocal/issues/49)
- 增强 Windows 11 经典右键菜单对 26H2 的兼容性。导入可识别的旧版单项配置后，导出时会补齐所需设置。 [#50](https://github.com/tigerJX95/UnattendLocal/issues/50)
- 改进导出受阻后的「前往修改」。窗口放得下时，完整显示设置卡片及其说明和操作按钮。空间较小时，优先将出错的编辑框滚入视野。

[历史版本](CHANGELOG.md)

## 💡 开发初衷

UnattendLocal 是基于 [Christoph Schneegans 的 UnattendGenerator](https://github.com/cschneegans/unattend-generator) 开发的 Windows 桌面配置工具，支持简体中文与英语界面，用于在本地编辑、检查和生成 Windows 10 / 11 的 `autounattend.xml`。

> 方便自己在本地离线配置，也方便下一次直接复用。

最初做 UnattendLocal，是想给自己准备一个可以在本地离线使用的 Windows 安装配置工具。把常用设置保存成方案，重新安装系统或换一台电脑时，直接载入，再根据实际环境调整，让重复的准备工作更省心。

项目以 Christoph Schneegans 的成熟生成核心为基础，将常用选项整理成中文桌面界面，并补上方案保存、配置摘要、检查预览和已有 XML 的导入编辑。希望从选择设置到生成文件，整个过程都更直观，也更容易核对。

希望这款工具能帮助有相同需求的人离线准备和复用 Windows 安装方案。

这里的离线使用指在本地编辑、保存与生成配置；微软账户登录、联网下载图片或其他联网脚本，仍取决于目标安装环境的网络条件。

## 📸 运行截图

以下截图拍摄于 **V1.58** 的 Windows 实际运行界面，展示「配置方案」和「版本与密钥」在浅色与深色主题下的外观。

| 页面 | 浅色主题 | 深色主题 |
| :--- | :---: | :---: |
| 配置方案 | ![V1.58 配置方案 · 浅色主题](docs/images/v158-zh-cn-overview-light.png) | ![V1.58 配置方案 · 深色主题](docs/images/v158-zh-cn-overview-dark.png) |
| 版本与密钥 | ![V1.58 版本与密钥 · 浅色主题](docs/images/v158-zh-cn-edition-and-key-light.png) | ![V1.58 版本与密钥 · 深色主题](docs/images/v158-zh-cn-edition-and-key-dark.png) |

图中的产品密钥为公开通用安装密钥，仅用于选择安装版本，不提供激活授权。

## ✨ 主要功能

- 即时切换简体中文与英语界面；语言资源独立存放，支持增量翻译维护。

- 按目标网卡 MAC 分别配置静态 IPv4 / IPv6，可同时启用双栈；指定地址、前缀、网关和 DNS，IPv4 在同一框填写子网掩码或 /前缀长度。

- 通过右上角“帮助与关于”查看版本、使用说明和内置第三方许可，支持离线查阅，项目地址可直接点击访问。

- 通过顶部放大镜或 Ctrl+F 搜索中英文设置名称与别名，按页面分类筛选，切页定位并高亮结果。
- 指定目标 Windows 的工作组名称与 PE 阶段日志目录，保留域加入等未知配置的原文。
- 独立配置 Windows 注册所有者与组织名称，保留登录账户、计算机名与激活设置的独立性。
- 配置安装架构、显示语言、区域、键盘、时区、计算机名及安装版本 / 产品密钥。
- 配置镜像选择、已有分区或自动分区、系统分区大小、分区前暂停及 CompactOS；涉及清空或格式化时显示风险说明并要求核对。启用 PE 脚本安装后，须填写安装介质中的实际镜像索引。常规 Windows Setup 支持全部镜像选择方式。
- 配置安装阶段动态更新与界面显示行为，以及目标 Windows PE 可访问的 INF 驱动目录。
- 配置本地账户、内置 Administrator 首次登录、密码、密码到期与锁定策略，以及 WPA2 / WPA3 / 开放 Wi-Fi、无线配置 XML、离线安装和 OOBE。
- 配置资源管理器、开始菜单、任务栏、系统桌面图标、视觉效果、配色、纯色或图片背景及锁屏图片。
- 按项选择 62 个应用与系统能力移除项目，提供中文影响说明、关键词搜索和选择摘要，默认不勾选。
- 配置 `$OEM$` 安装介质配置集与 AppLocker 策略 XML，提供策略编辑及结构检查。
- 配置讲述人辅助安装、Edge 卸载入口和 C 盘系统还原行为，三项默认不勾选。
- 配置 VMware、VirtualBox、KVM / QEMU（VirtIO）和 Parallels 的工具安装，附带所需介质及作用范围说明。
- 配置常用系统行为，包括快速启动、长路径、系统声音、设备自动加密、硬件关联应用、更新自动重启、NTFS 最后访问时间、进程创建审计、UAC / WPBT 及远程桌面 / PowerShell 执行策略等选项。
- 按原设计管理 System、DefaultUser、FirstLogon、UserOnce 自定义脚本；支持复制条目，副本默认停用供核对。
- 保存和恢复 JSON 方案，提供配置摘要、推荐差异、检查、脱敏预览和 XML 导出。
- 导入已有 XML 后编辑已支持设置，保留未知内容；遇到无法可靠合并的修改时停止导出并说明原因。

## 📦 下载与使用

已发布版本可从仓库的 [**Releases**](https://github.com/tigerJX95/UnattendLocal/releases/latest) 页面下载。V1.59 的程序文件及运行要求如下。

| 程序文件 | 运行要求 |
| --- | --- |
| `UnattendLocal_V1.59_x64_SelfContained.exe` | 集成 .NET 运行时，无需单独安装；通常选择此版。 |
| `UnattendLocal_V1.59_x64_FrameworkDependent.exe` | 文件较小，需安装 .NET 10 Desktop Runtime x64。 |

两个版本提供相同的功能。

1. 点击「新建配置」选择推荐、自定义或最小配置，或用「打开配置」继续编辑已有文件。
2. 按需要选择系统、外观及应用移除设置。
3. 点击“检查与预览”，核对摘要及待处理项，再导出实际 XML。
4. 将 `autounattend.xml` 放在目标安装介质根目录；遮蔽后的预览不能代替实际 XML。

「打开配置」支持 Windows 应答 XML 和 JSON 方案。已有的 XML 可直接打开编辑。要保存未完成的配置或停用的草稿，在「配置方案」页点击双文档图标，选择「保存编辑方案（JSON）」。省略凭据的方案重新打开后可能需要补填密码或密钥。详见 [配置文件的打开、保存和对比](docs/XmlImport.md)。

## 📖 使用说明

### 相关文档

- [XML 导入](docs/XmlImport.md) — 打开已有应答文件，修改支持的设置，再导出更新后的 XML。
- [PE 脚本安装](docs/GeneratedPe.md) — 选择安装镜像索引，配置目标磁盘和分区。
- 静态网络操作与范围见 [IPv4 / IPv6 配置](docs/StaticIP.md)。
- V1.0 定位与范围见 [版本说明](docs/V1Scope.md)。
- 关于与许可入口见 [帮助与关于](docs/About.md)。
- 首次登录选项见 [首次登录说明](docs/FirstLogon.md)。
- 设置搜索操作见 [搜索说明](docs/SettingsSearch.md)。

### 兼容联接点

- 兼容联接点选项按 ReparsePoint 属性删除指定范围的项目，可能包含其他重解析点；已删除的链接需要自行恢复。启用前请核对作用范围。

### 计算机命名

- 在“基础设置”选择命名方式。
- 固定名称留空时仍由 Windows 自动生成；安装时输入会中断无人值守流程，需完成有效输入才能继续。
- 安装时输入的标题、说明和无效名称提示跟随目标 Windows 的界面语言。简体中文环境显示中文，其余语言环境使用英语。
- 脚本必须返回一个有效计算机名（1–15 个字符，不能是纯数字或包含非法符号，也不应与本地账户同名）；工具不会执行或预先验证脚本结果。
- 命名脚本按原文保存在方案和 XML 中，分享前检查敏感信息。

### 语言与键盘

- 第二、第三组语言与键盘在“指定语言与区域”模式下生效，不安装语言包，也不改变本工具的中文界面。
- 交互选择语言时保留这些设置，但不写入固定语言配置。

### 系统保护与根目录权限

- 四项设置位于系统设置页，默认均不勾选，遵循 Windows 默认行为。
- 关闭 SAC、SmartScreen 或核心隔离会降低相应保护；SAC 关闭后重新启用可能需要重置或重装 Windows。
- SmartScreen 选项还会隐藏安全中心托盘图标，但不关闭 Defender 防病毒引擎。
- 核心隔离选项不卸载 Hyper-V、WSL2 或虚拟机工具，不保证性能提升；系统版本、组织策略和固件锁定可能影响结果。
- 根目录权限收紧可能影响依赖普通用户向 C 盘根目录写入的程序，不改变整个磁盘或其他盘的权限。

### 设置变更与 XML 编辑

- 取消勾选仅影响新生成配置，不恢复已安装系统。
- 导入 XML 仅对完整识别的原生流程开放编辑，未知或修改过的内容保留原文并拒绝不可靠覆盖。

### `$OEM$` 配置集

- `$OEM$` 开关只生成安装设置；需自行准备与 `autounattend.xml` 配套的介质目录。
- `$$` 对应 Windows 目录，`$1` 对应系统盘根目录。
- 复制可能覆盖同路径内容，不会自动安装其中的应用；不要预先建立未来用户的个人目录。
- 自定义 PE 脚本中的复制流程保留原文，不能由此开关可靠控制。

### AppLocker 策略

- AppLocker 在 specialize 阶段启动 AppIDSvc 并执行 Set-AppLockerPolicy，不带 `-Merge`，可能替换现有本地策略。
- 强制规则可能拦截安装脚本、系统工具或管理员应用；先在虚拟机审核并准备恢复方案。
- 结构检查不判断规则是否适合目标电脑，生效取决于 Windows 版本、组件和组织策略。
- 策略始终保存在 JSON 中，省略凭据不会移除其中的路径、SID 或自行填写的信息；预览整体遮蔽策略 XML。
- 取消仅改变新配置，不恢复已安装系统。

### 无线网络与无线配置 XML

- WPA3 需目标系统、无线驱动和接入点支持；开放网络没有无线链路加密，可能仍需门户认证。
- 无线配置 XML 可能含明文密码或其他认证资料，省略凭据时不保存整段无线 XML；自动连接时配置名称需与 SSID 一致，加密密钥不能可靠迁移。
- 证书和驱动仍需另行准备。

### 讲述人

- 启用讲述人后不会自动关闭朗读；定制 PE 可能缺少语音或音频支持。

### Edge 卸载入口

- 允许卸载 Edge 只尝试调整系统策略文件，不实际卸载、不移除 WebView2，可能因系统版本、权限或更新而不生效。

### C 盘系统还原

- 关闭 C 盘系统还原可能删除已有还原点，不能只当作暂停创建还原点。

### UAC 与 WPBT

- 关闭 UAC 会降低权限提升保护；阻止 WPBT 不修改固件、不卸载已有软件，可能影响厂商通过该机制提供的程序。

### 虚拟机工具与 PE 驱动

- 虚拟机工具需挂载官方工具介质并与目标 Windows / 架构匹配；未找到时不安装。
- VirtIO Guest Tools 不替代 Windows PE 阶段驱动，导入 XML 中已有的 PE 驱动脚本按原文保留。

### 命令行审计

- 命令行审计会将参数明文写入安全日志，可能含凭据；仅启用审计时不会强制关闭已有命令行记录策略。

### Windows 更新与重启

- 更新重启策略受 Windows 版本、组织策略、截止期限或用户安排的重启影响，不保证阻止全部重启；启用后需自行安排重启完成更新。

### NTFS 最后访问时间

- NTFS 最后访问时间设置可能影响依赖此时间的归档、备份或清理规则。

### 桌面与锁屏图片

- 桌面图片脚本必须返回图片原始字节，安装时需能访问图片；锁屏效果受版本和策略限制。

### 应用移除

- 应用移除可能影响相关功能，取消勾选不恢复已安装系统的应用。

### 远程桌面与 PowerShell 策略

- 远程桌面需要目标版本支持，RemoteSigned 的有效策略可能被更高优先级策略覆盖。

### 敏感信息与磁盘操作

- 导出的 XML、包含凭据的 JSON 和自定义脚本可能含敏感内容。
- 分享前自行移除密码、密钥和令牌；预览整体遮蔽无线配置 XML，不会自动识别任意脚本中的敏感信息。
- 磁盘清空 / 格式化可能删除数据，请核对目标磁盘并完成备份。

## 🛠️ 从源码生成

使用 Visual Studio 2026 与 .NET 10 SDK，安装“.NET 桌面开发”，打开仓库根目录的 `UnattendLocal.sln`。四个项目为 Desktop、Core、vendor/UnattendGenerator、Tests，默认将 Desktop 设为启动项目。

在 Windows 上运行源码根目录的 `build.cmd`，可生成 x64 自包含版和依赖框架版 EXE。默认输出到源码目录旁的 `UnattendLocal-release/v1.41`。

也可在源码根目录手动执行：

```powershell
dotnet restore UnattendLocal.sln
dotnet build UnattendLocal.sln -c Release -m:1 -nr:false
dotnet publish Desktop/Desktop.csproj -c Release -m:1 -nr:false -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64
```

## 🙏 引用与鸣谢

- **Christoph Schneegans**：[上游生成器源码](https://github.com/cschneegans/unattend-generator) · [原作者网站](https://schneegans.de/windows/unattend-generator/) · [使用说明](https://schneegans.de/windows/unattend-generator/usage/) · [脚本示例](https://schneegans.de/windows/unattend-generator/samples/)。本项目以其成熟生成核心为基础进行中文界面与本地适配。
- **James Newton-King 与 Newtonsoft.Json 贡献者**：[Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json)，用于上游生成核心的数据处理。
- **Microsoft / .NET 与 WPF 贡献者**：[.NET](https://github.com/dotnet/runtime) · [WPF](https://github.com/dotnet/wpf)，提供桌面与运行环境。
- **ChatGPT / Codex（OpenAI）**：[ChatGPT](https://chatgpt.com/) · [Codex](https://openai.com/codex/)。在需求梳理、代码实现、问题排查、中文说明与文档整理过程中提供辅助支持。

保留上游版权及 MIT 许可证，见 [vendor/UnattendGenerator/LICENSE.txt](vendor/UnattendGenerator/LICENSE.txt)。第三方声明与生成核心来源见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 和 [UPSTREAM.md](UPSTREAM.md)。本地工具不是原作者的官方桌面发行版。

## 💬 反馈

欢迎提交 Issues，说明工具版本、Windows 环境、复现步骤、预期与实际结果。安装问题请补充目标镜像版本、版本类型、架构与出现阶段。日志或配置只提供脱敏后的最小复现内容。

## 📖 项目许可证

本项目本地界面与适配代码采用 [MIT License](LICENSE)，Copyright (c) 2026 tigerJX95。第三方组件保留原版权及许可，见 [第三方声明](THIRD_PARTY_NOTICES.md)。完整许可也可在程序“帮助与关于 → 开源许可”中离线查看。
