# 设置搜索 / Settings search

点击顶部放大镜或按 Ctrl+F。可先从左侧选择分类，浏览该分类的设置，也可在右侧按当前界面语言输入设置名称或关键词。所有界面语言还支持简体中文、繁体中文和英文检索。多个关键词使用空格分隔，支持全角字符规范化。切换分类会保留关键词，并在窗口内更新结果。

Click the toolbar magnifier or press Ctrl+F. Choose a category on the left to browse its settings, or enter names or keywords in the current interface language. Simplified Chinese, Traditional Chinese and English also work in every interface language. Separate multiple keywords with spaces. Changing the category keeps the query and updates the results in the same window.

结果显示设置名称、页面、说明和当前值。密码、密钥及自定义内容仅显示是否已设置。点击结果或按 Enter 确认后，搜索窗口关闭，主窗口定位到该设置并高亮约四秒。输入框中的方向键可选择结果，Ctrl+L 返回输入框并全选。分类下拉框中的 Enter 用于确认分类。按 Esc 或点击标题栏的 × 可关闭窗口。再次打开时从全部分类和空白关键词开始。

Results show the setting, page, description and current value. Passwords, keys and custom content show only whether a value is present. Click a result or press Enter to close search, navigate to the setting and highlight it for about four seconds. Use the arrow keys from the query field to select a result and Ctrl+L to select the query for editing. Enter in the category list confirms the category. Press Esc or use the title bar’s close button to dismiss the dialog. The next search starts with an empty query and all categories.

勾选「仅已启用或已设置」可查看当前方案中生效的配置。勾选「仅与默认值不同」可与新建方案比较，包括已关闭的默认选项和暂不生效的修改。两个筛选条件可叠加。例如将默认播放音量设为 0%，同时勾选两个筛选条件后仍能找到这项设置。

**Enabled or configured only** shows active settings. **Changed from defaults only** compares against a new plan, including disabled defaults and edits to inactive fields. Select both to show active changes. An explicitly selected volume of 0% qualifies for both filters.

搜索框旁的橡皮擦会清空关键词，保留当前分类和筛选条件。分类内无匹配项时，可切换到全部分类扩大范围。输入时结果会短暂延迟刷新，按 Enter 定位时会先使用最新关键词。输入法选词期间，Enter 用于确认候选词。

The eraser next to the search field clears the query and keeps the category and filters. If nothing matches, select All categories to widen the search. Results refresh after a short delay while typing. Pressing Enter to go to a result uses the latest query. During input method composition, Enter confirms the candidate text.

搜索不自动启用设置。被当前模式隐藏的编辑器会定位到可见的所属区域，并在状态栏说明。应用移除条目会更新该页筛选，不改变勾选。

Search does not enable settings. Editors hidden by the current mode lead to a visible containing section with a status message. App-removal results update the page filter without changing selections.

搜索只使用内置标签与说明，不检索账户密码、Wi-Fi 密码、策略原文或脚本内容；关键词和分类不写入 JSON 方案或 XML。

Search uses built-in labels and descriptions, not account passwords, Wi-Fi secrets, policy text or script contents. The query and category are not written to JSON plans or XML.

### PE 恢复分区定位

| 当前状态 | 搜索目标 | 定位位置 |
| --- | --- | --- |
| PE 未启用 | 创建恢复分区 | PE 脚本安装开关 |
| PE 已启用，未选自动清盘分区 | 创建恢复分区 | 分区方式下拉框 |
| PE 已启用，已选自动清盘分区 | 创建恢复分区 | 恢复分区复选框 |
| PE 自动分区，恢复分区已关闭 | 恢复分区容量 | 恢复分区复选框 |
| 自动分区且恢复容量可见 | 恢复分区容量 | 容量输入框 |

这些目标不使用相邻控件回退；明确目标不可用时报告定位失败。定位不改变配置、不勾选复选框、不授予或撤销清盘确认。
