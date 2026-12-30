using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

namespace LeigodPauseSetup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Logger.Init(Paths.SetupLogPath);
            Logger.Log("安装程序启动。参数: " + string.Join(" ", args));

            bool silent = HasArg(args, "/s") || HasArg(args, "/silent") || HasArg(args, "/quiet");
            bool noStart = Paths.IsTest || HasArg(args, "/no-start");
            if (silent)
            {
                return RunSilent();
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(noStart));
            return 0;
        }

        private static int RunSilent()
        {
            try
            {
                InstallResult result = SetupEngine.Install(
                    Paths.DefaultInstallDir, true, true, false, true,
                    new Action<int, string>(delegate(int percent, string message)
                    {
                        Logger.Log("[" + percent + "%] " + message);
                    }));
                for (int i = 0; i < result.Warnings.Count; i++)
                {
                    Logger.Log("警告: " + result.Warnings[i]);
                }
                Logger.Log("静默安装完成: " + result.InstallDir);
                return 0;
            }
            catch (Exception ex)
            {
                Logger.Log("静默安装失败: " + ex.ToString());
                return 1;
            }
        }

        private static bool HasArg(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }

    internal sealed class InstallResult
    {
        public string InstallDir = string.Empty;
        public List<string> Warnings = new List<string>();
    }

    internal static class SetupEngine
    {
        private const string ResAppGzip = "app.gz";
        private const string ResLauncher = "launcher.exe";
        private const string ResUninstaller = "uninstaller.exe";
        private const string ResWatcher = "watcher.vbs";
        private const string ResGuide = "guide.html";
        private const string ResConfig = "config.ini";
        private const string ResLicense = "license.txt";

        public static InstallResult Install(string rawInstallDir, bool desktopShortcut, bool startupWatcher, bool launchAfter, bool noStart, Action<int, string> progress)
        {
            InstallResult result = new InstallResult();
            string installDir = Paths.NormalizeDir(rawInstallDir);
            result.InstallDir = installDir;
            Report(progress, 2, "检查安装位置...");
            ValidateInstallDir(installDir);

            Logger.Log("安装开始: " + installDir + " desktop=" + desktopShortcut + " watcher=" + startupWatcher + " launch=" + launchAfter + " noStart=" + noStart);
            Directory.CreateDirectory(installDir);

            string appPath = Path.Combine(installDir, Paths.AppExeName);
            string launcherPath = Path.Combine(installDir, Paths.LauncherExeName);
            string uninstallerPath = Path.Combine(installDir, Paths.UninstallerExeName);
            string watcherPath = Path.Combine(installDir, Paths.WatcherFileName);
            string guidePath = Path.Combine(installDir, Paths.GuideFileName);
            string configPath = Path.Combine(installDir, Paths.ConfigFileName);

            Report(progress, 8, "停止正在运行的旧实例...");
            ProcessUtil.KillOwnedProcesses(installDir);

            Report(progress, 18, "正在写入程序文件...");
            ExtractGzip(ResAppGzip, appPath);
            CopyResource(ResLauncher, launcherPath);
            CopyResource(ResUninstaller, uninstallerPath);
            CopyResource(ResWatcher, watcherPath);
            CopyResource(ResGuide, guidePath);
            CopyResource(ResLicense, Path.Combine(installDir, "LICENSE.txt"));

            bool hadConfig = File.Exists(configPath);
            if (!hadConfig)
            {
                CopyResource(ResConfig, configPath);
            }
            Logger.Log(hadConfig ? "检测到已有 config.ini，已保留。" : "已写入默认 config.ini。");

            Report(progress, 46, "创建快捷方式...");
            string iconPath = appPath;

            string menuFolder = Paths.StartMenuFolder;
            Directory.CreateDirectory(menuFolder);
            string menuAppLnk = Path.Combine(menuFolder, "打开雷神自动暂停.lnk");
            if (!ShortcutUtil.Create(menuAppLnk, launcherPath, "--show", installDir, iconPath, 0, "打开雷神自动暂停"))
            {
                result.Warnings.Add("未能创建开始菜单快捷方式: " + menuAppLnk);
            }
            string menuGuideLnk = Path.Combine(menuFolder, "使用说明.lnk");
            if (!ShortcutUtil.Create(menuGuideLnk, guidePath, string.Empty, installDir, iconPath, 0, "雷神自动暂停使用说明"))
            {
                result.Warnings.Add("未能创建使用说明快捷方式: " + menuGuideLnk);
            }
            string menuUninstallLnk = Path.Combine(menuFolder, "卸载雷神自动暂停.lnk");
            if (!ShortcutUtil.Create(menuUninstallLnk, uninstallerPath, string.Empty, installDir, uninstallerPath, 0, "卸载雷神自动暂停"))
            {
                result.Warnings.Add("未能创建卸载快捷方式: " + menuUninstallLnk);
            }

            string desktopLnk = Path.Combine(Paths.DesktopDir, "雷神自动暂停.lnk");
            if (desktopShortcut)
            {
                if (!ShortcutUtil.Create(desktopLnk, launcherPath, "--show", installDir, iconPath, 0, "雷神自动暂停"))
                {
                    result.Warnings.Add("未能创建桌面快捷方式: " + desktopLnk);
                }
            }
            else
            {
                ShortcutUtil.DeleteIfTargetUnder(desktopLnk, installDir);
            }

            string wscriptPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wscript.exe");
            string watcherLnk = Path.Combine(Paths.StartupDir, "leigod-pause-watcher.lnk");
            if (startupWatcher)
            {
                if (!ShortcutUtil.Create(watcherLnk, wscriptPath, "//B //Nologo \"" + watcherPath + "\"", installDir, iconPath, 0, "随雷神加速器启动 雷神自动暂停"))
                {
                    result.Warnings.Add("未能创建开机后台监听快捷方式: " + watcherLnk);
                }
            }
            else
            {
                ShortcutUtil.DeleteIfArgumentsContain(watcherLnk, watcherPath);
            }

            Report(progress, 66, "登记卸载信息...");
            long totalBytes = 0;
            try
            {
                string[] currentFiles = Directory.GetFiles(installDir);
                for (int i = 0; i < currentFiles.Length; i++)
                {
                    try { totalBytes += new FileInfo(currentFiles[i]).Length; } catch { }
                }
                RegistryUtil.WriteUninstallEntry(installDir, (long)(totalBytes / 1024));
            }
            catch (Exception ex)
            {
                Logger.Log("写入卸载登记失败: " + ex.Message);
                result.Warnings.Add("未能写入系统卸载登记: " + ex.Message);
            }

            if (!noStart)
            {
                Report(progress, 82, "启动后台监听...");
                if (startupWatcher)
                {
                    try
                    {
                        ProcessStartInfo info = new ProcessStartInfo(wscriptPath, "//B //Nologo \"" + watcherPath + "\"");
                        info.WorkingDirectory = installDir;
                        info.UseShellExecute = false;
                        info.CreateNoWindow = true;
                        Process.Start(info);
                    }
                    catch (Exception ex)
                    {
                        Logger.Log("启动后台监听失败: " + ex.Message);
                        result.Warnings.Add("后台监听本次未能启动，下次登录 Windows 后会自动启动: " + ex.Message);
                    }
                }

                if (launchAfter)
                {
                    try
                    {
                        ProcessStartInfo info = new ProcessStartInfo(launcherPath, "--show");
                        info.WorkingDirectory = installDir;
                        info.UseShellExecute = false;
                        Process.Start(info);
                    }
                    catch (Exception ex)
                    {
                        Logger.Log("启动主程序失败: " + ex.Message);
                        result.Warnings.Add("主程序本次未能自动打开，请从开始菜单或桌面快捷方式打开: " + ex.Message);
                    }
                }
            }

            Report(progress, 100, "安装完成");
            Logger.Log("安装完成: " + installDir + " warnings=" + result.Warnings.Count);
            return result;
        }

        private static void ValidateInstallDir(string installDir)
        {
            if (installDir.Length <= 3)
            {
                throw new InvalidOperationException("请不要安装到磁盘根目录。");
            }
            if (File.Exists(installDir))
            {
                throw new InvalidOperationException("安装位置是一个已有的文件，请换一个目录。");
            }
            string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\', '/');
            if (installDir.Equals(windowsDir, StringComparison.OrdinalIgnoreCase) || installDir.StartsWith(windowsDir + "\\", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("请不要安装到 Windows 系统目录。");
            }
            if (Paths.IsTest && !Paths.IsUnderDirectory(installDir, Paths.TestRoot))
            {
                throw new InvalidOperationException("测试模式只能安装到 LEIGODPAUSE_TESTROOT 指定的测试目录。");
            }
            try
            {
                Directory.CreateDirectory(installDir);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("无法创建安装目录：" + installDir + "\n" + ex.Message);
            }
        }

        private static Stream OpenResource(string resourceName)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                throw new InvalidOperationException("安装包缺少资源: " + resourceName);
            }
            return stream;
        }

        private static void ExtractGzip(string resourceName, string destination)
        {
            using (Stream source = OpenResource(resourceName))
            using (GZipStream gzip = new GZipStream(source, CompressionMode.Decompress))
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                gzip.CopyTo(output);
            }
        }

        private static void CopyResource(string resourceName, string destination)
        {
            using (Stream source = OpenResource(resourceName))
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                source.CopyTo(output);
            }
        }

        private static void Report(Action<int, string> progress, int percent, string message)
        {
            if (progress != null)
            {
                progress(percent, message);
            }
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly bool noStart;
        private readonly Font bodyFont;
        private readonly Font boldFont;
        private readonly Font titleFont;
        private readonly Font smallFont;

        private Panel installPanel;
        private Panel finishPanel;
        private TextBox pathBox;
        private Button browseButton;
        private CheckBox desktopCheck;
        private CheckBox watcherCheck;
        private CheckBox launchCheck;
        private Label pathInfoLabel;
        private Label configNoteLabel;
        private Label statusLabel;
        private ProgressBar progressBar;
        private Button installButton;
        private Button cancelButton;
        private Button openGuideButton;
        private Button finishButton;
        private Label finishInstructionLabel;
        private Label warningLabel;
        private bool installing;
        private string installedDir = string.Empty;

        public SetupForm(bool noStart)
        {
            this.noStart = noStart;
            bodyFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            boldFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            titleFont = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold);
            smallFont = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular);

            Text = "雷神自动暂停 安装程序";
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.White;
            ClientSize = new Size(620, 590);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;

            Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (appIcon != null) Icon = appIcon;

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.BackColor = Color.White;
            Controls.Add(layout);

            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Color.FromArgb(22, 59, 114);
            layout.Controls.Add(header, 0, 0);

            PictureBox iconBox = new PictureBox();
            iconBox.Location = new Point(26, 24);
            iconBox.Size = new Size(48, 48);
            iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            iconBox.BackColor = Color.FromArgb(22, 59, 114);
            if (appIcon != null) iconBox.Image = appIcon.ToBitmap();
            header.Controls.Add(iconBox);

            Label title = new Label();
            title.Text = "雷神自动暂停";
            title.ForeColor = Color.White;
            title.Font = titleFont;
            title.AutoSize = true;
            title.Location = new Point(88, 18);
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "安装程序 · leigod-pause v" + Paths.PackageVersion;
            subtitle.ForeColor = Color.FromArgb(210, 225, 245);
            subtitle.Font = bodyFont;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(90, 56);
            header.Controls.Add(subtitle);

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Color.White;
            layout.Controls.Add(content, 0, 1);

            BuildInstallPanel(content);
            BuildFinishPanel(content);

            installPanel.Visible = true;
            finishPanel.Visible = false;

            pathBox.Text = Paths.DefaultInstallDir;
            UpdatePathInfo();
            AcceptButton = installButton;
            CancelButton = cancelButton;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        private void BuildInstallPanel(Panel parent)
        {
            installPanel = new Panel();
            installPanel.Dock = DockStyle.Fill;
            installPanel.BackColor = Color.White;
            parent.Controls.Add(installPanel);

            Label description = new Label();
            description.Text = "退出游戏后自动暂停雷神加速计时，雷神彻底退出后自动关闭主程序。安装包不含任何账号或 token；登录在你自己的电脑上完成。";
            description.Font = bodyFont;
            description.ForeColor = Color.FromArgb(55, 65, 81);
            description.Location = new Point(28, 18);
            description.Size = new Size(564, 46);
            installPanel.Controls.Add(description);

            Label pathLabel = new Label();
            pathLabel.Text = "安装位置";
            pathLabel.Font = boldFont;
            pathLabel.AutoSize = true;
            pathLabel.Location = new Point(28, 74);
            installPanel.Controls.Add(pathLabel);

            pathBox = new TextBox();
            pathBox.Font = bodyFont;
            pathBox.Location = new Point(28, 96);
            pathBox.Size = new Size(468, 26);
            pathBox.TextChanged += delegate { UpdatePathInfo(); };
            installPanel.Controls.Add(pathBox);

            browseButton = new Button();
            browseButton.Text = "浏览...";
            browseButton.Font = bodyFont;
            browseButton.Location = new Point(504, 94);
            browseButton.Size = new Size(88, 28);
            browseButton.Click += delegate { BrowseInstallDir(); };
            installPanel.Controls.Add(browseButton);

            pathInfoLabel = new Label();
            pathInfoLabel.Text = "默认安装到当前用户目录，不需要管理员权限。";
            pathInfoLabel.Font = smallFont;
            pathInfoLabel.ForeColor = Color.FromArgb(107, 114, 128);
            pathInfoLabel.Location = new Point(28, 128);
            pathInfoLabel.Size = new Size(564, 20);
            installPanel.Controls.Add(pathInfoLabel);

            desktopCheck = new CheckBox();
            desktopCheck.Text = "创建桌面快捷方式";
            desktopCheck.Font = bodyFont;
            desktopCheck.AutoSize = true;
            desktopCheck.Checked = true;
            desktopCheck.Location = new Point(28, 156);
            installPanel.Controls.Add(desktopCheck);

            watcherCheck = new CheckBox();
            watcherCheck.Text = "开机后在后台监听雷神启动（推荐）";
            watcherCheck.Font = bodyFont;
            watcherCheck.AutoSize = true;
            watcherCheck.Checked = true;
            watcherCheck.Location = new Point(28, 184);
            installPanel.Controls.Add(watcherCheck);

            launchCheck = new CheckBox();
            launchCheck.Text = "安装完成后运行「雷神自动暂停」";
            launchCheck.Font = bodyFont;
            launchCheck.AutoSize = true;
            launchCheck.Checked = true;
            launchCheck.Location = new Point(28, 212);
            installPanel.Controls.Add(launchCheck);

            configNoteLabel = new Label();
            configNoteLabel.Font = bodyFont;
            configNoteLabel.ForeColor = Color.FromArgb(55, 65, 81);
            configNoteLabel.Location = new Point(28, 244);
            configNoteLabel.Size = new Size(564, 40);
            installPanel.Controls.Add(configNoteLabel);

            Label unsignedNote = new Label();
            unsignedNote.Text = "本安装程序没有数字签名，Windows 可能提示「未知发布者」；选择「更多信息 → 仍要运行」即可。安装不需要管理员权限。";
            unsignedNote.Font = smallFont;
            unsignedNote.ForeColor = Color.FromArgb(107, 114, 128);
            unsignedNote.Location = new Point(28, 292);
            unsignedNote.Size = new Size(564, 38);
            installPanel.Controls.Add(unsignedNote);

            statusLabel = new Label();
            statusLabel.Text = "准备就绪";
            statusLabel.Font = bodyFont;
            statusLabel.ForeColor = Color.FromArgb(55, 65, 81);
            statusLabel.Location = new Point(28, 346);
            statusLabel.Size = new Size(564, 22);
            installPanel.Controls.Add(statusLabel);

            progressBar = new ProgressBar();
            progressBar.Minimum = 0;
            progressBar.Maximum = 100;
            progressBar.Style = ProgressBarStyle.Continuous;
            progressBar.Location = new Point(28, 370);
            progressBar.Size = new Size(564, 14);
            progressBar.Value = 0;
            installPanel.Controls.Add(progressBar);

            installButton = new Button();
            installButton.Text = "安装";
            installButton.Font = boldFont;
            installButton.FlatStyle = FlatStyle.Flat;
            installButton.FlatAppearance.BorderSize = 0;
            installButton.BackColor = Color.FromArgb(31, 111, 235);
            installButton.ForeColor = Color.White;
            installButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(22, 74, 158);
            installButton.Cursor = Cursors.Hand;
            installButton.Location = new Point(400, 414);
            installButton.Size = new Size(102, 34);
            installButton.Click += delegate { StartInstall(); };
            installPanel.Controls.Add(installButton);

            cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.Font = bodyFont;
            cancelButton.Location = new Point(510, 414);
            cancelButton.Size = new Size(82, 34);
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Click += delegate { Close(); };
            installPanel.Controls.Add(cancelButton);
        }

        private void BuildFinishPanel(Panel parent)
        {
            finishPanel = new Panel();
            finishPanel.Dock = DockStyle.Fill;
            finishPanel.BackColor = Color.White;
            parent.Controls.Add(finishPanel);

            Label title = new Label();
            title.Text = "安装完成";
            title.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(16, 42, 67);
            title.AutoSize = true;
            title.Location = new Point(28, 24);
            finishPanel.Controls.Add(title);

            finishInstructionLabel = new Label();
            finishInstructionLabel.Font = bodyFont;
            finishInstructionLabel.ForeColor = Color.FromArgb(55, 65, 81);
            finishInstructionLabel.Location = new Point(28, 70);
            finishInstructionLabel.Size = new Size(564, 258);
            finishPanel.Controls.Add(finishInstructionLabel);

            warningLabel = new Label();
            warningLabel.Font = smallFont;
            warningLabel.ForeColor = Color.FromArgb(180, 83, 9);
            warningLabel.Location = new Point(28, 332);
            warningLabel.Size = new Size(564, 74);
            warningLabel.Visible = false;
            finishPanel.Controls.Add(warningLabel);

            openGuideButton = new Button();
            openGuideButton.Text = "打开使用说明";
            openGuideButton.Font = bodyFont;
            openGuideButton.Location = new Point(28, 420);
            openGuideButton.Size = new Size(134, 34);
            openGuideButton.Click += delegate { OpenInstalledGuide(); };
            finishPanel.Controls.Add(openGuideButton);

            finishButton = new Button();
            finishButton.Text = "完成";
            finishButton.Font = boldFont;
            finishButton.FlatStyle = FlatStyle.Flat;
            finishButton.FlatAppearance.BorderSize = 0;
            finishButton.BackColor = Color.FromArgb(31, 111, 235);
            finishButton.ForeColor = Color.White;
            finishButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(22, 74, 158);
            finishButton.Cursor = Cursors.Hand;
            finishButton.Location = new Point(508, 420);
            finishButton.Size = new Size(84, 34);
            finishButton.DialogResult = DialogResult.OK;
            finishButton.Click += delegate { Close(); };
            finishPanel.Controls.Add(finishButton);
        }

        private void BrowseInstallDir()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择雷神自动暂停的安装位置";
                dialog.ShowNewFolderButton = true;
                try
                {
                    string current = Paths.NormalizeDir(pathBox.Text);
                    if (Directory.Exists(current)) dialog.SelectedPath = current;
                }
                catch
                {
                }
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    pathBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void UpdatePathInfo()
        {
            try
            {
                string dir = Paths.NormalizeDir(pathBox.Text);
                string config = Path.Combine(dir, Paths.ConfigFileName);
                string appExe = Path.Combine(dir, Paths.AppExeName);
                if (File.Exists(config))
                {
                    configNoteLabel.Text = "该目录已有 config.ini：安装会保留你的设置和登录 token。";
                }
                else if (File.Exists(appExe))
                {
                    configNoteLabel.Text = "该目录已有旧版程序文件，将更新为当前安装包。";
                }
                else
                {
                    configNoteLabel.Text = "全新安装：安装后需要在软件内填入自己的雷神 token（安装包不含账号）。";
                }
            }
            catch
            {
                configNoteLabel.Text = "请输入有效的完整安装路径。";
            }
        }

        private string ValidateAndConfirmPath()
        {
            string dir;
            try
            {
                dir = Paths.NormalizeDir(pathBox.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            if (dir.Length <= 3)
            {
                MessageBox.Show(this, "请不要安装到磁盘根目录。", "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            if (File.Exists(dir))
            {
                MessageBox.Show(this, "安装位置是一个已有的文件，请换一个目录。", "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\', '/');
            if (dir.Equals(windowsDir, StringComparison.OrdinalIgnoreCase) || dir.StartsWith(windowsDir + "\\", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "请不要安装到 Windows 系统目录。", "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            if (Paths.IsTest && !Paths.IsUnderDirectory(dir, Paths.TestRoot))
            {
                MessageBox.Show(this, "测试模式只能安装到测试目录中。", "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            if (Directory.Exists(dir))
            {
                try
                {
                    string[] entries = Directory.GetFileSystemEntries(dir);
                    if (entries.Length > 0 && !File.Exists(Path.Combine(dir, Paths.AppExeName)))
                    {
                        DialogResult answer = MessageBox.Show(
                            this,
                            "目标目录已经存在，并且不是本工具的安装目录：\n" + dir + "\n\n继续会把程序文件写进这个目录，并可能覆盖同名文件。是否继续？",
                            "确认安装位置",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);
                        if (answer != DialogResult.Yes) return null;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "无法检查安装目录：\n" + ex.Message, "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
            }
            return dir;
        }

        private void StartInstall()
        {
            if (installing) return;
            string dir = ValidateAndConfirmPath();
            if (dir == null) return;

            installing = true;
            SetBusy(true);
            progressBar.Value = 0;
            statusLabel.Text = "正在准备...";

            try
            {
                InstallResult result = SetupEngine.Install(
                    dir,
                    desktopCheck.Checked,
                    watcherCheck.Checked,
                    launchCheck.Checked,
                    noStart,
                    new Action<int, string>(UpdateProgress));
                installedDir = result.InstallDir;
                installing = false;
                ShowFinish(result);
            }
            catch (Exception ex)
            {
                Logger.Log("安装失败: " + ex.ToString());
                installing = false;
                SetBusy(false);
                statusLabel.Text = "安装失败";
                MessageBox.Show(
                    this,
                    "安装失败：\n" + ex.Message + "\n\n可以查看日志：" + Paths.SetupLogPath,
                    "安装失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void SetBusy(bool busy)
        {
            pathBox.Enabled = !busy;
            browseButton.Enabled = !busy;
            desktopCheck.Enabled = !busy;
            watcherCheck.Enabled = !busy;
            launchCheck.Enabled = !busy;
            installButton.Enabled = !busy;
            cancelButton.Enabled = !busy;
            UseWaitCursor = busy;
        }

        private void UpdateProgress(int percent, string message)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            progressBar.Value = percent;
            statusLabel.Text = message;
            Application.DoEvents();
        }

        private void ShowFinish(InstallResult result)
        {
            installPanel.Visible = false;
            finishPanel.Visible = true;
            finishPanel.BringToFront();
            AcceptButton = finishButton;
            CancelButton = null;

            finishInstructionLabel.Text = BuildFinishText(result.InstallDir);
            if (result.Warnings.Count > 0)
            {
                string warningText = "提示：\n";
                int count = result.Warnings.Count;
                int shown = count > 3 ? 3 : count;
                for (int i = 0; i < shown; i++)
                {
                    warningText += "· " + result.Warnings[i] + "\n";
                }
                if (count > shown)
                {
                    warningText += "· 还有 " + (count - shown) + " 条提示，详见安装日志。";
                }
                warningLabel.Text = warningText;
                warningLabel.Visible = true;
            }
            else
            {
                warningLabel.Visible = false;
            }
        }

        private string BuildFinishText(string dir)
        {
            return "安装位置：" + dir + "\r\n\r\n" +
                "首次使用只需要做三件事：\r\n" +
                "1. 从开始菜单「雷神自动暂停工具 → 打开雷神自动暂停」或桌面快捷方式打开软件。在「登录」页按提示粘贴并保存雷神账号的 token；完整步骤和截图见「使用说明」。\r\n" +
                "2. 开始游戏前打开雷神，在「状态」页点「恢复加速」；想全自动就到「设置」勾选「游戏启动时自动恢复加速」并点「保存并应用」。\r\n" +
                "3. 退出游戏后默认等 180 秒自动暂停。Steam 游戏自动识别；其他游戏要在「设置 → 游戏规则」里添加进程名并保存。\r\n\r\n" +
                "雷神彻底退出约 5 秒后，会先补一次暂停，再自动关闭主程序；不显示界面的后台监听器仍会保留，下次启动雷神时自动拉起。\r\n\r\n" +
                "提示：token 保存在 config.ini 中（明文），请不要把这个文件发给别人。";
        }

        private void OpenInstalledGuide()
        {
            try
            {
                string guide = Path.Combine(installedDir, Paths.GuideFileName);
                if (!File.Exists(guide))
                {
                    MessageBox.Show(this, "找不到使用说明文件：\n" + guide, "雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ProcessStartInfo info = new ProcessStartInfo(guide);
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开使用说明失败：\n" + ex.Message, "雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (installing)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
