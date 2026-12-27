using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace DpCostSw
{
    // WPF 无边框窗口外观辅助：使用不透明窗口保留硬件渲染与 ClearType，
    // 圆角通过 Win11 DWM 原生圆角 + SetWindowRgn 圆角窗口区域实现，四角之外真正透明。
    internal static class DpWpfWindowChrome
    {
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_ROUND = 2;
        const double 圆角半径 = 10;

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int cx, int cy);

        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr hwnd, IntPtr hRgn, bool bRedraw);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr hObject);

        // WindowStyle=None + ResizeMode=CanResize 会被系统在顶部画一条多层边框/标题残留；
        // 用 WindowChrome 只保留透明命中区（无系统标题、无玻璃边框）提供四边/四角缩放手柄。
        public static void 启用缩放(Window 窗)
        {
            if (窗 == null) return;
            WindowChrome o缩放 = new WindowChrome();
            o缩放.CaptionHeight = 0;
            o缩放.ResizeBorderThickness = new Thickness(6);
            o缩放.GlassFrameThickness = new Thickness(0);
            o缩放.CornerRadius = new CornerRadius(0);
            o缩放.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(窗, o缩放);
        }

        // 统一标题栏拖动：在 Window 级 PreviewMouseLeftButtonDown 中判断落点是否位于标题栏矩形，
        // 不依赖标题栏 Border 是否设置透明背景/是否被子元素命中，按钮上的点击不触发拖动。
        public static void 启用标题栏拖动(Window 窗, FrameworkElement 标题栏, Action 双击)
        {
            if (窗 == null || 标题栏 == null) return;
            窗.PreviewMouseLeftButtonDown += delegate(object o发送者, MouseButtonEventArgs e)
            {
                if (e.ButtonState != MouseButtonState.Pressed) return;
                DependencyObject o源 = e.OriginalSource as DependencyObject;
                if (o源 != null && 查找祖先<Button>(o源) != null) return;
                Point p = e.GetPosition(标题栏);
                if (p.X < 0 || p.Y < 0 || p.X >= 标题栏.ActualWidth || p.Y >= 标题栏.ActualHeight) return;
                if (e.ClickCount == 2 && 双击 != null)
                {
                    e.Handled = true;
                    双击();
                    return;
                }
                try { 窗.DragMove(); }
                catch { }
            };
        }

        static T 查找祖先<T>(DependencyObject o) where T : DependencyObject
        {
            while (o != null)
            {
                T t = o as T;
                if (t != null) return t;
                o = (o is Visual || o is System.Windows.Media.Media3D.Visual3D)
                    ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);
            }
            return null;
        }

        public static void 启用圆角(Window 窗)
        {
            if (窗 == null) return;
            try
            {
                窗.SourceInitialized += delegate
                {
                    try { 更新窗口圆角区域(窗); }
                    catch { }
                };
                窗.SizeChanged += delegate
                {
                    try { 更新窗口圆角区域(窗); }
                    catch { }
                };
                窗.StateChanged += delegate
                {
                    try { 更新窗口圆角区域(窗); }
                    catch { }
                };
                IntPtr hwnd = new WindowInteropHelper(窗).Handle;
                if (hwnd != IntPtr.Zero) 更新窗口圆角区域(窗);
            }
            catch { }
        }

        static void 更新窗口圆角区域(Window 窗)
        {
            IntPtr hwnd = new WindowInteropHelper(窗).Handle;
            if (hwnd == IntPtr.Zero) return;
            if (窗.WindowState == WindowState.Maximized)
            {
                // 最大化时不裁剪圆角，直接铺满工作区。
                SetWindowRgn(hwnd, IntPtr.Zero, true);
                return;
            }
            RECT r;
            if (!GetWindowRect(hwnd, out r)) return;
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) return;
            double dpi = 1.0;
            try { dpi = VisualTreeHelper.GetDpi(窗).DpiScaleX; } catch { }
            int radius = Math.Max(1, (int)Math.Round(圆角半径 * dpi));
            IntPtr h区域 = CreateRoundRectRgn(0, 0, w + 1, h + 1, radius * 2, radius * 2);
            if (h区域 == IntPtr.Zero) return;
            if (SetWindowRgn(hwnd, h区域, true) == 0) DeleteObject(h区域);
            try
            {
                int 偏好 = DWMWCP_ROUND;
                // Win10 及更早系统不识别该属性，返回值忽略；圆角裁剪由 SetWindowRgn 兜底。
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref 偏好, sizeof(int));
            }
            catch { }
        }
    }
}