using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;

namespace WarningApp
{
    public partial class MainForm : Form
    {
        private NotifyIcon notifyIcon = null!;
        private ContextMenuStrip contextMenuStrip = null!;
        private ToolStripMenuItem settingMenuItem = null!;
        private ToolStripMenuItem exitMenuItem = null!;
        private System.Windows.Forms.Timer warningTimer = null!;
        private SettingForm? settingForm;
        private WarningForm? warningForm;
        private PictureBox mainPictureBox = null!;
        
        private string iniFilePath = Path.Combine(Application.StartupPath, "settings.ini");
        private string imagePath = Path.Combine(Application.StartupPath, "main.png");
        
        public int IntervalMinutes { get; set; } = 50;
        public int RestSeconds { get; set; } = 60;
        
        // 结束休息的方式（长按 / 验证码 / 前 70% 禁止退出）
        public RestExitMode ExitMode { get; set; } = RestExitMode.LongPress;
        
        // 界面语言（跟随系统 / 中文 / 英文）
        public AppLanguage Language { get; set; } = AppLanguage.Auto;
        
        // INI文件操作API
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool WritePrivateProfileString(string lpAppName, string lpKeyName, string lpString, string lpFileName);
        
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetPrivateProfileString(string lpAppName, string lpKeyName, string lpDefault, System.Text.StringBuilder lpReturnedString, int nSize, string lpFileName);

        static MainForm()
        {
            if (Environment.OSVersion.Version.Major >= 10)
            {
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            }
        }

        public MainForm()
        {
            InitializeComponent();
            InitializeMainPicture();
            
            // 确保窗口在启动时不可见
            this.WindowState = FormWindowState.Minimized;
            this.ShowInTaskbar = false;
            this.Visible = false;
            
            InitializeNotifyIcon();
            LoadSettings();
            UiStrings.Apply(Language);
            ApplyLanguageTexts();
            InitializeTimer();
            this.Hide();
            
            // 显示启动提示
            notifyIcon.BalloonTipTitle = UiStrings.AppName;
            notifyIcon.BalloonTipText = UiStrings.StartedHint;
            notifyIcon.ShowBalloonTip(2000);
        }

        private void InitializeNotifyIcon()
        {
            notifyIcon = new NotifyIcon();
            notifyIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            notifyIcon.Visible = true;

            contextMenuStrip = new ContextMenuStrip();
            settingMenuItem = new ToolStripMenuItem();
            settingMenuItem.Click += SettingMenuItem_Click;
            exitMenuItem = new ToolStripMenuItem();
            exitMenuItem.Click += ExitMenuItem_Click;

            contextMenuStrip.Items.Add(settingMenuItem);
            contextMenuStrip.Items.Add(exitMenuItem);

            notifyIcon.ContextMenuStrip = contextMenuStrip;
            ApplyLanguageTexts();
        }
        
        // 语言切换后刷新窗口标题、托盘提示与菜单文案
        public void ApplyLanguageTexts()
        {
            this.Text = UiStrings.AppName;
            if (notifyIcon != null)
            {
                notifyIcon.Text = UiStrings.AppName;
            }
            if (settingMenuItem != null)
            {
                settingMenuItem.Text = UiStrings.MenuSettings;
            }
            if (exitMenuItem != null)
            {
                exitMenuItem.Text = UiStrings.MenuExit;
            }
        }
        
        private void InitializeMainPicture()
        {
            // 设置窗口大小为16:9比例
            this.Width = 800;
            this.Height = 450;
            this.StartPosition = FormStartPosition.CenterScreen;
            
            // 创建并配置PictureBox
            mainPictureBox = new PictureBox();
            mainPictureBox.Dock = DockStyle.Fill;
            mainPictureBox.SizeMode = PictureBoxSizeMode.StretchImage;
            
            // 加载图片
            if (File.Exists(imagePath))
            {
                try
                {
                    mainPictureBox.Image = Image.FromFile(imagePath);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("加载图片失败: " + ex.Message);
                }
            }
            
            this.Controls.Add(mainPictureBox);
        }

        private void SettingMenuItem_Click(object? sender, EventArgs e)
        {
            ShowSettings();
        }

        // 打开设置窗口（语言切换后会用它重新打开一次）
        public void ShowSettings()
        {
            if (settingForm == null || settingForm.IsDisposed)
            {
                settingForm = new SettingForm(this);
            }
            settingForm.Show();
            settingForm.Activate();
        }

