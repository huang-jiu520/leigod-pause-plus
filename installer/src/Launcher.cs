using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LeigodPauseLauncher
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string appPath = Path.Combine(baseDir, "leigod-pause.exe");
            string markerPath = Path.Combine(baseDir, "guide.seen");

            bool hidden = HasAny(args, new string[] { "--hidden", "-b", "--background", "--tray", "--silent" });
            bool show = HasAny(args, new string[] { "--show", "-w", "--window", "--gui" });
            if (args.Length == 0) show = true;
            if (hidden) show = false;

            if (show && !File.Exists(markerPath))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (FirstRunForm form = new FirstRunForm(baseDir))
                {
                    DialogResult result = form.ShowDialog();
                    if (result != DialogResult.OK)
                    {
                        return 0;
                    }
                }
                try
                {
                    File.WriteAllText(markerPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), new UTF8Encoding(false));
                }
                catch
                {
                }
            }

            if (!File.Exists(appPath))
            {
                if (show)
                {
                    MessageBox.Show("找不到 leigod-pause.exe。\n请重新运行安装程序，或在「设置 → 应用」中修复安装。", "雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }

            try
            {
                ProcessStartInfo info = new ProcessStartInfo(appPath, show ? "--show" : "--hidden");
                info.WorkingDirectory = baseDir;
                info.UseShellExecute = false;
                Process.Start(info);
                return 0;
            }
            catch (Exception ex)
            {
                if (show)
                {
                    MessageBox.Show("启动 leigod-pause 失败：\n" + ex.Message, "雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        private static bool HasAny(string[] args, string[] names)
        {
            for (int i = 0; i < args.Length; i++)
            {
                for (int j = 0; j < names.Length; j++)
                {
                    if (string.Equals(args[i], names[j], StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }

    internal sealed class FirstRunForm : Form
    {
        private readonly string baseDir;
        private readonly Font headingFont;
        private readonly Font bodyFont;
        private readonly Font titleFont;
        private readonly Font subtitleFont;

        public FirstRunForm(string baseDir)
        {
            this.baseDir = baseDir;
            headingFont = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            bodyFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            titleFont = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold);
            subtitleFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);

            Text = "雷神自动暂停 · 首次使用";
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

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 96;
            header.BackColor = Color.FromArgb(22, 59, 114);
            Controls.Add(header);

            PictureBox iconBox = new PictureBox();
            iconBox.Location = new Point(26, 24);
            iconBox.Size = new Size(48, 48);
            iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            iconBox.BackColor = Color.Transparent;
            if (appIcon != null) iconBox.Image = appIcon.ToBitmap();
            header.Controls.Add(iconBox);

            Label title = new Label();
            title.Text = "欢迎使用 雷神自动暂停";
            title.ForeColor = Color.White;
            title.Font = titleFont;
            title.AutoSize = true;
            title.Location = new Point(88, 18);
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "退出游戏，自动暂停雷神加速计时";
            subtitle.ForeColor = Color.FromArgb(210, 225, 245);
            subtitle.Font = subtitleFont;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(90, 54);
            header.Controls.Add(subtitle);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 66;
            footer.BackColor = Color.FromArgb(247, 249, 252);
            Controls.Add(footer);

            Label footerHint = new Label();
            footerHint.Text = "点击「开始使用」后将打开主程序。";
            footerHint.ForeColor = Color.FromArgb(107, 114, 128);
            footerHint.Font = new Font("Microsoft YaHei UI", 8.5F);
            footerHint.AutoSize = true;
            footerHint.Location = new Point(10, 23);
            footer.Controls.Add(footerHint);

            Button startButton = new Button();
            startButton.Text = "开始使用";
            startButton.Font = headingFont;
            startButton.FlatStyle = FlatStyle.Flat;
            startButton.FlatAppearance.BorderSize = 0;
            startButton.BackColor = Color.FromArgb(31, 111, 235);
            startButton.ForeColor = Color.White;
            startButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(22, 74, 158);
            startButton.Cursor = Cursors.Hand;
            startButton.Size = new Size(112, 34);
            startButton.Location = new Point(footer.ClientSize.Width - 112 - 22, 16);
            startButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            startButton.DialogResult = DialogResult.OK;
            footer.Controls.Add(startButton);
            AcceptButton = startButton;

            Button cancelButton = new Button();
            cancelButton.Text = "暂不启动";
            cancelButton.Font = bodyFont;
            cancelButton.Size = new Size(92, 34);
            cancelButton.Location = new Point(footer.ClientSize.Width - 112 - 22 - 100, 16);
            cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cancelButton.DialogResult = DialogResult.Cancel;
            footer.Controls.Add(cancelButton);
            CancelButton = cancelButton;

            FlowLayoutPanel content = new FlowLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.FlowDirection = FlowDirection.TopDown;
            content.WrapContents = false;
            content.AutoScroll = true;
            content.Padding = new Padding(24, 18, 24, 10);
            content.BackColor = Color.White;
            Controls.Add(content);
            content.BringToFront();
            header.SendToBack();
            footer.SendToBack();

            AddBlock(content, "① 登录 token（只需一次）",
                "在「登录」页点「打开雷神官网」并登录，再点「复制命令」；浏览器按 F12 打开 Console，粘贴回车（显示 undefined 是正常的，token 已进剪贴板）；最后回软件粘贴并点「保存token」。");
            AddBlock(content, "② 开始游戏",
                "工具启动时若没有游戏，会先暂停计时。开始游戏前在「状态」页点「恢复加速」；想全自动就到「设置」勾选「游戏启动时自动恢复加速」并保存。");
            AddBlock(content, "③ 退出游戏",
                "所有游戏退出后等待 180 秒自动暂停。Steam 游戏自动识别；其他游戏在「设置 → 游戏规则」里填写进程名，添加后点「保存并应用」。");
            AddBlock(content, "④ 注意",
                "雷神彻底退出约 5 秒后，会先补一次暂停再自动关闭主程序（后台监听仍保留，下次启动雷神会自动拉起）。token 会过期，过期后重新获取；config.ini 里保存的是明文 token，请不要发给别人。");

            LinkLabel guideLink = new LinkLabel();
            guideLink.Text = "查看完整使用说明（含截图）";
            guideLink.Font = bodyFont;
            guideLink.AutoSize = true;
            guideLink.LinkColor = Color.FromArgb(31, 111, 235);
            guideLink.Margin = new Padding(3, 6, 3, 8);
            guideLink.LinkClicked += delegate(object sender, LinkLabelLinkClickedEventArgs e) { OpenGuide(); };
            content.Controls.Add(guideLink);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        private void AddBlock(FlowLayoutPanel panel, string heading, string body)
        {
            Label headingLabel = new Label();
            headingLabel.Text = heading;
            headingLabel.Font = headingFont;
            headingLabel.ForeColor = Color.FromArgb(16, 42, 67);
            headingLabel.AutoSize = true;
            headingLabel.Margin = new Padding(3, 6, 3, 2);
            panel.Controls.Add(headingLabel);

            Label bodyLabel = new Label();
            bodyLabel.Text = body;
            bodyLabel.Font = bodyFont;
            bodyLabel.ForeColor = Color.FromArgb(55, 65, 81);
            bodyLabel.AutoSize = true;
            bodyLabel.MaximumSize = new Size(540, 0);
            bodyLabel.Margin = new Padding(3, 0, 3, 10);
            panel.Controls.Add(bodyLabel);
        }

        private void OpenGuide()
        {
            try
            {
                string guidePath = Path.Combine(baseDir, "使用说明.html");
                if (!File.Exists(guidePath))
                {
                    MessageBox.Show("找不到使用说明文件。\n" + guidePath, "雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ProcessStartInfo info = new ProcessStartInfo(guidePath);
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                MessageBox.Show("打开使用说明失败：\n" + ex.Message, "雷神自动暂停", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
