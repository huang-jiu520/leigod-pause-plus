# 雷神自动暂停 · leigod-pause-plus

一个常驻 Windows 托盘的小工具：检测到游戏退出后，自动暂停雷神加速器的计时，避免挂机离开后继续扣时长。

本项目是基于 [FXSCZXCJ/leigod-pause](https://github.com/FXSCZXCJ/leigod-pause) **v3.5.0 源码的个人修改版**（MIT），加入了自己使用中需要的几项修正和安装器。它不是上游官方发布，也不代表上游认可这些修改。

> **非官方项目**：与雷神加速器（Leigod）及其关联公司没有关系。程序使用雷神官方网页前端所用的接口，接口可能变更或失效；请先阅读本文末尾的「安全、隐私与免责声明」。

## 这个修改版多了什么

| 改动 | 说明 |
|---|---|
| 宽限期内换游戏立即暂停 | 退出游戏进入 180 秒宽限期后，如果打开的是**另一款**游戏，不再继续加速；状态页显示「换游戏已暂停」。同一款游戏重启仍会取消本次暂停 |
| 雷神彻底退出后的收尾 | 本次运行见过雷神客户端后，若 `leigod.exe` 和 `leigod_launcher.exe` 都消失超过 5 秒，先补一次暂停，再自动退出主程序。轻量后台监听器保留，下次启动雷神会重新拉起；如果只是手工启动工具、从未见过雷神，不会误退 |
| 随雷神启动 | 安装器设置一个后台监听器，监听雷神主程序/启动器；启动任意入口的雷神都会按需拉起本工具。无需再套一层雷神快捷方式 |
| 安装程序 | 单文件安装包，首次启动有简短使用引导，附图文说明；开始菜单/桌面快捷方式、卸载入口、可选保留配置 |
| 更新提醒（只检查） | 在「设置 → 更新提醒」填写仓库后，启动时及每 24 小时读取 GitHub Releases，发现正式新版时通知、写日志并显示「打开发布页」按钮。**不会自动下载、替换或安装** |

当前版本：**v3.6.1**。

## 安装

发布后，从本仓库的 **Releases** 下载 `leigod-pause-plus-setup-v3.6.1.exe`（Windows 安装程序；本地文件名仍显示为 `雷神自动暂停安装程序_v3.6.1.exe`）。安装默认装到 `%LOCALAPPDATA%\Programs\leigod-pause`，按当前用户安装，不需要管理员权限。

- 安装器目前**没有数字签名**。Windows SmartScreen 可能提示「已保护你的电脑」：先确认来源与 SHA256，再点「更多信息 → 仍要运行」。
- 安装时可选择桌面快捷方式、随 Windows 启动的后台监听、安装后打开第一次引导。
- 安装包内**没有任何账号、手机号或 token**；首次运行需要在你自己的电脑上登录雷神官网获取 token。
- 已安装旧版时再次运行新版安装器即可覆盖升级，默认**保留已有 `config.ini`**，不会删除登录状态。

### 第一次使用

1. 打开「雷神自动暂停」→「登录」页，点「打开雷神官网」并登录。按页面提示点「复制命令」，在浏览器 F12 Console 粘贴执行；token 会进入剪贴板。回到登录页粘贴并点「保存token」。输入框提示登录成功即可。
   - 控制台显示 `undefined` 正常，因为 `copy()` 没有返回值。
   - 中文版 Chrome/Edge 控制台若提示禁止粘贴，按提示输入「允许粘贴」或 `allow pasting`。
   - 短信登录渠道可能报错；失败就按上文用 token。token 会过期，过期后重复这些步骤即可。
2. 先打开雷神并点「恢复加速」，再打开游戏。「游戏启动时自动恢复加速」默认关闭；想全程自动，可在「设置」勾选并「保存并应用」。
3. 退出所有游戏后等宽限期（默认 180 秒）自动暂停；宽限期内换成另一款游戏则立即暂停。Steam 库内游戏自动识别；其他游戏在「设置 → 游戏规则」添加进程名（如 `GTA5`）并点「保存并应用」。
4. 彻底退出雷神（主程序与启动器都关闭）约 5 秒后，工具补一次暂停并关闭主程序。**后台监听器不会退出**，它是留给下次启动雷神时用的；不想让它自启，可在 Windows「设置 → 应用 → 启动应用」里禁用，或卸载工具。

详细图文说明在安装目录的 `使用说明.html`（开始菜单 →「雷神自动暂停工具 → 使用说明」）。

## 自动更新检查

更新提醒位于「设置 → 更新提醒（只检查，不自动下载）」。相关字段（`config.ini` 的 `[config]` 节）：

```ini
update_check=1
update_repo=huang-jiu520/leigod-pause-plus
```

- `update_repo` 默认是项目的公开发布仓库 `huang-jiu520/leigod-pause-plus`。安装后启动时检查一次，此后约每 24 小时检查 GitHub Releases；也可随时点「立即检查更新」。要检查其他仓库，可改成自己的 `owner/repo` 或粘贴 GitHub 仓库链接；把它**清空**并点「保存并应用」则停止联网检查。
- 检查只向 `https://api.github.com/repos/<owner>/<repo>/releases/latest` 发 GET 请求，读取正式 Release 的版本号与发布页 HTML 链接；草稿和 Pre-release 会被忽略。请求不携带 token，不上传账号信息。
- 发现版本号更高的正式版时：写日志、弹 Windows 通知、状态页和**所有页签顶部**显示「发现新版本 vX.Y.Z」及「打开发布页」按钮。新版本可下载后再由你自己运行安装器，**工具不会自动下载或自动安装任何文件**。
- 清空仓库或关闭「启动时及之后每 24 小时检查 GitHub Releases」后不会检查。仓库不可访问时只显示错误，不下载任何内容；私有仓库无法匿名读取，应使用公开仓库。
- 界面的「轮询间隔」字段是 `update`（游戏进程扫描节拍），不是更新检查；更新检查用的是 `update_check` 与 `update_repo`。

## 功能概览

- 游戏退出后进入宽限期（默认 180 秒，可调 10–600 秒）再暂停；同款游戏重启取消暂停；换另一款游戏立即暂停且不自动恢复；同一款游戏在暂停状态重启时需手动恢复。
- Steam 自动识别（注册表与 `libraryfolders.vdf`）；非 Steam 游戏可按进程名或目录规则识别，并有排除名单。
- 假暂停巡检：服务端标记已暂停但时长仍在减少时重新暂停/强制刷新。
- 四页签主界面：状态、时长明细、设置、登录、日志；托盘菜单可暂停/恢复/打开雷神/退出并暂停。
- 关机前强制暂停；token 失效时挂起的暂停请求，在更新 token 后补执行。
- 局部 HTTP 接口与命名管道（短信 token 续期自动化）：`GET /status`、`GET /health`、`POST /token/sms`、`POST /token/code`；CLI 有 `info|pause|resume|sms|code <验证码>|status|steam|autostart`。
- 可选剪贴板自动识别 token（默认关闭）；日志在安装目录 `leigod_rs.log`。

## 配置与隐私

`config.ini` 与可执行文件同目录，**其中的 `uname`、`account_token` 等是明文**。它等同账号钥匙：

- **绝对不要把 `config.ini`、日志或截图里的 token 提交到 Git、上传网盘、发到群里或发给别人。** 本仓库的 `.gitignore` 已排除 `config.ini`、`config-dev.ini` 和 `*.log`，提交前仍请自己检查暂存区。
- 安装器只复制**空白配置模板**（占位手机号为空、token 为空），不包含任何真实账号。卸载时默认连配置一起删除；需要保留配置重装时会明确勾选。
- 怀疑 token 泄露时，在雷神官网重新登录一次通常会使旧 token 失效。剪贴板自动识别会把 token 短暂放入系统剪贴板，Windows 剪贴板历史也可能记录，敏感环境下请关闭该开关。
- 更新检查只访问 GitHub API，不向雷神或第三方上传 token。

## 从源码构建

需要 Windows 10/11、Rust stable（本项目在 `stable-x86_64-pc-windows-gnu` 下完成 v3.6.1 的 release 构建；一般 MSVC 工具链也可按上游说明构建）。

```powershell
cargo test
cargo build --release
```

主程序在 `target\release\leigod-pause.exe`。测试覆盖换游戏/退出监视状态机、版本比较、Releases 解析、更新源归一化、配置往返和原有功能，v3.6.1 共 **34** 项。构建脚本用 `winresource` 嵌图标，需要系统资源编译器。

安装器构建在 `installer/`，需要 Windows 自带的 .NET Framework 4.x C# 编译器（`csc.exe`）与 Python 3 + Pillow：

```powershell
python -m pip install pillow
$app = "target\release\leigod-pause.exe"
$size = (Get-Item -LiteralPath $app).Length
$hash = (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash.ToLower()
Copy-Item -LiteralPath $app -Destination "installer\build\leigod-pause.exe"
python installer\build.py --app-size $size --app-sha256 $hash
```

`build.py` 默认校验一个已知发布版的字节数和 SHA256，避免把错误主程序打进安装包；源码自行构建出的 exe 并不保证与发布版逐字节相同，所以显式传入本次生成的 size 与 hash。最终产物在 `installer/dist/`，日志会打印安装包的 SHA256。

### 自动发布工作流

`.github/workflows/release.yml` 在 `main` 上 `Cargo.toml` 的版本变化时（或手动 `workflow_dispatch`）触发：

1. 若 `v3.6.1` 这样的标签还不存在，运行 `cargo test --release`、`cargo build --release`。
2. 用刚构建的 exe 的 size/hash 调 `installer/build.py`，生成同版本安装包。
3. 创建并推送标签，使用仓库自带的 `GITHUB_TOKEN` 创建 Release，附上主程序 exe 和安装包。无需另配 secret。

要让更新提醒工作，发布后还要在工具「设置 → 更新提醒」把更新仓库改为你的 `用户名/leigod-pause-plus`；代码里没有写死任何 GitHub 用户名。

## 目录结构

```
src/                    Rust 主程序（monitor / gui / updater / actions 等）
installer/              安装器、启动器、卸载器（C# WinForms）与打包脚本
  resources/              使用说明模板、监听脚本、配置模板
  assets/                 图标、上游许可证、说明页图片
  src/                    Common.cs / Setup.cs / Launcher.cs / Uninstaller.cs
  README.md               安装器构建与卸载说明
.github/workflows/      Windows release 工作流
ARCHITECTURE.md         写给新手的线程模型、状态机与配置说明
API_NOTES.md            雷神接口的观察与实测记录
LICENSE                 MIT 许可证（保留上游版权声明）
NOTICE.md               来源、修改与署名说明
CHANGELOG.md            v3.5.1 起至 v3.6.1 的改动记录
```

## 安全、隐私与免责声明

1. **非官方**：本仓库与雷神加速器官方无关，未获其授权、赞助或认可，也未获得上游作者背书。仓库名与程序名中的「雷神」仅用于说明用途。
2. **接口可能变**：雷神接口来自官方网页前端的观察与实测（见 `API_NOTES.md`），不是公开 API；随时可能变更、限流或失效。
3. **风险自担**：自动暂停/恢复、读取剪贴板、修改启动项等行为可能影响账号、时长权益或本机数据，使用前请自行评估，作者不对直接或间接后果负责。
4. **遵守规则**：请遵守雷神用户协议、所在地区法律和软件许可；不要用于批量账号操作或绕过官方限制。
5. **许可证**：MIT，保留上游 `Copyright (c) 2026 FXSCZXCJ (繁星似尘)` 及许可证全文。你可以使用、修改、再分发，包括商业使用，但须保留版权与许可声明；修改版需标明改动，不应暗示得到官方或原作者背书。详见 [LICENSE](LICENSE) 与 [NOTICE.md](NOTICE.md)。
