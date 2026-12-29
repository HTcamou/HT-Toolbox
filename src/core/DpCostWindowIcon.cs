using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DpCostSw
{
    // 插件图标读取：toolbox 为品牌主图标；cost/injection/params/sort/rename/update/about 为图标5 功能图标（trend 等其余旧图标保留）。
    public static class DpCostWindowIcon
    {
        static readonly Dictionary<string, ImageSource> o缓存 =
            new Dictionary<string, ImageSource>(StringComparer.Ordinal);

        public static ImageSource 图标(string s名)
        {
            string s键 = string.IsNullOrWhiteSpace(s名) ? "toolbox" : s名.Trim();
            lock (o缓存)
            {
                ImageSource o已有;
                if (o缓存.TryGetValue(s键, out o已有)) return o已有;
            }
            string s资源 = s键 == "toolbox" ? "DpCostSw.appicon.png" : "DpCostSw.icons.64." + s键 + ".png";
            ImageSource o图 = 读图标(s资源);
            if (o图 == null && s键 != "toolbox") o图 = 读图标("DpCostSw.appicon.png");
            if (o图 != null)
            {
                lock (o缓存) o缓存[s键] = o图;
            }
            return o图;
        }

        public static ImageSource 品牌图标()
        {
            return 图标("toolbox");
        }

        static ImageSource 读图标(string s资源名)
        {
            using (Stream o流 = typeof(DpCostWindowIcon).Assembly.GetManifestResourceStream(s资源名))
            {
                if (o流 == null) return null;
                BitmapImage o图 = new BitmapImage();
                o图.BeginInit();
                o图.CacheOption = BitmapCacheOption.OnLoad;
                o图.StreamSource = o流;
                o图.EndInit();
                o图.Freeze();
                return o图;
            }
        }

        public static void 应用(Window 窗, FrameworkElement 根)
        {
            应用(窗, 根, "toolbox");
        }

        public static void 应用(Window 窗, FrameworkElement 根, string s图标名)
        {
            ImageSource o图 = 图标(s图标名);
            if (o图 != null && 窗 != null) 窗.Icon = o图;
            if (根 == null) return;
            Image o小图标 = 根.FindName("BrandIcon") as Image;
            if (o小图标 != null) o小图标.Source = o图;
        }

        public static void 设图像(FrameworkElement 根, string s控件名, string s图标名)
        {
            if (根 == null) return;
            Image o图 = 根.FindName(s控件名) as Image;
            if (o图 != null) o图.Source = 图标(s图标名);
        }

        public static void 应用(Window 窗)
        {
            ImageSource o图 = 品牌图标();
            if (o图 != null && 窗 != null) 窗.Icon = o图;
        }
    }
}