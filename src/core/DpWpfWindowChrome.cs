using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;

namespace DpCostSw
{
    // WPF 无边框窗口外观辅助：使用不透明窗口保留硬件渲染与 ClearType，再交给 Win11 DWM 做原生圆角。
    internal static class DpWpfWindowChrome
    {
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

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

        public static void 启用圆角(Window 窗)
        {
            if (窗 == null) return;
            try
            {
                WindowInteropHelper 助手 = new WindowInteropHelper(窗);
                if (助手.Handle != IntPtr.Zero)
                {
                    设圆角(助手.Handle);
                    return;
                }
                EventHandler 挂 = null;
                挂 = delegate(object o发送者, EventArgs e)
                {
                    窗.SourceInitialized -= 挂;
                    try { 设圆角(new WindowInteropHelper(窗).Handle); }
                    catch { }
                };
                窗.SourceInitialized += 挂;
            }
            catch { }
        }

        static void 设圆角(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int 偏好 = DWMWCP_ROUND;
            // Win10 及更早系统不识别该属性，返回值忽略即可（窗口退化为直角）。
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref 偏好, sizeof(int));
        }
    }
}