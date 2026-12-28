# 国际化与语言包 / Internationalization

[下载最新版本 / Download](https://github.com/tigerJX95/UnattendLocal/releases/latest) · [中文首页](../README.md) · [English README](../README_EN.md)

## 语言和主题

从 V1.68 起，右上角的语言、主题菜单都默认勾选「跟随系统」。可以单独固定其中一项，也可以随时恢复自动。切换显示偏好会保留当前方案以及尚未保存的配置。

| 菜单 | 跟随系统时 | 手动选择 |
| --- | --- | --- |
| 语言（地球图标） | 使用当前用户的 Windows 显示语言，独立于键盘和区域格式 | 简体中文、繁体中文、英语、日语、韩国语、印度尼西亚语 |
| 界面主题（显示器、太阳或月亮图标） | 使用 Windows 的应用颜色模式，系统通知或窗口重新激活时刷新 | 浅色、深色 |

语言先按完整代码匹配。简体中文包括中国大陆和新加坡，繁体中文包括台湾、香港和澳门。明确指定文字时，优先采用 Hans 或 Hant。英语地区共用英语资源。没有匹配的内置语言时使用英语，菜单仍勾选「跟随系统」。第三方语言包可以手动选择。更改 Windows 显示语言后，如果 Windows 要求注销，请先完成注销并重新登录。

偏好保存在 `%LOCALAPPDATA%\UnattendLocal\ui-preferences.json`。升级保留有效的手动选择，缺少或无效的单项恢复自动。即使当前实际语言或颜色与手动选项一致，也可以从自动切到固定。菜单上的勾选表示保存的模式。

界面语言只影响工具的显示，不改变目标 Windows 的显示语言、区域或键盘配置。旧 JSON 方案中的中文选项值继续使用原有格式；不会因英文界面被改成英文。用户名、密码、SSID、路径、标识符、脚本、策略及原始 XML 不作为译文处理。

完整语言包在程序目录中的文件结构如下。

```text
Languages/
  languages.json
  zh-CN.json
  zh-Hant.json
  en-US.json
  ja-JP.json
  ko-KR.json
  id-ID.json
```

`zh-CN.json`、`zh-Hant.json`、`en-US.json`、`ja-JP.json`、`ko-KR.json` 和 `id-ID.json` 是 UTF-8 的“资源键: 译文”对象。可独立替换或修订语言文件，重新启动程序，或切换到该语言重新加载；无须修改程序代码。只修改文字值，保留资源键、`{0}` 等占位符、链接和文件筛选模式。带 `StructuredLines` 标记的摘要模板还需保留行数、各行占位符和标签分隔符；它们用于分组显示。

语言包支持部分覆盖。缺少条目时使用内置的对应语言；新增语言缺少条目时回退英语。缺少整个文件时仍可使用内置简体中文、繁体中文、英语、日语、韩语和印度尼西亚语。重复键、未知键、空值、损坏的占位符和被改变的受保护内容会使整个文件被拒绝，不会部分加载；界面显示提示并保留有效资源。语言文件只作为文本数据读取，不执行脚本或 XAML。读取上限为每包 4 MiB、语言列表 64 KiB。

安装时输入计算机名的提示跟随目标 Windows 的界面语言，独立于配置工具的语言选择。

已有的第三方许可和脚本原文保持原样。语言包不翻译安装时脚本控制台输出，也不改变系统文件对话框由 Windows 自身提供的按钮语言。

## 维护翻译

译者从 [参与翻译指南](../Localization/README.md) 开始，按步骤完成新增语言、分批导入和 PR 提交。

源码中的语言文件位于 `Localization/Resources/`，构建时复制到程序的 `Languages` 目录，并嵌入一份基础资源作为回退。维护译文后重新构建即可更新发布包。

| 文件 | 作用 |
| --- | --- |
| `zh-CN.json` | 可维护的中文显示文案，也是翻译任务的源文 |
| `en-US.json` | 英语显示文案 |
| `zh-Hant.json` | 繁体中文显示文案 |
| `ja-JP.json` | 日语显示文案 |
| `ko-KR.json` | 韩语显示文案 |
| `id-ID.json` | 印度尼西亚语显示文案 |
| `languages.json` | 语言代码和原生名称列表 |
| `catalog.json` | 稳定键、兼容源值、使用位置、参数及受保护内容 |
| `translation-state.json` | 各语言已审阅源文的 SHA-256，检测源文变化后待更新的译文 |

日常修改只编辑对应语言 JSON。中文显示文案与 `catalog.json` 的兼容源值分别保存：修订措辞时修改 `zh-CN.json`，保留兼容源值，避免改变已保存方案的取值。源文变化后，检查会要求重新审阅对应译文。

Python 3.10 及以上可运行以下维护工具；桌面程序、普通构建和验证不依赖 Python：

```powershell
python Tools/localization.py check
python Tools/localization.py status --language en-US
python Tools/localization.py export --language en-US --file translations-en-US.json
# 翻译或审阅 entries 中的 target 字段，保留其余字段。
python Tools/localization.py import --language en-US --file translations-en-US.json
python Tools/localization.py check
```

`status` 统计已复核、待复核和缺译数量。默认只导出缺译或待复核的条目，全面校对时为 `export` 加 `--all`。可翻译条目的源文变化后，旧译文放在 `previous_target`，待复核的 `target` 留空。任务文件包含键、源文、源文哈希、使用位置、占位符、保护内容及目标译文。导入前校验整批内容；任何条目过期或不合法都不写入。保存采用临时文件替换；若两份文件之间发生中断，状态检查会要求再次审阅。

自动翻译可以由 CI 或外部服务读取相同任务文件，填写 `target`，经人工核对后导入；流程不绑定翻译厂商。默认不联网发送文案，也不读取方案或用户凭据。重要风险说明应人工核对后再发布。

新增界面文案时先注册稳定、语义明确的键：

```powershell
python Tools/localization.py add --key export.exampleHelp --source "核对应答文件后导出。" --context "Desktop/MainWindow.xaml:Text"
```

XAML 静态显示使用 `{loc:Text export.exampleHelp}`；绑定的说明使用 `{loc:Display Value={Binding Summary}}`。需要保持原选项值的 `Content` 使用 `{loc:Source key}`，通过显示模板翻译。C# 使用 `UiText.Source(key)` 返回兼容值，在显示处 `UiText.Translate(...)`；参数说明通过 `UiText.Format(key, UiText.Arg(value))` 构造，并在 catalog 的 `RawArgs` 中将用户输入参数标记为 `true`，避免翻译数据。不要把显示译文写回配置或给可编辑文本框加翻译转换器。

为新增资源运行任务导出、补译与检查，再运行 `verify.ps1`。新增命令、链接或技术示例时同步维护 `ProtectedTokens`、`FilterPatterns` 或 `Opaque` 标记。不要修改现有资源键或兼容源值来修订翻译。原始兼容选项常量保留在代码中供旧方案比较使用；显示译文只在资源中维护。

## 增加其他语言

使用 `init` 并传入所选语言的代码和显示名称，可注册语言并创建空语言包和审阅记录。导出任务后，只填写完成的 `target`，使用 `import --translated-only` 分批导入。命令完整示例见贡献指南。UTF-8 BOM 文件可由维护工具直接读取。

在 `languages.json` 添加语言代码及原生名称，例如 `{"Code":"fr-FR","Name":"Français"}`，并放入同名 `fr-FR.json`。运行时可直接读取新增语言，无须增加语言枚举或分支代码。源码维护时通过相同的导出 / 导入工具建立翻译状态；新增语言可以先部分翻译，缺失内容使用英语。

## English

See the [translation contribution guide](../Localization/README.md#english) for language initialization, partial imports, UI preview and pull requests.

From V1.68, the language and app theme menus default to **Use system setting** independently. The language follows the current Windows display language. Simplified and Traditional Chinese are matched by script or region. Unsupported display languages use English while the automatic option stays checked. Numeric formats and keyboards are independent. The app theme follows the Windows app color mode and refreshes on settings changes or when the main window regains focus.

To pin either preference, choose a language or select Light or Dark. Existing explicit choices survive upgrades. Missing or invalid preferences individually return to automatic mode. Neither menu changes the installation plan, target Windows settings, scripts, user input, IDs or generated XML.

UTF-8 language packs are independent JSON dictionaries in the `Languages` directory beside the executable. Replace or edit a pack, then restart or select that language again. All six built-in languages remain available if the external files are absent. Partial packs overlay the bundled language; additional languages fall back to English for missing keys. Invalid packs are rejected as a whole. Third-party licenses and script contents remain in their original language; Windows supplies the native file-dialog button language.

Source packs live in `Localization/Resources`. Stable keys and canonical compatibility values are recorded in `catalog.json`; editable Chinese wording lives in `zh-CN.json`. Revise displayed wording without changing canonical values used by old plans. `translation-state.json` records the source hash reviewed for each target entry.

Use the Python commands above to validate resources, check translation progress and export/import incremental jobs. Add `--all` to export a complete review batch. Jobs include source hashes, contexts, placeholders and protected tokens. A stale or invalid entry rejects the entire import before any writes. An interrupted two-file update is detected as stale state by validation. The optional tool requires Python 3.10+; the application and normal build do not.

External translation services can fill the same job format without changing the desktop architecture. No translation service is contacted automatically, and user plans or credentials are not translation inputs. Review safety-critical messages before release.

Add another language by registering its culture code and native name in `languages.json` and supplying `<code>.json`. No program enum or language-specific branch is required. Mark user-supplied dynamic arguments as raw in the catalog; localize only presentation bindings, never editable data or persisted option values. Run `verify.ps1` before publishing.
