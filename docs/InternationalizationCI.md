# 国际化 PR 检查 / i18n pull-request checks

V1.20 为国际化资源引入独立工作流 `.github/workflows/i18n-check.yml`。现在对每个 PR 都触发，并且始终报告一个稳定的 `i18n required gate` 检查结果；只有当语言资源、桌面 UI、本地化检查、翻译工具及其检查脚本、工作流本身或本说明文档变化时，才运行完整的翻译资源校验和 Windows 构建与本地化检查。与国际化无关的 PR 会跳过重型检查，并让门禁正常通过。亦可手动触发。

- **Validate translations (Linux, Python 标准库)**：验证 JSON / UTF-8、重复键、语言标识、六种内置语言完整键集、未知键、空值、格式占位符、受保护的标记、文件筛选器模式、结构化行、源文本哈希及各语言已提交译文的审核状态哈希；输出各语言已提交资源键的覆盖率。
- **Build and localization regression (Windows, .NET 10)**：使用 `--localization-only` 检查资源语义校验、运行时语言切换、用户设置持久化、语言包校验以及切换语言前后的 XML / JSON 输出一致性。

提交第三方语言时，从 [参与翻译指南](../Localization/README.md) 开始，用 `init` 注册语言并创建空语言包，再通过 `export` / `import` 填写译文并生成 `translation-state.json` 审阅记录。第三方语言包允许未覆盖的键，但已提交的项必须合法；缺失内容按应用已有回退机制处理。`zh-CN`、`zh-Hant`、`en-US`、`ja-JP`、`ko-KR` 与 `id-ID` 是内置语言，均覆盖完整资源键。

本地在仓库根目录运行：

```powershell
python Tools/check_i18n.py
python Tools/localization.py check
python -m unittest discover -s Tools/tests
```

Windows 且有 .NET 10 SDK 时，可再运行 `dotnet build Tests/Tests.csproj -c Release -warnaserror` 与 `dotnet Tests/bin/Release/net10.0/Tests.dll --localization-only`。

翻译语义、文案自然度及 WPF 控件溢出仍须人工审核。PR 检查不自动发布 EXE，且只赋予 `contents: read` 权限。已有通用 `quality.yml` 会继续独立运行。

## 分支保护 / Required check

首次在 PR 中确认 `i18n required gate` 正常出现后，在分支规则中仅将 **`i18n required gate`** 设置为必需检查，不要将 `Validate translations` 或 `Build and localization regression` 设置为必需检查；它们对无关 PR 会跳过。检测变更失败时，门禁会失败而不是放行。`pull_request` 不使用路径过滤，以免出现始终 Pending 的必需检查。

对 `main` / `master` 的直接 push 和手动运行仍会执行完整检查，但这不会替代 PR 分支保护。


## 内置语言回归与显示偏好

`languages.json` 定义语言顺序和原生名称。将语言升级为内置语言时，在资源目录的 `catalog.json` 和全部内置译文中补齐 `language.menu.<代码>`，同时更新翻译审核记录。运行时与门禁据此确定内置语言集合。已有六种语言受最低覆盖清单保护。只有注册信息的贡献草稿仍可分批翻译，跟随系统不会自动选用未完成的语言包。

- `Tools/pack_contracts.py` 校验语言和主题菜单可区分、同类选项无重名、时区偏移完整、命令和包标识未遭破坏。已知错误样例由单元测试反向验证。
- `dotnet Tests/bin/Release/net10.0/Tests.dll --v168-only` 比对所有内置资源与实际显示内容，验证首次启动、旧偏好迁移、手动固定、恢复自动和未支持语言回退。对每个界面语言与区域格式组合验证方案 JSON 及 XML 输出不变。
- 任务栏日历与通知中心分别检查同一菜单内的选项重名。`dotnet Tests/bin/Release/net10.0/Tests.dll --taskbar-calendar-only` 覆盖各项组合、搜索、六语冲突提示、旧方案默认行为、原生 XML 与可逆方案回导。Windows WPF 回归另外验证实际选项绑定及导出警告的出现和清除。
- Windows WPF 回归检查语言和主题两个菜单的本地化标签、当前图标和唯一勾选。测试不修改 Windows 的显示语言、区域格式或颜色设置。
- Windows 实机检查应覆盖浅色和深色切换、系统和应用颜色模式相反、重新激活窗口、重新启动，以及固定某一项后另一项仍跟随系统。升级检查应保留已有用户偏好。

