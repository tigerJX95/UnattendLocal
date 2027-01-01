# 生成核心来源

- 来源：https://github.com/cschneegans/unattend-generator
- 原作者网站：https://schneegans.de/windows/unattend-generator/
- 基础固定提交：97c1141d51a9cdae6831107cb3311c2f9eb8121b。
- 生成核心另包含提交 b20a1e52bc8cd988224737a008600cc734e267c6（Remove support for JScript，仅 Main.cs 与 modifier/Script.cs）。
- ComputerNamePrompt.ps1 来自官网发布提交 27237f82e9a8498d9c5bab7d398dc34b7682a1e8，保留在 Core/Resources 中。
- 许可证：MIT，原文见 vendor/UnattendGenerator/LICENSE.txt。

第三方组件及许可证见 [第三方声明](THIRD_PARTY_NOTICES.md)。

V1.61 的动态计算机名校验及构建来源追溯分别参考上游 PR #417 和 #458。GitHub.com Actions 构建使用 `GITHUB_REPOSITORY` 和 `GITHUB_SHA`，包括派生仓库。本地构建可用 MSBuild 属性 `GeneratorSourceRevision` 指定完整的 40 位提交号，并用 `GeneratorSourceRepository` 指定 GitHub 仓库，格式为 `所有者/仓库名`。仅指定提交号时沿用 `tigerJX95/UnattendLocal`。源码包没有对应的已提交修订时应留空。生成 XML 可离线完成，重新导出时保留导入文件已有的来源。

V1.62 同步上游 [cd033fc](https://github.com/cschneegans/unattend-generator/commit/cd033fc466bf3ba68c0799eda70796cbb4b7114d) 的 MIT 版权年份（2024–2026），生成核心的固定提交保持不变。

V1.63 在本地生成核心中增加 `Configuration.SeparateStartupSound`。默认值为 `false`，保留上游 `TurnOffSystemSounds` 的组合行为，便于还原旧版 XML 的导入基线。新配置在生成时启用该选项，仅跳过 `modifier/Optimizations.cs` 中的两条开机音注册表命令，提示音方案及其他脚本保持不变。开机音由本地设置单独写入 `Microsoft-Windows-Authentication-AuthUI/DisableStartupSound`。

V1.70 在固定生成核心的 Configuration 中增加可空的 DisableCoInstallers。未指定时沿用上游 PreventDeviceApps 的组合语义。本地方案将元数据选项传入 PreventDeviceApps，另行传入协同安装程序选项。两项同时启用时保持原来的命令顺序与脚本块。参见上游 [#448](https://github.com/cschneegans/unattend-generator/issues/448) 和 [#455](https://github.com/cschneegans/unattend-generator/issues/455)。

Edge 安装策略是 UnattendLocal 的独立扩展，沿用生成器的 specialize 脚本管线。未替换上游的桌面清理命令。实现边界及来源见 [V1.70 说明](docs/V170.md)。

V1.71 参考[上游 #487](https://github.com/cschneegans/unattend-generator/issues/487) 的版本回填问题，分别核对应答文件中的安装密钥、激活密钥与镜像选择。修订限于本地导入、方案兼容和保存流程，生成核心固定提交保持不变。详见 [V1.71 说明](docs/V171.md)。
