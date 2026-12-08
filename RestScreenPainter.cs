using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace WarningApp
{
    // 一帧的绘制输入
    public struct RestScreenFrame
    {
        public TimeSpan Clock;          // 动画时钟，驱动光晕呼吸与光点漂移
        public int RemainingSeconds;
        public int TotalSeconds;
        public string ExitText;
        public bool ExitHover;
        public bool ExitLocked;
        public float HoldProgress;      // 0~1，长按退出时的填充进度
        public string Tip;
        public float TipAlpha;          // 0~1，提示语淡入淡出
        public string Title;            // 圆环上方的标题（按界面语言）
    }

    // 休息界面整屏自绘：背景压暗 + 渐晕 + 呼吸光晕 + 漂浮光点 + 环形进度 + 大字倒计时 + 提示语
    public sealed class RestScreenPainter : IDisposable
    {
        private sealed class Particle
        {
            public float X;             // 0~1 归一化横向位置
            public float Y0;            // 0~1 归一化起始纵向位置
            public float Speed;         // 每秒上升的归一化高度
            public float Sway;          // 横向摆动幅度（归一化宽度）
            public float SwaySpeed;
            public float Phase;
            public float Radius;
            public SolidBrush Brush = null!;
        }

        private const int ParticleCount = 54;

        // 逐字符绘制时用固定格式，MeasureTrailingSpaces 保证英文字符串里的空格不被吞掉
        private static readonly StringFormat Typographic = CreateTypographicFormat();

        private readonly string imagePath;
        private readonly Particle[] particles;
        private readonly string countdownFamily;
        private readonly string uiFamily;

        private Image? photo;
        private Bitmap? backgroundLayer;
        private Bitmap? glowLayer;
        private Size cachedSize;

        private Font? countdownFont;
        private Font? countdownFontCompact;
        private Font? titleFont;
        private Font? tipFont;
        private Font? buttonFont;

        public RestScreenPainter(string imagePath)
        {
            this.imagePath = imagePath;
            // 字体按当前界面语言选择：中文用雅黑，英文用 Segoe UI
            this.countdownFamily = UiStrings.DisplayFont;
            this.uiFamily = UiStrings.BodyFont;
            this.particles = CreateParticles();
            this.glowLayer = CreateGlowLayer();
        }

        // 退出按钮的位置（同时用于输入钩子放行点击的命中判断）
        public static Rectangle ExitButtonBounds(Size size)
        {
            int width = Math.Clamp((int)(size.Width * 0.16), 190, 360);
            int height = Math.Clamp((int)(size.Height * 0.043), 38, 62);
            int margin = Math.Clamp((int)(size.Width * 0.022), 14, 64);
            return new Rectangle(size.Width - margin - width, margin, width, height);
        }

        public void Draw(Graphics g, Size size, RestScreenFrame frame)
        {
            if (size.Width <= 0 || size.Height <= 0)
            {
                return;
            }
            if (backgroundLayer == null || cachedSize != size)
            {
                BuildLayers(size);
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            g.DrawImage(backgroundLayer!, new Rectangle(0, 0, size.Width, size.Height));

            float clock = (float)frame.Clock.TotalSeconds;
            float cx = size.Width / 2f;
            float cy = size.Height * 0.46f;
            float radius = Math.Min(size.Width, size.Height) * 0.155f;

            DrawGlow(g, cx, cy, radius, clock);
            DrawParticles(g, size, clock);
            DrawOrbit(g, cx, cy, radius, clock);
            DrawRing(g, cx, cy, radius, frame);
            DrawCountdown(g, cx, cy, frame);
            DrawTitle(g, cx, cy, radius, size, frame);
            DrawTip(g, cx, cy, radius, size, frame);
            DrawBottomProgress(g, size, frame);
            DrawExitButton(g, size, frame);
        }

        public void Dispose()
        {
            foreach (Particle p in particles)
            {
                p.Brush.Dispose();
            }
            DisposeLayers();
            glowLayer?.Dispose();
            glowLayer = null;
        }

        private static Particle[] CreateParticles()
        {
            // 固定种子，保证每次休息的光点分布一致、可复现
            var random = new Random(20260601);
            var list = new Particle[ParticleCount];
            for (int i = 0; i < list.Length; i++)
            {
                float alpha = 0.10f + (float)random.NextDouble() * 0.30f;
                list[i] = new Particle
                {
                    X = (float)random.NextDouble(),
                    Y0 = (float)random.NextDouble(),
                    Speed = 0.004f + (float)random.NextDouble() * 0.020f,
                    Sway = 0.002f + (float)random.NextDouble() * 0.010f,
                    SwaySpeed = 0.20f + (float)random.NextDouble() * 0.60f,
                    Phase = (float)(random.NextDouble() * Math.PI * 2),
                    Radius = 1.2f + (float)random.NextDouble() * 2.6f,
                    Brush = new SolidBrush(Color.FromArgb((int)(alpha * 255), 255, 255, 255))
                };
            }
            return list;
        }

        private static Bitmap CreateGlowLayer()
        {
            const int size = 512;
            var bitmap = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bitmap))
            using (var path = new GraphicsPath())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                path.AddEllipse(0, 0, size - 1, size - 1);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = Color.FromArgb(190, 255, 255, 255);
                    brush.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                    brush.FocusScales = new PointF(0.18f, 0.18f);
                    g.FillPath(brush, path);
                }
            }
            return bitmap;
        }

        private void BuildLayers(Size size)
        {
            DisposeLayers();
            cachedSize = size;

            LoadPhoto();

            backgroundLayer = new Bitmap(size.Width, size.Height);
            using (var g = Graphics.FromImage(backgroundLayer))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                if (photo != null)
                {
                    // 等比铺满，居中裁切，避免拉伸变形
                    float scale = Math.Max((float)size.Width / photo.Width, (float)size.Height / photo.Height);
                    int w = (int)Math.Ceiling(photo.Width * scale);
                    int h = (int)Math.Ceiling(photo.Height * scale);
                    g.DrawImage(photo, new Rectangle((size.Width - w) / 2, (size.Height - h) / 2, w, h));
                }
                else
                {
                    using (var brush = new LinearGradientBrush(
                        new Rectangle(0, 0, size.Width, size.Height),
                        Color.FromArgb(40, 46, 70), Color.FromArgb(8, 10, 18), 65f))
                    {
                        g.FillRectangle(brush, 0, 0, size.Width, size.Height);
                    }
                }

                // 整体压暗，保证文字可读
                using (var brush = new LinearGradientBrush(
                    new Rectangle(0, 0, size.Width, size.Height),
                    Color.FromArgb(112, 8, 10, 16), Color.FromArgb(150, 3, 5, 10), 90f))
                {
                    g.FillRectangle(brush, 0, 0, size.Width, size.Height);
                }

                // 四周渐晕，让画面聚焦在中间
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(
                        -size.Width * 0.22f, -size.Height * 0.32f,
                        size.Width * 1.44f, size.Height * 1.64f);
                    using (var brush = new PathGradientBrush(path))
                    {
                        brush.CenterColor = Color.FromArgb(0, 0, 0, 0);
                        brush.SurroundColors = new[] { Color.FromArgb(168, 0, 0, 0) };
                        g.FillRectangle(brush, 0, 0, size.Width, size.Height);
                    }
                }
            }

            float radius = Math.Min(size.Width, size.Height) * 0.155f;
            float countdownPx = Math.Clamp(radius * 0.52f, 22f, 210f);
            countdownFont = new Font(countdownFamily, countdownPx, FontStyle.Regular, GraphicsUnit.Pixel);
            // 时长可能超过 1 小时（01:00:00），用更小的字号保证不越出圆环
            countdownFontCompact = new Font(countdownFamily, countdownPx * 0.7f, FontStyle.Regular, GraphicsUnit.Pixel);
            titleFont = new Font(uiFamily, Math.Clamp(size.Height * 0.023f, 14f, 46f), FontStyle.Regular, GraphicsUnit.Pixel);
            tipFont = new Font(uiFamily, Math.Clamp(size.Height * 0.023f, 14f, 46f), FontStyle.Regular, GraphicsUnit.Pixel);
            buttonFont = new Font(uiFamily, Math.Clamp(size.Height * 0.019f, 13f, 32f), FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private void LoadPhoto()
        {
            if (photo != null || !File.Exists(imagePath))
            {
                return;
            }
            try
            {
                using (var source = Image.FromFile(imagePath))
                {
                    photo = new Bitmap(source);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("加载图片失败: " + ex.Message);
            }
        }

        private void DisposeLayers()
        {
            backgroundLayer?.Dispose();
            backgroundLayer = null;
            countdownFont?.Dispose();
            countdownFont = null;
            countdownFontCompact?.Dispose();
            countdownFontCompact = null;
            titleFont?.Dispose();
            titleFont = null;
            tipFont?.Dispose();
            tipFont = null;
            buttonFont?.Dispose();
            buttonFont = null;
        }

        private void DrawGlow(Graphics g, float cx, float cy, float radius, float clock)
        {
            if (glowLayer == null)
            {
                return;
            }
            // 9 秒一个呼吸周期：光晕随之缓慢放大、变亮
            float breath = (float)Math.Sin(clock * Math.PI * 2 / 9.0);
            float scale = 1.0f + 0.05f * breath;
            float alpha = Math.Clamp(0.30f + 0.10f * breath, 0.08f, 0.58f);
            float r = radius * 3.1f * scale;
            var dest = Rectangle.Round(RectangleF.FromLTRB(cx - r, cy - r, cx + r, cy + r));
            using (var attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
                g.DrawImage(glowLayer, dest, 0, 0, glowLayer.Width, glowLayer.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        private void DrawParticles(Graphics g, Size size, float clock)
        {
            foreach (Particle p in particles)
            {
                float y = Wrap01(p.Y0 - p.Speed * clock) * size.Height;
                float x = (p.X + (float)Math.Sin(clock * p.SwaySpeed + p.Phase) * p.Sway) * size.Width;
                g.FillEllipse(p.Brush, x - p.Radius, y - p.Radius, p.Radius * 2f, p.Radius * 2f);
            }
        }

        private static float Wrap01(float value)
        {
            value %= 1f;
            return value < 0f ? value + 1f : value;
        }
        
        // 缓慢环绕的光点，给静止画面一点“运行感”
        private static void DrawOrbit(Graphics g, float cx, float cy, float radius, float clock)
        {
            float orbitRadius = radius * 1.28f;
            var rect = new RectangleF(cx - orbitRadius, cy - orbitRadius, orbitRadius * 2f, orbitRadius * 2f);
            using (var pen = new Pen(Color.FromArgb(16, 255, 255, 255), 1f))
            {
                g.DrawEllipse(pen, rect);
            }
            
            double angle = clock * 0.45;   // 约 14 秒一圈
            float x = cx + orbitRadius * (float)Math.Cos(angle);
            float y = cy + orbitRadius * (float)Math.Sin(angle);
            using (var halo = new SolidBrush(Color.FromArgb(58, 255, 255, 255)))
            {
                g.FillEllipse(halo, x - 6.5f, y - 6.5f, 13f, 13f);
            }
            using (var core = new SolidBrush(Color.FromArgb(232, 255, 255, 255)))
            {
                g.FillEllipse(core, x - 2.2f, y - 2.2f, 4.4f, 4.4f);
            }
        }

        private static void DrawRing(Graphics g, float cx, float cy, float radius, RestScreenFrame frame)
        {
            float thickness = Math.Clamp(radius * 0.045f, 3f, 11f);
            var rect = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (var track = new Pen(Color.FromArgb(26, 255, 255, 255), thickness))
            {
                g.DrawEllipse(track, rect);
            }

            float sweep = 360f * ProgressOf(frame);
            if (sweep <= 0.2f)
            {
                return;
            }
            using (var glow = new Pen(Color.FromArgb(26, 255, 255, 255), thickness * 3.4f))
            using (var glowInner = new Pen(Color.FromArgb(64, 255, 255, 255), thickness * 1.9f))
            using (var main = new Pen(Color.FromArgb(238, 255, 255, 255), thickness)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            })
            {
                g.DrawArc(glow, rect, -90f, sweep);
                g.DrawArc(glowInner, rect, -90f, sweep);
                g.DrawArc(main, rect, -90f, sweep);
            }
        }

        private void DrawCountdown(Graphics g, float cx, float cy, RestScreenFrame frame)
        {
            string text = FormatTime(frame.RemainingSeconds);
            Font font = (text.Length > 5 ? countdownFontCompact : countdownFont) ?? countdownFont!;
            float tracking = font.Size * 0.07f;

            float width = 0f;
            var widths = new float[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                widths[i] = MeasureChar(g, text[i].ToString(), font);
                width += widths[i];
            }
            width += tracking * Math.Max(0, text.Length - 1);

            float height = font.GetHeight(g);
            float x = cx - width / 2f;
            float y = cy - height / 2f;
            StringFormat format = Typographic;

            using (var shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
            using (var brush = new SolidBrush(Color.FromArgb(246, 255, 255, 255)))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    g.DrawString(text[i].ToString(), font, shadow, x + 1.5f, y + 2.5f, format);
                    g.DrawString(text[i].ToString(), font, brush, x, y, format);
                    x += widths[i] + tracking;
                }
            }
        }

        private void DrawTitle(Graphics g, float cx, float cy, float radius, Size size, RestScreenFrame frame)
        {
            if (titleFont == null || string.IsNullOrEmpty(frame.Title))
            {
                return;
            }
            float y = cy - radius - size.Height * 0.062f;
            // 拉丁字母字距不能像汉字放那么开
            float tracking = UiStrings.IsEnglish ? size.Height * 0.0028f : size.Height * 0.008f;
            DrawTracked(g, frame.Title, titleFont, tracking, Color.FromArgb(190, 255, 255, 255), cx, y);
        }

        private void DrawTip(Graphics g, float cx, float cy, float radius, Size size, RestScreenFrame frame)
        {
            if (tipFont == null || frame.TipAlpha <= 0.01f || string.IsNullOrEmpty(frame.Tip))
            {
                return;
            }
            int alpha = (int)Math.Clamp(210f * frame.TipAlpha, 0f, 255f);
            float y = cy + radius + size.Height * 0.062f;
            float tracking = UiStrings.IsEnglish ? size.Height * 0.0012f : size.Height * 0.0025f;
            DrawTracked(g, frame.Tip, tipFont, tracking, Color.FromArgb(alpha, 235, 238, 242), cx, y);
        }

        private void DrawBottomProgress(Graphics g, Size size, RestScreenFrame frame)
        {
            int height = Math.Max(3, (int)(size.Height * 0.004f));
            int top = size.Height - height;
            using (var track = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
            {
                g.FillRectangle(track, 0, top, size.Width, height);
            }

            int width = (int)(size.Width * ProgressOf(frame));
            if (width <= 0)
            {
                return;
            }
            using (var brush = new LinearGradientBrush(
                new Rectangle(0, top, size.Width, height),
                Color.FromArgb(80, 255, 255, 255), Color.FromArgb(205, 255, 255, 255), 0f))
            {
                g.FillRectangle(brush, 0, top, width, height);
            }
        }

        private void DrawExitButton(Graphics g, Size size, RestScreenFrame frame)
        {
            Rectangle rect = ExitButtonBounds(size);
            using (var path = RoundedRect(rect, Math.Min(rect.Height * 0.42f, 16f)))
            {
                int fillAlpha = frame.ExitLocked ? 8 : (frame.ExitHover ? 30 : 14);
                using (var fill = new SolidBrush(Color.FromArgb(fillAlpha, 255, 255, 255)))
                {
                    g.FillPath(fill, path);
                }

                if (frame.HoldProgress > 0f)
                {
                    GraphicsState state = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    int fillHeight = (int)(rect.Height * Math.Clamp(frame.HoldProgress, 0f, 1f));
                    using (var hold = new SolidBrush(Color.FromArgb(140, 110, 200, 255)))
                    {
                        g.FillRectangle(hold, rect.X, rect.Bottom - fillHeight, rect.Width, fillHeight);
                    }
                    g.Restore(state);
                }

                int borderAlpha = frame.ExitLocked ? 38 : (frame.ExitHover ? 120 : 72);
                using (var pen = new Pen(Color.FromArgb(borderAlpha, 255, 255, 255), 1.4f))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (buttonFont == null || string.IsNullOrEmpty(frame.ExitText))
            {
                return;
            }
            int textAlpha = frame.ExitLocked ? 96 : (frame.ExitHover ? 248 : 208);
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var brush = new SolidBrush(Color.FromArgb(textAlpha, 255, 255, 255)))
            {
                g.DrawString(frame.ExitText, buttonFont, brush, rect, format);
            }
        }

        // 带字间距的居中绘制，大字号时更透气
        private static void DrawTracked(Graphics g, string text, Font font, float tracking, Color color, float centerX, float centerY)
        {
            float width = 0f;
            var widths = new float[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                widths[i] = MeasureChar(g, text[i].ToString(), font);
                width += widths[i];
            }
            width += tracking * Math.Max(0, text.Length - 1);

            float height = font.GetHeight(g);
            float x = centerX - width / 2f;
            float y = centerY - height / 2f;
            StringFormat format = Typographic;

            using (var shadow = new SolidBrush(Color.FromArgb((int)(color.A * 0.45f), 0, 0, 0)))
            using (var brush = new SolidBrush(color))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    g.DrawString(text[i].ToString(), font, shadow, x + 1.2f, y + 2f, format);
                    g.DrawString(text[i].ToString(), font, brush, x, y, format);
                    x += widths[i] + tracking;
                }
            }
        }

        private static float MeasureChar(Graphics g, string text, Font font)
        {
            return g.MeasureString(text, font, new SizeF(4000f, 4000f), Typographic).Width;
        }

        private static StringFormat CreateTypographicFormat()
        {
            return new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces
            };
        }

        private static GraphicsPath RoundedRect(Rectangle rect, float radius)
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

        private static float ProgressOf(RestScreenFrame frame)
        {
            if (frame.TotalSeconds <= 0)
            {
                return 0f;
            }
            float progress = (frame.TotalSeconds - frame.RemainingSeconds) / (float)frame.TotalSeconds;
            return Math.Clamp(progress, 0f, 1f);
        }

        private static string FormatTime(int seconds)
        {
            if (seconds >= 3600)
            {
                return $"{seconds / 3600:00}:{seconds % 3600 / 60:00}:{seconds % 60:00}";
            }
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
