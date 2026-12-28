# Release 附件检查与自动构建 / Release assets and automatic builds

[简体中文](#简体中文) | [English](#english)

## 简体中文

从 V1.24 起，`.github/workflows/build.yml` 只监听 Release 的 `published` 事件及手动运行，不再监听分支提交或标签推送。普通提交、仅创建标签、保存 Release 草稿均不自动构建 EXE。

发布时先运行只读附件检查。只要已有一个上传完成且非空的 `.exe` 附件（名称大小写不限，自定义文件名也有效），即认为用户选择手动提供程序，跳过整个 Windows 编译、打包和自动上传。即使只上传了一种版本，也不擅自补齐另一种。文件名判断不能验证 EXE 的功能或版本，请自行核对手动附件。

没有 EXE 时，工作流按该 Release 的标签源码构建两种程序，核对版本、main 分支历史和依赖，运行项目质量检查，生成 Actions 产物，并附加到同一条已发布的 Release。源码 ZIP、说明文档等非 EXE 附件不阻止构建。标签须为与项目版本一致的 `v1.24` 形式。

上传前和改名前均重新查询附件。编译期间若出现手动上传的 EXE，自动上传会停止。工作流不覆盖或删除已有文件，不修改 Release 标题、说明或标签。发现空 EXE、未完成的 EXE、标签或 Release ID 不符、附件列表异常或 Release 不可追加时，流程会报错并停止。

每次上传使用唯一的临时名，格式为 `<正式文件名>.upload-<随机标识>`。工作流读取服务器上的附件状态、大小和 SHA-256，全部匹配后才按附件 ID 改为正式名，再次验证附件。上传或改名遇到 HTTP 408、500、502、503、504 或部分连接中断错误时，先回查服务器，已成功的操作不会重复执行。每个文件的上传和改名各最多尝试 3 次。权限不足、名称冲突或校验异常时停止。

临时文件可能短暂出现在公开附件中。若流程中断，可能留下同类临时附件，它们不会占用正式文件名。工作流不自动清理。若只成功发布了一款 EXE，请保留它，从同次运行的 Actions 产物中核对并手动补传缺少的一款。手工清理前请核对附件 ID、状态、大小和摘要。旧流程留下的正式名 `starter` 即使显示完整大小也不能视为上传成功。

`workflow_dispatch` 手动运行只构建并保留 Actions 产物，不附加到 Release。自动运行的检查任务仅需读取权限；需要生成附件的 Windows 构建任务使用 `contents: write`，上传步骤通过仓库令牌写入附件，无需另设个人令牌。仓库策略仍须允许该权限。

已发布的标签应继续指向对应版本的源码。手动提供附件时请上传该版本的程序。

GitHub 启用不可变 Release 后，已发布版本不能追加附件；这种仓库需改用先构建草稿附件、再发布的流程，本工作流会停止并提示。

## English

V1.24 listens only to `release: published` and `workflow_dispatch`. Ordinary commits, standalone tag pushes and saved Release drafts do not build EXEs.

A lightweight read-only job queries every asset page. Any completely uploaded, non-empty `.exe` attachment, including a custom filename or one variant alone, skips the entire Windows build and automatic upload. File names do not establish executable correctness or version; verify manual attachments yourself.

With no EXE attachments, build both variants from the release tag, validate the tag/version and main history, run the project quality checks, retain Actions outputs and attach the EXEs to the same Release. Non-EXE assets do not prevent a build. The tag must match the project version, for example `v1.24`.

Recheck before uploading and before renaming so manual EXEs are preserved. The workflow never overwrites or deletes assets or edits release titles, notes or tags. Invalid asset lists, incomplete EXEs, identity mismatches and immutable releases stop the workflow. Manual Actions builds do not modify releases.

Each upload gets a unique temporary name of the form `<final filename>.upload-<random ID>`. The workflow verifies the uploaded state, length and SHA-256 before renaming that asset by ID, then verifies it again. On HTTP 408, 500, 502, 503, 504 or selected connection errors, it reads back the server state before retrying. Uploads and renames each have a limit of three attempts per file. Authorization failures, name conflicts and verification errors stop the operation.

Temporary assets may be visible publicly and may remain after an interruption. They do not reserve the final name. There is no automatic cleanup. If only one EXE was published, keep it and manually attach the missing variant from the verified artifacts of the same run. Check ID, state, size and digest before manual cleanup. A legacy `starter` asset may display the full file size even when incomplete.

Keep published tags at the source revision for that version. When supplying executable attachments manually, upload the corresponding binaries.

An immutable published Release cannot accept further attachments and requires a separate draft-first process.

## 官方依据 / Official references

- [Release workflow events](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#release)
- [Release assets API](https://docs.github.com/en/rest/releases/assets)
- [Managing Releases](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)
