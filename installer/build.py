#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build the LeigodPause friendly installer without external installer tools."""
import argparse
import base64
import gzip
import hashlib
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "src"
RES = ROOT / "resources"
ASSETS = ROOT / "assets"
BUILD = ROOT / "build"
DIST = ROOT / "dist"

EXPECTED_APP_SIZE = 8634368
EXPECTED_APP_SHA256 = "d29fba5447e7f291a8a40b449bd2d10237e7842cfe046a5bc5bcbcf911f06b7f"
SETUP_NAME = "雷神自动暂停安装程序_v3.6.1.exe"


def log(message):
    print(message, flush=True)


def sha256_file(path):
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def find_csc():
    candidates = [
        Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
        Path(r"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"),
    ]
    for candidate in candidates:
        if candidate.exists():
            return candidate
    raise SystemExit("找不到 .NET Framework 4.x 的 csc.exe")


def run(command):
    log("> " + " ".join(str(x) for x in command))
    completed = subprocess.run([str(x) for x in command])
    if completed.returncode != 0:
        raise SystemExit("命令失败，退出码 %s" % completed.returncode)


def data_uri(path):
    blob = path.read_bytes()
    return "data:image/png;base64," + base64.b64encode(blob).decode("ascii")


def prepare():
    BUILD.mkdir(parents=True, exist_ok=True)
    DIST.mkdir(parents=True, exist_ok=True)

    app = BUILD / "leigod-pause.exe"
    if not app.exists():
        raise SystemExit("缺少 build\\leigod-pause.exe")
    size = app.stat().st_size
    digest = sha256_file(app)
    if size != EXPECTED_APP_SIZE or digest.lower() != EXPECTED_APP_SHA256:
        raise SystemExit("build\\leigod-pause.exe 不是预期的 v3.6.1 主程序（size=%s sha256=%s）" % (size, digest))
    log("主程序校验通过: %s bytes, sha256 %s" % (size, digest))

    app_gz = BUILD / "app.gz"
    raw = app.read_bytes()
    with open(app_gz, "wb") as handle:
        handle.write(gzip.compress(raw, compresslevel=9, mtime=0))
    log("主程序已压缩: %s bytes" % app_gz.stat().st_size)

    screenshots = ASSETS / "screenshots"
    settings = screenshots / "settings.png"
    crop_path = BUILD / "settings_crop.png"
    with Image.open(settings) as image:
        image = image.convert("RGB")
        # Remove the top tab strip and the outdated 常规设置 section (old 开机自启 checkbox).
        crop = image.crop((0, 60, image.width, 372))
        crop.save(crop_path, optimize=True)
    log("设置页截图已裁剪: %s" % crop_path)

    login = screenshots / "login.png"
    status = screenshots / "status.png"
    template = (RES / "guide.template.html").read_text(encoding="utf-8-sig")
    guide = (template
             .replace("{{IMG_LOGIN}}", data_uri(login))
             .replace("{{IMG_STATUS}}", data_uri(status))
             .replace("{{IMG_SETTINGS}}", data_uri(crop_path)))
    if "{{" in guide:
        raise SystemExit("使用说明中仍有未替换的占位符")
    (BUILD / "guide.html").write_text(guide, encoding="utf-8", newline="\n")
    log("使用说明已生成（内嵌截图）: %s bytes" % (BUILD / "guide.html").stat().st_size)

    for name in ("leigod.ico",):
        if not (ASSETS / name).exists():
            raise SystemExit("缺少资源 " + name)
    if not (ASSETS / "LICENSE.txt").exists():
        raise SystemExit("缺少 LICENSE.txt")


def compile_all():
    csc = find_csc()
    icon = ASSETS / "leigod.ico"
    manifest = SRC / "app.manifest"
    common = SRC / "Common.cs"

    base_refs = [
        "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll",
    ]
    base_args = [
        csc, "/nologo", "/target:winexe", "/codepage:65001", "/optimize+",
        "/win32icon:" + str(icon), "/win32manifest:" + str(manifest),
    ]

    launcher = BUILD / "leigod-pause-launcher.exe"
    run(base_args + [
        "/reference:" + "System.dll",
        "/reference:" + "System.Core.dll",
        "/reference:" + "System.Drawing.dll",
        "/reference:" + "System.Windows.Forms.dll",
        "/out:" + str(launcher),
        str(SRC / "Launcher.cs"),
    ])
    log("启动器已编译: %s bytes" % launcher.stat().st_size)

    uninstaller = BUILD / "Uninstall.exe"
    uninstall_refs = base_refs + ["System.Management.dll", "Microsoft.CSharp.dll"]
    run(base_args + ["/reference:" + r for r in uninstall_refs] + [
        "/out:" + str(uninstaller),
        str(common),
        str(SRC / "Uninstaller.cs"),
    ])
    log("卸载程序已编译: %s bytes" % uninstaller.stat().st_size)

    setup = DIST / SETUP_NAME
    setup_refs = base_refs + ["System.Management.dll", "Microsoft.CSharp.dll", "System.IO.Compression.dll"]
    resources = [
        (BUILD / "app.gz", "app.gz"),
        (launcher, "launcher.exe"),
        (uninstaller, "uninstaller.exe"),
        (RES / "leigod-pause-watcher.vbs", "watcher.vbs"),
        (BUILD / "guide.html", "guide.html"),
        (RES / "config.template.ini", "config.ini"),
        (ASSETS / "LICENSE.txt", "license.txt"),
    ]
    for path, name in resources:
        if not path.exists():
            raise SystemExit("缺少资源文件 " + str(path))
    run(base_args + ["/reference:" + r for r in setup_refs] + [
        "/out:" + str(setup),
        str(common),
        str(SRC / "Setup.cs"),
    ] + ["/resource:%s,%s" % (path, name) for path, name in resources])
    log("安装程序已编译: %s bytes" % setup.stat().st_size)


def main():
    global EXPECTED_APP_SIZE, EXPECTED_APP_SHA256
    parser = argparse.ArgumentParser(description="Build the LeigodPause installer")
    parser.add_argument("--app-size", type=int, help="override the expected app size (CI / source builds)")
    parser.add_argument("--app-sha256", help="override the expected app SHA256 (CI / source builds)")
    args = parser.parse_args()
    if args.app_size is not None:
        EXPECTED_APP_SIZE = args.app_size
    if args.app_sha256 is not None:
        EXPECTED_APP_SHA256 = args.app_sha256.strip().lower()
    prepare()
    compile_all()
    setup = DIST / SETUP_NAME
    log("")
    log("构建完成")
    log("文件: " + str(setup))
    log("大小: %s bytes" % setup.stat().st_size)
    log("SHA256: " + sha256_file(setup))


if __name__ == "__main__":
    main()
