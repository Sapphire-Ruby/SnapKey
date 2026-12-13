using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using Forms = System.Windows.Forms;

namespace SnapKey
{
    internal static class Desktop
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT
        {
            public int Left, Top, Right, Bottom;
            public Rectangle ToRect() { return Rectangle.FromLTRB(Left, Top, Right, Bottom); }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfo
        {
            public int Size;
            public RECT Bounds, Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        }
        private delegate bool Enumerate(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr rect, Enumerate callback, IntPtr data);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo info);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder name, int len);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT rect);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out RECT rect, int len);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr h, int show);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll", SetLastError=true)]
        internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);

        private static Display ReadDisplay(IntPtr h)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (h == IntPtr.Zero || !GetMonitorInfo(h, ref info) ||
                info.Work.Right <= info.Work.Left || info.Work.Bottom <= info.Work.Top) return null;
            return new Display(info.Name, info.Bounds.ToRect(), info.Work.ToRect(), (info.Flags & 1) != 0);
        }

        internal static List<Display> Displays()
        {
            var result = new List<Display>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, IntPtr r, IntPtr data)
            {
                Display d = ReadDisplay(h);
                if (d != null && !result.Exists(s => s.Bounds == d.Bounds)) result.Add(d);
                return true;
            }, IntPtr.Zero);
            result.Sort((a,b) => a.Bounds.Left == b.Bounds.Left ?
                a.Bounds.Top.CompareTo(b.Bounds.Top) : a.Bounds.Left.CompareTo(b.Bounds.Left));
            return result;
        }

        internal static Display Source(IntPtr h) { return ReadDisplay(MonitorFromWindow(h, 2)); }

        private static bool Suitable(IntPtr h)
        {
            if (h == IntPtr.Zero || h == GetDesktopWindow() || h == GetShellWindow() ||
                !IsWindowVisible(h) || IsIconic(h) || (GetWindowLong(h, -16) & 0x40000) == 0) return false;
            var name = new StringBuilder(128);
            GetClassName(h, name, name.Capacity);
            switch (name.ToString())
            {
                case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": case "WorkerW":
                case "Progman": case "#32768": return false;
                default: return !IsHungAppWindow(h);
            }
        }

        internal static Rectangle Frame(IntPtr h)
        {
            RECT raw, visible;
            if (!GetWindowRect(h, out raw)) return Rectangle.Empty;
            if (DwmGetWindowAttribute(h, 9, out visible, 16) == 0 &&
                visible.Right > visible.Left && visible.Bottom > visible.Top) return visible.ToRect();
            return raw.ToRect();
        }

        internal static string Plan(Gesture g, out Rectangle area)
        {
            area = Rectangle.Empty;
            if (!Suitable(g.Window)) return "请先选中一个可调整大小的普通窗口。";
            Display source = Source(g.Window);
            if (source == null) return "未找到窗口所在屏幕。";
            Display dest = g.Destination(Displays(), source);
            if (dest == null) return "这个方向没有相邻屏幕，窗口留在原位。";
            if (g.Target != Zone.Keep) area = Layout.Place(dest.Work, g.Target, g.Config.Ratios);
            else if (IsZoomed(g.Window)) area = dest.Work;
            else
            {
                var frame = Frame(g.Window);
                if (frame.IsEmpty) return "无法读取当前窗口的位置。";
                area = Layout.Transfer(frame, source.Work, dest.Work, g.Config.Ratios);
            }
            return null;
        }

        private static bool SetFrame(IntPtr h, Rectangle target)
        {
            RECT raw;
            if (!GetWindowRect(h, out raw)) return false;
            Rectangle frame = Frame(h);
            if (frame.IsEmpty) return false;
            // A window can have invisible resize borders. Measure them again after a DPI change.
            int l = frame.Left - raw.Left, t = frame.Top - raw.Top;
            int r = raw.Right - frame.Right, b = raw.Bottom - frame.Bottom;
            if (Math.Abs(l) > 64 || Math.Abs(t) > 64 || Math.Abs(r) > 64 || Math.Abs(b) > 64) l = t = r = b = 0;
            return SetWindowPos(h, IntPtr.Zero, target.Left - l, target.Top - t,
                target.Width + l + r, target.Height + t + b, 0x0014 | 0x0200 | 0x4000);
        }

        private static int generation;

        internal static async System.Threading.Tasks.Task<string> Apply(Gesture g, bool requireFocus)
        {
            IntPtr h = g.Window;
            int ticket = ++generation;
            Rectangle target;
            string error = Plan(g, out target);
            if (error != null) return error;
            if (requireFocus && h != GetForegroundWindow()) return null;
            bool maximized = IsZoomed(h);
            bool maximizeAgain = g.Target == Zone.Maximize || (maximized && g.Target == Zone.Keep);
            if (g.Target == Zone.Maximize && g.Moves.Count == 0)
                return maximized ? null : await Maximize(h,ticket);
            var original = maximizeAgain ? Source(h) : null;
            if (maximizeAgain && original == null) return "未找到原屏幕。";
            if (maximized)
            {
                if (!ShowWindowAsync(h, 9)) return "无法还原最大化窗口。";
                for (int i = 0; i < 16 && IsZoomed(h); i++) await System.Threading.Tasks.Task.Delay(15);
                if (IsZoomed(h)) return "请先还原此窗口再试。";
            }
            if (maximizeAgain)
            {
                var frame = Frame(h);
                if (frame.IsEmpty) return "无法读取还原后的窗口位置。";
                target = Layout.Transfer(frame, original.Work, target, g.Config.Ratios);
            }
            for (int pass = 0; pass < 2; pass++)
            {
                if (ticket != generation || !Suitable(h) || (requireFocus && GetForegroundWindow() != h)) return null;
                if (!SetFrame(h, target)) return "无法调整这个窗口，请检查应用权限。";
                await System.Threading.Tasks.Task.Delay(pass == 0 ? 85 : 110);
                if (ticket != generation || !IsWindowVisible(h) || (requireFocus && GetForegroundWindow() != h)) return null;
                if (Layout.Near(Frame(h), target, 2)) break;
            }
            if (maximizeAgain) return await Maximize(h,ticket);
            else if (!Layout.Near(Frame(h), target, 4)) return "应用可能限制了最小尺寸，或拒绝了窗口调整。";
            return null;
        }

        private static async System.Threading.Tasks.Task<string> Maximize(IntPtr h, int ticket)
        {
            if (!ShowWindowAsync(h,3)) return "窗口不支持最大化，或权限不足。";
            for (int i=0; i<24 && ticket == generation && !IsZoomed(h); ++i)
                await System.Threading.Tasks.Task.Delay(15);
            return ticket != generation || IsZoomed(h) ? null : "此窗口没有响应最大化请求。";
        }
    }

    internal sealed class Overlay : Forms.Form
    {
        internal Overlay()
        {
            FormBorderStyle = Forms.FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = Forms.FormStartPosition.Manual;
            BackColor = Color.FromArgb(22, 126, 237);
            Opacity = 0.23;
            AutoScaleMode = Forms.AutoScaleMode.None;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override Forms.CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x20 | 0x80; // No activation, click-through, tool window.
                return p;
            }
        }
        internal void Present(Rectangle area)
        {
            if (!Visible) { Bounds = area; Show(); }
            Desktop.SetWindowPos(Handle, new IntPtr(-1), area.X, area.Y, area.Width, area.Height, 0x10);
        }
    }
}