        // 保存设置后给一个明确反馈，避免误以为设置没生效
        public void ShowSavedHint()
        {
            if (notifyIcon == null)
            {
                return;
            }
            notifyIcon.BalloonTipTitle = UiStrings.AppName;
            notifyIcon.BalloonTipText = UiStrings.SettingsSaved;
            notifyIcon.ShowBalloonTip(3000);
        }

        private void ExitMenuItem_Click(object? sender, EventArgs e)
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            warningTimer?.Dispose();
            Application.Exit();
        }
        
        private void ShowMenuItem_Click(object? sender, EventArgs e)
        {
            // 显示主界面
            this.WindowState = FormWindowState.Normal;
            this.ShowInTaskbar = true;
            this.Visible = true;
            this.Show();
            this.Activate();
        }

        private void InitializeTimer()
        {
            warningTimer = new System.Windows.Forms.Timer();
            warningTimer.Interval = IntervalMinutes * 60 * 1000;
            warningTimer.Tick += WarningTimer_Tick;
            warningTimer.Start();
        }

        private void WarningTimer_Tick(object? sender, EventArgs e)
        {
            // 每次都在所有显示器上创建新的警告窗口，确保倒计时从0开始
            if (warningForm != null && !warningForm.IsDisposed)
            {
                warningForm.Dispose();
            }

            WarningForm? primaryForm = null;
            foreach (Screen screen in Screen.AllScreens)
            {
                var form = new WarningForm(RestSeconds, this, screen.Bounds);
                if (screen.Primary)
                {
                    primaryForm = form;
                }
                else
                {
                    form.Show();
                }
            }

            if (primaryForm != null)
            {
                warningForm = primaryForm;
                primaryForm.ShowDialog();
                // 模态窗口 Close 后不会自动释放，立即 Dispose 以回收计时器/背景图等资源，
                // 并确保全局输入钩子已在窗口关闭时完成注销
                primaryForm.Dispose();
                if (warningForm == primaryForm)
                {
                    warningForm = null;
                }
            }
        }

        public void ResetTimer()
        {
            warningTimer.Stop();
            warningTimer.Interval = IntervalMinutes * 60 * 1000;
            warningTimer.Start();
        }
        
        private void LoadSettings()
        {
            if (File.Exists(iniFilePath))
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder(255);
                
                // 加载休息间隔
                GetPrivateProfileString("Settings", "IntervalMinutes", "50", sb, sb.Capacity, iniFilePath);
                if (int.TryParse(sb.ToString(), out int interval))
                {
                    IntervalMinutes = interval;
                }
                
                // 加载休息时长（单位：秒），兼容旧版以分钟存储的 RestMinutes
                GetPrivateProfileString("Settings", "RestSeconds", "", sb, sb.Capacity, iniFilePath);
                if (int.TryParse(sb.ToString(), out int restSeconds))
                {
                    RestSeconds = restSeconds;
                }
                else
                {
                    GetPrivateProfileString("Settings", "RestMinutes", "", sb, sb.Capacity, iniFilePath);
                    if (int.TryParse(sb.ToString(), out int restMinutes))
                    {
                        RestSeconds = restMinutes * 60;
                    }
                }
                
                // 加载退出方式，非法值回退为长按退出
                GetPrivateProfileString("Settings", "ExitMode", "0", sb, sb.Capacity, iniFilePath);
                if (int.TryParse(sb.ToString(), out int exitMode) && Enum.IsDefined(typeof(RestExitMode), exitMode))
                {
                    ExitMode = (RestExitMode)exitMode;
                }

                // 加载界面语言，未配置时跟随系统
                GetPrivateProfileString("Settings", "Language", "0", sb, sb.Capacity, iniFilePath);
                if (int.TryParse(sb.ToString(), out int language) && Enum.IsDefined(typeof(AppLanguage), language))
                {
                    Language = (AppLanguage)language;
                }
            }
        }
        
        public void SaveSettings()
        {
            WritePrivateProfileString("Settings", "IntervalMinutes", IntervalMinutes.ToString(), iniFilePath);
            WritePrivateProfileString("Settings", "RestSeconds", RestSeconds.ToString(), iniFilePath);
            WritePrivateProfileString("Settings", "ExitMode", ((int)ExitMode).ToString(), iniFilePath);
            WritePrivateProfileString("Settings", "Language", ((int)Language).ToString(), iniFilePath);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
            }
            base.OnFormClosing(e);
        }
        
        protected override void OnSizeChanged(EventArgs e)
        {
            // 最小化时隐藏主界面
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.Hide();
            }
            base.OnSizeChanged(e);
        }

        private System.ComponentModel.IContainer? components;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ShowInTaskbar = false;
        }
    }
}