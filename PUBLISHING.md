# 发布与更新

公开仓库：<https://github.com/huang-jiu520/leigod-pause-plus>。

当前公开的 v3.6.1 Release 附有安装程序与独立主程序；SHA-256 在 Release 说明中。更新检查默认读取这个公开仓库的 Releases（仅提醒并给出发布页链接，不会自动下载或安装）。

## 发布新版本

1. 同步修改版本号：`Cargo.toml` 的 `version`、`installer/src/Common.cs` 的 `PackageVersion`，以及 README、使用说明和 CHANGELOG。`installer/build.py` 里的 `EXPECTED_APP_SIZE` / `EXPECTED_APP_SHA256` / `SETUP_NAME` 在得到新 release 二进制后更新。
2. 运行 `cargo test`、`cargo build --release`；把 `target/release/leigod-pause.exe` 放到 `installer/build/leigod-pause.exe`，再用本次的字节数/哈希运行 `python installer/build.py --app-size ... --app-sha256 ...`。需要 Python 3 + Pillow 和 Windows 自带的 .NET Framework 4.x C# 编译器。
3. 提交并推送源码。`.github/workflows/release.yml` 的设计是：`main` 上 `Cargo.toml` 变化时测试、构建、生成安装程序，创建版本标签并发布 GitHub Release。若 `v<version>` 标签已存在则跳过。
4. 确认公开的 Releases 中版本标签、标题及两个可执行文件都已上传。首次发布的提交由 GitHub API 写入，提交作者是中性占位名；后续可在 Git 配置自己的署名。

## 本次发布的注意事项

- 本次用于写入仓库的 GitHub OAuth 授权只有 `repo` 范围，没有 `workflow` 范围；GitHub 拒绝上传 `.github/workflows/release.yml`。因此**公开仓库当前未包含该工作流**，v3.6.1 的 Release 是经 GitHub API 手动发布的。本地源码快照保留了该文件。
- 要恢复 Actions 自动发布，可在 GitHub 网页手动添加工作流文件，或使用有 `workflow` 范围的授权推送它。到 `Settings → Actions → General` 确认允许工作流写仓库内容，然后在 Actions 查看结果。
- 无 Actions 时也可以手动发布：在 GitHub Releases 页面以 `v<version>` 为标签创建草案，确认标题与说明，再上传 `leigod-pause.exe` 和安装程序（建议用 ASCII 附件名，如 `leigod-pause-plus-setup-v<version>.exe`；GitHub 会规范化非 ASCII 附件名）。安装器里的版本来源是 `PackageVersion` 与 `build.py` 的 `SETUP_NAME`，一定同步。
- 发布前检查暂存区：不要提交 `config.ini`、`leigod_rs.log`、`watcher.log`、`installer/build`、`installer/dist`、测试目录、`target`、`.cargo` 或本机绝对路径。`.gitignore` 已排除常见项，但仍需自己确认。

- GitHub Release 会把非 ASCII 附件名规范化（本次中文名被显示成 `_v3.6.1.exe`）；本次已通过 API 将安装包重命名为 `leigod-pause-plus-setup-v3.6.1.exe`。
