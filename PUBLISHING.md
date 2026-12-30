# 发布指南：首次推送到 GitHub

本地仓库的分支是 `main`，只有一个源码快照提交，**没有配置 remote，也没有推送或创建 GitHub Release**。仓库名建议用 `leigod-pause-plus`。

## 发布前检查

- 只把本仓库（源码、安装器源码、文档、截图）推送到 GitHub。**不要**把真实的 `config.ini`、`leigod_rs.log`、`watcher.log`、测试目录或任何 token 加进来；这些已经在 `.gitignore`。
- 建议创建 **Public** 仓库：更新检查用匿名 GitHub API 读取 Releases，私有仓库读不到。
- 仓库没有写死任何 GitHub 用户名。`update_repo` 默认留空，只有你填了以后才会联网检查更新。

## 第一次发布

1. 在 GitHub 新建空仓库 `leigod-pause-plus`（不要另外初始化 README、.gitignore 或 License，本地已有）。
2. 配置 remote，然后推 `main`：

   ```powershell
   git remote add origin https://github.com/<你的GitHub用户名>/leigod-pause-plus.git
   git push -u origin main
   ```

   **先不要**手动推送 `v3.6.0` 标签。`.github/workflows/release.yml` 会在这次 push 触发：测试 → 构建主程序 → 构建安装包 → 创建并推送 `v3.6.0` 标签 → 创建 Release，附上 `leigod-pause.exe` 与 `雷神自动暂停安装程序_v3.6.0.exe`。workflow 看到标签已存在时会跳过，所以让它来打标签。
3. 在仓库 `Settings → Actions → General` 确认 Workflow permissions 允许 **Read and write permissions**（workflow 需要 `contents: write` 才能建 Release）。
4. 到 **Actions → Release** 查看运行结果。完成后在 **Releases** 确认有两个附件；下载后可用 `Get-FileHash -Algorithm SHA256` 核对。
5. 在自己的雷神自动暂停「设置 → 更新提醒」填 `<你的GitHub用户名>/leigod-pause-plus`，保存，点「立即检查更新」。此后会在启动时及每 24 小时检查一次；它只提醒和提供「打开发布页」，不会自动下载或安装。

## 发布后改版本

改 `Cargo.toml` 的版本（例如 `3.6.1`）并提交、推送到 `main`，workflow 会按同样流程传播到安装器、标签和 Release。`installer/build.py` 里固定的旧 size/hash 是本地验证基准；workflow 会用当次编译出的真实 size/hash 通过 `--app-size`、`--app-sha256` 传给它。本地手动构建也可以这样做，见 README。

## 如果 Actions 失败

看 Actions 日志里的第一个报错。可以手动下载 Release 之前先用 README 的本地构建步骤：`cargo test --release`、`cargo build --release`、`python installer/build.py --app-size ... --app-sha256 ...`。

## 初始提交的作者签名

本地初始提交使用中性占位作者 `leigod-pause-plus <leigod-pause-plus@users.noreply.github.com>`，不是你的 GitHub 账号。想改成自己的署名再推的话：

```powershell
git config user.name "你的 GitHub 用户名"
git config user.email "你的 GitHub noreply 邮箱"
git commit --amend --reset-author --no-edit
```

不改也不影响代码与发布；只是 GitHub 提交记录不会关联到你的账号。
