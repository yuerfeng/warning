using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WarningApp
{
    public partial class WarningForm : Form
    {
        private int restSeconds;
        private int totalSeconds;
        private System.Windows.Forms.Timer countdownTimer = null!;
        private MainForm mainForm = null!;
        
        // 整屏自绘：背景压暗 + 呼吸光晕 + 漂浮光点 + 环形进度 + 大字倒计时
        private RestScreenPainter painter = null!;
        private System.Windows.Forms.Timer animationTimer = null!;
        private Stopwatch animationClock = null!;
        private string exitText = string.Empty;
        private bool exitHover;
        private bool exitLocked;
        private float holdProgress;
        
        // 休息提示语轮播（按当前界面语言取文案）
        private readonly string[] tips = UiStrings.Tips;
        private const int TipIntervalMilliseconds = 9000;
        private const int TipFadeMilliseconds = 700;
        private int tipIndex;
        private long tipShownAt;
        
        // 长按退出：按住退出按钮满 3 秒才结束休息
        private const int LongPressMilliseconds = 3000;
        private System.Windows.Forms.Timer? holdTimer;
        private DateTime holdStartTime;
        
        // 验证码退出：需输入面板上显示的 4 位数字
        private Panel captchaPanel = null!;
        private Label captchaTitleLabel = null!;
        private Label captchaCodeLabel = null!;
        private TextBox captchaTextBox = null!;
        private Label captchaHintLabel = null!;
        private string captchaCode = string.Empty;
        
        // 全局键盘/鼠标钩子相关
        private delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);
        
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]         private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);
        
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        
        // 全局鼠标钩子相关
        private const int WH_MOUSE_LL = 14;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_MOUSEWHEEL = 0x020A;
        
        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public Point pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }
        
        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }
        
        public WarningForm(int restSeconds, MainForm mainForm, Rectangle screenBounds)
        {
            InitializeComponent();
            this.mainForm = mainForm;
            this.totalSeconds = restSeconds;
            this.restSeconds = this.totalSeconds;
            this.DoubleBuffered = true;
            this.Bounds = screenBounds;
            painter = new RestScreenPainter(Path.Combine(Application.StartupPath, "main.png"));
            InitializeCaptchaPanel();
            InitializeAnimation();
            UpdateExitText();
            InitializeTimer();
            
            // 全局输入屏蔽（多显示器时所有提醒窗口共享同一套钩子）
            InputBlocker.Register(this);
        }

        private void InitializeTimer()
        {
            countdownTimer = new System.Windows.Forms.Timer();
            countdownTimer.Interval = 1000;
            countdownTimer.Tick += CountdownTimer_Tick;
            countdownTimer.Start();
        }
        
        private void InitializeAnimation()
        {
            animationClock = Stopwatch.StartNew();
            animationTimer = new System.Windows.Forms.Timer();
            animationTimer.Interval = 33;   // 约 30fps，动效顺滑且不吃 CPU
            animationTimer.Tick += AnimationTimer_Tick;
            animationTimer.Start();
        }
        
        private void AnimationTimer_Tick(object? sender, EventArgs e)
        {
            if (animationClock.ElapsedMilliseconds - tipShownAt >= TipIntervalMilliseconds)
            {
                tipIndex = (tipIndex + 1) % tips.Length;
                tipShownAt = animationClock.ElapsedMilliseconds;
            }
            Invalidate();
        }
        
        // 提示语淡入淡出，尽量避免文字硬切
        private float CurrentTipAlpha()
        {
            long elapsed = animationClock.ElapsedMilliseconds - tipShownAt;
            if (elapsed < TipFadeMilliseconds)
            {
                return elapsed / (float)TipFadeMilliseconds;
            }
            long remain = TipIntervalMilliseconds - elapsed;
            if (remain < TipFadeMilliseconds)
            {
                return Math.Max(0f, remain / (float)TipFadeMilliseconds);
            }
            return 1f;
        }

        private void CountdownTimer_Tick(object? sender, EventArgs e)
        {
            restSeconds--;
            UpdateExitText();
            Invalidate();
            
            if (restSeconds <= 0)
            {
                countdownTimer.Stop();
                this.Close();
            }
        }

        // 根据退出方式更新按钮文案（前 70% 模式下列出解锁倒计时）
        private void UpdateExitText()
        {
            switch (mainForm.ExitMode)
            {
                case RestExitMode.Captcha:
                    exitLocked = false;
                    exitText = UiStrings.ExitNeedCode;
                    break;
                case RestExitMode.TimeGate:
                    int lockedSeconds = ExitUnlockElapsedSeconds - (totalSeconds - restSeconds);
                    exitLocked = lockedSeconds > 0;
                    exitText = lockedSeconds > 0
                        ? string.Format(UiStrings.ExitEarlyFormat, FormatTime(lockedSeconds))
                        : UiStrings.ExitEarly;
                    break;
                default:
                    exitLocked = false;
                    exitText = UiStrings.ExitHold;
                    break;
            }
        }

        private static string FormatTime(int seconds)
        {
            if (seconds >= 3600)
            {
                return $"{seconds / 3600:00}:{seconds % 3600 / 60:00}:{seconds % 60:00}";
            }
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        // 退出按钮为自绘区域，点击由窗体自己分发
        private void OnExitButtonClicked()
        {
            switch (mainForm.ExitMode)
            {
                case RestExitMode.Captcha:
                    ShowCaptchaPanel();
                    break;
                case RestExitMode.TimeGate:
                    if (IsExitUnlocked())
                    {
                        EndRest();
                    }
                    break;
                default:
                    StartHold();
                    break;
            }
        }
        
        // 真正结束本次休息：停止倒计时并关闭所有显示器上的提醒窗口
        private void EndRest()
        {
            countdownTimer.Stop();
            CancelHold(false);
            InputBlocker.CloseAll();
        }
        
        // 前 70% 休息时间不允许退出
        private int ExitUnlockElapsedSeconds => (int)(totalSeconds * 0.7);
        
        private bool IsExitUnlocked()
        {
            return totalSeconds - restSeconds >= ExitUnlockElapsedSeconds;
        }
        
        private void StartHold()
        {
            if (holdTimer != null)
            {
                return;
            }
            holdStartTime = DateTime.UtcNow;
            holdTimer = new System.Windows.Forms.Timer();
            holdTimer.Interval = 50;
            holdTimer.Tick += HoldTimer_Tick;
            holdTimer.Start();
        }
        
        private void HoldTimer_Tick(object? sender, EventArgs e)
        {
            double progress = (DateTime.UtcNow - holdStartTime).TotalMilliseconds / LongPressMilliseconds;
            if (progress >= 1)
            {
                holdProgress = 1f;
                EndRest();
                return;
            }
            holdProgress = (float)progress;
            Invalidate();
        }
        
        // 松开/移出按钮时清零长按进度
        private void CancelHold(bool resetProgress)
        {
            if (holdTimer != null)
            {
                holdTimer.Stop();
                holdTimer.Dispose();
                holdTimer = null;
            }
            if (resetProgress && holdProgress != 0f)
            {
                holdProgress = 0f;
                Invalidate();
            }
        }
        
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (painter == null || animationClock == null)
            {
                return;
            }
            var frame = new RestScreenFrame
            {
                Clock = animationClock.Elapsed,
                RemainingSeconds = restSeconds,
                TotalSeconds = totalSeconds,
                ExitText = exitText,
                ExitHover = exitHover,
                ExitLocked = exitLocked,
                HoldProgress = holdProgress,
                Tip = tips[tipIndex],
                TipAlpha = CurrentTipAlpha(),
                Title = UiStrings.RestTitle
            };
            painter.Draw(e.Graphics, ClientSize, frame);
        }
        
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 整屏自绘，背景由 RestScreenPainter 一次画完，避免闪烁
        }
        
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }
        
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hover = RestScreenPainter.ExitButtonBounds(ClientSize).Contains(e.Location);
            if (hover != exitHover)
            {
                exitHover = hover;
                Cursor = hover ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            if (holdTimer != null && !hover)
            {
                CancelHold(true);
            }
        }
        
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (exitHover)
            {
                exitHover = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
            if (holdTimer != null)
            {
                CancelHold(true);
            }
        }
        
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !RestScreenPainter.ExitButtonBounds(ClientSize).Contains(e.Location))
            {
                return;
            }
            OnExitButtonClicked();
        }
        
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                CancelHold(true);
            }
        }
        
        // 退出按钮的屏幕矩形（按钮为自绘，命中判断交给输入钩子）
        internal Rectangle GetExitButtonScreenRect()
        {
            return RectangleToScreen(RestScreenPainter.ExitButtonBounds(ClientSize));
        }
        
        private static GraphicsPath RoundedPath(Rectangle rect, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
        
        private void InitializeCaptchaPanel()
        {
            captchaPanel = new Panel();
            captchaPanel.BackColor = Color.FromArgb(30, 34, 42);
            captchaPanel.Size = new Size(380, 170);
            captchaPanel.Visible = false;
            // 圆角外框，与新界面风格保持一致
            using (GraphicsPath rounded = RoundedPath(new Rectangle(0, 0, captchaPanel.Width, captchaPanel.Height), 14f))
            {
                captchaPanel.Region = new Region(rounded);
            }
            
            captchaTitleLabel = new Label();
            captchaTitleLabel.ForeColor = Color.White;
            captchaTitleLabel.Font = new Font(UiStrings.BodyFont, 11F);
            captchaTitleLabel.Text = UiStrings.CaptchaTitle;
            captchaTitleLabel.TextAlign = ContentAlignment.MiddleCenter;
            captchaTitleLabel.Location = new Point(0, 12);
            captchaTitleLabel.Size = new Size(380, 26);
            
            captchaCodeLabel = new Label();
            captchaCodeLabel.ForeColor = Color.FromArgb(255, 220, 120);
            captchaCodeLabel.Font = new Font("Consolas", 26F, FontStyle.Bold);
            captchaCodeLabel.TextAlign = ContentAlignment.MiddleCenter;
            captchaCodeLabel.Location = new Point(0, 40);
            captchaCodeLabel.Size = new Size(380, 46);
            
            captchaTextBox = new TextBox();
            captchaTextBox.MaxLength = 4;
            captchaTextBox.ReadOnly = true;
            captchaTextBox.Font = new Font("Consolas", 16F);
            captchaTextBox.TextAlign = HorizontalAlignment.Center;
            captchaTextBox.BackColor = Color.FromArgb(70, 70, 70);
            captchaTextBox.ForeColor = Color.White;
            captchaTextBox.BorderStyle = BorderStyle.FixedSingle;
            captchaTextBox.Location = new Point(110, 92);
            captchaTextBox.Size = new Size(160, 30);
            
            captchaHintLabel = new Label();
            captchaHintLabel.ForeColor = Color.FromArgb(200, 200, 200);
            captchaHintLabel.Font = new Font(UiStrings.BodyFont, 9F);
            captchaHintLabel.Text = UiStrings.CaptchaHint;
            captchaHintLabel.TextAlign = ContentAlignment.MiddleCenter;
            captchaHintLabel.Location = new Point(0, 132);
            captchaHintLabel.Size = new Size(380, 24);
            
            captchaPanel.Controls.Add(captchaTitleLabel);
            captchaPanel.Controls.Add(captchaCodeLabel);
            captchaPanel.Controls.Add(captchaTextBox);
            captchaPanel.Controls.Add(captchaHintLabel);
            Controls.Add(captchaPanel);
        }
        
        private void ShowCaptchaPanel()
        {
            if (captchaPanel.Visible)
            {
                return;
            }
            RefreshCaptchaCode();
            captchaTextBox.Clear();
            captchaHintLabel.Text = UiStrings.CaptchaHint;
            captchaPanel.Left = (ClientSize.Width - captchaPanel.Width) / 2;
            captchaPanel.Top = (ClientSize.Height - captchaPanel.Height) / 2;
            captchaPanel.Visible = true;
            captchaPanel.BringToFront();
            // 鼠标此时离开按钮区域，清掉悬停高亮
            exitHover = false;
            Cursor = Cursors.Default;
        }
        
        private void RefreshCaptchaCode()
        {
            captchaCode = Random.Shared.Next(1000, 10000).ToString();
            captchaCodeLabel.Text = captchaCode;
        }
        
        // 由全局钩子直接投递验证码按键，不依赖窗口焦点，输入也不会泄漏到其他程序
        internal void PostCaptchaKey(uint vkCode)
        {
            if (!IsHandleCreated)
            {
                return;
            }
            // 异步投递，避免在钩子回调内直接关闭窗口
            BeginInvoke(new Action<uint>(HandleCaptchaKey), vkCode);
        }
        
        private void HandleCaptchaKey(uint vkCode)
        {
            if (IsDisposed || !IsCaptchaInputVisible)
            {
                return;
            }
            if (vkCode >= 0x30 && vkCode <= 0x39)
            {
                if (captchaTextBox.Text.Length < 4)
                {
                    captchaTextBox.Text += (char)vkCode;
                }
            }
            else if (vkCode >= 0x60 && vkCode <= 0x69)
            {
                if (captchaTextBox.Text.Length < 4)
                {
                    captchaTextBox.Text += (char)('0' + (vkCode - 0x60));
                }
            }
            else if (vkCode == 0x08)
            {
                if (captchaTextBox.Text.Length > 0)
                {
                    captchaTextBox.Text = captchaTextBox.Text[..^1];
                }
            }
            else if (vkCode == 0x0D)
            {
                VerifyCaptcha();
            }
        }
        
        private void VerifyCaptcha()
        {
            if (captchaTextBox.Text.Trim() == captchaCode)
            {
                EndRest();
                return;
            }
            RefreshCaptchaCode();
            captchaTextBox.Clear();
            captchaHintLabel.Text = UiStrings.CaptchaWrong;
        }
        
        // 验证码面板是否正在等待输入（钩子据此放行数字键）
        internal bool IsCaptchaInputVisible => captchaPanel != null && captchaPanel.Visible;
        
        // 验证码面板的屏幕矩形（钩子据此放行该区域的鼠标点击）
        internal Rectangle? GetCaptchaScreenRect()
        {
            if (captchaPanel == null || !captchaPanel.Visible || !captchaPanel.IsHandleCreated)
            {
                return null;
            }
            return captchaPanel.RectangleToScreen(captchaPanel.ClientRectangle);
        }

        private System.ComponentModel.IContainer? components;

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // 关键：窗口一经关闭必须立即注销全局钩子。
            // 主显示器窗口以 ShowDialog() 显示，模态窗口 Close() 后不会自动 Dispose()，
            // 若仅在 Dispose 中注销，关闭后钩子会一直拦截全部键盘/鼠标输入，导致系统无法操作
            countdownTimer?.Stop();
            holdTimer?.Stop();
            animationTimer?.Stop();
            InputBlocker.Unregister(this);
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            countdownTimer?.Dispose();
            holdTimer?.Dispose();
            animationTimer?.Dispose();
            animationClock?.Stop();
            painter?.Dispose();
            // 兜底：未经过 FormClosed 直接被 Dispose 时同样注销；
            // 所有提醒窗口都注销后将自动卸载全局钩子
            InputBlocker.Unregister(this);
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.SuspendLayout();
            // 
            // WarningForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.ControlBox = false;
            this.DoubleBuffered = true;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "WarningForm";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            this.Text = "WarningForm";
            this.TopMost = true;
            this.ResumeLayout(false);
        }
        
        // 全局输入拦截器：屏蔽键盘与鼠标点击（仅放行“退出按钮”与验证码面板），多显示器时所有提醒窗口共享同一套钩子
        private static class InputBlocker
        {
            private static IntPtr keyboardHookId = IntPtr.Zero;
            private static IntPtr mouseHookId = IntPtr.Zero;
            private static LowLevelHookProc? keyboardProc;
            private static LowLevelHookProc? mouseProc;
            private static readonly List<WarningForm> activeForms = new List<WarningForm>();

            public static void Register(WarningForm form)
            {
                activeForms.Add(form);
                if (activeForms.Count == 1)
                {
                    InstallHooks();
                }
            }

            public static void Unregister(WarningForm form)
            {
                if (activeForms.Remove(form) && activeForms.Count == 0)
                {
                    UninstallHooks();
                }
            }

            public static void CloseAll()
            {
                foreach (WarningForm form in activeForms.ToArray())
                {
                    if (!form.IsDisposed)
                    {
                        form.Close();
                    }
                }
            }

            private static void InstallHooks()
            {
                keyboardProc = KeyboardHookCallback;
                keyboardHookId = SetHook(WH_KEYBOARD_LL, keyboardProc);
                mouseProc = MouseHookCallback;
                mouseHookId = SetHook(WH_MOUSE_LL, mouseProc);
            }

            private static void UninstallHooks()
            {
                if (keyboardHookId != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(keyboardHookId);
                    keyboardHookId = IntPtr.Zero;
                }
                if (mouseHookId != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(mouseHookId);
                    mouseHookId = IntPtr.Zero;
                }
            }

            private static IntPtr SetHook(int idHook, LowLevelHookProc proc)
            {
                using (Process curProcess = Process.GetCurrentProcess())
                using (ProcessModule curModule = curProcess.MainModule!)
                {
                    return SetWindowsHookEx(idHook, proc, GetModuleHandle(curModule.ModuleName), 0);
                }
            }

            private static IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
            {
                if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_KEYUP ||
                                   wParam == (IntPtr)WM_SYSKEYDOWN || wParam == (IntPtr)WM_SYSKEYUP))
                {
                    // 验证码面板打开时，数字键/退格/回车由钩子直接投递给面板，
                    // 不依赖窗口焦点，也不放行给其他程序；其余按键一律屏蔽
                    if (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN)
                    {
                        WarningForm? captchaForm = FindCaptchaForm();
                        if (captchaForm != null && IsCaptchaInputKey(lParam, out uint vkCode))
                        {
                            captchaForm.PostCaptchaKey(vkCode);
                        }
                    }
                    return (IntPtr)1;
                }
                return CallNextHookEx(keyboardHookId, nCode, wParam, lParam);
            }
            
            private static WarningForm? FindCaptchaForm()
            {
                foreach (WarningForm form in activeForms)
                {
                    if (!form.IsDisposed && form.IsHandleCreated && form.Visible && form.IsCaptchaInputVisible)
                    {
                        return form;
                    }
                }
                return null;
            }
            
            private static bool IsCaptchaInputKey(IntPtr lParam, out uint vkCode)
            {
                vkCode = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam).vkCode;
                bool isDigit = (vkCode >= 0x30 && vkCode <= 0x39) || (vkCode >= 0x60 && vkCode <= 0x69);
                return isDigit || vkCode == 0x08 || vkCode == 0x0D;
            }

            private static IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
            {
                if (nCode >= 0)
                {
                    int msg = wParam.ToInt32();
                    if (msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP ||
                        msg == WM_MBUTTONDOWN || msg == WM_MBUTTONUP ||
                        msg == WM_MOUSEWHEEL)
                    {
                        // 屏蔽右键、中键与滚轮
                        return (IntPtr)1;
                    }
                    if (msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP)
                    {
                        // 仅放行“退出按钮”与验证码面板区域，其余位置一律屏蔽
                        if (IsOverInteractiveArea(lParam))
                        {
                            return CallNextHookEx(mouseHookId, nCode, wParam, lParam);
                        }
                        return (IntPtr)1;
                    }
                }
                return CallNextHookEx(mouseHookId, nCode, wParam, lParam);
            }

            private static bool IsOverInteractiveArea(IntPtr lParam)
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                foreach (WarningForm form in activeForms)
                {
                    // 已释放、句柄已销毁或不可见的窗口不再参与点击放行判断
                    if (form.IsDisposed || !form.IsHandleCreated || !form.Visible)
                    {
                        continue;
                    }
                    var buttonRect = form.GetExitButtonScreenRect();
                    if (buttonRect.Contains(data.pt))
                    {
                        return true;
                    }
                    // 验证码面板区域，便于用鼠标点入输入框
                    var captchaRect = form.GetCaptchaScreenRect();
                    if (captchaRect.HasValue && captchaRect.Value.Contains(data.pt))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

    }
}