## 印度尼西亚语回归检查

`id-ID` 为内置语言。程序界面、区域格式和目标系统的安装语言分别测试。运行检查无需更改用户的 Windows 区域设置。

- 资源检查要求译文、源文和审核记录的键集一致。检查英文回退、意外混入的中日韩文字、人工换行、产品密钥用词和六语菜单。产品名、架构名、符号以及不可翻译的样例按原样保留。
- 以源选项标识逐项校验安装语言、区域格式、地理位置、键盘与输入法、时区。检查同类重名、IME 完整 GUID 和 UTC 偏移，并验证印度尼西亚区域、雅加达时区及键盘回导。
- 独立进程分别使用 `id-ID`、`en-US`、`zh-CN` 区域格式并切换至印尼语。检查分组和小数分隔符、搜索定位、动态帮助与错误、脱敏、SKU、配置回导以及切换界面语言时 XML 是否保持一致。
- Windows 上另以 `id-ID` 验证 WPF 实际绑定、容量输入、语言菜单、SKU、时区、深浅色搜索框及窄窗口布局。工作流要求 Windows 运行成功。仅跨平台构建不能替代这一步。
- `verify.ps1` 包含印尼语专项检查。单独运行 Windows 专项检查可使用以下命令。

```powershell
dotnet build Tests/Tests.csproj -c Release -warnaserror
dotnet build Tests/WpfBindings/WpfBindings.csproj -c Release -warnaserror
./Tests/IndonesianLanguage.Tests.ps1 -RequireWindows
```

术语参考见 [Microsoft 印尼语键盘辅助功能](https://support.microsoft.com/id-id/accessibility/windows/windows-keyboard-shortcuts-for-accessibility)、[输入法默认配置](https://learn.microsoft.com/id-id/windows-hardware/manufacture/desktop/default-input-locales-for-windows-language-packs?view=windows-11)和[时区默认配置](https://learn.microsoft.com/id-id/windows-hardware/manufacture/desktop/default-time-zones?view=windows-11)。语言和地域名称部分基于 Unicode CLDR 48.0，许可见 `docs/licenses/Unicode.txt`。

## 术语和界面语境

- 部署语境中的 Windows 镜像用 image，开始菜单磁贴用 tile，应答文件用 answer file，卸载应用用 uninstall。术语检查按源文和资源用途限定范围。六语镜像选择及帮助分别检查“镜像”“映像”“image”“イメージ”“이미지”“citra”。
- 命令示例的说明可以翻译，命令行应完整保留。目录的 ProtectedTokens 同时用于静态检查、翻译导入与运行时校验。回归样例覆盖 DISM 镜像查询、/Compact、/CheckIntegrity /Verify、setup.exe /Unattend: 以及示例路径的空格与引号。
- [远程桌面](https://support.microsoft.com/id-id/windows/experience/connectivity-networking/how-to-use-remote-desktop)使用 Desktop Jauh。安装时的通用产品密钥用于选择 SKU，和激活授权分开表述。
- [智能应用控制](https://support.microsoft.com/id-id/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)在部分更新后的设备上可直接重新启用。涉及重置或重装的限制仍按条件提示。
- [Windows 默认输入法表](https://learn.microsoft.com/id-id/windows-hardware/manufacture/desktop/windows-language-pack-default-values?view=windows-11)中，尼泊尔语配置下的输入法是 Hindi Phonetic。核对输入法应匹配语言标识和完整 GUID。
- [Unicode CLDR 48 印尼语条目](https://www.unicode.org/cldr/charts/48/summary/id.html)区分现代标准阿拉伯语、瑞士高地德语、达里语及其所属区域。
- 生成摘要按标签和值分开显示。带有 `StructuredLines` 的条目须保留标签分隔符。无线配置和 Edge 卸载入口另有独立标签，运行时测试同时检查标题、值和自定义路径。
