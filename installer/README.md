# 安装器（Windows · 免管理员）

本目录是把 v3.6.1 的 `leigod-pause.exe` 包装成朋友可以直接双击安装的 Windows 程序。无需 Inno Setup / NSIS，只用 .NET Framework 自带的 C# 编译器与 Python。

## 目录

- `src/Common.cs`：路径、快捷方式、进程/注册表与卸载引擎。
- `src/Setup.cs`：安装向导、静默安装（`/s`）、资源解压、快捷方式与卸载登记。
- `src/Launcher.cs`：首次启动的简短引导、`guide.seen` 标记，然后按 `--show` / `--hidden` 启动主程序。
- `src/Uninstaller.cs`：卸载界面、`/S`、`/keep-config`。
- `resources/config.template.ini`：不含任何账号/token 的初始配置。
- `resources/leigod-pause-watcher.vbs`：按脚本所在目录解析路径的 WMI 进程启动监听器。
- `resources/guide.template.html`：图文使用说明模板（构建时内嵌截图）。
- `assets/`：图标、上游许可证副本、说明页图片。
- `build.py`：校验主程序、gzip、嵌入截图、调用 csc 编译并嵌入资源。

`build/`、`dist/`、`test-tools/`、`testroot*/`、日志与配置是构建/测试产物，不入源码库。

## 构建

见仓库根目录 [README](../README.md) 的「从源码构建」。简而言之：先把可信的 `leigod-pause.exe` 放到 `installer/build/leigod-pause.exe`，再运行：

```powershell
python installer\build.py --app-size <exe字节数> --app-sha256 <exe的SHA256小写>
```

不传参数时会校验 `build.py` 中固定的发布版字节数与 SHA256；源码自行编译的 exe 通常不具备相同哈希，所以本地构建和 CI 都要传入本次生成的数值。输出是 `installer/dist/雷神自动暂停安装程序_v3.6.1.exe`。

## 安装行为

- 默认安装到 `%LOCALAPPDATA%\Programs\leigod-pause`，按当前用户安装，无需管理员权限。
- 解压出主程序、启动器、`Uninstall.exe`、后台监听器、`使用说明.html`、`LICENSE.txt`，写入初始 `config.ini`（已存在则**保留**）。
- 开始菜单文件夹「雷神自动暂停工具」：打开程序、使用说明、卸载；可选桌面快捷方式和当前用户启动文件夹的监听器快捷方式。
- 注销登记在当前用户 `Software\Microsoft\Windows\CurrentVersion\Uninstall\LeigodPause`，不使用系统级安装目录。
- 静默安装 `Setup.exe /s` 会按推荐选项安装且不自动启动；卸载 `Uninstall.exe /S` 完整卸载，加 `/keep-config` 保留 `config.ini`。
- 卸载会清理本工具自己的快捷方式、监听器快捷方式、卸载登记和已知文件，并在需要时自删除。安装目录中不认识的文件不会删。

## 隐私

安装包只有空白配置模板。`config.ini` 中的 token 是明文，勿上传或随仓库分发；测试时使用 `LEIGODPAUSE_TESTROOT` 指向隔离目录，避免触碰本机真实安装目录和真实账号。默认监听器只监听雷神进程启动，不访问网络；更新检查由主程序的可选设置控制且只读 Releases。
