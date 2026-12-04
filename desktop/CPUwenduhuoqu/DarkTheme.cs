using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CPUwenduhuoqu
{
    /// <summary>
    /// 深色主题配色表。全部集中在这里，调色只改这一处。
    /// 基调：近黑的蓝灰底 + 青色（CPU）/ 蓝色（GPU）高亮，状态色 绿 / 灰 / 红。
    /// </summary>
    internal static class Theme
    {
        // 背景层次
        public static readonly Color WindowBackground = Color.FromArgb(15, 20, 27);
        public static readonly Color CardBackground = Color.FromArgb(23, 30, 40);
        public static readonly Color CardBorder = Color.FromArgb(38, 48, 64);

        // 普通控件（下拉框 / 按钮）
        public static readonly Color ControlBackground = Color.FromArgb(28, 36, 48);
        public static readonly Color ControlBorder = Color.FromArgb(47, 58, 74);
        public static readonly Color ControlHover = Color.FromArgb(42, 52, 68);
        public static readonly Color ControlPressed = Color.FromArgb(31, 39, 51);

        // 文字
        public static readonly Color TextPrimary = Color.FromArgb(230, 237, 243);
        public static readonly Color TextSecondary = Color.FromArgb(139, 152, 169);

        // 温度高亮
        public static readonly Color CpuAccent = Color.FromArgb(34, 211, 238);
        public static readonly Color GpuAccent = Color.FromArgb(96, 165, 250);
        public static readonly Color TempWarm = Color.FromArgb(240, 136, 62);
        public static readonly Color TempHot = Color.FromArgb(248, 81, 73);

        // 串口三态：已连接 / 未连接 / 错误（断开重连中）
        public static readonly Color StateConnected = Color.FromArgb(63, 185, 80);
        public static readonly Color StateDisconnected = Color.FromArgb(139, 152, 169);
        public static readonly Color StateFaulted = Color.FromArgb(248, 81, 73);

        // 三态胶囊的底色（对应状态的低饱和深色）
        public static readonly Color StateConnectedBackground = Color.FromArgb(20, 46, 28);
        public static readonly Color StateDisconnectedBackground = Color.FromArgb(31, 38, 48);
        public static readonly Color StateFaultedBackground = Color.FromArgb(52, 24, 24);

        // 温度配色阈值（°C）：>= WarmThreshold 转橙，>= HotThreshold 转红
        public const float WarmThreshold = 65f;
        public const float HotThreshold = 80f;

        /// <summary>按温度返回显示颜色：正常用各自的高亮色，偏热转橙，过热转红。</summary>
        public static Color TemperatureColor(float? temperature, Color normalColor)
        {
            if (!temperature.HasValue)
            {
                return TextSecondary;
            }
            if (temperature.Value >= HotThreshold)
            {
                return TempHot;
            }
            if (temperature.Value >= WarmThreshold)
            {
                return TempWarm;
            }
            return normalColor;
        }

        /// <summary>圆角矩形路径。</summary>
        public static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            int diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            var path = new GraphicsPath();
            var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// 程序自绘的托盘图标（圆环 + 三片扇叶，青色）。项目没有 .ico 资源，用 GDI+ 现画，
        /// 避免依赖 exe 的默认图标。
        /// </summary>
        public static Icon CreateTrayIcon()
        {
            using (var bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (var background = new SolidBrush(CardBackground))
                    {
                        g.FillEllipse(background, 1, 1, 30, 30);
                    }
                    using (var ring = new Pen(CpuAccent, 2.5F))
                    {
                        g.DrawEllipse(ring, 4, 4, 24, 24);
                    }
                    using (var blade = new Pen(CpuAccent, 3F))
                    {
                        blade.StartCap = LineCap.Round;
                        blade.EndCap = LineCap.Round;
                        Point center = new Point(16, 16);
                        g.DrawLine(blade, center, new Point(16, 7));
                        g.DrawLine(blade, center, new Point(24, 21));
                        g.DrawLine(blade, center, new Point(8, 21));
                    }
                    using (var hub = new SolidBrush(WindowBackground))
                    {
                        g.FillEllipse(hub, 12, 12, 8, 8);
                    }
                }

                // GetHicon 的句柄由进程持有（整个生命周期只创建这一个图标，不单独 DestroyIcon）
                IntPtr handle = bitmap.GetHicon();
                using (Icon temporary = Icon.FromHandle(handle))
                {
                    return (Icon)temporary.Clone();
                }
            }
        }
    }

    /// <summary>圆角卡片面板：深色填充 + 1px 描边。原生 Panel 子类，无第三方依赖。</summary>
    internal class RoundedPanel : Panel
    {
        public Color BorderColor { get; set; }
        public Color FillColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedPanel()
        {
            BorderColor = Theme.CardBorder;
            FillColor = Theme.CardBackground;
            CornerRadius = 8;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 先铺父容器底色，再画圆角填充
            Color outer = Parent != null ? Parent.BackColor : Theme.WindowBackground;
            e.Graphics.Clear(outer);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Theme.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius))
            using (var fill = new SolidBrush(FillColor))
            {
                e.Graphics.FillPath(fill, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Theme.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius))
            using (var border = new Pen(BorderColor))
            {
                e.Graphics.DrawPath(border, path);
            }
        }
    }
}
