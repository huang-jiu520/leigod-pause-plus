using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LeigodPauseSetup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Logger.Init(Paths.UninstallLogPath);
            Logger.Log("卸载程序启动。参数: " + string.Join(" ", args));

            bool silent = HasArg(args, "/s") || HasArg(args, "/silent") || HasArg(args, "/quiet");
            bool keepConfig = HasArg(args, "/keep-config");

            string installDir;
            try
            {
                installDir = Paths.NormalizeDir(Path.GetDirectoryName(Application.ExecutablePath));
            }
            catch (Exception ex)
            {
                Logger.Log("无法确定安装目录: " + ex.Message);
                if (!silent)
                {
                    MessageBox.Show("无法确定安装目录：\n" + ex.Message, "卸载雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }

            Logger.Log("安装目录: " + installDir + " silent=" + silent + " keepConfig=" + keepConfig);

            if (Paths.IsTest && !Paths.IsUnderDirectory(installDir, Paths.TestRoot))
            {
                Logger.Log("测试模式下拒绝操作测试目录以外的路径: " + installDir);
                if (!silent)
                {
                    MessageBox.Show("测试模式下只能卸载测试目录中的安装。", "卸载雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }

            bool appPresent = File.Exists(Path.Combine(installDir, Paths.AppExeName)) ||
                              File.Exists(Path.Combine(installDir, Paths.LauncherExeName));
            if (!appPresent)
            {
                Logger.Log("目录中没有找到本程序文件: " + installDir);
                if (!silent)
                {
                    MessageBox.Show(
                        "这个目录里没有找到雷神自动暂停的程序文件：\n" + installDir +
                        "\n\n如果已经卸载过，可以手动删除这个文件夹。",
                        "卸载雷神自动暂停",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                return 1;
            }

            if (silent)
            {
                return RunUninstall(installDir, keepConfig, true, false);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (UninstallForm form = new UninstallForm(installDir))
            {
                Application.Run(form);
                if (form.UninstallDone)
                {
                    return 0;
                }
                return 0;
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

        internal static int RunUninstall(string installDir, bool keepConfig, bool silent, bool showResultBox)
        {
            UninstallResult result = null;
            try
            {
                result = UninstallEngine.Uninstall(installDir, keepConfig);
            }
            catch (Exception ex)
            {
                Logger.Log("卸载异常: " + ex.ToString());
                if (!silent)
                {
                    MessageBox.Show("卸载时发生错误：\n" + ex.Message + "\n\n日志：" + Paths.UninstallLogPath, "卸载雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }

            for (int i = 0; i < result.Warnings.Count; i++)
            {
                Logger.Log("警告: " + result.Warnings[i]);
            }
            for (int i = 0; i < result.Errors.Count; i++)
            {
                Logger.Log("错误: " + result.Errors[i]);
            }

            bool success = result.Success;
            if (success)
            {
                ScheduleSelfCleanup(installDir, keepConfig);
            }

            if (!silent && showResultBox)
            {
                if (success)
                {
                    string message = "雷神自动暂停已卸载。";
                    if (keepConfig)
                    {
                        message += "\n\n已保留 config.ini（含账号 token），以后重装可继续使用。";
                    }
                    else
                    {
                        message += "\n\nconfig.ini（含账号 token）也已删除。";
                    }
                    if (result.Warnings.Count > 0)
                    {
                        message += "\n\n有 " + result.Warnings.Count + " 条提示，已写入卸载日志：\n" + Paths.UninstallLogPath;
                    }
                    MessageBox.Show(message, "卸载雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    string message = "卸载没有完全成功，部分文件可能被占用或无权删除：\n";
                    int count = result.Errors.Count > 4 ? 4 : result.Errors.Count;
                    for (int i = 0; i < count; i++)
                    {
                        message += "\n· " + result.Errors[i];
                    }
                    if (result.Errors.Count > count)
                    {
                        message += "\n· 还有 " + (result.Errors.Count - count) + " 条，详见卸载日志。";
                    }
                    message += "\n\n日志：" + Paths.UninstallLogPath;
                    MessageBox.Show(message, "卸载雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            return success ? 0 : 1;
        }

        private static void ScheduleSelfCleanup(string installDir, bool keepConfig)
        {
            try
            {
                string exePath = Application.ExecutablePath;
                string command = "ping 127.0.0.1 -n 3 >nul & del /f /q \"" + exePath + "\" & rmdir \"" + installDir + "\" >nul 2>&1";
                ProcessStartInfo info = new ProcessStartInfo("cmd.exe", "/c " + command);
                info.WorkingDirectory = Path.GetTempPath();
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                Logger.Log("安排删除卸载程序自身失败: " + ex.Message);
            }
        }
    }

    internal sealed class UninstallForm : Form
    {
        private readonly string installDir;
        private readonly Font bodyFont;
        private readonly Font boldFont;
        private readonly CheckBox keepConfigCheck;
        private readonly Button uninstallButton;
        private readonly Button cancelButton;
        private bool busy;

        public bool UninstallDone = false;

        public UninstallForm(string installDir)
        {
            this.installDir = installDir;
            bodyFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            boldFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);

            Text = "卸载雷神自动暂停";
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.White;
            ClientSize = new Size(540, 318);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;

            Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (appIcon != null) Icon = appIcon;

            Label title = new Label();
            title.Text = "卸载雷神自动暂停";
            title.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(16, 42, 67);
            title.AutoSize = true;
            title.Location = new Point(26, 22);
            Controls.Add(title);

            Label description = new Label();
            description.Text = "将删除这个目录中的主程序、后台监听、快捷方式和卸载登记：";
            description.Font = bodyFont;
            description.ForeColor = Color.FromArgb(55, 65, 81);
            description.Location = new Point(26, 70);
            description.Size = new Size(488, 24);
            Controls.Add(description);

            Label pathLabel = new Label();
            pathLabel.Text = installDir;
            pathLabel.Font = boldFont;
            pathLabel.ForeColor = Color.FromArgb(16, 42, 67);
            pathLabel.AutoEllipsis = true;
            pathLabel.Location = new Point(26, 96);
            pathLabel.Size = new Size(488, 24);
            Controls.Add(pathLabel);

            Label note = new Label();
            note.Text = "卸载前会先关闭本程序的主窗口和后台监听。你可以在浏览器里继续使用雷神官网；本工具不会动雷神加速器客户端本身。";
            note.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular);
            note.ForeColor = Color.FromArgb(107, 114, 128);
            note.Location = new Point(26, 128);
            note.Size = new Size(488, 42);
            Controls.Add(note);

            keepConfigCheck = new CheckBox();
            keepConfigCheck.Text = "保留 config.ini（含账号 token，重装后可继续使用）";
            keepConfigCheck.Font = bodyFont;
            keepConfigCheck.AutoSize = true;
            keepConfigCheck.Checked = false;
            keepConfigCheck.Location = new Point(26, 182);
            keepConfigCheck.Visible = File.Exists(Path.Combine(installDir, Paths.ConfigFileName));
            Controls.Add(keepConfigCheck);

            uninstallButton = new Button();
            uninstallButton.Text = "卸载";
            uninstallButton.Font = boldFont;
            uninstallButton.FlatStyle = FlatStyle.Flat;
            uninstallButton.FlatAppearance.BorderSize = 0;
            uninstallButton.BackColor = Color.FromArgb(185, 28, 28);
            uninstallButton.ForeColor = Color.White;
            uninstallButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(153, 27, 27);
            uninstallButton.Cursor = Cursors.Hand;
            uninstallButton.Location = new Point(330, 252);
            uninstallButton.Size = new Size(88, 34);
            uninstallButton.Click += delegate { ConfirmAndUninstall(); };
            Controls.Add(uninstallButton);

            cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.Font = bodyFont;
            cancelButton.Location = new Point(428, 252);
            cancelButton.Size = new Size(86, 34);
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Click += delegate { Close(); };
            Controls.Add(cancelButton);

            AcceptButton = cancelButton;
            CancelButton = cancelButton;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        private void ConfirmAndUninstall()
        {
            if (busy) return;
            string question = "确定要卸载雷神自动暂停吗？\n\n" + installDir;
            if (keepConfigCheck.Visible && keepConfigCheck.Checked)
            {
                question += "\n\n会保留 config.ini（含账号 token）。";
            }
            else
            {
                question += "\n\nconfig.ini（含账号 token）也会被删除。";
            }
            DialogResult answer = MessageBox.Show(this, question, "确认卸载", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            busy = true;
            uninstallButton.Enabled = false;
            cancelButton.Enabled = false;
            keepConfigCheck.Enabled = false;
            UseWaitCursor = true;

            int code = Program.RunUninstall(installDir, keepConfigCheck.Visible && keepConfigCheck.Checked, false, true);
            busy = false;
            UseWaitCursor = false;
            if (code == 0)
            {
                UninstallDone = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                uninstallButton.Enabled = true;
                cancelButton.Enabled = true;
                keepConfigCheck.Enabled = true;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
