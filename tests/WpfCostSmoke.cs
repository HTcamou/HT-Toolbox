using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using unvell.ReoGrid;
using unvell.ReoGrid.Actions;

namespace DpCostSw
{
    // WPF 开发烟测：无 SolidWorks 宿主显示成本主窗/参数窗，校验关键控件文本与布局。
    // 用法：WpfCostSmoke.exe [main|fallback|stock|settings|market|plating|gold|area|trend|stale|fix|reload|settingsbad]
    // trend 模式需联网，打开独立大盘价格走势窗口验证曲线实际绘制；stale 用两天前的缓存验证过期提醒。
    public static class WpfCostSmoke
    {
        static int i通过 = 0;
        static int i失败 = 0;

        [STAThread]
        public static int Main(string[] args)
        {
            string s模式 = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "main";
            string s根 = Path.Combine(Path.GetTempPath(), "DpCostSmoke_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(s根);
            Environment.SetEnvironmentVariable("DPCOST_CONFIG_DIR", Path.Combine(s根, "配置"));
            Environment.SetEnvironmentVariable("DPCOST_LOG_DIR", Path.Combine(s根, "日志"));
            Environment.SetEnvironmentVariable("DPCOST_NO_NET", s模式 == "trend" ? "0" : "1");
            if (s模式 == "market" || s模式 == "gold" || s模式 == "trendcache") 准备行情缓存(false);
            else if (s模式 == "stale") 准备行情缓存(true);
            if (s模式 == "reload")
            {
                DpCostStoreData d初始 = DpCostStore.加载();
                d初始.o默认工艺.n刀宽 = 2.5;
                DpCostStore.保存(d初始);
            }
            if (s模式 == "injection" || s模式 == "injectionfallback"
                || s模式 == "injectionsettings" || s模式 == "injectionsettingsbad")
                return 运行注塑烟测(s模式, s根);
            if (s模式 == "configrename" || s模式 == "configrenameerror" || s模式 == "configrenameapplyerror")
                return 运行配置改名烟测(s模式, s根);
            if (s模式 == "update" || s模式 == "updateinstall" || s模式 == "uptodate" || s模式 == "updateerror" || s模式 == "updatedownloaderror")
                return 运行检查更新烟测(s模式, s根);
            if (s模式 == "table") return 运行表格烟测(s模式, s根);
            if (s模式 == "tableexcel") return 运行表格编辑烟测(s模式, s根);
            if (s模式 == "reotable") return 运行Reo表格烟测(s模式, s根);
            if (s模式 == "tablepanel") return 运行原生表格面板烟测(s模式, s根);
            DpWpfCostWindow 成本窗实例 = null;
            DpWpfCostSettingsWindow 设置窗实例 = null;
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(s模式 == "trend" ? 7000 : 1200);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count > 0)
                        {
                            Window w = Application.Current.Windows[0];
                            FrameworkElement 根 = 找根(w);
                            Console.WriteLine("窗口：" + (int)Math.Ceiling(w.ActualWidth) + "x" + (int)Math.Ceiling(w.ActualHeight));
                            if (s模式 == "reload" && 成本窗实例 != null)
                            {
                                DpCostStoreData d新 = DpCostStore.加载();
                                d新.o默认工艺.n刀宽 = 3.0;
                                d新.o默认工艺.n总量 = 5000;
                                d新.a工序模板[0].n单价 = 0.07;
                                DpCostPlating p新 = new DpCostPlating();
                                p新.s名称 = "测试镀";
                                p新.s行情品种 = "";
                                p新.n密度 = 8;
                                p新.n默认厚度 = 1;
                                p新.n加工费 = 2;
                                p新.n损耗系数 = 1;
                                d新.a镀种库.Add(p新);
                                DpCostStore.保存(d新);
                                MethodInfo mi重载 = typeof(DpWpfCostWindow).GetMethod("重载参数",
                                    BindingFlags.Instance | BindingFlags.NonPublic);
                                if (mi重载 != null) mi重载.Invoke(成本窗实例, null);
                                w.UpdateLayout();
                            }
                            else if (s模式 == "settingsbad" && 设置窗实例 != null)
                            {
                                StackPanel mp坏 = 根.FindName("MaterialPanel") as StackPanel;
                                if (mp坏 != null && mp坏.Children.Count >= 2)
                                {
                                    Grid r0 = mp坏.Children[0] as Grid;
                                    Grid r1 = mp坏.Children[1] as Grid;
                                    TextBox n0 = r0 != null && r0.Children.Count > 0 ? r0.Children[0] as TextBox : null;
                                    TextBox n1 = r1 != null && r1.Children.Count > 0 ? r1.Children[0] as TextBox : null;
                                    if (n0 != null && n1 != null) n1.Text = n0.Text;
                                }
                                Button save坏 = 根.FindName("SaveButton") as Button;
                                if (save坏 != null) save坏.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                w.UpdateLayout();
                            }
                            string s截图 = Environment.GetEnvironmentVariable("DPCOST_SHOT");
                            if (!string.IsNullOrEmpty(s截图))
                            {
                                if (Environment.GetEnvironmentVariable("DPCOST_SCROLL") == "bottom")
                                {
                                    ScrollViewer 滚 = 根.FindName("MainScroll") as ScrollViewer;
                                    if (滚 == null) 滚 = 根.FindName("SettingsScroll") as ScrollViewer;
                                    if (滚 != null) { 滚.ScrollToEnd(); 滚.UpdateLayout(); }
                                }
                                w.UpdateLayout();
                                ScrollViewer 截滚 = 根.FindName("MainScroll") as ScrollViewer;
                                if (截滚 == null) 截滚 = 根.FindName("SettingsScroll") as ScrollViewer;
                                if (截滚 != null) Console.WriteLine("截图滚动偏移：" + 截滚.VerticalOffset + "/" + 截滚.ScrollableHeight);
                                // 预览截图按 2 倍 DPI 输出，聊天窗口缩放查看时文字边缘更清晰；同时顺带断言窗口为不透明（ClearType 可用）。
                                RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth) * 2,
                                    (int)Math.Ceiling(w.ActualHeight) * 2, 192, 192, PixelFormats.Pbgra32);
                                rtb.Render((Visual)w.Content);
                                PngBitmapEncoder enc = new PngBitmapEncoder();
                                enc.Frames.Add(BitmapFrame.Create(rtb));
                                using (FileStream fs = new FileStream(s截图, FileMode.Create, FileAccess.Write))
                                    enc.Save(fs);
                            }
                            真("窗口不透明（硬件渲染/ClearType 可用）", !w.AllowsTransparency);
                            做断言(s模式, 根, 成本窗实例);
                        }
                        else
                        {
                            失败("没有窗口");
                        }
                    }
                    catch (Exception ex)
                    {
                        失败("回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try
                    {
                        if (s模式 == "settingsbad" && 设置窗实例 != null)
                        {
                            FieldInfo fi脏 = typeof(DpWpfCostSettingsWindow).GetField("b脏",
                                BindingFlags.Instance | BindingFlags.NonPublic);
                            if (fi脏 != null) fi脏.SetValue(设置窗实例, false);
                        }
                        if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close();
                    }
                    catch { }
                };
                o计时.Start();

                if (s模式 == "settings")
                {
                    using (DpWpfCostSettingsWindow 窗 = new DpWpfCostSettingsWindow())
                    {
                        设置窗实例 = 窗;
                        窗.ShowDialog();
                    }
                }
                else if (s模式 == "settingsbad")
                {
                    using (DpWpfCostSettingsWindow 窗 = new DpWpfCostSettingsWindow())
                    {
                        设置窗实例 = 窗;
                        窗.ShowDialog();
                    }
                }
                else if (s模式 == "trend")
                {
                    using (DpWpfCostTrendWindow 窗 = new DpWpfCostTrendWindow("紫铜", "T2紫铜棒"))
                        窗.ShowDialog();
                }
                else if (s模式 == "trendcache")
                {
                    using (DpWpfCostTrendWindow 窗 = new DpWpfCostTrendWindow("镀金", "99黄金@上海地区", null, "镀种"))
                        窗.ShowDialog();
                }
                else
                {
                    模拟宿主 宿主 = new 模拟宿主();
                    宿主.b失败 = (s模式 == "fallback");
                    宿主.b非回转体阻断 = (s模式 == "nonrot");
                    宿主.n外径 = (s模式 == "stock") ? 1.27 : 2.0;
                    if (s模式 == "area") 宿主.n表面积 = 0.00624512;
                    if (s模式 == "fix")
                    {
                        宿主.n体积cm3指定 = 0.0481 / 8.9;
                        宿主.n模型质量指定 = 0.0481;
                    }
                    using (DpWpfCostWindow 窗 = new DpWpfCostWindow(宿主, "1.0"))
                    {
                        成本窗实例 = 窗;
                        窗.ShowDialog();
                    }
                }
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static DpCostMarketQuote 造行情(string s品种, string s市场, double n元每吨, string s时间)
        {
            return 造行情(s品种, s市场, n元每吨, s时间, "元/吨");
        }

        static DpCostMarketQuote 造行情(string s品种, string s市场, double n元每吨, string s时间, string s原始单位)
        {
            DpCostMarketQuote q = new DpCostMarketQuote();
            q.b成功 = true;
            q.s品种 = s品种;
            q.s市场 = s市场;
            q.s备注 = s品种 == "磷铜带" ? "不含税" : "含税";
            q.s原始单位 = s原始单位;
            q.n元每吨 = n元每吨;
            q.s行情时间 = s时间;
            q.s来源 = "长江有色";
            return q;
        }

        static void 准备行情缓存(bool b过期)
        {
            DateTime t = b过期 ? DateTime.Now.AddDays(-2) : DateTime.Now;
            string s抓取 = t.ToString("yyyy-MM-dd HH:mm:ss");
            string s行情 = b过期 ? t.ToString("yyyy-MM-dd HH:mm:ss") : "2026-12-21 10:40:19";
            DpCostStoreData d = DpCostStore.加载();
            DpCostMarketBatch b = new DpCostMarketBatch();
            b.b成功 = true;
            b.s来源 = "长江有色";
            b.s抓取时间 = s抓取;
            b.a报价.Add(造行情("T2紫铜棒", "上海地区", 100200, s行情));
            b.a报价.Add(造行情("H62黄铜棒", "上海地区", 75750, s行情));
            b.a报价.Add(造行情("H59黄铜棒", "上海地区", 71400, s行情));
            b.a报价.Add(造行情("磷铜带", "佛山现货", 96450, s行情));
            b.a报价.Add(造行情("99黄金", "上海地区", 789000000, s行情, "元/克"));
            b.a报价.Add(造行情("1#白银", "上海地区", 10395000, s行情, "元/千克"));
            b.a报价.Add(造行情("1#镍", "上海地区", 116600, s行情));
            DpCostMarket.写入缓存(d.o大盘价, b);
            // 镀种金属行情已改为期货连续合约日线 + 本地缓存；种子缓存保持与旧断言同价（金 789 元/克、镍 116600 元/吨）。
            DpCostTrendSeries 金系列 = new DpCostTrendSeries();
            金系列.b成功 = true;
            金系列.s代码 = "AU0";
            金系列.s名称 = "沪金连续";
            金系列.s单位 = "元/克";
            金系列.s品种 = "99黄金@上海地区";
            金系列.s抓取时间 = s抓取;
            金系列.a点.Add(new DpCostTrendPoint { s日期 = t.AddDays(-1).ToString("yyyy-MM-dd"), n收盘 = 780 });
            金系列.a点.Add(new DpCostTrendPoint { s日期 = t.ToString("yyyy-MM-dd"), n收盘 = 789 });
            d.d走势缓存["AU0"] = 金系列;
            DpCostTrendSeries 镍系列 = new DpCostTrendSeries();
            镍系列.b成功 = true;
            镍系列.s代码 = "NI0";
            镍系列.s名称 = "沪镍连续";
            镍系列.s单位 = "元/吨";
            镍系列.s品种 = "1#镍@上海地区";
            镍系列.s抓取时间 = s抓取;
            镍系列.a点.Add(new DpCostTrendPoint { s日期 = t.AddDays(-1).ToString("yyyy-MM-dd"), n收盘 = 115000 });
            镍系列.a点.Add(new DpCostTrendPoint { s日期 = t.ToString("yyyy-MM-dd"), n收盘 = 116600 });
            d.d走势缓存["NI0"] = 镍系列;
            DpCostStore.保存(d);
        }

        static FrameworkElement 找根(Window w)
        {
            DependencyObject o = w.Content as DependencyObject;
            for (int i = 0; i < 8 && o != null; i++)
            {
                FrameworkElement fe = o as FrameworkElement;
                if (fe != null && fe.Name == "Root") return fe;
                if (VisualTreeHelper.GetChildrenCount(o) > 0) o = VisualTreeHelper.GetChild(o, 0);
                else break;
            }
            return w.Content as FrameworkElement;
        }

        static void 真(string s名, bool b)
        {
            if (b) i通过++;
            else 失败(s名);
        }

        static void 串(string s名, string s实际, string s期望)
        {
            if (s实际 == s期望) i通过++;
            else 失败(s名 + "：实际 [" + s实际 + "]，期望 [" + s期望 + "]");
        }

        static void 失败(string s)
        {
            i失败++;
            Console.WriteLine("FAIL " + s);
        }

        static string 取文本(FrameworkElement 根, string s名)
        {
            if (根 == null) return "<无根>";
            TextBlock tb = 根.FindName(s名) as TextBlock;
            if (tb != null) return tb.Text ?? "";
            TextBox bx = 根.FindName(s名) as TextBox;
            if (bx != null) return bx.Text ?? "";
            ComboBox cb = 根.FindName(s名) as ComboBox;
            if (cb != null)
            {
                ComboBoxItem ci = cb.SelectedItem as ComboBoxItem;
                return ci != null ? (ci.Content as string ?? "") : (cb.Text ?? "");
            }
            return "<无控件:" + s名 + ">";
        }

        static double 文本宽度(string s文本, double 字号)
        {
            FormattedText ft = new FormattedText(s文本 ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Microsoft YaHei UI"), 字号, Brushes.Black, 1.0);
            return ft.WidthIncludingTrailingWhitespace;
        }

        static Rect 取位置(FrameworkElement 根, FrameworkElement 元素)
        {
            GeneralTransform t = 元素.TransformToAncestor(根);
            return t.TransformBounds(new Rect(0, 0, 元素.ActualWidth, 元素.ActualHeight));
        }

        static void 在区内(FrameworkElement 根, string s名, double n宽, double n高)
        {
            FrameworkElement fe = 根.FindName(s名) as FrameworkElement;
            if (fe == null) { 失败("找不到元素 " + s名); return; }
            if (fe.ActualWidth <= 0 || fe.ActualHeight <= 0)
            {
                失败("元素未布局 " + s名 + " " + fe.ActualWidth + "x" + fe.ActualHeight);
                return;
            }
            Rect r = 取位置(根, fe);
            if (r.Left >= -1 && r.Top >= -1 && r.Right <= n宽 + 1 && r.Bottom <= n高 + 1) i通过++;
            else 失败(s名 + " 超出窗口：" + r.Left.ToString("0.#") + "," + r.Top.ToString("0.#") + " "
                + r.Width.ToString("0.#") + "x" + r.Height.ToString("0.#"));
        }

        static int 运行注塑烟测(string s模式, string s根)
        {
            DpCostStoreData d = DpCostStore.加载();
            d.o塑料行情 = new DpCostMarketCache();
            d.o塑料行情.s来源 = "生意社";
            d.o塑料行情.s抓取时间 = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            DpCostMarketQuote qPp = new DpCostMarketQuote();
            qPp.b成功 = true; qPp.s品种 = "PP(拉丝)"; qPp.s市场 = "基准价"; qPp.s原始单位 = "元/吨";
            qPp.n元每吨 = 10616.67; qPp.s行情时间 = "2026-12-24"; qPp.s来源 = "生意社";
            d.o塑料行情.a报价.Add(qPp);
            DpCostMarketQuote qAbs = new DpCostMarketQuote();
            qAbs.b成功 = true; qAbs.s品种 = "ABS"; qAbs.s市场 = "基准价"; qAbs.s原始单位 = "元/吨";
            qAbs.n元每吨 = 12150; qAbs.s行情时间 = "2026-12-24"; qAbs.s来源 = "生意社";
            d.o塑料行情.a报价.Add(qAbs);
            DpCostStore.保存(d);

            DpWpfInjectionSettingsWindow 参数窗实例 = null;
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1200);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        FrameworkElement 根 = 找根(w);
                        Console.WriteLine("窗口：" + (int)Math.Ceiling(w.ActualWidth) + "x" + (int)Math.Ceiling(w.ActualHeight));
                        string s截图 = Environment.GetEnvironmentVariable("DPCOST_SHOT");
                        if (!string.IsNullOrEmpty(s截图))
                        {
                            w.UpdateLayout();
                            RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth) * 2,
                                (int)Math.Ceiling(w.ActualHeight) * 2, 192, 192, PixelFormats.Pbgra32);
                            rtb.Render((Visual)w.Content);
                            PngBitmapEncoder enc = new PngBitmapEncoder();
                            enc.Frames.Add(BitmapFrame.Create(rtb));
                            using (FileStream fs = new FileStream(s截图, FileMode.Create, FileAccess.Write))
                                enc.Save(fs);
                        }
                        真("注塑窗口不透明", !w.AllowsTransparency);
                        if (s模式 == "injection") 断言注塑窗口(w, 根);
                        else if (s模式 == "injectionfallback") 断言注塑手填窗口(根);
                        else if (s模式 == "injectionsettings") 断言注塑参数窗保存(w, 根);
                        else if (s模式 == "injectionsettingsbad") 断言注塑参数窗重复拦截(w, 根);
                    }
                    catch (Exception ex)
                    {
                        失败("注塑烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try
                    {
                        if (s模式 == "injectionsettingsbad" && 参数窗实例 != null)
                        {
                            FieldInfo fi脏 = typeof(DpWpfInjectionSettingsWindow).GetField("b脏",
                                BindingFlags.Instance | BindingFlags.NonPublic);
                            if (fi脏 != null) fi脏.SetValue(参数窗实例, false);
                        }
                        if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close();
                    }
                    catch { }
                };
                o计时.Start();

                if (s模式 == "injectionsettings" || s模式 == "injectionsettingsbad")
                {
                    using (DpWpfInjectionSettingsWindow 窗 = new DpWpfInjectionSettingsWindow())
                    {
                        参数窗实例 = 窗;
                        窗.ShowDialog();
                    }
                }
                else
                {
                    模拟宿主 宿主 = new 模拟宿主();
                    宿主.b失败 = (s模式 == "injectionfallback");
                    宿主.n注塑X = 100; 宿主.n注塑Y = 100; 宿主.n注塑Z = 2;
                    宿主.n注塑体积 = 20; 宿主.n注塑表面积 = 2.08; 宿主.n注塑材质 = "PP";
                    宿主.s诊断文本 = "回转校验未通过：存在与主轴偏心 11.45 mm 的外圆柱面，疑似非回转/多轴结构";
                    using (DpWpfInjectionWindow 窗 = new DpWpfInjectionWindow(宿主, "2.0.0.5"))
                    {
                        窗.ShowDialog();
                    }
                }
                if (s模式 == "injectionsettings")
                {
                    DpCostStoreData d新 = DpCostStore.加载();
                    真("注塑参数保存后材料单价更新", Math.Abs(d新.a塑料材料库[0].n单价 - 11.99) < 1e-9);
                }
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static double 读数值(FrameworkElement 根, string s名)
        {
            string s = 取文本(根, s名).Replace("¥", "").Replace(",", "").Trim();
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"-?[0-9]+(?:\.[0-9]+)?");
            double n;
            if (m.Success) double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out n);
            else n = 0;
            return n;
        }

        static void 近似(string s名, double n实际, double n期望, double n容差)
        {
            真(s名 + "（实际 " + n实际.ToString("0.######", CultureInfo.InvariantCulture) + "）",
                Math.Abs(n实际 - n期望) <= n容差);
        }

        static void 断言注塑窗口(Window w, FrameworkElement 根)
        {
            ComboBox 材料 = 根.FindName("MaterialBox") as ComboBox;
            真("注塑 默认选中 PP", 材料 != null && 材料.SelectedItem != null && 材料.SelectedItem.ToString() == "PP");
            近似("注塑 自动套用塑料行情价", 读数值(根, "PriceBox"), 10.61667, 1e-4);
            串("注塑 单价标签=行情", 取文本(根, "PriceTag"), "行情");
            近似("注塑 自动净重 18.2g", 读数值(根, "WeightBox"), 18.2, 1e-4);
            近似("注塑 投影面积自动估算 75cm²", 读数值(根, "ProjectedAreaBox"), 75, 1e-3);
            近似("注塑 平均壁厚自动估算", 读数值(根, "WallThicknessBox"), 1.923077, 1e-3);
            近似("注塑 周期自动估算", 读数值(根, "CycleBox"), 2 * 1.9230769 * 1.9230769 + 12, 1e-2);
            string s锁 = 取文本(根, "LockForceText");
            真("注塑 锁模力与推荐机台", s锁.Contains("30.19") && s锁.Contains("80 T") && s锁.Contains("45"));
            近似("注塑 机台自动费率", 读数值(根, "MachineRateBox"), 45, 1e-3);
            真("注塑 单件净成本非零", 读数值(根, "UnitCostText") > 0.3 && 读数值(根, "UnitCostText") < 0.8);
            真("注塑 后处理默认合计", 取文本(根, "PostOpSumText") == "合计 0.0500 元/只");
            真("注塑 后处理默认 4 行", (根.FindName("PostOpPanel") as StackPanel).Children.Count == 4);
            真("注塑 塑料行情文本含生意社", 取文本(根, "PlasticMarketText").Contains("生意社") && 取文本(根, "PlasticMarketText").Contains("PP(拉丝)"));
            真("注塑 不显示车制回转校验诊断", !取文本(根, "ReadNotice").Contains("回转校验"));

            TextBox 投影 = 根.FindName("ProjectedAreaBox") as TextBox;
            投影.Text = "50";
            串("注塑 手改投影面积标签=手动", 取文本(根, "ProjectedAreaTag"), "手动");
            真("注塑 手改投影面积锁模力更新", 取文本(根, "LockForceText").Contains("20.13"));
            Button 恢复投 = 根.FindName("ResetProjectedButton") as Button;
            恢复投.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            串("注塑 恢复估算标签", 取文本(根, "ProjectedAreaTag"), "自动估算");
            近似("注塑 恢复估算数值", 读数值(根, "ProjectedAreaBox"), 75, 1e-3);

            材料.SelectedItem = "ABS";
            近似("注塑 切 ABS 行情价", 读数值(根, "PriceBox"), 12.15, 1e-4);
            近似("注塑 切 ABS 自动净重", 读数值(根, "WeightBox"), 21.0, 1e-4);
            真("注塑 切 ABS 后成本变化", 读数值(根, "UnitCostText") > 0.3);

            double n净 = 读数值(根, "UnitCostText");
            (根.FindName("MoldCostBox") as TextBox).Text = "5000";
            (根.FindName("MoldQtyBox") as TextBox).Text = "10000";
            真("注塑 模具摊销 0.5000", 取文本(根, "MoldAmortText").Contains("0.5000"));
            近似("注塑 含模具摊销单件", 读数值(根, "MoldUnitText"), n净 + 0.5, 1e-3);
            真("注塑 主结果仍为不含模具", Math.Abs(读数值(根, "UnitCostText") - n净) < 1e-6);

            CheckBox 镀启 = 根.FindName("PlatingEnableBox") as CheckBox;
            ComboBox 镀计 = 根.FindName("PlatingModeBox") as ComboBox;
            镀启.IsChecked = true;
            镀计.SelectedIndex = 1;
            (根.FindName("PlatingPriceBox") as TextBox).Text = "5";
            (根.FindName("PlatingMinBox") as TextBox).Text = "100";
            (根.FindName("PlatingRackBox") as TextBox).Text = "50";
            真("注塑 电镀面积单位切元/dm²", 取文本(根, "PlatingUnitText") == "元/dm²");
            近似("注塑 电镀面积自动取表面积", 读数值(根, "PlatingAreaBox"), 2.08, 1e-4);
            真("注塑 电镀单件计入结果", 读数值(根, "PlatingCostText") > 1.0);
            真("注塑 电镀后净成本上升", 读数值(根, "UnitCostText") > n净 + 1.0);

            (根.FindName("ExpandButton") as Button).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            真("注塑 明细含单件净成本与含模具", 取文本(根, "DetailText").Contains("单件净成本（不含模具）")
                && 取文本(根, "DetailText").Contains("含模具摊销单件"));
        }

        static void 断言注塑手填窗口(FrameworkElement 根)
        {
            串("注塑 无图时来源=手工", 取文本(根, "SourceBadgeText"), "手工");
            真("注塑 无图时提示可手填", 取文本(根, "ReadNotice").Contains("手动填写"));
            (根.FindName("VolumeBox") as TextBox).Text = "20";
            (根.FindName("AreaBox") as TextBox).Text = "2.08";
            (根.FindName("BBoxXBox") as TextBox).Text = "100";
            (根.FindName("BBoxYBox") as TextBox).Text = "100";
            (根.FindName("BBoxZBox") as TextBox).Text = "2";
            近似("注塑 手填后自动净重", 读数值(根, "WeightBox"), 18.2, 1e-4);
            近似("注塑 手填后自动投影面积", 读数值(根, "ProjectedAreaBox"), 75, 1e-3);
            真("注塑 手填后成本可算", 读数值(根, "UnitCostText") > 0.3);
        }

        static void 断言注塑参数窗保存(Window w, FrameworkElement 根)
        {
            StackPanel 材p = 根.FindName("MaterialRowsPanel") as StackPanel;
            StackPanel 机p = 根.FindName("MachineRowsPanel") as StackPanel;
            真("注塑参数 默认 10 种材料", 材p != null && 材p.Children.Count == 10);
            真("注塑参数 默认 10 台机台", 机p != null && 机p.Children.Count == 10);
            串("注塑参数 默认压力", 取文本(根, "PressureBox"), "35");
            串("注塑参数 默认良率", 取文本(根, "YieldBox"), "97");
            串("注塑参数 默认冷却系数", 取文本(根, "CoolingBox"), "2");
            Grid 首行 = 材p.Children[0] as Grid;
            TextBox 价 = 首行 != null && 首行.Children.Count > 1 ? 首行.Children[1] as TextBox : null;
            真("注塑参数 首行 PP 单价框存在", 价 != null);
            if (价 != null) 价.Text = "11.99";
            Button 保存 = 根.FindName("SaveButton") as Button;
            保存.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        static void 断言注塑参数窗重复拦截(Window w, FrameworkElement 根)
        {
            StackPanel 材p = 根.FindName("MaterialRowsPanel") as StackPanel;
            if (材p != null && 材p.Children.Count >= 2)
            {
                Grid r0 = 材p.Children[0] as Grid;
                Grid r1 = 材p.Children[1] as Grid;
                TextBox n0 = r0 != null && r0.Children.Count > 0 ? r0.Children[0] as TextBox : null;
                TextBox n1 = r1 != null && r1.Children.Count > 0 ? r1.Children[0] as TextBox : null;
                if (n0 != null && n1 != null) n1.Text = n0.Text;
            }
            (根.FindName("SaveButton") as Button).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            真("注塑参数 重复材料名保存被拒绝", 取文本(根, "FooterStatusText").Contains("重复"));
            真("注塑参数 校验失败窗口保持打开", w.IsVisible);
        }

        static void 做断言(string s模式, FrameworkElement 根, DpWpfCostWindow 成本窗实例)
        {
            if (根 == null) { 失败("找不到 Root 元素"); return; }
            if (s模式 == "main")
            {
                串("材料", 取文本(根, "MaterialBox"), "紫铜");
                串("材料单价", 取文本(根, "PriceBox"), "115");
                串("外径", 取文本(根, "DiaBox"), "2");
                串("零件长度", 取文本(根, "LenBox"), "9.2");
                串("刀宽余量", 取文本(根, "KerfBox"), "1.5");
                串("净重", 取文本(根, "WeightBox"), "0.048");
                串("单只净成本", 取文本(根, "UnitCostText"), "0.1243");
                串("总价", 取文本(根, "TotalCostText"), "¥ 1,242.97");
                串("总量", 取文本(根, "TotalQtyText"), " / 10,000 只");
                串("加工成本汇总", 取文本(根, "MachiningCostTotalText"), "0.1017");
                串("电镀成本汇总默认0", 取文本(根, "PlatingCostTotalText"), "0.0000");
                串("单价标签", 取文本(根, "PriceTag"), "库价");
                串("外径标签", 取文本(根, "DiaTag"), "整料");
                串("档位下拉", 取文本(根, "DiaModeBox"), "整数");
                真("棒料提示 Ø2 整料", 取文本(根, "DiaStockHint").Contains("Ø2 mm（整料）"));
                串("长度标签", 取文本(根, "LenTag"), "自动");
                串("净重标签", 取文本(根, "WeightTag"), "自动");
                串("来源徽标", 取文本(根, "SourceBadgeText"), "当前零件");
                串("工序合计", 取文本(根, "ProcessSumText"), "合计 0.0600 元/只");
                串("电镀成本默认0", 取文本(根, "PlatingCostText"), "+0.0000");
                串("电镀汇总默认0", 取文本(根, "PlatingSumText"), "计入 0.0000 元/只");
                串("电镀默认镀种", 取文本(根, "PlatingNameBox"), "镀镍");
                串("电镀默认计价", 取文本(根, "PlatingModeBox"), "按重量");
                串("电镀面积标签", 取文本(根, "PlatingAreaTag"), "自动");
                真("电镀默认未勾选", (根.FindName("PlatingEnableBox") as CheckBox).IsChecked != true);
                真("刀宽提示含下料长度 10.7", 取文本(根, "KerfHint").Contains("10.7"));
                真("无结果警告", (根.FindName("ResultWarningText") as TextBlock).Visibility == Visibility.Collapsed);
                真("模型提示含体积", 取文本(根, "ModelHintText").Contains("cm³"));
                真("模型提示面积按最多8位去尾0显示", 取文本(根, "ModelHintText").Contains("表面积 0.01 dm²"));
                真("面积框宽度足够显示8位小数", (根.FindName("PlatingAreaBox") as TextBox).Width >= 100);
                真("电镀单价框宽度足够显示完整单价", (根.FindName("PlatingPriceBox") as TextBox).Width >= 90);
                真("电镀厚度框宽度足够显示0.025", (根.FindName("PlatingThicknessBox") as ComboBox).Width >= 86);
                真("电镀加工费/损耗/批量费用框已加宽",
                    (根.FindName("PlatingProcessBox") as TextBox).Width >= 60
                    && (根.FindName("PlatingLossBox") as TextBox).Width >= 50
                    && (根.FindName("PlatingMinBox") as TextBox).Width >= 60
                    && (根.FindName("PlatingRackBox") as TextBox).Width >= 60);
                StackPanel sp = 根.FindName("ProcessPanel") as StackPanel;
                真("二道工序 4 行", sp != null && sp.Children.Count == 4);
                Border detail = 根.FindName("DetailPanel") as Border;
                真("中间量默认收起", detail != null && detail.Visibility == Visibility.Collapsed);
                真("中间量含加工成本与电镀成本汇总",
                    取文本(根, "DetailText").Contains("加工成本：0.1017 元/只（车削 0.0417 + 二道工序 0.0600）")
                    && 取文本(根, "DetailText").Contains("电镀成本：0.0000 元/只"));

                // 布局：固定元素都在 1040x680 窗口内，页脚按钮不重叠，左输入区与右结果区不重叠
                foreach (string s名 in new string[] { "DocTitleText", "RereadButton", "UnitCostText",
                    "TotalCostText", "MachiningCostTotalText", "PlatingCostTotalText",
                    "CopyButton", "ExportButton", "SettingsButton", "CloseButton", "TrendButton" })
                    在区内(根, s名, 1040, 680);
                在区内(根, "DiaModeBox", 1040, 680);
                在区内(根, "DiaStockHint", 1040, 680);
                真("走势图已移出主窗", 根.FindName("MarketChartBox") == null && 根.FindName("MarketChartCanvas") == null);
                Button 走势按钮 = 根.FindName("TrendButton") as Button;
                真("主窗提供大盘走势独立入口", 走势按钮 != null && (走势按钮.Content as string) == "大盘走势");
                Button 镀种走势按钮 = 根.FindName("PlatingTrendButton") as Button;
                真("主窗提供镀种走势独立入口", 镀种走势按钮 != null && (镀种走势按钮.Content as string) == "镀种走势");
                bool b无小图标 = 根.FindName("TrendButtonIcon") == null && 根.FindName("BrandIcon") == null;
                foreach (string s图名 in new string[] { "StepReadIcon", "StepStockIcon", "StepScrapIcon",
                    "StepTurningIcon", "StepStepsIcon", "StepPlatingIcon" })
                    if (根.FindName(s图名) != null) b无小图标 = false;
                真("主窗已去掉看不清的小图标", b无小图标);
                Window o主窗 = Window.GetWindow(根);
                真("主窗允许拖动边缘缩放", o主窗 != null && o主窗.ResizeMode == ResizeMode.CanResize);
                System.Windows.Shell.WindowChrome o缩放 = o主窗 == null ? null : System.Windows.Shell.WindowChrome.GetWindowChrome(o主窗);
                真("主窗用 WindowChrome 缩放且无系统顶边残留", o缩放 != null && o缩放.CaptionHeight == 0
                    && o缩放.GlassFrameThickness == new Thickness(0) && o缩放.ResizeBorderThickness.Left >= 4);
                真("主窗有最大化/还原按钮", 根.FindName("MaxButton") is Button);
                真("右栏有整栏滚动容器", 根.FindName("ResultScroll") is ScrollViewer);
                Rect r加工卡 = 取位置(根, (FrameworkElement)根.FindName("MachiningCostTotalText"));
                Rect r电镀卡 = 取位置(根, (FrameworkElement)根.FindName("PlatingCostTotalText"));
                真("加工成本与电镀成本两处汇总并排不重叠", r加工卡.Right <= r电镀卡.Left - 20 && r电镀卡.Right <= 1010);
                Rect r走势按钮 = 取位置(根, (FrameworkElement)根.FindName("TrendButton"));
                Rect r刷新按钮 = 取位置(根, (FrameworkElement)根.FindName("RefreshMarketButton"));
                真("大盘走势与刷新按钮不重叠", r走势按钮.Right <= r刷新按钮.Left + 0.5 && r刷新按钮.Right <= 1040);
                ScrollViewer 主滚 = 根.FindName("MainScroll") as ScrollViewer;
                真("主窗打开停在顶部", 主滚 != null && 主滚.VerticalOffset < 0.5);
                Rect r材料 = 取位置(根, (FrameworkElement)根.FindName("MaterialBox"));
                Rect r单价 = 取位置(根, (FrameworkElement)根.FindName("PriceBox"));
                Rect r单价标签 = 取位置(根, (FrameworkElement)根.FindName("PriceTag"));
                Rect r单只 = 取位置(根, (FrameworkElement)根.FindName("UnitCostText"));
                Rect r总价 = 取位置(根, (FrameworkElement)根.FindName("TotalCostText"));
                真("材料单价行未截断", r单价.Right <= r单价标签.Left + 1 && r单价标签.Right <= 1040);
                Rect r长标签 = 取位置(根, (FrameworkElement)根.FindName("LenTag"));
                Rect r档位 = 取位置(根, (FrameworkElement)根.FindName("DiaModeBox"));
                真("长度标签不压档位下拉", r长标签.Right <= r档位.Left + 0.5);
                Rect r复制 = 取位置(根, (FrameworkElement)根.FindName("CopyButton"));
                Rect r导出 = 取位置(根, (FrameworkElement)根.FindName("ExportButton"));
                Rect r设置 = 取位置(根, (FrameworkElement)根.FindName("SettingsButton"));
                真("页脚按钮不重叠", r复制.Right <= r导出.Left + 0.5 && r导出.Right <= r设置.Left + 0.5);
                真("左输入区不压右结果区", r材料.Right <= r单只.Left - 20);
                Console.WriteLine("布局：材料框右边=" + r材料.Right.ToString("0.#") + "，单只=" + r单只.Left.ToString("0.#")
                    + "~" + r单只.Right.ToString("0.#") + "，总价=" + r总价.Left.ToString("0.#") + "~" + r总价.Right.ToString("0.#"));

                // 输入校验：非空非法数字（中文逗号/全角等）标红，并在结果区明确列出字段名与改法
                TextBox 价框 = 根.FindName("PriceBox") as TextBox;
                价框.Text = "1,5";
                TextBlock 警 = 根.FindName("ResultWarningText") as TextBlock;
                SolidColorBrush 红框 = 价框.BorderBrush as SolidColorBrush;
                真("非法数字输入框标红", 红框 != null && 红框.Color == Color.FromRgb(0xD9, 0x53, 0x4F));
                真("非法数字在结果区列出字段与提示", 警 != null && 警.Visibility == Visibility.Visible
                    && 警.Text.Contains("材料单价") && 警.Text.Contains("英文小数点"));

                // 最大化/还原：标题栏 MaxButton 占满当前工作区，再点恢复原尺寸
                Button 最大化按钮 = 根.FindName("MaxButton") as Button;
                double n原宽 = o主窗.Width, n原高 = o主窗.Height;
                if (最大化按钮 != null && o主窗 != null)
                {
                    最大化按钮.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    bool b放大 = o主窗.Width > n原宽 && o主窗.Width >= SystemParameters.WorkArea.Width - 2
                        && (最大化按钮.Content as string) == "▣";
                    最大化按钮.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    bool b还原 = Math.Abs(o主窗.Width - n原宽) < 0.5 && Math.Abs(o主窗.Height - n原高) < 0.5
                        && (最大化按钮.Content as string) == "□";
                    真("最大化/还原按钮生效", b放大 && b还原);

                    // 窗口缩到较矮时（临时放开最小高度模拟内容超出），右栏应出现整栏滚动而不是截断底部内容
                    double n原最小高 = o主窗.MinHeight;
                    o主窗.MinHeight = 420;
                    o主窗.Width = 1100;
                    o主窗.Height = 420;
                    // WindowChrome 下系统窗口尺寸消息异步生效，等一帧再读 ActualHeight 与滚动范围
                    DispatcherFrame 等帧 = new DispatcherFrame();
                    Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                        new Action(delegate { 等帧.Continue = false; }));
                    Dispatcher.PushFrame(等帧);
                    o主窗.UpdateLayout();
                    ScrollViewer 右滚 = 根.FindName("ResultScroll") as ScrollViewer;
                    Console.WriteLine("缩放检查：窗口=" + o主窗.ActualWidth.ToString("0") + "x" + o主窗.ActualHeight.ToString("0")
                        + "，右栏可滚=" + (右滚 == null ? "null" : 右滚.ScrollableHeight.ToString("0.#") + "/" + 右滚.ExtentHeight.ToString("0.#")));
                    真("窗口变矮时右栏可滚动不截断", 右滚 != null && 右滚.ScrollableHeight > 0);
                    o主窗.Width = n原宽;
                    o主窗.Height = n原高;
                    o主窗.MinHeight = n原最小高;
                    o主窗.UpdateLayout();
                }
            }
            else if (s模式 == "stale")
            {
                string s行情 = 取文本(根, "MarketText");
                真("过期缓存行情行有橙字过期提醒", s行情.Contains("缓存已过期") && s行情.Contains("2 天前"));
                TextBlock 行情行 = 根.FindName("MarketText") as TextBlock;
                SolidColorBrush 橙 = 行情行 != null ? 行情行.Foreground as SolidColorBrush : null;
                真("过期缓存文字为橙色", 橙 != null && 橙.Color == Color.FromRgb(0xB3, 0x6B, 0x00));
                真("过期缓存页脚注明继续用旧缓存", 取文本(根, "FooterStatusText").Contains("继续使用上次缓存")
                    && 取文本(根, "FooterStatusText").Contains("缓存已过期"));
                string s镀行情 = 取文本(根, "PlatingMarketText");
                真("过期镀种缓存仍有价格不空白", s镀行情.Contains("沪镍连续") && s镀行情.Contains("116.60 元/kg")
                    && s镀行情.Contains("缓存已过期"));
                TextBlock 镀行情行 = 根.FindName("PlatingMarketText") as TextBlock;
                SolidColorBrush 镀橙 = 镀行情行 != null ? 镀行情行.Foreground as SolidColorBrush : null;
                真("过期镀种缓存文字为橙色", 镀橙 != null && 镀橙.Color == Color.FromRgb(0xB3, 0x6B, 0x00));
            }
            else if (s模式 == "fallback")
            {
                串("来源徽标", 取文本(根, "SourceBadgeText"), "手工录入");
                串("文档标题", 取文本(根, "DocTitleText"), "未读取到当前图纸（可手工录入）");
                真("读取提示可见", (根.FindName("ReadNotice") as TextBlock).Visibility == Visibility.Visible);
                串("外径标签", 取文本(根, "DiaTag"), "待填");
                串("单价标签", 取文本(根, "PriceTag"), "库价");
                串("单只净成本", 取文本(根, "UnitCostText"), "0.1017");
                串("总价", 取文本(根, "TotalCostText"), "¥ 1,016.67");
                真("零尺寸警告可见", (根.FindName("ResultWarningText") as TextBlock).Visibility == Visibility.Visible);
            }
            else if (s模式 == "nonrot")
            {
                串("非回转体 来源仍为当前零件", 取文本(根, "SourceBadgeText"), "当前零件");
                TextBlock 提示 = 根.FindName("ReadNotice") as TextBlock;
                真("非回转体 顶部警告可见", 提示 != null && 提示.Visibility == Visibility.Visible
                    && 提示.Text.Contains("回转体校验未通过") && 提示.Text.Contains("折弯"));
                串("非回转体 外径标签=待填", 取文本(根, "DiaTag"), "待填");
                串("非回转体 长度标签=待填", 取文本(根, "LenTag"), "待填");
                真("非回转体 模型提示含回转校验", 取文本(根, "ModelHintText").Contains("回转校验：非回转体")
                    && 取文本(根, "ModelHintText").Contains("已停自动取尺寸"));
                TextBlock 警 = 根.FindName("ResultWarningText") as TextBlock;
                真("非回转体 结果警告含未自动填入/手填/未计入折弯", 警 != null && 警.Visibility == Visibility.Visible
                    && 警.Text.Contains("未自动填入") && 警.Text.Contains("手动填写") && 警.Text.Contains("折弯/多向加工未计入"));
                string s零成本 = 取文本(根, "UnitCostText");
                TextBox 径 = 根.FindName("DiaBox") as TextBox;
                TextBox 长 = 根.FindName("LenBox") as TextBox;
                径.Text = "2";
                长.Text = "9.2";
                真("非回转体 手填尺寸后警告仍在", 警 != null && 警.Visibility == Visibility.Visible
                    && 警.Text.Contains("折弯/多向加工未计入"));
                真("非回转体 手填尺寸后可继续测算", 取文本(根, "UnitCostText") != s零成本);
            }
            else if (s模式 == "stock")
            {
                ComboBox 档位 = 根.FindName("DiaModeBox") as ComboBox;
                真("找到档位下拉", 档位 != null);
                if (档位 != null)
                {
                    串("图纸Ø1.27 默认整数档→棒料Ø2", 取文本(根, "DiaBox"), "2");
                    串("图纸Ø1.27 整数档标签", 取文本(根, "DiaTag"), "整料");
                    串("默认档位=整数", 取文本(根, "DiaModeBox"), "整数");
                    真("提示含图纸外径→向上取整", 取文本(根, "DiaStockHint").Contains("图纸外径 Ø1.27")
                        && 取文本(根, "DiaStockHint").Contains("Ø2 mm（整料）"));
                    串("整数档 单只净成本", 取文本(根, "UnitCostText"), "0.1243");
                    串("整数档 总价", 取文本(根, "TotalCostText"), "¥ 1,242.97");

                    档位.SelectedIndex = 1;
                    串("0.5档→棒料Ø1.5", 取文本(根, "DiaBox"), "1.5");
                    串("0.5档 标签", 取文本(根, "DiaTag"), "0.5档");
                    串("0.5档 下拉", 取文本(根, "DiaModeBox"), "0.5档");
                    真("0.5档 提示", 取文本(根, "DiaStockHint").Contains("图纸外径 Ø1.27")
                        && 取文本(根, "DiaStockHint").Contains("Ø1.5 mm（0.5档）"));
                    串("0.5档 单只净成本", 取文本(根, "UnitCostText"), "0.1157");
                    串("0.5档 总价", 取文本(根, "TotalCostText"), "¥ 1,157.00");

                    档位.SelectedIndex = 2;
                    串("0.1档→棒料Ø1.3", 取文本(根, "DiaBox"), "1.3");
                    串("0.1档 标签=定制", 取文本(根, "DiaTag"), "定制");
                    真("0.1档 提示含定制", 取文本(根, "DiaStockHint").Contains("Ø1.3 mm（定制）")
                        && 取文本(根, "DiaStockHint").Contains("0.1 档需定制采购"));
                    TextBlock warn = 根.FindName("ResultWarningText") as TextBlock;
                    真("0.1档 定制警告可见且含 0.1 档", warn != null && warn.Visibility == Visibility.Visible
                        && warn.Text.Contains("0.1 档") && warn.Text.Contains("定制"));
                    串("0.1档 单只净成本", 取文本(根, "UnitCostText"), "0.1129");

                    // 手动输入任意小数：显示/计算按 0.1 向上规整，失焦后输入框也规整
                    TextBox dia = 根.FindName("DiaBox") as TextBox;
                    dia.Text = "2.34";
                    串("手动 2.34 按 0.1 规整为 2.4", 取文本(根, "DiaStockHint"), "棒料：Ø2.4 mm（定制，手动） · 0.1 档需定制采购");
                    串("手动 2.34 单只按 Ø2.4", 取文本(根, "UnitCostText"), "0.1329");
                    KeyboardFocusChangedEventArgs kf = new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, Environment.TickCount, dia, null);
                    kf.RoutedEvent = Keyboard.LostKeyboardFocusEvent;
                    dia.RaiseEvent(kf);
                    串("失焦后直径框显示 2.4", 取文本(根, "DiaBox"), "2.4");

                    档位.SelectedIndex = 0;
                    串("手动+整数档 向上取整→Ø3", 取文本(根, "DiaBox"), "3");
                    串("手动+整数档 标签", 取文本(根, "DiaTag"), "整料");
                    真("手动+整数档 提示含手动/整料", 取文本(根, "DiaStockHint").Contains("Ø3 mm（整料，手动）"));
                }
            }
            else if (s模式 == "market")
            {
                串("行情模式 初始材料", 取文本(根, "MaterialBox"), "紫铜");
                串("紫铜 按自己行情 100.2", 取文本(根, "PriceBox"), "100.2");
                串("紫铜 标签=大盘价", 取文本(根, "PriceTag"), "大盘价");
                string s行情 = 取文本(根, "MarketText");
                真("紫铜行情行 含品种/市场/税价/吨价/kg价", s行情.Contains("T2紫铜棒") && s行情.Contains("上海地区")
                    && s行情.Contains("含税") && s行情.Contains("100,200") && s行情.Contains("100.20") && s行情.Contains("长江有色"));
                ComboBox 材料 = 根.FindName("MaterialBox") as ComboBox;
                真("找到材料下拉", 材料 != null);
                if (材料 != null)
                {
                    材料.SelectedItem = "H62";
                    串("H62 按自己行情 75.75", 取文本(根, "PriceBox"), "75.75");
                    串("H62 标签=大盘价", 取文本(根, "PriceTag"), "大盘价");
                    s行情 = 取文本(根, "MarketText");
                    真("H62行情行 含H62黄铜棒/75750/75.75", s行情.Contains("H62黄铜棒") && s行情.Contains("75,750")
                        && s行情.Contains("75.75"));

                    材料.SelectedItem = "HPb59-1";
                    串("HPb59-1 按自己行情 71.4", 取文本(根, "PriceBox"), "71.4");
                    s行情 = 取文本(根, "MarketText");
                    真("H59-1行情行 含H59黄铜棒/71400", s行情.Contains("H59黄铜棒") && s行情.Contains("71,400"));

                    材料.SelectedItem = "锡磷青铜";
                    串("锡磷青铜 按自己行情 96.45", 取文本(根, "PriceBox"), "96.45");
                    s行情 = 取文本(根, "MarketText");
                    真("磷铜带行情行 含佛山现货/不含税/96450", s行情.Contains("磷铜带") && s行情.Contains("佛山现货")
                        && s行情.Contains("不含税") && s行情.Contains("96,450"));

                    材料.SelectedItem = "紫铜";
                    TextBox 价 = 根.FindName("PriceBox") as TextBox;
                    价.Text = "88.88";
                    串("手动改价 标签=手动", 取文本(根, "PriceTag"), "手动");
                    材料.SelectedItem = "H62";
                    串("手动价切材料 不被覆盖", 取文本(根, "PriceBox"), "88.88");
                    串("手动价切材料 标签仍手动", 取文本(根, "PriceTag"), "手动");
                    Button 用大盘 = 根.FindName("ApplyMarketButton") as Button;
                    真("找到用大盘价按钮", 用大盘 != null);
                    if (用大盘 != null)
                    {
                        用大盘.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        串("用大盘价 切回H62行情 75.75", 取文本(根, "PriceBox"), "75.75");
                        串("用大盘价 标签恢复大盘价", 取文本(根, "PriceTag"), "大盘价");
                    }
                }
            }
            else if (s模式 == "plating")
            {
                CheckBox 启用 = 根.FindName("PlatingEnableBox") as CheckBox;
                ComboBox 计价 = 根.FindName("PlatingModeBox") as ComboBox;
                真("找到电镀启用/计价控件", 启用 != null && 计价 != null);
                if (启用 != null && 计价 != null)
                {
                    串("初始未启用 单只基线", 取文本(根, "UnitCostText"), "0.1243");
                    启用.IsChecked = true;
                    串("启用后自动面积0.01", 取文本(根, "PlatingAreaBox"), "0.01");
                    串("面积来源自动", 取文本(根, "PlatingAreaTag"), "自动");
                    串("未填单价提示计价单位 元/kg", 取文本(根, "PlatingUnitText"), "元/kg");

                    ComboBox 镀名 = 根.FindName("PlatingNameBox") as ComboBox;
                    真("镀种下拉存在", 镀名 != null);
                    TextBox 单价 = 根.FindName("PlatingPriceBox") as TextBox;
                    TextBox 面积 = 根.FindName("PlatingAreaBox") as TextBox;
                    TextBox 最低 = 根.FindName("PlatingMinBox") as TextBox;
                    TextBox 挂具 = 根.FindName("PlatingRackBox") as TextBox;
                    TextBox 总量 = 根.FindName("TotalBox") as TextBox;
                    if (镀名 != null) 镀名.Text = "镀镍";
                    计价.SelectedIndex = 1;
                    单价.Text = "50";
                    串("按面积 单位=元/dm²", 取文本(根, "PlatingUnitText"), "元/dm²");
                    串("按面积 裸费0.5 单只0.6243", 取文本(根, "UnitCostText"), "0.6243");
                    串("按面积 单件电镀+0.5000", 取文本(根, "PlatingCostText"), "+0.5000");
                    串("按面积 电镀成本汇总0.5000", 取文本(根, "PlatingCostTotalText"), "0.5000");
                    串("按面积 加工成本汇总仍0.1017", 取文本(根, "MachiningCostTotalText"), "0.1017");
                    串("按面积 汇总行", 取文本(根, "PlatingSumText"), "计入 0.5000 元/只");
                    串("按面积 总价6242.97", 取文本(根, "TotalCostText"), "¥ 6,242.97");
                    string s提示 = 取文本(根, "PlatingHintText");
                    真("按面积 提示含0.01dm²/50.00/0.5000", s提示.Contains("0.01 dm²") && s提示.Contains("50.00") && s提示.Contains("0.5000"));

                    计价.SelectedIndex = 0;
                    串("按重量 单位=元/kg", 取文本(根, "PlatingUnitText"), "元/kg");
                    串("按重量 切模式不沿用面积单价", 取文本(根, "PlatingPriceBox"), "0");
                    串("按重量 单价空标签=待填", 取文本(根, "PlatingPriceTag"), "待填");
                    单价.Text = "50";
                    串("按重量 0.048g×50=0.0024", 取文本(根, "PlatingCostText"), "+0.0024");
                    串("按重量 电镀成本汇总0.0024", 取文本(根, "PlatingCostTotalText"), "0.0024");
                    串("按重量 单只0.1267", 取文本(根, "UnitCostText"), "0.1267");
                    真("按重量 提示含净重0.0480", 取文本(根, "PlatingHintText").Contains("0.0480 g"));

                    计价.SelectedIndex = 2;
                    单价.Text = "0.01";
                    总量.Text = "100";
                    最低.Text = "100";
                    挂具.Text = "20";
                    串("按件+最低消费 单件1.2", 取文本(根, "PlatingCostText"), "+1.2000");
                    串("按件+最低消费 电镀成本汇总1.2000", 取文本(根, "PlatingCostTotalText"), "1.2000");
                    串("按件+最低消费 单只1.3243", 取文本(根, "UnitCostText"), "1.3243");
                    串("按件+最低消费 总价132.43", 取文本(根, "TotalCostText"), "¥ 132.43");
                    真("最低消费提示含120.00元/批", 取文本(根, "PlatingHintText").Contains("120.00 元/批"));

                    计价.SelectedIndex = 1;
                    面积.Text = "0.02";
                    总量.Text = "10000";
                    单价.Text = "50";
                    最低.Text = "0";
                    挂具.Text = "0";
                    串("手改面积 标签=手动", 取文本(根, "PlatingAreaTag"), "手动");
                    串("手改面积 单件电镀+1.0000", 取文本(根, "PlatingCostText"), "+1.0000");
                    串("手改面积 单只1.1243", 取文本(根, "UnitCostText"), "1.1243");

                    启用.IsChecked = false;
                    串("关闭电镀 单只回基线", 取文本(根, "UnitCostText"), "0.1243");
                    串("关闭电镀 单件电镀0", 取文本(根, "PlatingCostText"), "+0.0000");
                    串("关闭电镀 电镀成本汇总0", 取文本(根, "PlatingCostTotalText"), "0.0000");
                    串("关闭电镀 汇总0", 取文本(根, "PlatingSumText"), "计入 0.0000 元/只");
                }
            }
            else if (s模式 == "gold")
            {
                CheckBox 启用 = 根.FindName("PlatingEnableBox") as CheckBox;
                ComboBox 镀名 = 根.FindName("PlatingNameBox") as ComboBox;
                ComboBox 计价 = 根.FindName("PlatingModeBox") as ComboBox;
                ComboBox 厚度 = 根.FindName("PlatingThicknessBox") as ComboBox;
                TextBox 单价 = 根.FindName("PlatingPriceBox") as TextBox;
                TextBox 加工 = 根.FindName("PlatingProcessBox") as TextBox;
                TextBox 损耗 = 根.FindName("PlatingLossBox") as TextBox;
                Button 用行情 = 根.FindName("PlatingApplyButton") as Button;
                真("找到镀金行情控件", 启用 != null && 镀名 != null && 计价 != null && 厚度 != null && 单价 != null
                    && 加工 != null && 损耗 != null && 用行情 != null);
                if (启用 != null && 镀名 != null && 计价 != null && 厚度 != null && 单价 != null && 加工 != null && 损耗 != null && 用行情 != null)
                {
                    启用.IsChecked = true;
                    镀名.SelectedItem = "镀金";
                    串("镀金默认厚度 0.1", 取文本(根, "PlatingThicknessBox"), "0.1");
                    串("镀金默认加工费 3", 取文本(根, "PlatingProcessBox"), "3");
                    串("镀金默认损耗 1", 取文本(根, "PlatingLossBox"), "1");
                    真("镀金厚度预设含0.025/0.075/0.2/2",
                        厚度.Items.Contains("0.025") && 厚度.Items.Contains("0.075") && 厚度.Items.Contains("0.2") && 厚度.Items.Contains("2"));

                    计价.SelectedIndex = 1;
                    串("镀金按面积 自动单价18.243", 取文本(根, "PlatingPriceBox"), "18.243");
                    串("镀金单价来源=行情", 取文本(根, "PlatingPriceTag"), "行情");
                    串("镀金0.1μm 单件电镀+0.1824", 取文本(根, "PlatingCostText"), "+0.1824");
                    串("镀金0.1μm 电镀成本汇总0.1824", 取文本(根, "PlatingCostTotalText"), "0.1824");
                    串("镀金0.1μm 单只0.3038", 取文本(根, "UnitCostText"), "0.3038");
                    串("镀金0.1μm 总价3038.14", 取文本(根, "TotalCostText"), "¥ 3,038.14");
                    string s行情 = 取文本(根, "PlatingMarketText");
                    真("镀金行情行 含沪金连续/789.00元克/金属15.24/18.24/新浪财经",
                        s行情.Contains("沪金连续") && s行情.Contains("789.00 元/克") && s行情.Contains("15.24")
                        && s行情.Contains("18.24") && s行情.Contains("新浪财经"));
                    string s提示 = 取文本(根, "PlatingHintText");
                    真("镀金提示含厚度0.1μm/行情789.00/金属15.24",
                        s提示.Contains("厚 0.1 μm") && s提示.Contains("789.00 元/克") && s提示.Contains("金属 15.24"));
                    Button 镀种走势 = 根.FindName("PlatingTrendButton") as Button;
                    Rect r镀走势 = 取位置(根, (FrameworkElement)根.FindName("PlatingTrendButton"));
                    Rect r镀用 = 取位置(根, (FrameworkElement)根.FindName("PlatingApplyButton"));
                    Rect r镀刷 = 取位置(根, (FrameworkElement)根.FindName("PlatingRefreshButton"));
                    真("镀种走势/用行情/刷新三个按钮不重叠且不出右边界",
                        镀种走势 != null && 镀种走势.IsEnabled && r镀走势.Right <= r镀用.Left + 0.5
                        && r镀用.Right <= r镀刷.Left + 0.5 && r镀刷.Right <= 1040);

                    厚度.SelectedItem = "0.2";
                    串("镀金0.2μm 自动单价33.487", 取文本(根, "PlatingPriceBox"), "33.487");
                    串("镀金0.2μm 单件电镀+0.3349", 取文本(根, "PlatingCostText"), "+0.3349");
                    串("镀金0.2μm 单只0.4563", 取文本(根, "UnitCostText"), "0.4563");
                    串("镀金0.2μm 总价4562.54", 取文本(根, "TotalCostText"), "¥ 4,562.54");

                    厚度.SelectedItem = "0.05";
                    串("镀金0.05μm 自动单价10.622", 取文本(根, "PlatingPriceBox"), "10.622");
                    串("镀金0.05μm 单只0.2276", 取文本(根, "UnitCostText"), "0.2276");

                    // 手改单价后切厚度不覆盖；点「用镀种行情」恢复
                    单价.Text = "88";
                    串("手改电镀单价 标签=手动", 取文本(根, "PlatingPriceTag"), "手动");
                    厚度.SelectedItem = "0.1";
                    串("手改单价 切厚度仍为88", 取文本(根, "PlatingPriceBox"), "88");
                    串("手改单价 单只1.0014", 取文本(根, "UnitCostText"), "1.0014");
                    用行情.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    串("用镀种行情 恢复18.243", 取文本(根, "PlatingPriceBox"), "18.243");
                    串("用镀种行情 标签回行情", 取文本(根, "PlatingPriceTag"), "行情");

                    // 加工费/损耗改动自动重算
                    加工.Text = "5";
                    串("加工费5 自动单价20.243", 取文本(根, "PlatingPriceBox"), "20.243");
                    串("加工费5 单只0.3238", 取文本(根, "UnitCostText"), "0.3238");
                    损耗.Text = "1.2";
                    串("损耗1.2 自动单价23.292", 取文本(根, "PlatingPriceBox"), "23.292");

                    // 切到镀镍走自己的行情（1#镍 116.6元/kg）
                    镀名.SelectedItem = "镀镍";
                    串("切镀镍默认厚度2", 取文本(根, "PlatingThicknessBox"), "2");
                    真("切镀镍行情行含沪镍连续/116.60元kg", 取文本(根, "PlatingMarketText").Contains("沪镍连续")
                        && 取文本(根, "PlatingMarketText").Contains("116.60 元/kg"));
                    真("切镀镍自动单价=2.021", 取文本(根, "PlatingPriceBox") == "2.021");

                    // 非法/自定义厚度即时校验与重算
                    厚度.Text = "abc";
                    ComboBox 厚度框 = 根.FindName("PlatingThicknessBox") as ComboBox;
                    SolidColorBrush 厚红 = 厚度框 != null ? 厚度框.BorderBrush as SolidColorBrush : null;
                    真("非法电镀厚度标红", 厚红 != null && 厚红.Color == Color.FromRgb(0xD9, 0x53, 0x4F));
                    真("非法电镀厚度警告可见", 取文本(根, "ResultWarningText").Contains("电镀厚度"));
                    厚度.Text = "0.15";
                    真("手输厚度即时重算不等待失焦", 取文本(根, "PlatingHintText").Contains("厚 0.15 μm"));

                    // 切到无行情镀锡：自动单价必须清 0、标红并提示“不会沿用上一镀种价格”
                    镀名.SelectedItem = "镀锡";
                    串("切无行情镀锡 单价清0", 取文本(根, "PlatingPriceBox"), "0");
                    串("切无行情镀锡 标签=缺行情", 取文本(根, "PlatingPriceTag"), "缺行情");
                    TextBlock 警锡 = 根.FindName("ResultWarningText") as TextBlock;
                    真("切无行情镀锡 警告提示不沿用旧价", 警锡 != null && 警锡.Visibility == Visibility.Visible
                        && 警锡.Text.Contains("已清空电镀单价") && 警锡.Text.Contains("不会沿用上一镀种价格"));
                    // 镀铬无对应期货连续合约：不抓瞎也不空白，明确提示手填单价
                    镀名.SelectedItem = "镀铬";
                    串("切无期货镀铬 单价清0", 取文本(根, "PlatingPriceBox"), "0");
                    string s铬 = 取文本(根, "PlatingMarketText");
                    真("切无期货镀铬 明确提示暂无公开期货行情/手填", s铬.Contains("镀铬") && s铬.Contains("暂无公开期货行情")
                        && s铬.Contains("手填单价"));
                    SolidColorBrush 价红 = 单价.BorderBrush as SolidColorBrush;
                    真("切无行情镀锡 单价红框", 价红 != null && 价红.Color == Color.FromRgb(0xD9, 0x53, 0x4F));

                    // 排版复核：底部长单价、厚度 0.025 等文本都要能在框内完整显示
                    镀名.SelectedItem = "镀金";
                    计价.SelectedIndex = 1;
                    厚度.SelectedItem = "0.025";
                    串("镀金厚度0.025 文本完整", 取文本(根, "PlatingThicknessBox"), "0.025");
                    真("镀金0.025μm 单价文本非空", 取文本(根, "PlatingPriceBox").Length >= 5);
                    真("电镀单价18.243 可完整显示", 文本宽度(取文本(根, "PlatingPriceBox"), 13) <= (根.FindName("PlatingPriceBox") as TextBox).Width - 18);
                    真("电镀厚度0.025 可完整显示", 文本宽度("0.025", 13) <= (根.FindName("PlatingThicknessBox") as ComboBox).Width - 37);
                }
            }
            else if (s模式 == "settings")
            {
                StackPanel mp = 根.FindName("MaterialPanel") as StackPanel;
                StackPanel pp = 根.FindName("ProcessPanel") as StackPanel;
                StackPanel 镀p = 根.FindName("PlatingPanel") as StackPanel;
                真("材料库 4 行", mp != null && mp.Children.Count == 4);
                真("镀种行情库 7 行", 镀p != null && 镀p.Children.Count == 7);
                真("工序模板 4 行", pp != null && pp.Children.Count == 4);
                if (镀p != null && 镀p.Children.Count > 0)
                {
                    Grid 首镀行 = 镀p.Children[0] as Grid;
                    TextBox 镀名框 = 首镀行 != null && 首镀行.Children.Count > 1 ? 首镀行.Children[0] as TextBox : null;
                    TextBox 镀品种框 = 首镀行 != null && 首镀行.Children.Count > 1 ? 首镀行.Children[1] as TextBox : null;
                    串("首镀种=镀金", 镀名框 != null ? 镀名框.Text : "<无>", "镀金");
                    串("镀金行情品种=99黄金@上海地区", 镀品种框 != null ? 镀品种框.Text : "<无>", "99黄金@上海地区");
                }
                if (mp != null && mp.Children.Count > 0)
                {
                    Grid 首行 = mp.Children[0] as Grid;
                    TextBox 品种框 = 首行 != null && 首行.Children.Count > 3 ? 首行.Children[3] as TextBox : null;
                    串("首行行情品种=H59黄铜棒", 品种框 != null ? 品种框.Text : "<无>", "H59黄铜棒");
                }
                串("默认总量", 取文本(根, "TotalBox"), "10000");
                串("默认刀宽", 取文本(根, "KerfBox"), "1.5");
                串("默认料棒长度", 取文本(根, "BarLenBox"), "2500");
                串("默认料尾长度", 取文本(根, "TailBox"), "250");
                串("默认电镀镀种", 取文本(根, "PlatingNameBox"), "镀镍");
                串("默认电镀计价", 取文本(根, "PlatingModeBox"), "按重量");
                真("默认电镀默认未启用", (根.FindName("PlatingEnableBox") as CheckBox).IsChecked != true);
                在区内(根, "SaveButton", 920, 680);
                在区内(根, "ExportConfigButton", 920, 680);
                在区内(根, "ImportConfigButton", 920, 680);
                在区内(根, "MaterialPanel", 920, 680);
                真("参数窗提供导出/导入参数按钮", 根.FindName("ExportConfigButton") is Button
                    && 根.FindName("ImportConfigButton") is Button);
                Rect r保存 = 取位置(根, (FrameworkElement)根.FindName("SaveButton"));
                Rect r状态 = 取位置(根, (FrameworkElement)根.FindName("SettingsStatusText"));
                Rect r导出按钮 = 取位置(根, (FrameworkElement)根.FindName("ExportConfigButton"));
                真("设置页脚状态与按钮不重叠", r状态.Right <= r保存.Left + 1 && r状态.Right <= r导出按钮.Left + 1);
                ScrollViewer 设滚 = 根.FindName("SettingsScroll") as ScrollViewer;
                真("参数窗打开停在顶部", 设滚 != null && 设滚.VerticalOffset < 0.5);
                真("参数窗电镀单价框宽度足够", (根.FindName("PlatingPriceBox") as TextBox).Width >= 90);
                真("参数窗电镀最低消费/挂具框已加宽",
                    (根.FindName("PlatingMinBox") as TextBox).Width >= 68
                    && (根.FindName("PlatingRackBox") as TextBox).Width >= 68);
                真("参数窗标题栏已去掉小图标", 根.FindName("BrandIcon") == null);
            }
            else if (s模式 == "area")
            {
                串("小面积自动回填保留8位", 取文本(根, "PlatingAreaBox"), "0.00624512");
                真("模型提示面积8位", 取文本(根, "ModelHintText").Contains("表面积 0.00624512 dm²"));
                CheckBox 启用 = 根.FindName("PlatingEnableBox") as CheckBox;
                ComboBox 计价 = 根.FindName("PlatingModeBox") as ComboBox;
                启用.IsChecked = true;
                计价.SelectedIndex = 1;
                真("电镀提示面积8位", 取文本(根, "PlatingHintText").Contains("0.00624512 dm²"));
                真("小面积切换计价后不被截断", 取文本(根, "PlatingAreaBox") == "0.00624512");
            }
            else if (s模式 == "fix")
            {
                串("净重4位小数不被截断", 取文本(根, "WeightBox"), "0.0481");
                TextBox 价 = 根.FindName("PriceBox") as TextBox;
                价.Text = "";
                串("材料单价清空 标签=待填", 取文本(根, "PriceTag"), "待填");
                TextBlock 警 = 根.FindName("ResultWarningText") as TextBlock;
                真("材料单价清空 不产生非法数字警告", 警 == null || 警.Visibility == Visibility.Collapsed);

                // 清空后保存记忆不应把“手动 0”写入按图号记忆
                if (成本窗实例 != null)
                {
                    MethodInfo mi保存 = typeof(DpWpfCostWindow).GetMethod("保存记忆",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (mi保存 != null) mi保存.Invoke(成本窗实例, null);
                }
                DpCostStoreData d配置 = DpCostStore.加载();
                DpCostSaved sv = DpCostStore.取按图号(d配置, "DP7.740.1025");
                真("清空单价不写手动0记忆", sv == null || sv.n材料单价 < 0);

                价.Text = "115";
                串("重新填写正数 标签=手动", 取文本(根, "PriceTag"), "手动");

                // 二道工序负单价：标红、警告、不冲减成本
                StackPanel sp = 根.FindName("ProcessPanel") as StackPanel;
                // 选第二行（默认单价 0 的“铣扁”），负价被忽略按 0 计后单只成本应完全不变
                Grid 首工序 = sp != null && sp.Children.Count > 1 ? sp.Children[1] as Grid : null;
                TextBox 工序价 = 首工序 != null && 首工序.Children.Count > 1 ? 首工序.Children[1] as TextBox : null;
                真("找到零价工序单价框", 工序价 != null);
                if (工序价 != null)
                {
                    string s基成本 = 取文本(根, "UnitCostText");
                    工序价.Text = "-5";
                    SolidColorBrush 红 = 工序价.BorderBrush as SolidColorBrush;
                    真("负工序单价标红", 红 != null && 红.Color == Color.FromRgb(0xD9, 0x53, 0x4F));
                    真("负工序单价警告", 警 != null && 警.Visibility == Visibility.Visible && 警.Text.Contains("不能为负"));
                    串("负工序单价不冲减成本", 取文本(根, "UnitCostText"), s基成本);
                    工序价.Text = "0";
                }

                // 料棒<=料尾：警告且不静默按0算
                TextBox 尾 = 根.FindName("TailBox") as TextBox;
                尾.Text = "2500";
                真("料尾>=料棒 警告可见", 警 != null && 警.Visibility == Visibility.Visible
                    && 警.Text.Contains("料尾长度不小于料棒长度"));
                尾.Text = "250";
                真("恢复合理料尾 警告消失", 警 == null || 警.Visibility == Visibility.Collapsed);

                // 电镀面积模式：非法厚度标红提示、自定义厚度即时重算
                CheckBox 启用 = 根.FindName("PlatingEnableBox") as CheckBox;
                ComboBox 计价 = 根.FindName("PlatingModeBox") as ComboBox;
                TextBox 镀价 = 根.FindName("PlatingPriceBox") as TextBox;
                ComboBox 厚度 = 根.FindName("PlatingThicknessBox") as ComboBox;
                启用.IsChecked = true;
                计价.SelectedIndex = 1;
                镀价.Text = "50";
                厚度.Text = "abc";
                SolidColorBrush 厚红 = 厚度 != null ? 厚度.BorderBrush as SolidColorBrush : null;
                真("非法厚度标红", 厚红 != null && 厚红.Color == Color.FromRgb(0xD9, 0x53, 0x4F));
                真("非法厚度警告", 警 != null && 警.Visibility == Visibility.Visible && 警.Text.Contains("电镀厚度"));
                厚度.Text = "0.15";
                SolidColorBrush 厚常 = 厚度 != null ? 厚度.BorderBrush as SolidColorBrush : null;
                真("合法厚度恢复边框", 厚常 != null && 厚常.Color == Color.FromRgb(0xCB, 0xD9, 0xE8));
                真("手输厚度即时重算", 取文本(根, "PlatingHintText").Contains("厚 0.15 μm"));
            }
            else if (s模式 == "reload")
            {
                串("参数窗保存后 刀宽同步", 取文本(根, "KerfBox"), "3");
                串("参数窗保存后 总量同步", 取文本(根, "TotalBox"), "5000");
                串("参数窗保存后 工序模板同步", 取文本(根, "ProcessSumText"), "合计 0.1000 元/只");
                ComboBox 镀名 = 根.FindName("PlatingNameBox") as ComboBox;
                真("参数窗保存后 镀种下拉含新增镀种", 镀名 != null && 镀名.Items.Contains("测试镀"));
                真("参数窗保存后 总量文字同步", 取文本(根, "TotalQtyText").Contains("5,000"));
            }
            else if (s模式 == "settingsbad")
            {
                真("重复材料名保存被拒绝", 取文本(根, "SettingsStatusText").Contains("重复材料"));
                Window w设 = Window.GetWindow(根);
                真("重复材料校验失败参数窗保持打开", w设 != null && w设.IsVisible);
            }
            else if (s模式 == "trend")
            {
                ComboBox 品种 = 根.FindName("SeriesBox") as ComboBox;
                真("走势窗为独立窗口", 根.FindName("MainScroll") == null && 根.FindName("TrendCanvas") != null);
                真("走势窗品种下拉 6 个合约", 品种 != null && 品种.Items.Count == 6 && 品种.SelectedIndex == 0);
                真("走势窗默认跟随当前材料映射", 取文本(根, "MaterialHintText").Contains("紫铜") && 取文本(根, "MaterialHintText").Contains("T2紫铜棒"));
                真("走势窗标题含沪铜连续", 取文本(根, "TrendTitle").Contains("沪铜连续"));
                真("走势窗元信息含最新", 取文本(根, "TrendMeta").Contains("最新"));
                Canvas 图 = 根.FindName("TrendCanvas") as Canvas;
                真("走势窗已绘制曲线", 图 != null && 图.Visibility == Visibility.Visible && 图.Children.Count > 15);
                TextBlock 空 = 根.FindName("TrendEmpty") as TextBlock;
                真("走势窗空提示已隐藏", 空 != null && 空.Visibility == Visibility.Collapsed);
                真("走势窗刷新按钮启用", (根.FindName("RefreshTrendButton") as Button).IsEnabled);
                真("走势窗标题栏已去掉小图标", 根.FindName("BrandIcon") == null);
            }
            else if (s模式 == "trendcache")
            {
                ComboBox 品种 = 根.FindName("SeriesBox") as ComboBox;
                真("镀种走势窗 默认选中黄金连续", 品种 != null && 品种.Items.Count == 6 && 品种.SelectedIndex == 1);
                string s提示 = 取文本(根, "MaterialHintText");
                真("镀种走势窗 提示含镀金/沪金连续/本地缓存", s提示.Contains("镀金") && s提示.Contains("沪金连续")
                    && s提示.Contains("本地缓存"));
                真("断网走势窗 标题标注缓存", 取文本(根, "TrendTitle").Contains("沪金连续")
                    && 取文本(根, "TrendTitle").Contains("缓存"));
                真("断网走势窗 元信息仍有最新价", 取文本(根, "TrendMeta").Contains("最新"));
                Canvas 图 = 根.FindName("TrendCanvas") as Canvas;
                真("断网走势窗 用缓存绘制曲线不空白", 图 != null && 图.Visibility == Visibility.Visible && 图.Children.Count > 10);
                TextBlock 空 = 根.FindName("TrendEmpty") as TextBlock;
                真("断网走势窗 空提示隐藏", 空 != null && 空.Visibility == Visibility.Collapsed);
                string s状态 = 取文本(根, "TrendStatusText");
                真("断网走势窗 状态提示显示上次缓存与网络原因", s状态.Contains("显示上次缓存") && s状态.Contains("已禁用联网"));
                TextBlock 状态 = 根.FindName("TrendStatusText") as TextBlock;
                SolidColorBrush 橙 = 状态 != null ? 状态.Foreground as SolidColorBrush : null;
                真("断网走势窗 缓存状态为橙色", 橙 != null && 橙.Color == Color.FromRgb(0xB3, 0x6B, 0x00));
            }
        }

        static void 存截图(Window w, string s截图)
        {
            if (string.IsNullOrEmpty(s截图) || w == null) return;
            w.UpdateLayout();
            RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth) * 2,
                (int)Math.Ceiling(w.ActualHeight) * 2, 192, 192, PixelFormats.Pbgra32);
            rtb.Render((Visual)w.Content);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(s截图, FileMode.Create, FileAccess.Write))
                enc.Save(fs);
        }

        static int 取配置行数(FrameworkElement 根)
        {
            StackPanel p = 根 == null ? null : 根.FindName("RowsPanel") as StackPanel;
            return p == null ? -1 : p.Children.Count;
        }

        static Grid 取配置行网格(FrameworkElement 根, int i行)
        {
            StackPanel p = 根 == null ? null : 根.FindName("RowsPanel") as StackPanel;
            if (p == null || i行 < 0 || i行 >= p.Children.Count) return null;
            Border b = p.Children[i行] as Border;
            return b == null ? null : b.Child as Grid;
        }

        static TextBox 取行新名(FrameworkElement 根, int i行)
        {
            Grid g = 取配置行网格(根, i行);
            return g != null && g.Children.Count >= 5 ? g.Children[3] as TextBox : null;
        }

        static TextBlock 取行状态框(FrameworkElement 根, int i行)
        {
            Grid g = 取配置行网格(根, i行);
            return g != null && g.Children.Count >= 5 ? g.Children[4] as TextBlock : null;
        }

        static TextBlock 取行原名称框(FrameworkElement 根, int i行)
        {
            Grid g = 取配置行网格(根, i行);
            return g != null && g.Children.Count >= 5 ? g.Children[2] as TextBlock : null;
        }

        static Border 取行当前徽标(FrameworkElement 根, int i行)
        {
            Grid g = 取配置行网格(根, i行);
            return g != null && g.Children.Count >= 5 ? g.Children[1] as Border : null;
        }

        static string 取行状态(FrameworkElement 根, int i行)
        {
            TextBlock t = 取行状态框(根, i行);
            return t == null ? "<无状态>" : (t.Text ?? "");
        }

        static string 取行原名(FrameworkElement 根, int i行)
        {
            TextBlock t = 取行原名称框(根, i行);
            return t == null ? "<无原名>" : (t.Text ?? "");
        }

        static void 点按钮(FrameworkElement 根, string s名)
        {
            Button b = 根.FindName(s名) as Button;
            if (b == null) { 失败("找不到按钮 " + s名); return; }
            if (!b.IsEnabled) { 失败("按钮不可用 " + s名); return; }
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        static int 运行表格烟测(string s模式, string s根)
        {
            i通过 = 0;
            i失败 = 0;
            模拟表格宿主 宿主 = new 模拟表格宿主();
            DpWpfTableWindow 窗实例 = null;
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1200);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        FrameworkElement 根 = 找根(w);
                        Console.WriteLine("窗口：" + (int)Math.Ceiling(w.ActualWidth) + "x" + (int)Math.Ceiling(w.ActualHeight));
                        存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
                        真("表格窗口不透明", !w.AllowsTransparency);
                        断言表格主窗(w, 根, 宿主, 窗实例);
                        存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT2"));
                    }
                    catch (Exception ex)
                    {
                        失败("表格烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); }
                    catch { }
                };
                o计时.Start();
                窗实例 = new DpWpfTableWindow(宿主);
                using (窗实例)
                    窗实例.ShowDialog();
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static Dp表格数据 取表格工作数据(DpWpfTableWindow 窗)
        {
            FieldInfo fi = typeof(DpWpfTableWindow).GetField("o工作数据", BindingFlags.Instance | BindingFlags.NonPublic);
            return fi == null ? null : fi.GetValue(窗) as Dp表格数据;
        }

        static void 断言表格主窗(Window w, FrameworkElement 根, 模拟表格宿主 宿主, DpWpfTableWindow 窗)
        {
            真("表格窗口类型正确", 窗 != null);
            if (窗 == null) return;
            串("表格 文档标题", 取文本(根, "DocTitleText"), "DP装配体.SLDDRW");
            ComboBox 表选择 = 根.FindName("TableCombo") as ComboBox;
            真("表格 清单两项", 表选择 != null && 表选择.Items.Count == 2 && 表选择.SelectedIndex == 0);
            真("表格 默认选普通表格可编辑", 取文本(根, "TableInfoText").Contains("可批量编辑"));
            DataGrid 格 = 根.FindName("TableGrid") as DataGrid;
            真("表格 网格3行4列", 格 != null && 格.Items.Count == 3 && 格.Columns.Count == 4);
            真("表格 网格禁用内联编辑防崩溃", 格 != null && 格.IsReadOnly);
            格.UpdateLayout();
            IInputElement 命中 = 格.InputHitTest(new Point(150, 45));
            DependencyObject 命父 = 命中 as DependencyObject;
            while (命父 != null && !(命父 is DataGridCell)) 命父 = VisualTreeHelper.GetParent(命父);
            真("表格 网格可正常点击命中", 命父 is DataGridCell);
            Button 应用 = 根.FindName("ApplyButton") as Button;
            Button 整理 = 根.FindName("FormatButton") as Button;
            真("表格 初始可应用可整理", 应用 != null && 应用.IsEnabled && 整理 != null && 整理.IsEnabled);
            真("表格 初始未修改提示", 取文本(根, "GridHintText").Contains("3 行 × 4 列")
                && 取文本(根, "GridHintText").Contains("未修改"));
            TextBox 编辑框 = 根.FindName("CellEditBox") as TextBox;
            真("表格 原地编辑框存在且初始隐藏", 编辑框 != null && 编辑框.Visibility == Visibility.Collapsed);

            // 覆盖原单元格的原地编辑框（不通过 DataGrid 内联编辑）]
            try { if (格.SelectedCells != null) 格.SelectedCells.Clear(); 格.CurrentCell = new DataGridCellInfo(格.Items[1], 格.Columns[0]); 格.SelectedCells.Add(new DataGridCellInfo(格.Items[1], 格.Columns[0])); } catch { }
            try { 根.Dispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.ContextIdle); } catch { }
            if (编辑框 != null)
            {
                窗.开始原地编辑(false, null);
                存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT_EDIT"));
                try { 格.CurrentCell = 格.CurrentCell; } catch { }
                try { 根.Dispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.ContextIdle); } catch { }
                真("表格 编辑中当前格同步不关闭编辑框", 编辑框.Visibility == Visibility.Visible);
                真("表格 原地编辑框显示在单元格上", 编辑框.Visibility == Visibility.Visible && 编辑框.Text == "1"
                    && Math.Abs(编辑框.Margin.Left - 44) < 0.1 && Math.Abs(编辑框.Margin.Top - 60) < 0.1
                    && Math.Abs(编辑框.Width - 120) < 1 && 编辑框.TextAlignment == TextAlignment.Center);
                编辑框.Text = "10";
                窗.结束原地编辑(true, false);
                Dp表格数据 数据0 = 取表格工作数据(窗);
                真("表格 原地编辑写入工作数据", 数据0 != null && 数据0.文本(1, 0) == "10"
                    && 编辑框.Visibility == Visibility.Collapsed
                    && 取文本(根, "FooterStatusText").Contains("已暂存第 2 行第 1 列"));
                窗.开始原地编辑(false, null);
                编辑框.Text = "1";
                窗.结束原地编辑(true, false);
            }
            try { if (格.SelectedCells != null) 格.SelectedCells.Clear(); } catch { }

            // 查找替换（本地暂存，不立即写 SolidWorks）
            ((TextBox)根.FindName("FindBox")).Text = "螺母";
            ((TextBox)根.FindName("ReplaceBox")).Text = "螺帽";
            点按钮(根, "ReplaceButton");
            Dp表格数据 数据 = 取表格工作数据(窗);
            真("表格 查找替换生效", 数据 != null && 数据.文本(1, 1) == "M6螺帽");
            真("表格 查找替换页脚", 取文本(根, "FooterStatusText").Contains("已在本地替换 1 个单元格"));
            真("表格 修改计数1", 取文本(根, "GridHintText").Contains("待应用") && 取文本(根, "GridHintText").Contains("1 格文本"));

            // 多格粘贴（从第2行第3列开始；直接传入制表符文本避免烟测进程剪贴板被占用）
            try
            {
                if (格 != null && 格.Items.Count > 1 && 格.Columns.Count > 2)
                    格.CurrentCell = new DataGridCellInfo(格.Items[1], 格.Columns[2]);
            }
            catch { }
            窗.粘贴文本("P1\tP2\r\nP3\tP4");
            数据 = 取表格工作数据(窗);
            真("表格 多格粘贴生效", 数据 != null && 数据.文本(1, 2) == "P1" && 数据.文本(1, 3) == "P2"
                && 数据.文本(2, 2) == "P3" && 数据.文本(2, 3) == "P4");
            真("表格 粘贴页脚", 取文本(根, "FooterStatusText").Contains("已粘贴 2 行 × 2 列")
                && 取文本(根, "FooterStatusText").Contains("更新 4 格"));
            真("表格 修改计数5", 取文本(根, "GridHintText").Contains("5 格文本"));
            真("表格 文本修改尚未调用宿主", 宿主.i写回次数 == 0);

            // 应用文本
            点按钮(根, "ApplyButton");
            真("表格 写回宿主次数", 宿主.i写回次数 == 1);
            真("表格 写回宿主内容", 宿主.l表[0].文本(1, 1) == "M6螺帽" && 宿主.l表[0].文本(2, 3) == "P4");
            真("表格 写回后提示手动保存", 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("文本 5 格")
                && 取文本(根, "FooterStatusText").Contains("不自动保存"));
            真("表格 写回后未修改", 取文本(根, "GridHintText").Contains("未修改"));

            // 一键整理格式：先加入待应用，点击应用后才调用宿主
            ((TextBox)根.FindName("RowHeightBox")).Text = "6.5";
            ((TextBox)根.FindName("ColWidthBox")).Text = "25";
            ((TextBox)根.FindName("LastColWidthBox")).Text = "35";
            点按钮(根, "FormatButton");
            真("表格 整理暂存不调宿主", 宿主.i整理次数 == 0 && 取文本(根, "FooterStatusText").Contains("加入待应用"));
            真("表格 整理摘要待应用", 取文本(根, "FormatSummaryText").Contains("待应用：")
                && 取文本(根, "FormatSummaryText").Contains("末列宽 35 mm"));
            点按钮(根, "ApplyButton");
            真("表格 整理宿主次数", 宿主.i整理次数 == 1 && 宿主.o最后格式 != null && 宿主.i最后格式索引 == 0);
            真("表格 整理选项", 宿主.o最后格式 != null && 宿主.o最后格式.b设置行高 && Math.Abs(宿主.o最后格式.n行高mm - 6.5) < 1e-9
                && 宿主.o最后格式.b设置列宽 && Math.Abs(宿主.o最后格式.n列宽mm - 25) < 1e-9
                && 宿主.o最后格式.b设置末列宽 && Math.Abs(宿主.o最后格式.n末列宽mm - 35) < 1e-9
                && 宿主.o最后格式.b锁定列宽 && 宿主.o最后格式.b锁定行高);
            真("表格 整理后末列宽生效", Math.Abs(宿主.l表[0].l列宽mm[3] - 35) < 1e-9
                && Math.Abs(宿主.l表[0].l列宽mm[0] - 25) < 1e-9);
            真("表格 整理后行列锁定", 宿主.l表[0].l锁定列宽[3] && 宿主.l表[0].l锁定行高[0]);
            真("表格 整理应用后提示", 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("格式："));
            格 = 根.FindName("TableGrid") as DataGrid;

            // 结构操作：本地插行、插列，点击应用后才调用宿主并只刷新一次
            try { 格.CurrentCell = new DataGridCellInfo(格.Items[1], 格.Columns[1]); } catch { }
            点按钮(根, "InsertRowBelowButton");
            真("表格 下方插入行本地暂存", 宿主.i插入行次数 == 0 && 格.Items.Count == 4
                && 取文本(根, "FooterStatusText").Contains("已在本地插入 1 行")
                && 取文本(根, "GridHintText").Contains("4 行 × 4 列")
                && 取文本(根, "GridHintText").Contains("插入 1 行"));
            try { 格.CurrentCell = new DataGridCellInfo(格.Items[1], 格.Columns[1]); } catch { }
            点按钮(根, "InsertColRightButton");
            真("表格 右侧插入列本地暂存", 宿主.i插入列次数 == 0 && 格.Columns.Count == 5
                && 取文本(根, "FooterStatusText").Contains("已在本地插入 1 列")
                && 取文本(根, "GridHintText").Contains("4 行 × 5 列")
                && 取文本(根, "GridHintText").Contains("插入 1 列"));
            try { 格.CurrentCell = new DataGridCellInfo(格.Items[1], 格.Columns[1]); } catch { }
            if (格.SelectedCells != null) 格.SelectedCells.Clear();
            try { 格.CurrentCell = new DataGridCellInfo(格.Items[1], 格.Columns[1]); } catch { }
            点按钮(根, "MergeCellsButton");
            真("表格 合并单格被拦截", 宿主.i合并次数 == 0
                && 取文本(根, "FooterStatusText").Contains("至少选择两个单元格"));
            Button 上插 = 根.FindName("InsertRowAboveButton") as Button;
            Button 合并 = 根.FindName("MergeCellsButton") as Button;
            真("表格 普通表结构按钮可用", 上插 != null && 上插.IsEnabled && 合并 != null && 合并.IsEnabled);
            点按钮(根, "ApplyButton");
            真("表格 结构应用调用宿主", 宿主.i插入行次数 == 1 && 宿主.i插入列次数 == 1
                && 宿主.l表[0].行数 == 4 && 宿主.l表[0].列数 == 5);
            格 = 根.FindName("TableGrid") as DataGrid;
            真("表格 结构应用后刷新", 格 != null && 格.Items.Count == 4 && 格.Columns.Count == 5
                && 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("插入 1 行")
                && 取文本(根, "FooterStatusText").Contains("插入 1 列")
                && 取文本(根, "GridHintText").Contains("未修改"));

            // 多格合并：本地合并 + 覆盖层显示，点应用后才调用宿主
            格.UpdateLayout();
            try
            {
                if (格.SelectedCells != null) 格.SelectedCells.Clear();
                格.SelectedCells.Add(new DataGridCellInfo(格.Items[1], 格.Columns[1]));
                格.SelectedCells.Add(new DataGridCellInfo(格.Items[2], 格.Columns[2]));
            }
            catch { }
            点按钮(根, "MergeCellsButton");
            Dp表格数据 并数据 = 取表格工作数据(窗);
            真("表格 合并本地生效", 并数据 != null && 并数据.l合并.Count == 1
                && 并数据.l合并[0].i起始行 == 1 && 并数据.l合并[0].i结束行 == 2
                && 并数据.l合并[0].i起始列 == 1 && 并数据.l合并[0].i结束列 == 2);
            try { 根.Dispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.ContextIdle); } catch { }
            Canvas 合并层 = 根.FindName("MergedOverlay") as Canvas;
            真("表格 合并覆盖层绘制", 合并层 != null && 合并层.Children.Count == 1);
            Border 合并块 = 合并层 != null && 合并层.Children.Count > 0 ? 合并层.Children[0] as Border : null;
            TextBlock 合并文本 = 合并块 == null ? null : 合并块.Child as TextBlock;
            真("表格 合并文本对齐与单元格一致", 合并文本 != null && 合并文本.TextAlignment == TextAlignment.Center);
            存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT_MERGE"));
            真("表格 合并尚未调用宿主", 宿主.i合并次数 == 0 && 宿主.l表[0].l合并.Count == 0);
            点按钮(根, "ApplyButton");
            真("表格 合并应用调用宿主", 宿主.i合并次数 == 1 && 宿主.l表[0].l合并.Count == 1);
            真("表格 合并应用后保留", 取表格工作数据(窗).l合并.Count == 1
                && 取文本(根, "FooterStatusText").Contains("合并 1 处"));
            格 = 根.FindName("TableGrid") as DataGrid;

            // 1×N 合并（单行多列）也要显示为合并单元格
            格.UpdateLayout();
            try
            {
                if (格.SelectedCells != null) 格.SelectedCells.Clear();
                格.SelectedCells.Add(new DataGridCellInfo(格.Items[3], 格.Columns[1]));
                格.SelectedCells.Add(new DataGridCellInfo(格.Items[3], 格.Columns[3]));
            }
            catch { }
            点按钮(根, "MergeCellsButton");
            Dp表格数据 单行并 = 取表格工作数据(窗);
            真("表格 单行合并本地生效", 单行并 != null && 单行并.l合并.Count == 2
                && DpTableCore.包含合并区域(单行并.l合并, new Dp表格合并区域 { i起始行 = 3, i结束行 = 3, i起始列 = 1, i结束列 = 3 }));
            try { 根.Dispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.ContextIdle); } catch { }
            存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT_MERGE1N"));
            Canvas 合并层2 = 根.FindName("MergedOverlay") as Canvas;
            真("表格 单行合并覆盖层绘制", 合并层2 != null && 合并层2.Children.Count == 2);
            点按钮(根, "ApplyButton");
            真("表格 单行合并应用后保留", 取表格工作数据(窗).l合并.Count == 2
                && 宿主.l表[0].l合并.Count == 2 && 宿主.i合并次数 == 2
                && 取文本(根, "FooterStatusText").Contains("合并 1 处"));
            格 = 根.FindName("TableGrid") as DataGrid;

            // 切换材料明细表：只读，但格式整理可暂存并由应用按钮写回
            表选择.SelectedIndex = 1;
            真("表格 BOM只读", 格.IsReadOnly && !应用.IsEnabled);
            真("表格 BOM结构按钮禁用", 上插 != null && !上插.IsEnabled && 合并 != null && !合并.IsEnabled);
            真("表格 BOM可整理", 整理.IsEnabled && 取文本(根, "GridHintText").Contains("只读"));
            ((TextBox)根.FindName("RowHeightBox")).Text = "";
            ((TextBox)根.FindName("ColWidthBox")).Text = "18";
            ((TextBox)根.FindName("LastColWidthBox")).Text = "";
            点按钮(根, "FormatButton");
            真("表格 BOM格式暂存可应用", 宿主.i整理次数 == 1 && 应用.IsEnabled
                && 取文本(根, "FormatSummaryText").Contains("待应用：")
                && 取文本(根, "FormatSummaryText").Contains("列宽 18 mm"));
            点按钮(根, "ApplyButton");
            真("表格 BOM整理调用", 宿主.i整理次数 == 2 && 宿主.i最后格式索引 == 1
                && 宿主.o最后格式 != null && 宿主.o最后格式.b设置列宽 && Math.Abs(宿主.o最后格式.n列宽mm - 18) < 1e-9
                && !宿主.o最后格式.b设置行高);
            真("表格 BOM应用摘要显示", 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("格式：")
                && 取文本(根, "FooterStatusText").Contains("列宽 18 mm"));
        }
        static int 运行表格编辑烟测(string s模式, string s根)
        {
            i通过 = 0;
            i失败 = 0;
            模拟表格宿主 宿主 = new 模拟表格宿主();
            DpWpfTableWindow 窗实例 = null;
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1200);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        FrameworkElement 根 = 找根(w);
                        断言表格编辑主窗(w, 根, 宿主, 窗实例);
                    }
                    catch (Exception ex)
                    {
                        失败("表格编辑烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); }
                    catch { }
                };
                o计时.Start();
                窗实例 = new DpWpfTableWindow(宿主);
                using (窗实例)
                    窗实例.ShowDialog();
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static void 断言表格编辑主窗(Window w, FrameworkElement 根, 模拟表格宿主 宿主, DpWpfTableWindow 窗)
        {
            真("编辑烟测 窗口存在", 窗 != null);
            if (窗 == null) return;
            DataGrid 格 = 根.FindName("TableGrid") as DataGrid;
            真("编辑烟测 网格初始3行4列", 格 != null && 格.Items.Count == 3 && 格.Columns.Count == 4);
            Button 撤销钮 = 根.FindName("UndoButton") as Button;
            Button 重做钮 = 根.FindName("RedoButton") as Button;
            Button 复制钮 = 根.FindName("CopyButton") as Button;
            Button 剪切钮 = 根.FindName("CutButton") as Button;
            Button 删行钮 = 根.FindName("DeleteRowButton") as Button;
            Button 删列钮 = 根.FindName("DeleteColButton") as Button;
            Button 下填钮 = 根.FindName("FillDownButton") as Button;
            Button 右填钮 = 根.FindName("FillRightButton") as Button;
            真("编辑烟测 新工具按钮齐全", 撤销钮 != null && 重做钮 != null && 复制钮 != null && 剪切钮 != null
                && 删行钮 != null && 删列钮 != null && 下填钮 != null && 右填钮 != null);
            真("编辑烟测 初始撤销重做禁用", 撤销钮 != null && !撤销钮.IsEnabled && 重做钮 != null && !重做钮.IsEnabled);
            真("编辑烟测 复制剪切删除填充可用", 复制钮 != null && 复制钮.IsEnabled && 剪切钮 != null && 剪切钮.IsEnabled
                && 删行钮 != null && 删行钮.IsEnabled && 删列钮 != null && 删列钮.IsEnabled
                && 下填钮 != null && 下填钮.IsEnabled && 右填钮 != null && 右填钮.IsEnabled);
            真("编辑烟测 右键菜单齐全", 格.ContextMenu != null && 格.ContextMenu.Items.Count >= 15);
            TextBox 编辑框 = 根.FindName("CellEditBox") as TextBox;

            // 选区设置与复制粘贴
            窗.设置选择区域(1, 0, 2, 1, true, true);
            真("编辑烟测 区域选择4格", 格.SelectedCells != null && 格.SelectedCells.Count == 4);
            窗.复制选区(false);
            真("编辑烟测 复制页脚", 取文本(根, "FooterStatusText").Contains("已复制 2 行 × 2 列"));
            窗.设置选择区域(1, 2, 1, 2, true, true);
            点按钮(根, "PasteButton");
            Dp表格数据 数据 = 取表格工作数据(窗);
            真("编辑烟测 复制粘贴2x2", 数据 != null && 数据.文本(1, 2) == "1" && 数据.文本(1, 3) == "M6螺母"
                && 数据.文本(2, 2) == "2" && 数据.文本(2, 3) == "M8螺栓");
            真("编辑烟测 粘贴后撤销可用", 撤销钮 != null && 撤销钮.IsEnabled);
            窗.执行撤销();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 撤销恢复粘贴", 数据 != null && 数据.文本(1, 2) == "M6" && 数据.文本(1, 3) == "Alpha"
                && 数据.文本(2, 2) == "M8" && 数据.文本(2, 3) == "alpha-2");
            真("编辑烟测 撤销后重做可用", 重做钮 != null && 重做钮.IsEnabled);
            窗.执行重做();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 重做恢复粘贴", 数据 != null && 数据.文本(1, 2) == "1" && 数据.文本(1, 3) == "M6螺母"
                && 数据.文本(2, 2) == "2" && 数据.文本(2, 3) == "M8螺栓");
            真("编辑烟测 复制粘贴未写宿主", 宿主.i写回次数 == 0);

            // 剪切粘贴：清空源区域，撤销可完整恢复
            窗.设置选择区域(2, 2, 2, 3, true, true);
            窗.复制选区(true);
            真("编辑烟测 剪切页脚", 取文本(根, "FooterStatusText").Contains("已剪切 1 行 × 2 列"));
            窗.设置选择区域(1, 2, 1, 2, true, true);
            点按钮(根, "PasteButton");
            数据 = 取表格工作数据(窗);
            真("编辑烟测 剪切粘贴目标", 数据 != null && 数据.文本(1, 2) == "2" && 数据.文本(1, 3) == "M8螺栓");
            真("编辑烟测 剪切清空源", 数据 != null && 数据.文本(2, 2) == "" && 数据.文本(2, 3) == "");
            窗.执行撤销();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 撤销恢复剪切", 数据 != null && 数据.文本(1, 2) == "1" && 数据.文本(1, 3) == "M6螺母"
                && 数据.文本(2, 2) == "2" && 数据.文本(2, 3) == "M8螺栓");

            // 还原初始并验证撤销栈清空
            点按钮(根, "RevertButton");
            格 = 根.FindName("TableGrid") as DataGrid;
            数据 = 取表格工作数据(窗);
            真("编辑烟测 还原初始", 数据 != null && 数据.文本(1, 2) == "M6" && 数据.文本(2, 3) == "alpha-2"
                && 取表格工作数据(窗).l文本.Count == 3);
            真("编辑烟测 还原后撤销重做禁用", 撤销钮 != null && !撤销钮.IsEnabled && 重做钮 != null && !重做钮.IsEnabled);

            // 原格编辑 + Enter 下移 + 撤销
            窗.设置选择区域(1, 1, 1, 1, true, true);
            窗.开始原地编辑(false, null);
            真("编辑烟测 开始编辑显示", 编辑框.Visibility == Visibility.Visible && 编辑框.Text == "M6螺母");
            编辑框.Text = "改名测试";
            窗.结束原地编辑(true, true);
            数据 = 取表格工作数据(窗);
            真("编辑烟测 原格编辑生效", 数据 != null && 数据.文本(1, 1) == "改名测试");
            真("编辑烟测 回车移动到下一行", 取当前选中行(格) == 2 && 取当前选中列(格) == 1);
            窗.执行撤销();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 撤销恢复原格编辑", 数据 != null && 数据.文本(1, 1) == "M6螺母");
            真("编辑烟测 撤销恢复选区", 取当前选中行(格) == 1 && 取当前选中列(格) == 1);
            窗.执行重做();
            真("编辑烟测 重做恢复文本", 取表格工作数据(窗).文本(1, 1) == "改名测试");
            点按钮(根, "RevertButton");
            格 = 根.FindName("TableGrid") as DataGrid;

            // 清除内容与撤销
            窗.设置选择区域(1, 0, 1, 1, true, true);
            窗.清除选区内容();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 清除选区内容", 数据 != null && 数据.文本(1, 0) == "" && 数据.文本(1, 1) == "");
            窗.执行撤销();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 撤销恢复清除", 数据 != null && 数据.文本(1, 0) == "1" && 数据.文本(1, 1) == "M6螺母");

            // 向下/向右填充与撤销
            窗.设置选择区域(1, 0, 2, 0, true, true);
            窗.向下填充();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 向下填充", 数据 != null && 数据.文本(2, 0) == "1");
            窗.执行撤销();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 撤销恢复向下填充", 数据 != null && 数据.文本(2, 0) == "2");
            窗.设置选择区域(1, 0, 1, 2, true, true);
            窗.向右填充();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 向右填充", 数据 != null && 数据.文本(1, 1) == "1" && 数据.文本(1, 2) == "1");
            窗.执行撤销();
            数据 = 取表格工作数据(窗);
            真("编辑烟测 撤销恢复向右填充", 数据 != null && 数据.文本(1, 1) == "M6螺母" && 数据.文本(1, 2) == "M6");

            // 键盘方向导航
            窗.设置选择区域(1, 1, 1, 1, true, true);
            窗.移动当前单元格(0, 1);
            真("编辑烟测 向右移动一格", 取当前选中行(格) == 1 && 取当前选中列(格) == 2);
            窗.移动当前单元格(1, 0);
            真("编辑烟测 向下移动一格", 取当前选中行(格) == 2 && 取当前选中列(格) == 2);

            // 删除列本地暂存、撤销、重做
            窗.设置选择区域(0, 3, 2, 3, true, true);
            窗.删除选中列();
            真("编辑烟测 删除列本地生效", 格.Columns.Count == 3 && 取文本(根, "GridHintText").Contains("删除 1 列")
                && 取文本(根, "FooterStatusText").Contains("已在本地删除 1 列"));
            真("编辑烟测 删除列未写宿主", 宿主.i删除列次数 == 0);
            窗.执行撤销();
            真("编辑烟测 撤销恢复删除列", 格.Columns.Count == 4);
            窗.执行重做();
            真("编辑烟测 重做恢复删除列", 格.Columns.Count == 3);
            窗.执行撤销();
            真("编辑烟测 再撤销恢复4列", 格.Columns.Count == 4);

            // 删除行本地暂存与撤销
            窗.设置选择区域(2, 0, 2, 2, true, true);
            窗.删除选中行();
            真("编辑烟测 删除行本地生效", 格.Items.Count == 2 && 取文本(根, "GridHintText").Contains("删除 1 行"));
            窗.执行撤销();
            真("编辑烟测 撤销恢复删除行", 格.Items.Count == 3);

            // 删除行+列后应用到宿主
            窗.设置选择区域(2, 0, 2, 2, true, true);
            窗.删除选中行();
            窗.设置选择区域(0, 3, 1, 3, true, true);
            窗.删除选中列();
            真("编辑烟测 待应用同时含删除行列", 取文本(根, "GridHintText").Contains("删除 1 行")
                && 取文本(根, "GridHintText").Contains("删除 1 列"));
            点按钮(根, "ApplyButton");
            真("编辑烟测 应用调用宿主删除", 宿主.i删除行次数 == 1 && 宿主.i删除列次数 == 1
                && 宿主.l表[0].行数 == 2 && 宿主.l表[0].列数 == 3);
            真("编辑烟测 应用删除摘要", 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("删除 1 行")
                && 取文本(根, "FooterStatusText").Contains("删除 1 列"));
            真("编辑烟测 应用后撤销清空", 撤销钮 != null && !撤销钮.IsEnabled);
            格 = 根.FindName("TableGrid") as DataGrid;
            真("编辑烟测 应用后网格2行3列", 格.Items.Count == 2 && 格.Columns.Count == 3);
        }

        static int 取当前选中行(DataGrid 格)
        {
            try
            {
                if (格.CurrentCell.Item == null || 格.CurrentCell.Column == null) return -1;
                return 格.Items.IndexOf(格.CurrentCell.Item);
            }
            catch { return -1; }
        }

        static int 取当前选中列(DataGrid 格)
        {
            try
            {
                if (格.CurrentCell.Column == null) return -1;
                return 格.Columns.IndexOf(格.CurrentCell.Column);
            }
            catch { return -1; }
        }
        static int 运行Reo表格烟测(string s模式, string s根)
        {
            i通过 = 0;
            i失败 = 0;
            模拟表格宿主 宿主 = new 模拟表格宿主();
            DpReoTableWindow 窗实例 = null;
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1500);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        FrameworkElement 根 = 找根(w);
                        断言Reo表格主窗(w, 根, 宿主, 窗实例);
                    }
                    catch (Exception ex)
                    {
                        失败("Reo 表格烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); }
                    catch { }
                };
                o计时.Start();
                窗实例 = new DpReoTableWindow(宿主);
                using (窗实例)
                    窗实例.ShowDialog();
                DpReoTableWindow 窗实例2 = null;
                DispatcherTimer o计时2 = new DispatcherTimer();
                o计时2.Interval = TimeSpan.FromMilliseconds(600);
                o计时2.Tick += delegate
                {
                    o计时2.Stop();
                    try
                    {
                        真("Reo 第二次打开有窗口", Application.Current.Windows.Count > 0);
                        if (Application.Current.Windows.Count > 0)
                        {
                            Window w2 = Application.Current.Windows[0];
                            ReoGridControl c2 = 窗实例2 == null ? null : 窗实例2.测试控件;
                            真("Reo 第二次打开控件正常", c2 != null && c2.CurrentWorksheet != null && c2.CurrentWorksheet.RowCount == 3);
                            w2.Close();
                        }
                    }
                    catch (Exception ex) { 失败("Reo 第二次打开异常：" + ex.GetType().FullName + " / " + ex.Message); }
                    try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); } catch { }
                };
                o计时2.Start();
                窗实例2 = new DpReoTableWindow(宿主);
                using (窗实例2)
                    窗实例2.ShowDialog();
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static int 运行原生表格面板烟测(string s模式, string s根)
        {
            i通过 = 0;
            i失败 = 0;
            模拟表格宿主 宿主 = new 模拟表格宿主();
            DpNativeTableWindow 窗实例 = null;
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1400);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("原生表格面板没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        ReoTablePanelTestApi api = 窗实例.测试接口;
                        Grid 根 = api.Root;
                        try { w.UpdateLayout(); } catch { }
                        存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
                        真("原生面板 初始读取普通表格", api.当前数据 != null && api.当前索引 == 0
                            && api.当前数据.信息.s类型名 == "普通表格");
                        ComboBox 表选择 = 根.FindName("TableCombo") as ComboBox;
                        真("原生面板 表格清单列出两个表", 表选择 != null && 表选择.Items.Count == 2);
                        真("原生面板 初始普通表可操作", (根.FindName("InsertRowAboveButton") as Button).IsEnabled
                            && (根.FindName("FormatButton") as Button).IsEnabled);
                        真("原生面板 文档标题与范围提示", 取文本(根, "DocTitleText").Contains("DP装配体")
                            && 取文本(根, "RangeHintText").Contains("第 1 行、第 1 列"));

                        // 编辑区直接编辑单元格：ReoGrid 单元格修改立即写回原生表格宿主
                        ReoGridControl 编辑表 = api.编辑控件;
                        Worksheet 编辑库 = 编辑表 == null ? null : 编辑表.CurrentWorksheet;
                        真("原生面板 编辑区加载表格内容", 编辑库 != null && 编辑库.RowCount == 3 && 编辑库.ColumnCount == 4
                            && 取Reo文本(编辑库, 1, 1) == "M6螺母"
                            && 编辑库.GetCell(0, 0).IsReadOnly && !编辑库.GetCell(1, 1).IsReadOnly);
                        int 编辑写回前 = 宿主.i写回次数;
                        编辑表.DoAction(编辑库, new SetCellDataAction(1, 1, "编辑测试"));
                        真("原生面板 编辑区修改立即写回", 宿主.i写回次数 > 编辑写回前
                            && 宿主.l表[0].文本(1, 1) == "编辑测试"
                            && api.当前数据.文本(1, 1) == "编辑测试"
                            && 取文本(根, "FooterStatusText").Contains("已写回 1 个单元格修改"));
                        编辑表.DoAction(编辑库, new SetCellDataAction(1, 1, "M6螺母"));
                        真("原生面板 编辑区还原内容", 宿主.l表[0].文本(1, 1) == "M6螺母");
                        刷新Reo调度(根);

                        // 切到材料明细表：只读自动表只能整理格式，结构/文本按钮禁用
                        表选择.SelectedIndex = 1;
                        真("原生面板 材料明细表只读", api.当前索引 == 1 && 取文本(根, "TableInfoText").Contains("材料明细表")
                            && !(根.FindName("InsertRowAboveButton") as Button).IsEnabled
                            && !(根.FindName("PasteButton") as Button).IsEnabled
                            && (根.FindName("FormatButton") as Button).IsEnabled);
                        编辑库 = 编辑表.CurrentWorksheet;
                        真("原生面板 材料明细表编辑区只读", 编辑库 != null && 取Reo文本(编辑库, 1, 1) == "DP-001"
                            && 编辑库.GetCell(1, 1).IsReadOnly);
                        表选择.SelectedIndex = 0;

                        // 插入行（第2行下方）
                        (根.FindName("StartRowBox") as TextBox).Text = "2";
                        (根.FindName("StartColBox") as TextBox).Text = "1";
                        (根.FindName("RowCountBox") as TextBox).Text = "1";
                        (根.FindName("ColCountBox") as TextBox).Text = "1";
                        点按钮(根, "InsertRowBelowButton");
                        真("原生面板 插入行写回宿主", 宿主.i插入行次数 == 1 && 宿主.l表[0].行数 == 4
                            && 取文本(根, "FooterStatusText").Contains("插入 1 行"));

                        // 插入列（第1列右侧）
                        (根.FindName("StartRowBox") as TextBox).Text = "1";
                        (根.FindName("StartColBox") as TextBox).Text = "1";
                        点按钮(根, "InsertColRightButton");
                        真("原生面板 插入列写回宿主", 宿主.i插入列次数 == 1 && 宿主.l表[0].列数 == 5
                            && 取文本(根, "FooterStatusText").Contains("插入 1 列"));

                        // 合并第2行第1~2列，再取消合并
                        (根.FindName("StartRowBox") as TextBox).Text = "2";
                        (根.FindName("StartColBox") as TextBox).Text = "1";
                        (根.FindName("RowCountBox") as TextBox).Text = "1";
                        (根.FindName("ColCountBox") as TextBox).Text = "2";
                        点按钮(根, "MergeCellsButton");
                        真("原生面板 合并写回宿主", 宿主.i合并次数 == 1 && 宿主.l表[0].l合并.Count >= 1
                            && 取文本(根, "FooterStatusText").Contains("合并"));
                        (根.FindName("ColCountBox") as TextBox).Text = "1";
                        点按钮(根, "UnmergeCellsButton");
                        真("原生面板 取消合并写回宿主", 宿主.i拆分次数 == 1);

                        // 查找替换
                        (根.FindName("FindBox") as TextBox).Text = "M6螺母";
                        (根.FindName("ReplaceBox") as TextBox).Text = "M6螺帽";
                        int 写回前 = 宿主.i写回次数;
                        点按钮(根, "ReplaceButton");
                        真("原生面板 查找替换写回", 宿主.i写回次数 > 写回前 && 宿主.l表[0].文本(1, 2) == "M6螺帽"
                            && 取文本(根, "FooterStatusText").Contains("替换"));

                        // 粘贴多格到起始格（第2行第2列；测试直接注入 TSV 文本，避免依赖系统剪贴板）
                        (根.FindName("StartRowBox") as TextBox).Text = "2";
                        (根.FindName("StartColBox") as TextBox).Text = "2";
                        (根.FindName("RowCountBox") as TextBox).Text = "1";
                        (根.FindName("ColCountBox") as TextBox).Text = "1";
                        写回前 = 宿主.i写回次数;
                        api.粘贴文本("P1\tP2\r\nQ1\tQ2");
                        真("原生面板 多格粘贴写回", 宿主.i写回次数 > 写回前
                            && 宿主.l表[0].文本(1, 1) == "P1" && 宿主.l表[0].文本(2, 2) == "Q2");

                        // 一键整理格式
                        (根.FindName("RowHeightBox") as TextBox).Text = "7.5";
                        (根.FindName("ColWidthBox") as TextBox).Text = "25";
                        (根.FindName("LastColWidthBox") as TextBox).Text = "18";
                        点按钮(根, "FormatButton");
                        真("原生面板 一键整理格式", 宿主.o最后格式 != null && 宿主.o最后格式.b设置行高
                            && Math.Abs(宿主.o最后格式.n行高mm - 7.5) < 1e-9
                            && 宿主.o最后格式.b设置末列宽 && Math.Abs(宿主.o最后格式.n末列宽mm - 18) < 1e-9
                            && Math.Abs(宿主.l表[0].l列宽mm[宿主.l表[0].列数 - 1] - 18) < 1e-9
                            && 取文本(根, "FooterStatusText").Contains("整理格式"));

                        // 只设置选区行高
                        (根.FindName("StartRowBox") as TextBox).Text = "2";
                        (根.FindName("RowCountBox") as TextBox).Text = "1";
                        (根.FindName("RowHeightBox") as TextBox).Text = "8.5";
                        int 尺寸前 = 宿主.i行列尺寸次数;
                        点按钮(根, "SetRowHeightButton");
                        真("原生面板 选区行高写回", 宿主.i行列尺寸次数 > 尺寸前
                            && Math.Abs(宿主.l表[0].l行高mm[1] - 8.5) < 1e-9
                            && 取文本(根, "FooterStatusText").Contains("设置选区行高"));

                        // 按内容适应列宽/行高
                        (根.FindName("StartRowBox") as TextBox).Text = "2";
                        (根.FindName("StartColBox") as TextBox).Text = "1";
                        (根.FindName("RowCountBox") as TextBox).Text = "1";
                        (根.FindName("ColCountBox") as TextBox).Text = "1";
                        尺寸前 = 宿主.i行列尺寸次数;
                        点按钮(根, "FitColButton");
                        真("原生面板 适应列宽写回", 宿主.i行列尺寸次数 > 尺寸前
                            && 取文本(根, "FooterStatusText").Contains("适应列宽"));
                        尺寸前 = 宿主.i行列尺寸次数;
                        点按钮(根, "FitRowButton");
                        真("原生面板 适应行高写回", 宿主.i行列尺寸次数 > 尺寸前
                            && 取文本(根, "FooterStatusText").Contains("适应行高"));
                    }
                    catch (Exception ex)
                    {
                        失败("原生表格面板烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); }
                    catch { }
                };
                o计时.Start();
                窗实例 = new DpNativeTableWindow(宿主);
                using (窗实例)
                    窗实例.ShowDialog();
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static void 刷新Reo调度(FrameworkElement 根)
        {
            try { 根.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ContextIdle); } catch { }
        }

        static string 取Reo文本(Worksheet ws, int r, int c)
        {
            try
            {
                object o = ws.GetCellData(r, c);
                return o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture);
            }
            catch { return ""; }
        }

        static void 断言Reo表格主窗(Window w, FrameworkElement 根, 模拟表格宿主 宿主, DpReoTableWindow 窗)
        {
            真("Reo 窗口存在", 窗 != null);
            if (窗 == null) return;
            ReoGridControl 控件 = 窗.测试控件;
            Worksheet ws = 窗.测试工作表;
            真("Reo 控件存在且已加载", 控件 != null && ws != null);
            if (ws == null) return;
            try { 控件.UpdateLayout(); } catch { }
            存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
            真("Reo 初始3行4列", ws.RowCount == 3 && ws.ColumnCount == 4);
            真("Reo 初始列宽按SW实际比例", Math.Abs(ws.GetColumnWidth(0) - 38) <= 1
                && Math.Abs(ws.GetColumnWidth(1) - 113) <= 1
                && Math.Abs(ws.GetColumnWidth(2) - 76) <= 1
                && Math.Abs(ws.GetColumnWidth(3) - 151) <= 1);
            真("Reo 初始行高按SW实际值", Math.Abs(ws.GetRowHeight(0) - 23) <= 1);
            真("Reo 初始按窗口等比适配", ws.ScaleFactor >= 0.8 && ws.ScaleFactor <= 1.25);
            真("Reo 右侧整理格式面板已移除", 根.FindName("TableSizeHintText") == null
                && 根.FindName("FormatButton") == null && 根.FindName("RowHeightBox") == null
                && 根.FindName("FormatSummaryText") == null);
            真("Reo 初始文本正确", 取Reo文本(ws, 0, 0) == "序号" && 取Reo文本(ws, 1, 1) == "M6螺母"
                && 取Reo文本(ws, 2, 3) == "alpha-2");
            // Esc 只取消当前单元格编辑并还原原值，且非编辑态不会清掉选区内容
            string Esc原值 = 取Reo文本(ws, 1, 1);
            ws.SelectRange(1, 1, 1, 1);
            ws.FocusPos = new CellPosition(1, 1);
            ws.StartEdit();
            ws.CellEditText = "临时修改";
            bool bEsc处理 = 窗.测试按Esc();
            刷新Reo调度(根);
            真("Reo Esc取消编辑恢复原值", bEsc处理 && !ws.IsEditing && 取Reo文本(ws, 1, 1) == Esc原值);
            ws.SelectRange(0, 0, ws.RowCount, ws.ColumnCount);
            窗.测试按Esc();
            刷新Reo调度(根);
            真("Reo Esc不清除选区内容", 取Reo文本(ws, 0, 0) == "序号" && 取Reo文本(ws, 1, 1) == Esc原值
                && 取Reo文本(ws, 2, 3) == "alpha-2");
            ws.SelectRange(1, 1, 1, 1);
            ws.FocusPos = new CellPosition(1, 1);
            真("Reo 表头只读正文可编辑", ws.GetCell(0, 0).IsReadOnly && !ws.GetCell(1, 0).IsReadOnly);
            真("Reo 初始对齐居中", ws.GetCellStyles(1, 1).HAlign == ReoGridHorAlign.Center
                && ws.GetCellStyles(1, 1).VAlign == ReoGridVerAlign.Middle);
            WorksheetRangeStyle 表头字 = ws.GetCellStyles(0, 0);
            WorksheetRangeStyle 正文笔 = ws.GetCellStyles(1, 1);
            WorksheetRangeStyle 斜线笔 = ws.GetCellStyles(2, 3);
            真("Reo 初始字体按SW表头显示", 表头字.FontName == "黑体" && Math.Abs(表头字.FontSize - 12f) < 0.01f && 表头字.Bold && !表头字.Italic);
            真("Reo 初始字体按SW正文显示", 正文笔.FontName == "宋体" && Math.Abs(正文笔.FontSize - 9.5f) < 0.01f && !正文笔.Bold);
            真("Reo 初始字体按SW字形显示", 斜线笔.FontName == "Arial" && Math.Abs(斜线笔.FontSize - 8f) < 0.01f && 斜线笔.Italic && 斜线笔.Underline);
            真("Reo 初始文本颜色黑色", 正文笔.TextColor.A == 255 && 正文笔.TextColor.R == 0 && 正文笔.TextColor.G == 0 && 正文笔.TextColor.B == 0);
            真("Reo 初始未修改提示", 取文本(根, "GridHintText").Contains("3 行 × 4 列")
                && 取文本(根, "GridHintText").Contains("未修改"));
            Button 撤销钮 = 根.FindName("UndoButton") as Button;
            Button 重做钮 = 根.FindName("RedoButton") as Button;
            Button 应用钮 = 根.FindName("ApplyButton") as Button;
            真("Reo 初始撤销重做禁用", 撤销钮 != null && !撤销钮.IsEnabled && 重做钮 != null && !重做钮.IsEnabled);
            真("Reo 初始应用可用", 应用钮 != null && 应用钮.IsEnabled);

            // WPS 风格字体组：字体名/字号/粗体/斜体/下划线/删除线，支持撤销和待应用提示
            真("Reo 字体栏控件齐全且可用", 窗.测试字体控件可用
                && 根.FindName("FontNameCombo") is ComboBox && 根.FindName("FontSizeCombo") is ComboBox
                && 根.FindName("BoldToggle") is ToggleButton && 根.FindName("ItalicToggle") is ToggleButton
                && 根.FindName("UnderlineToggle") is ToggleButton && 根.FindName("StrikeToggle") is ToggleButton);
            ws.SelectRange(1, 1, 1, 1);
            ws.FocusPos = new CellPosition(1, 1);
            刷新Reo调度(根);
            真("Reo 字体栏同步当前单元格", 窗.测试字体栏字体名 == "宋体" && 窗.测试字体栏字号 == "9.5"
                && 窗.测试字体栏粗体 == false && 窗.测试字体栏斜体 == false
                && 窗.测试字体栏下划线 == false && 窗.测试字体栏删除线 == false);
            窗.测试设置字体名("微软雅黑");
            窗.测试设置字号("14");
            窗.测试切换字体样式(PlainStyleFlag.FontStyleBold, "加粗");
            窗.测试切换字体样式(PlainStyleFlag.FontStyleItalic, "斜体");
            窗.测试切换字体样式(PlainStyleFlag.FontStyleUnderline, "下划线");
            窗.测试切换字体样式(PlainStyleFlag.FontStyleStrikethrough, "删除线");
            刷新Reo调度(根);
            WorksheetRangeStyle 改字 = ws.GetCellStyles(1, 1);
            真("Reo 字体组修改字体名/字号/字形", 改字.FontName == "微软雅黑" && Math.Abs(改字.FontSize - 14f) < 0.01f
                && 改字.Bold && 改字.Italic && 改字.Underline && 改字.Strikethrough);
            真("Reo 字体栏同步修改结果", 窗.测试字体栏字体名 == "微软雅黑" && 窗.测试字体栏字号 == "14"
                && 窗.测试字体栏粗体 == true && 窗.测试字体栏斜体 == true
                && 窗.测试字体栏下划线 == true && 窗.测试字体栏删除线 == true);
            真("Reo 字体修改待应用提示", 取文本(根, "GridHintText").Contains("字体 1 格") && 应用钮.IsEnabled);
            真("Reo 字体修改不破坏其他格", ws.GetCellStyles(1, 2).FontName == "宋体"
                && Math.Abs(ws.GetCellStyles(1, 2).FontSize - 9.5f) < 0.01f && !ws.GetCellStyles(1, 2).Bold);
            // 表头默认只读，也允许改字体（格式与文本可编辑是两件事）
            ws.SelectRange(0, 0, 1, 1);
            刷新Reo调度(根);
            窗.测试设置字体名("微软雅黑");
            刷新Reo调度(根);
            真("Reo 字体组可改只读表头字体", ws.GetCellStyles(0, 0).FontName == "微软雅黑"
                && 窗.测试字体栏字体名 == "微软雅黑" && 取文本(根, "GridHintText").Contains("字体 2 格"));
            窗.测试设置字号("10");
            窗.测试设置字号("10x");
            真("Reo 字体栏拒绝非法字号", 取文本(根, "FooterStatusText").Contains("整数磅")
                && 窗.测试字体栏字号 == "10");
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            真("Reo 还原恢复原字体", ws.GetCellStyles(1, 1).FontName == "宋体"
                && Math.Abs(ws.GetCellStyles(1, 1).FontSize - 9.5f) < 0.01f
                && !ws.GetCellStyles(1, 1).Bold && ws.GetCellStyles(0, 0).FontName == "黑体"
                && 取文本(根, "GridHintText").Contains("未修改"));

            // 直接输入首字符进入编辑；编辑中按方向键确认当前输入并切到相邻单元格
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            ws.SelectRange(0, 0, 1, 1);
            ws.FocusPos = new CellPosition(0, 0);
            bool b表头首字 = 窗.测试输入字符("A");
            真("Reo 只读表头直接输入不进入编辑", !b表头首字 && !ws.IsEditing && 取Reo文本(ws, 0, 0) == "序号");
            ws.SelectRange(1, 1, 1, 1);
            ws.FocusPos = new CellPosition(1, 1);
            刷新Reo调度(根);
            bool b首字 = 窗.测试输入字符("Q");
            刷新Reo调度(根);
            真("Reo 单元格直接输入首字符进入编辑", b首字 && ws.IsEditing && ws.CellEditText == "Q");
            bool b右移 = 窗.测试编辑中按方向键(Key.Right);
            刷新Reo调度(根);
            真("Reo 编辑中右方向键确认并右移", b右移 && !ws.IsEditing && 取Reo文本(ws, 1, 1) == "Q"
                && ws.SelectionRange.Row == 1 && ws.SelectionRange.Col == 2
                && ws.FocusPos.Row == 1 && ws.FocusPos.Col == 2);
            bool b下字 = 窗.测试输入字符("W");
            bool b下移 = 窗.测试编辑中按方向键(Key.Down);
            刷新Reo调度(根);
            真("Reo 编辑中下方向键确认并下移", b下字 && b下移 && !ws.IsEditing && 取Reo文本(ws, 1, 2) == "W"
                && ws.SelectionRange.Row == 2 && ws.SelectionRange.Col == 2
                && ws.FocusPos.Row == 2 && ws.FocusPos.Col == 2);
            bool b上字 = 窗.测试输入字符("E");
            bool b上移 = 窗.测试编辑中按方向键(Key.Up);
            刷新Reo调度(根);
            真("Reo 编辑中上方向键确认并上移", b上字 && b上移 && !ws.IsEditing && 取Reo文本(ws, 2, 2) == "E"
                && ws.SelectionRange.Row == 1 && ws.SelectionRange.Col == 2
                && ws.FocusPos.Row == 1 && ws.FocusPos.Col == 2);
            bool b左字 = 窗.测试输入字符("R");
            bool b左移 = 窗.测试编辑中按方向键(Key.Left);
            刷新Reo调度(根);
            真("Reo 编辑中左方向键确认并左移", b左字 && b左移 && !ws.IsEditing && 取Reo文本(ws, 1, 2) == "R"
                && ws.SelectionRange.Row == 1 && ws.SelectionRange.Col == 1
                && ws.FocusPos.Row == 1 && ws.FocusPos.Col == 1);
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            真("Reo 键盘测试后还原原表", 取Reo文本(ws, 1, 1) == "M6螺母" && 取Reo文本(ws, 1, 2) == "M6"
                && 取Reo文本(ws, 2, 2) == "M8" && 取文本(根, "GridHintText").Contains("未修改"));

            真("Reo 右键菜单齐全", 控件.CellsContextMenu != null && 控件.CellsContextMenu.Items.Count >= 15);
            真("Reo WPS 功能区样式资源齐全", 根.TryFindResource("RibbonBigButton") is Style
                && 根.TryFindResource("WpsContextMenuStyle") is Style
                && 根.TryFindResource("WpsMenuItemStyle") is Style);
            真("Reo 列头行头右键菜单齐全", 控件.ColumnHeaderContextMenu != null && 控件.ColumnHeaderContextMenu.Items.Count >= 10
                && 控件.RowHeaderContextMenu != null && 控件.RowHeaderContextMenu.Items.Count >= 10);
            string s列头全文 = 窗.测试表头菜单全文(true);
            string s行头全文 = 窗.测试表头菜单全文(false);
            真("Reo 列头菜单含 WPS 常用操作", s列头全文.Contains("删除列") && s列头全文.Contains("在左侧插入列")
                && s列头全文.Contains("在右侧插入列") && s列头全文.Contains("列宽")
                && s列头全文.Contains("最适合的列宽") && s列头全文.Contains("清除内容")
                && !s列头全文.Contains("设置单元格格式"));
            真("Reo 行头菜单含 WPS 常用操作", s行头全文.Contains("删除行") && s行头全文.Contains("在上方插入行")
                && s行头全文.Contains("在下方插入行") && s行头全文.Contains("行高")
                && s行头全文.Contains("最适合的行高") && s行头全文.Contains("清除内容")
                && !s行头全文.Contains("设置单元格格式"));
            真("Reo 插入数量解析限制 1-50", DpReoTableWindow.测试解析插入数量("3") == 3
                && DpReoTableWindow.测试解析插入数量("0") == 1 && DpReoTableWindow.测试解析插入数量("99") == 50
                && DpReoTableWindow.测试解析插入数量("abc") == 1);
            真("Reo 可编辑表头菜单操作可用", 窗.测试表头菜单项状态(true, "删除列") == "可用"
                && 窗.测试表头菜单项状态(true, "列宽") == "可用"
                && 窗.测试表头菜单项状态(false, "删除行") == "可用");
            窗.测试打开表头菜单(true);
            刷新Reo调度(根);
            真("Reo 列头菜单可正常展开渲染", 窗.测试列头菜单.IsOpen && 窗.测试列头菜单.ActualWidth > 180
                && 窗.测试列头菜单.ActualHeight > 100);
            窗.测试关闭表头菜单(true);
            刷新Reo调度(根);

            // 原生动作编辑 + 撤销/重做
            控件.DoAction(ws, new SetCellDataAction(1, 1, "Reo改名"));
            刷新Reo调度(根);
            真("Reo 编辑生效", 取Reo文本(ws, 1, 1) == "Reo改名");
            真("Reo 编辑后提示待应用", 取文本(根, "GridHintText").Contains("待应用")
                && 取文本(根, "GridHintText").Contains("1 格文本"));
            真("Reo 编辑后撤销可用", 撤销钮 != null && 撤销钮.IsEnabled);
            点按钮(根, "UndoButton");
            刷新Reo调度(根);
            真("Reo 撤销文本", 取Reo文本(ws, 1, 1) == "M6螺母");
            真("Reo 撤销后重做可用", 重做钮 != null && 重做钮.IsEnabled);
            点按钮(根, "RedoButton");
            刷新Reo调度(根);
            真("Reo 重做文本", 取Reo文本(ws, 1, 1) == "Reo改名");

            // 还原初始
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            真("Reo 还原初始", 取Reo文本(ws, 1, 1) == "M6螺母"
                && 取文本(根, "GridHintText").Contains("未修改"));
            真("Reo 还原后撤销重做禁用", 撤销钮 != null && !撤销钮.IsEnabled && 重做钮 != null && !重做钮.IsEnabled);

            // 查找替换与填充
            ((TextBox)根.FindName("FindBox")).Text = "螺母";
            ((TextBox)根.FindName("ReplaceBox")).Text = "螺帽";
            点按钮(根, "ReplaceButton");
            刷新Reo调度(根);
            真("Reo 查找替换生效", 取Reo文本(ws, 1, 1) == "M6螺帽"
                && 取文本(根, "GridHintText").Contains("待应用"));
            点按钮(根, "UndoButton");
            刷新Reo调度(根);
            真("Reo 撤销查找替换", 取Reo文本(ws, 1, 1) == "M6螺母");
            ws.SelectRange(1, 0, 2, 2);
            点按钮(根, "FillDownButton");
            刷新Reo调度(根);
            真("Reo 向下填充按钮", 取Reo文本(ws, 2, 0) == "1" && 取Reo文本(ws, 2, 1) == "M6螺母");
            点按钮(根, "UndoButton");
            刷新Reo调度(根);
            真("Reo 撤销向下填充", 取Reo文本(ws, 2, 0) == "2" && 取Reo文本(ws, 2, 1) == "M8螺栓");
            ws.SelectRange(1, 0, 1, 3);
            点按钮(根, "FillRightButton");
            刷新Reo调度(根);
            真("Reo 向右填充按钮", 取Reo文本(ws, 1, 1) == "1" && 取Reo文本(ws, 1, 2) == "1");
            点按钮(根, "UndoButton");
            刷新Reo调度(根);
            真("Reo 撤销向右填充", 取Reo文本(ws, 1, 1) == "M6螺母" && 取Reo文本(ws, 1, 2) == "M6");

            // 合并/取消合并按钮
            ws.SelectRange(1, 1, 2, 2);
            点按钮(根, "MergeCellsButton");
            刷新Reo调度(根);
            RangePosition 合区 = ws.GetRangeIfMergedCell(new CellPosition(1, 1));
            真("Reo 合并按钮生效", 合区.Rows == 2 && 合区.Cols == 2 && 合区.Row == 1 && 合区.Col == 1);
            真("Reo 合并后待应用", 取文本(根, "GridHintText").Contains("待应用"));
            ws.SelectRange(1, 1, 1, 1);
            点按钮(根, "UnmergeCellsButton");
            刷新Reo调度(根);
            合区 = ws.GetRangeIfMergedCell(new CellPosition(1, 1));
            真("Reo 取消合并按钮生效", 合区.Rows == 1 && 合区.Cols == 1);

            // 结构按钮插入行 + 撤销重做镜像
            ws.SelectRange(1, 0, 1, 1);
            点按钮(根, "InsertRowBelowButton");
            刷新Reo调度(根);
            真("Reo 插入行按钮生效", ws.RowCount == 4 && 窗.测试结构镜像.Count == 1
                && 取文本(根, "GridHintText").Contains("插入 1 行"));
            真("Reo 插入行后旧数据下移", 取Reo文本(ws, 2, 0) == "" && 取Reo文本(ws, 3, 0) == "2"
                && 取Reo文本(ws, 3, 3) == "alpha-2");
            Cell 新行格 = ws.GetCell(2, 0);
            真("Reo 插入行新行可编辑", 新行格 == null || !新行格.IsReadOnly);
            WorksheetRangeStyle 新行字 = ws.GetCellStyles(2, 1);
            真("Reo 插入行沿用相邻字体", 新行字.FontName == "宋体" && Math.Abs(新行字.FontSize - 9.5f) < 0.01f && !新行字.Bold);
            点按钮(根, "UndoButton");
            刷新Reo调度(根);
            真("Reo 撤销插入行", ws.RowCount == 3 && 窗.测试结构镜像.Count == 0
                && !取文本(根, "GridHintText").Contains("插入 1 行"));
            点按钮(根, "RedoButton");
            刷新Reo调度(根);
            真("Reo 重做插入行", ws.RowCount == 4 && 窗.测试结构镜像.Count == 1);
            点按钮(根, "UndoButton");
            刷新Reo调度(根);
            真("Reo 再撤销插入行", ws.RowCount == 3 && 窗.测试结构镜像.Count == 0);

            // 应用：文本 + 合并
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            控件.DoAction(ws, new SetCellDataAction(1, 1, "ReoApply"));
            ws.SelectRange(1, 1, 2, 2);
            点按钮(根, "MergeCellsButton");
            刷新Reo调度(根);
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            真("Reo 应用写回文本", 宿主.i写回次数 == 1 && 宿主.l表[0].文本(1, 1) == "ReoApply");
            真("Reo 应用写回合并", 宿主.l表[0].l合并.Count == 1 && 宿主.i合并次数 == 1);
            真("Reo 应用摘要", 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("文本 1 格")
                && 取文本(根, "FooterStatusText").Contains("合并 1 处"));
            真("Reo 应用后未修改", 取文本(根, "GridHintText").Contains("未修改"));

            // 应用：插入行（保留合并区域平移）
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            ws.SelectRange(1, 0, 1, 1);
            点按钮(根, "InsertRowAboveButton");
            刷新Reo调度(根);
            真("Reo 插入行按钮生效", ws.RowCount == 4 && 窗.测试结构镜像.Count == 1
                && 取文本(根, "GridHintText").Contains("插入 1 行"));
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            真("Reo 应用插入行", 宿主.i插入行次数 == 1 && 宿主.l表[0].行数 == 4
                && 取文本(根, "FooterStatusText").Contains("插入 1 行"));
            真("Reo 应用插入行保留合并平移", 宿主.l表[0].l合并.Count == 1
                && 宿主.l表[0].l合并[0].i起始行 == 2 && 宿主.l表[0].l合并[0].i结束行 == 3);

            // 应用：删除行
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            ws.SelectRange(0, 0, 1, 1);
            点按钮(根, "DeleteRowButton");
            刷新Reo调度(根);
            真("Reo 删除行按钮生效", ws.RowCount == 3 && 窗.测试结构镜像.Count == 1
                && 取文本(根, "GridHintText").Contains("删除 1 行"));
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            真("Reo 应用删除行", 宿主.i删除行次数 == 1 && 宿主.l表[0].行数 == 3
                && 取文本(根, "FooterStatusText").Contains("删除 1 行"));

            // 直接拖动列宽/行高：预览尺寸变化也要待应用并写回 SolidWorks
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            int i尺寸前 = 宿主.i行列尺寸次数;
            控件.DoAction(ws, new SetColumnsWidthAction(0, 1, 150));
            控件.DoAction(ws, new SetRowsHeightAction(1, 1, 40));
            刷新Reo调度(根);
            真("Reo 拖拽列宽行高后待应用", 取文本(根, "GridHintText").Contains("行高 1 行")
                && 取文本(根, "GridHintText").Contains("列宽 1 列") && 应用钮.IsEnabled);
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            真("Reo 拖拽列宽行高写回宿主", 宿主.i行列尺寸次数 == i尺寸前 + 1
                && 宿主.o最后行列尺寸 != null && 宿主.o最后行列尺寸.改行高数量 == 1
                && 宿主.o最后行列尺寸.改列宽数量 == 1
                && 宿主.o最后行列尺寸.l改行高[1] && !宿主.o最后行列尺寸.l改行高[0]
                && 宿主.o最后行列尺寸.l改列宽[0] && !宿主.o最后行列尺寸.l改列宽[1]
                && !宿主.o最后行列尺寸.l改列宽[2] && !宿主.o最后行列尺寸.l改列宽[3]);
            真("Reo 拖拽只改被拖的列宽行高", Math.Abs(宿主.l表[0].l列宽mm[0] - 150.0 / (96.0 / 25.4)) < 0.02
                && Math.Abs(宿主.l表[0].l列宽mm[1] - 30) < 1e-9 && Math.Abs(宿主.l表[0].l列宽mm[2] - 20) < 1e-9
                && Math.Abs(宿主.l表[0].l列宽mm[3] - 40) < 1e-9
                && Math.Abs(宿主.l表[0].l行高mm[1] - 40.0 / (96.0 / 25.4)) < 0.02
                && Math.Abs(宿主.l表[0].l行高mm[0] - 6) < 1e-9);
            真("Reo 拖拽写回摘要", 取文本(根, "FooterStatusText").Contains("已应用：")
                && 取文本(根, "FooterStatusText").Contains("行列尺寸：行高 1 行、列宽 1 列"));
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            真("Reo 拖拽应用后预览尺寸一致", Math.Abs(ws.GetColumnWidth(0) - 150) <= 1
                && Math.Abs(ws.GetRowHeight(1) - 40) <= 1 && Math.Abs(ws.GetRowHeight(0) - 23) <= 1);

            // WPS 风格表头右键选中、双击自适应与行列尺寸设置
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            窗.测试选中表头列(2, false);
            RangePosition 列选中 = ws.SelectionRange;
            真("Reo 右键列头选中整列", 列选中.Row == 0 && 列选中.Rows == ws.RowCount
                && 列选中.Col == 2 && 列选中.Cols == 1);
            ws.SelectRange(0, 0, ws.RowCount, 2);
            窗.测试选中表头列(1, true);
            列选中 = ws.SelectionRange;
            真("Reo 列头右键保留多选", 列选中.Col == 0 && 列选中.Cols == 2 && 列选中.Rows == ws.RowCount);
            窗.测试选中表头行(1, false);
            RangePosition 行选中 = ws.SelectionRange;
            真("Reo 右键行头选中整行", 行选中.Row == 1 && 行选中.Rows == 1
                && 行选中.Col == 0 && 行选中.Cols == ws.ColumnCount);
            ws.SelectRange(0, 0, 2, ws.ColumnCount);
            窗.测试选中表头行(1, true);
            行选中 = ws.SelectionRange;
            真("Reo 行头右键保留多选", 行选中.Row == 0 && 行选中.Rows == 2 && 行选中.Cols == ws.ColumnCount);

            // 表头命中计算（列/行分隔线双击自适应与表头右键定位）
            double n视左, n视上, n视比例, n滚X, n滚Y;
            窗.测试取视口参数(out n视左, out n视上, out n视比例, out n滚X, out n滚Y);
            bool b命中列 = false, b命中行 = false; int i命中 = -1;
            double n列0右 = ws.GetColumnWidth(0);
            double n列边X = n视左 + (n列0右 - n滚X) * n视比例;
            double n列头Y = Math.Max(2, n视上 * 0.5);
            真("Reo 列分隔线双击命中", 窗.测试命中表头点(n列边X, n列头Y, true, out b命中列, out b命中行, out i命中)
                && b命中列 && !b命中行 && i命中 == 0);
            double n列1心X = n视左 + (ws.GetColumnWidth(0) + ws.GetColumnWidth(1) * 0.5 - n滚X) * n视比例;
            真("Reo 列头右键命中列", 窗.测试命中表头点(n列1心X, n列头Y, false, out b命中列, out b命中行, out i命中)
                && b命中列 && !b命中行 && i命中 == 1);
            double n行头X = Math.Max(2, n视左 * 0.5);
            double n行0下Y = n视上 + (ws.GetRowHeight(0) - n滚Y) * n视比例;
            真("Reo 行分隔线双击命中", 窗.测试命中表头点(n行头X, n行0下Y, true, out b命中列, out b命中行, out i命中)
                && !b命中列 && b命中行 && i命中 == 0);
            double n行1心Y = n视上 + (ws.GetRowHeight(0) + ws.GetRowHeight(1) * 0.5 - n滚Y) * n视比例;
            真("Reo 行头右键命中行", 窗.测试命中表头点(n行头X, n行1心Y, false, out b命中列, out b命中行, out i命中)
                && !b命中列 && b命中行 && i命中 == 1);

            // 多列选中后自动适应列宽
            double 原列宽0 = ws.GetColumnWidth(0), 原列宽1 = ws.GetColumnWidth(1);
            ws.SelectRange(0, 0, ws.RowCount, 2);
            窗.测试自动适应选中表头(true);
            刷新Reo调度(根);
            double 新列宽0 = ws.GetColumnWidth(0), 新列宽1 = ws.GetColumnWidth(1);
            真("Reo 选中多列自适应列宽", (Math.Abs(新列宽0 - 原列宽0) > 0.5 || Math.Abs(新列宽1 - 原列宽1) > 0.5)
                && DpReoTableWindow.自动列宽余量px >= 6
                && 取文本(根, "FooterStatusText").Contains("自动适应")
                && 取文本(根, "GridHintText").Contains("列宽"));
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;

            // 行高自适应按内容调整：行高大于内容适配高度时压缩，小于时增高（与 WPS 双击行边界一致）
            控件.DoAction(ws, new SetCellDataAction(0, 0, "序号"));
            刷新Reo调度(根);
            double 原行高0 = ws.GetRowHeight(0);
            窗.测试自动适应行(new int[] { 0 });
            刷新Reo调度(根);
            double 新行高0 = ws.GetRowHeight(0);
            真("Reo 行高自适应按内容压缩", 新行高0 < 原行高0
                && 取文本(根, "FooterStatusText").Contains("自动适应")
                && 取文本(根, "GridHintText").Contains("行高"));
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            控件.DoAction(ws, new SetCellDataAction(0, 0, "序号"));
            控件.DoAction(ws, new SetRowsHeightAction(0, 1, 8));
            刷新Reo调度(根);
            窗.测试自动适应行(new int[] { 0 });
            刷新Reo调度(根);
            真("Reo 行高自适应随内容增高", ws.GetRowHeight(0) > 8);
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;

            // 列宽变窄导致内容换行：预览行高自动增高（带 SolidWorks 最小行高安全余量），并纳入应用写回
            控件.DoAction(ws, new SetCellDataAction(1, 3, "这是一个很长的材料名称需要自动换行显示测试"));
            刷新Reo调度(根);
            double 换行前高 = ws.GetRowHeight(1);
            窗.测试设置列宽mm(new int[] { 3 }, 10.0);
            刷新Reo调度(根);
            double 换行后高 = ws.GetRowHeight(1);
            真("Reo 列宽变窄换行自动增高行高", 换行后高 > 换行前高 + 2
                && 取文本(根, "FooterStatusText").Contains("增高")
                && 取文本(根, "GridHintText").Contains("行高"));
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            真("Reo 换行增高行高纳入应用写回", 宿主.o最后行列尺寸 != null
                && 宿主.o最后行列尺寸.l改列宽[3] && 宿主.o最后行列尺寸.l改行高[1]
                && 宿主.o最后行列尺寸.l行高mm[1] > 换行前高 / (96.0 / 25.4));
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;

            // 右键「列宽/行高」批量设置
            窗.测试设置列宽mm(new int[] { 1, 2 }, 25.0);
            刷新Reo调度(根);
            真("Reo 批量设置列宽", Math.Abs(ws.GetColumnWidth(1) - 25.0 * 96.0 / 25.4) <= 1
                && Math.Abs(ws.GetColumnWidth(2) - 25.0 * 96.0 / 25.4) <= 1
                && 取文本(根, "GridHintText").Contains("列宽 2 列")
                && 取文本(根, "FooterStatusText").Contains("25"));
            窗.测试设置行高mm(new int[] { 1 }, 7.5);
            刷新Reo调度(根);
            真("Reo 设置行高", Math.Abs(ws.GetRowHeight(1) - 7.5 * 96.0 / 25.4) <= 1
                && 取文本(根, "GridHintText").Contains("行高 1 行")
                && 取文本(根, "FooterStatusText").Contains("7.5"));
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;

            // 按数量插入行/列
            ws.SelectRange(1, 0, 1, 1);
            窗.测试插入行数量(true, 2);
            刷新Reo调度(根);
            真("Reo 按数量插入行", ws.RowCount == 5 && 取文本(根, "GridHintText").Contains("插入 2 行")
                && 取文本(根, "FooterStatusText").Contains("2 行"));
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            ws.SelectRange(0, 1, 1, 1);
            窗.测试插入列数量(false, 2);
            刷新Reo调度(根);
            真("Reo 按数量插入列", ws.ColumnCount == 6 && 取文本(根, "GridHintText").Contains("插入 2 列")
                && 取文本(根, "FooterStatusText").Contains("2 列"));
            {
                FieldInfo o边f = typeof(Cell).GetField("bounds", BindingFlags.Instance | BindingFlags.NonPublic);
                object o边 = o边f == null ? null : o边f.GetValue(ws.GetCell(0, 5));
                double nX = 0;
                if (o边 != null)
                {
                    object vx = o边.GetType().GetField("X").GetValue(o边);
                    nX = Convert.ToDouble(vx);
                }
                double n期望X = 0;
                for (int c = 0; c < 5; c++) n期望X += ws.GetColumnWidth(c);
                真("Reo 插入列后单元格文本边界同步刷新", o边 != null && Math.Abs(nX - n期望X) <= 0.5);
            }
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            // 模拟表头只读：整列清除时应跳过只读表头，仅清除正文
            ws.GetCell(0, 1).IsReadOnly = false;
            ws.SetCellData(0, 1, "表头保留");
            ws.GetCell(0, 1).IsReadOnly = true;
            ws.SelectRange(0, 1, ws.RowCount, 1);
            窗.测试清除选区内容();
            刷新Reo调度(根);
            真("Reo 整列清除内容保留只读表头", 取Reo文本(ws, 0, 1) == "表头保留"
                && 取Reo文本(ws, 1, 1) == "" && 取Reo文本(ws, 2, 1) == ""
                && 取文本(根, "FooterStatusText").Contains("跳过只读表头"));
            点按钮(根, "RevertButton");
            刷新Reo调度(根);

            // 表头单击/拖拽范围多选与安全文本剪贴板
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            ws.SelectRange(0, 0, 1, 1);
            窗.测试选择表头列范围(0, 2);
            RangePosition 拖选列 = ws.SelectionRange;
            真("Reo 表头拖选跨列多选", 拖选列.Col == 0 && 拖选列.Cols == 3 && 拖选列.Row == 0 && 拖选列.Rows == ws.RowCount);
            窗.测试选择表头行范围(0, 1);
            RangePosition 拖选行 = ws.SelectionRange;
            真("Reo 表头拖选跨行多选", 拖选行.Row == 0 && 拖选行.Rows == 2 && 拖选行.Col == 0 && 拖选行.Cols == ws.ColumnCount);

            // Ctrl 点列头非连续多选（如第 1、4 列），并验证高亮与批量自适应
            控件.DoAction(ws, new SetColumnsWidthAction(0, 1, 90));
            控件.DoAction(ws, new SetColumnsWidthAction(3, 1, 90));
            刷新Reo调度(根);
            窗.测试选择表头列范围(0, 0);
            窗.测试切换表头列多选(3);
            List<int> 多选列 = 窗.测试取表头选中列();
            真("Reo Ctrl 列头非连续多选跨列", 多选列.Count == 2 && 多选列[0] == 0 && 多选列[1] == 3
                && ws.SelectionRange.Row == 0 && ws.SelectionRange.Rows == ws.RowCount
                && ws.SelectionRange.Col == 3 && ws.SelectionRange.Cols == 1
                && 窗.测试附加高亮数() == 1);
            窗.测试切换表头列多选(3);
            多选列 = 窗.测试取表头选中列();
            真("Reo Ctrl 再点已选列取消非连续多选", 多选列.Count == 1 && 多选列[0] == 0 && 窗.测试附加高亮数() == 0);
            窗.测试切换表头列多选(3);
            窗.测试自动适应选中表头(true);
            刷新Reo调度(根);
            真("Reo 非连续多选列批量自适应", Math.Abs(ws.GetColumnWidth(0) - 90) > 5 && Math.Abs(ws.GetColumnWidth(3) - 90) > 5
                && 取文本(根, "FooterStatusText").Contains("2 列"));
            窗.测试删除选中列();
            刷新Reo调度(根);
            真("Reo 非连续多选列批量删除", ws.ColumnCount == 2
                && 取文本(根, "FooterStatusText").Contains("删除 2 列"));
            ws.SelectRange(1, 1, 1, 1);
            刷新Reo调度(根);
            真("Reo 普通单元格选区清除非连续列高亮", 窗.测试附加高亮数() == 0);
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            string s复制11 = 取Reo文本(ws, 1, 1), s复制12 = 取Reo文本(ws, 1, 2);
            string s复制21 = 取Reo文本(ws, 2, 1), s复制22 = 取Reo文本(ws, 2, 2);
            ws.SelectRange(1, 1, 2, 2);
            string s期望复制 = s复制11 + "\t" + s复制12 + "\r\n" + s复制21 + "\t" + s复制22;
            真("Reo 选区复制文本为 TSV", 窗.测试选区剪贴板文本() == s期望复制);
            窗.测试复制选区();
            真("Reo 复制选区写入系统剪贴板并保持多格选区", 窗.测试系统剪贴板文本() == s期望复制
                && ws.SelectionRange.Row == 1 && ws.SelectionRange.Col == 1
                && ws.SelectionRange.Rows == 2 && ws.SelectionRange.Cols == 2);
            ws.SelectRange(1, 0, 1, 1);
            int i粘贴跳过 = 0;
            int i粘贴数 = 窗.测试粘贴文本("A\r\nD", out i粘贴跳过);
            刷新Reo调度(根);
            真("Reo 文本粘贴按矩阵写入", i粘贴数 == 2 && i粘贴跳过 == 0
                && 取Reo文本(ws, 1, 0) == "A" && 取Reo文本(ws, 2, 0) == "D");
            点按钮(根, "RevertButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;

            // 应用后回读校准：模拟 SolidWorks 最终把行高撑大，预览必须刷新为实际值而不是停留在目标值
            宿主.b模拟应用后行高被撑高 = true;
            窗.测试设置行高mm(new int[] { 1 }, 7.5);
            刷新Reo调度(根);
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            真("Reo 应用后回读校准预览跟随SW实际行高", 宿主.l表[0].l行高mm[1] > 8.8
                && Math.Abs(ws.GetRowHeight(1) - 宿主.l表[0].l行高mm[1] * 96.0 / 25.4) <= 1.0
                && 取文本(根, "FooterStatusText").Contains("已回读"));
            宿主.b模拟应用后行高被撑高 = false;

            // 字体格式写回：普通表格可写回字体/字号/字形，应用后回读校准；只读表自动生成仍禁止字体编辑
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            ws.SelectRange(1, 1, 1, 1);
            ws.FocusPos = new CellPosition(1, 1);
            刷新Reo调度(根);
            int i字体次数前 = 宿主.i字体写回次数;
            窗.测试设置字体名("黑体");
            窗.测试设置字号("12");
            窗.测试切换字体样式(PlainStyleFlag.FontStyleBold, "加粗");
            刷新Reo调度(根);
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            真("Reo 字体写回宿主", 宿主.i字体写回次数 == i字体次数前 + 1 && 宿主.i最后字体修改数 == 1
                && 宿主.l表[0].取字体(1, 1).s字体名 == "黑体"
                && Math.Abs(宿主.l表[0].取字体(1, 1).n字号pt - 12) < 0.01
                && 宿主.l表[0].取字体(1, 1).b粗体);
            真("Reo 字体应用摘要与回读", 取文本(根, "FooterStatusText").Contains("字体 1 格")
                && 取文本(根, "FooterStatusText").Contains("已回读")
                && 取文本(根, "GridHintText").Contains("未修改")
                && ws.GetCellStyles(1, 1).FontName == "黑体"
                && Math.Abs(ws.GetCellStyles(1, 1).FontSize - 12f) < 0.01f
                && ws.GetCellStyles(1, 1).Bold);

            // 材料明细表：只读，不能编辑，但可整理格式
            ComboBox 表选择 = 根.FindName("TableCombo") as ComboBox;
            表选择.SelectedIndex = 1;
            刷新Reo调度(根);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            真("Reo BOM只读状态", ws != null && ws.RowCount == 3 && ws.ColumnCount == 3
                && !窗.测试表可编辑 && ws.GetCell(0, 0).IsReadOnly
                && 取文本(根, "GridHintText").Contains("只读"));
            int i写回前 = 宿主.i写回次数;
            try { 控件.DoAction(ws, new SetCellDataAction(0, 0, "不应写入")); } catch { }
            刷新Reo调度(根);
            真("Reo BOM拦截编辑动作", 取Reo文本(ws, 0, 0) == "序号" && 宿主.i写回次数 == i写回前);
            真("Reo BOM结构按钮禁用且无整理格式面板", !((Button)根.FindName("DeleteRowButton")).IsEnabled
                && !((Button)根.FindName("MergeCellsButton")).IsEnabled
                && 根.FindName("FormatButton") == null && 根.FindName("RowHeightBox") == null);
            ws = 窗.测试工作表;
            控件 = 窗.测试控件;
            int i明细尺寸前 = 宿主.i行列尺寸次数;
            控件.DoAction(ws, new SetColumnsWidthAction(1, 1, 150));
            刷新Reo调度(根);
            真("Reo BOM拖拽列宽后待应用", 取文本(根, "GridHintText").Contains("列宽 1 列") && 应用钮.IsEnabled);
            点按钮(根, "ApplyButton");
            刷新Reo调度(根);
            真("Reo BOM拖拽列宽写回宿主", 宿主.i行列尺寸次数 == i明细尺寸前 + 1
                && 宿主.o最后行列尺寸 != null && 宿主.o最后行列尺寸.改列宽数量 == 1
                && 宿主.o最后行列尺寸.l改列宽[1] && !宿主.o最后行列尺寸.l改列宽[0]
                && Math.Abs(宿主.l表[1].l列宽mm[1] - 150.0 / (96.0 / 25.4)) < 0.02
                && Math.Abs(宿主.l表[1].l列宽mm[0] - 20) < 1e-9
                && Math.Abs(宿主.l表[1].l列宽mm[2] - 20) < 1e-9);
            真("Reo BOM拖拽列宽摘要且文本未改", 取文本(根, "FooterStatusText").Contains("行列尺寸：列宽 1 列")
                && 宿主.l表[1].文本(0, 0) == "序号");
            真("Reo BOM表头菜单只开放尺寸类操作", 窗.测试表头菜单项状态(true, "删除列") == "禁用"
                && 窗.测试表头菜单项状态(true, "列宽") == "可用"
                && 窗.测试表头菜单项状态(true, "最适合的列宽") == "可用"
                && 窗.测试表头菜单项状态(false, "清除内容") == "禁用"
                && 窗.测试表头菜单项状态(false, "最适合的行高") == "可用");
        }
        static int 运行配置改名烟测(string s模式, string s根)
        {
            i通过 = 0;
            i失败 = 0;
            模拟配置改名宿主 宿主 = new 模拟配置改名宿主("默认", "默认<派生>", "Config A", "Config B", "Alpha", "beta");
            if (s模式 == "configrenameerror") 宿主.b读取失败 = true;
            else if (s模式 == "configrenameapplyerror")
            {
                宿主 = new 模拟配置改名宿主("默认", "默认<派生>", "Config A");
                宿主.b执行失败 = true;
            }
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1200);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        FrameworkElement 根 = 找根(w);
                        Console.WriteLine("窗口：" + (int)Math.Ceiling(w.ActualWidth) + "x" + (int)Math.Ceiling(w.ActualHeight));
                        存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
                        真("配置改名窗口不透明", !w.AllowsTransparency);
                        if (s模式 == "configrename") 断言配置改名主窗(w, 根, 宿主);
                        else if (s模式 == "configrenameerror") 断言配置改名读取失败(w, 根);
                        else 断言配置改名应用失败(w, 根, 宿主);
                        存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT2"));
                    }
                    catch (Exception ex)
                    {
                        失败("配置改名烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                    }
                    try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); }
                    catch { }
                };
                o计时.Start();
                using (DpWpfConfigRenameWindow 窗 = new DpWpfConfigRenameWindow(宿主))
                    窗.ShowDialog();
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static void 断言配置改名主窗(Window w, FrameworkElement 根, 模拟配置改名宿主 宿主)
        {
            string s标题 = 取文本(根, "DocTitleText");
            真("配置改名 文档标题显示", s标题.Contains("PDS120"));
            串("配置改名 配置数量显示", 取文本(根, "ConfigCountText"), "共 6 个配置");
            串("配置改名 活动配置显示", 取文本(根, "ActiveConfigText"), "当前：默认");
            Border 活动徽标 = 根.FindName("ActiveBadge") as Border;
            真("配置改名 活动徽标可见", 活动徽标 != null && 活动徽标.Visibility == Visibility.Visible);
            真("配置改名 列出全部六行", 取配置行数(根) == 6);
            真("配置改名 初始状态未修改", 取行状态(根, 0) == "未修改" && 取行状态(根, 5) == "未修改");
            真("配置改名 初始原名称显示", 取行原名(根, 2) == "Config A");
            真("配置改名 初始标记当前配置", 取行当前徽标(根, 0).Visibility == Visibility.Visible
                && 取行当前徽标(根, 1).Visibility == Visibility.Collapsed);
            Button 应用 = 根.FindName("ApplyButton") as Button;
            真("配置改名 初始应用改名禁用", 应用 != null && !应用.IsEnabled);
            真("配置改名 初始页脚无待改", 取文本(根, "FooterStatusText").Contains("没有需要改名"));

            // 查找替换、加前后缀
            ((TextBox)根.FindName("FindBox")).Text = "Config";
            ((TextBox)根.FindName("ReplaceBox")).Text = "型号";
            点按钮(根, "ReplaceButton");
            真("配置改名 查找替换后新名", 取行新名(根, 2) != null && 取行新名(根, 2).Text == "型号 A"
                && 取行新名(根, 3).Text == "型号 B");
            真("配置改名 查找替换后状态待改", 取行状态(根, 2) == "待改名" && 取行状态(根, 0) == "未修改");
            真("配置改名 查找替换后应用可用", 应用.IsEnabled);
            真("配置改名 查找替换后页脚", 取文本(根, "FooterStatusText").Contains("更新 2 个"));

            ((TextBox)根.FindName("PrefixBox")).Text = "P_";
            点按钮(根, "PrefixButton");
            真("配置改名 加前缀后新名", 取行新名(根, 0).Text == "P_默认" && 取行新名(根, 5).Text == "P_beta");
            真("配置改名 加前缀后全部待改", 取行状态(根, 0) == "待改名" && 取行状态(根, 5) == "待改名");
            ((TextBox)根.FindName("SuffixBox")).Text = "_V1";
            点按钮(根, "SuffixButton");
            真("配置改名 加后缀后新名", 取行新名(根, 2).Text == "P_型号 A_V1");
            真("配置改名 加后缀后页脚", 取文本(根, "FooterStatusText").Contains("6 个配置"));

            // 重名 / 空名 / 非法字符校验与拦截
            取行新名(根, 1).Text = 取行新名(根, 0).Text;
            真("配置改名 重名两行均标红状态", 取行状态(根, 0) == "名称重复" && 取行状态(根, 1) == "名称重复");
            真("配置改名 重名时应用禁用", !应用.IsEnabled);
            真("配置改名 重名页脚提示", 取文本(根, "FooterStatusText").Contains("配置名重复"));
            TextBlock 状态0 = 取行状态框(根, 0);
            SolidColorBrush 红刷 = 状态0 == null ? null : 状态0.Foreground as SolidColorBrush;
            真("配置改名 错误状态为红色", 红刷 != null && 红刷.Color == Color.FromRgb(0xC9, 0x3E, 0x3E));

            取行新名(根, 1).Text = "P_默认<派生>_V1";
            取行新名(根, 2).Text = "";
            真("配置改名 UI 名称为空拦截", 取行状态(根, 2) == "名称为空" && !应用.IsEnabled
                && 取文本(根, "FooterStatusText").Contains("不能为空"));
            取行新名(根, 2).Text = "A/B";
            真("配置改名 UI 非法字符拦截", 取行状态(根, 2) == "非法字符" && !应用.IsEnabled
                && 取文本(根, "FooterStatusText").Contains("不能包含"));
            取行新名(根, 2).Text = "P_型号 A_V1";
            真("配置改名 改回合法后恢复可应用", 取行状态(根, 2) == "待改名" && 应用.IsEnabled);

            // 恢复原名
            点按钮(根, "ResetButton");
            真("配置改名 恢复原名内容", 取行新名(根, 0).Text == "默认" && 取行新名(根, 2).Text == "Config A"
                && 取行新名(根, 1).Text == "默认<派生>");
            真("配置改名 恢复原名状态", 取行状态(根, 0) == "未修改" && 取行状态(根, 2) == "未修改");
            真("配置改名 恢复原名后应用禁用", !应用.IsEnabled);
            真("配置改名 恢复原名页脚", 取文本(根, "FooterStatusText").Contains("恢复"));

            // 表格逐行改：互换 Config A 与 Config B
            取行新名(根, 2).Text = "Config B";
            取行新名(根, 3).Text = "Config A";
            真("配置改名 逐行互换后状态", 取行状态(根, 2) == "待改名" && 取行状态(根, 3) == "待改名"
                && 取文本(根, "FooterStatusText").Contains("待改名 2 个"));
            真("配置改名 逐行互换后可应用", 应用.IsEnabled);
            点按钮(根, "ApplyButton");
            真("配置改名 逐行互换已执行一次", 宿主.i执行次数 == 1);
            真("配置改名 逐行互换宿主最终名", 宿主.l配置名[2] == "Config B" && 宿主.l配置名[3] == "Config A"
                && 宿主.l配置名[0] == "默认");
            真("配置改名 应用后表格原名刷新", 取行原名(根, 2) == "Config B" && 取行原名(根, 3) == "Config A");
            真("配置改名 应用后表格新名保持", 取行新名(根, 2).Text == "Config B");
            真("配置改名 应用后状态已改名未保存", 取行状态(根, 2) == "已改名（未保存）"
                && 取行状态(根, 3) == "已改名（未保存）" && 取行状态(根, 0) == "未修改");
            真("配置改名 应用后按钮禁用", !应用.IsEnabled);
            真("配置改名 应用后页脚提示手动保存", 取文本(根, "FooterStatusText").Contains("已改名 2 个")
                && 取文本(根, "FooterStatusText").Contains("手动保存"));

            // 第二轮：批量加前缀并应用，活动配置随改名同步
            ((TextBox)根.FindName("PrefixBox")).Text = "N_";
            点按钮(根, "PrefixButton");
            真("配置改名 第二轮待改六项", 取文本(根, "FooterStatusText").Contains("6 个配置加上前缀")
                && 应用.IsEnabled && 取行状态(根, 0) == "待改名" && 取行状态(根, 2) == "待改名");
            点按钮(根, "ApplyButton");
            真("配置改名 第二轮执行成功", 宿主.i执行次数 == 2 && 宿主.l配置名[0] == "N_默认"
                && 宿主.l配置名[2] == "N_Config B");
            串("配置改名 第二轮后活动配置更新", 取文本(根, "ActiveConfigText"), "当前：N_默认");
            真("配置改名 第二轮后当前徽标仍仅第一行", 取行当前徽标(根, 0).Visibility == Visibility.Visible
                && 取行当前徽标(根, 1).Visibility == Visibility.Collapsed);
            真("配置改名 第二轮后全部状态已改", 取行状态(根, 0) == "已改名（未保存）"
                && 取行状态(根, 5) == "已改名（未保存）");
            真("配置改名 第二轮后页脚六项", 取文本(根, "FooterStatusText").Contains("已改名 6 个"));
            真("配置改名 第二轮后按钮禁用", !应用.IsEnabled);
        }

        static void 断言配置改名读取失败(Window w, FrameworkElement 根)
        {
            串("配置改名失败 标题", 取文本(根, "DocTitleText"), "未能读取当前文档的配置");
            串("配置改名失败 数量清空", 取文本(根, "ConfigCountText"), "");
            Border 活动徽标 = 根.FindName("ActiveBadge") as Border;
            真("配置改名失败 活动徽标隐藏", 活动徽标 != null && 活动徽标.Visibility == Visibility.Collapsed);
            真("配置改名失败 无配置行", 取配置行数(根) == 0);
            真("配置改名失败 规则禁用", !((TextBox)根.FindName("FindBox")).IsEnabled
                && !((TextBox)根.FindName("ReplaceBox")).IsEnabled
                && !((TextBox)根.FindName("PrefixBox")).IsEnabled
                && !((TextBox)根.FindName("SuffixBox")).IsEnabled
                && !((Button)根.FindName("ReplaceButton")).IsEnabled
                && !((Button)根.FindName("PrefixButton")).IsEnabled
                && !((Button)根.FindName("SuffixButton")).IsEnabled
                && !((Button)根.FindName("ResetButton")).IsEnabled
                && !((Button)根.FindName("ApplyButton")).IsEnabled);
            真("配置改名失败 页脚显示原因", 取文本(根, "FooterStatusText").Contains("当前文档没有读到配置"));
            TextBlock 页脚 = 根.FindName("FooterStatusText") as TextBlock;
            SolidColorBrush 红刷 = 页脚 == null ? null : 页脚.Foreground as SolidColorBrush;
            真("配置改名失败 页脚为红色", 红刷 != null && 红刷.Color == Color.FromRgb(0xC9, 0x3E, 0x3E));
        }

        static void 断言配置改名应用失败(Window w, FrameworkElement 根, 模拟配置改名宿主 宿主)
        {
            真("配置改名失败恢复 初始三行", 取配置行数(根) == 3 && 取行状态(根, 0) == "未修改");
            ((TextBox)根.FindName("FindBox")).Text = "Config";
            ((TextBox)根.FindName("ReplaceBox")).Text = "型号";
            点按钮(根, "ReplaceButton");
            Button 应用 = 根.FindName("ApplyButton") as Button;
            真("配置改名失败恢复 规则后待改", 取行状态(根, 2) == "待改名" && 应用.IsEnabled);
            点按钮(根, "ApplyButton");
            真("配置改名失败恢复 首次执行失败", 宿主.i执行次数 == 1 && 宿主.l配置名[2] == "Config A");
            真("配置改名失败恢复 页脚报告失败并刷新", 取文本(根, "FooterStatusText").Contains("模拟改名失败")
                && 取文本(根, "FooterStatusText").Contains("已刷新配置列表"));
            真("配置改名失败恢复 列表刷新为原名", 取配置行数(根) == 3 && 取行原名(根, 2) == "Config A"
                && 取行新名(根, 2).Text == "Config A" && 取行状态(根, 2) == "未修改");
            真("配置改名失败恢复 应用按钮禁用", !应用.IsEnabled);
            TextBlock 页脚 = 根.FindName("FooterStatusText") as TextBlock;
            SolidColorBrush 红刷 = 页脚 == null ? null : 页脚.Foreground as SolidColorBrush;
            真("配置改名失败恢复 页脚为红色", 红刷 != null && 红刷.Color == Color.FromRgb(0xC9, 0x3E, 0x3E));
            // 排除故障后可重新应用
            宿主.b执行失败 = false;
            ((TextBox)根.FindName("FindBox")).Text = "Config";
            ((TextBox)根.FindName("ReplaceBox")).Text = "型号";
            点按钮(根, "ReplaceButton");
            真("配置改名失败恢复 重试前可应用", 应用.IsEnabled && 取行状态(根, 2) == "待改名");
            点按钮(根, "ApplyButton");
            真("配置改名失败恢复 重试成功", 宿主.i执行次数 == 2 && 宿主.l配置名[2] == "型号 A");
            真("配置改名失败恢复 成功后状态", 取行原名(根, 2) == "型号 A" && 取行状态(根, 2) == "已改名（未保存）"
                && 取文本(根, "FooterStatusText").Contains("已改名 1 个"));
            真("配置改名失败恢复 成功后按钮禁用", !应用.IsEnabled);
        }

        static int 运行检查更新烟测(string s模式, string s根)
        {
            i通过 = 0;
            i失败 = 0;
            Environment.SetEnvironmentVariable("DPCOST_UPDATE_DIR", Path.Combine(s根, "更新"));
            模拟更新服务 服务 = new 模拟更新服务();
            if (s模式 == "updateerror")
            {
                服务.b检查失败 = true;
                服务.s检查错误 = "无法访问 GitHub Release（HTTP 403）。";
            }
            else if (s模式 == "updatedownloaderror")
            {
                服务.b下载失败 = true;
                服务.s下载错误 = "安装包 SHA256 校验失败，已删除下载文件。";
            }
            string s当前版本 = "2.1.7";
            string s当前批次 = s模式 == "uptodate" ? "2026.12.29.1" : "2026.12.25.1";
            string s更新根 = Path.Combine(s根, "更新");
            Directory.CreateDirectory(s更新根);
            string s取消路径 = Path.Combine(s根, "等待取消.cancel");
            bool b宿主在 = s模式 != "updateinstall";
            int i等待启动 = 0, i直接安装 = 0;
            string s启动路径 = "";
            Func<bool> f宿主 = delegate { return b宿主在; };
            Func<string, string> f等待 = delegate(string p) { i等待启动++; s启动路径 = p; return s取消路径; };
            Action<string> f安装 = delegate(string p) { i直接安装++; s启动路径 = p; };
            try
            {
                Application o应用 = new Application();
                o应用.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                DispatcherTimer o计时 = new DispatcherTimer();
                o计时.Interval = TimeSpan.FromMilliseconds(1000);
                o计时.Tick += delegate
                {
                    o计时.Stop();
                    try
                    {
                        if (Application.Current.Windows.Count == 0) { 失败("没有窗口"); return; }
                        Window w = Application.Current.Windows[0];
                        FrameworkElement 根 = 找根(w);
                        Console.WriteLine("窗口：" + (int)Math.Ceiling(w.ActualWidth) + "x" + (int)Math.Ceiling(w.ActualHeight));
                        真("检查更新窗口不透明", !w.AllowsTransparency);
                        真("检查更新 独立窗口显示在任务栏且无宿主 Owner", w.ShowInTaskbar);
                        Border 标题栏 = 根.FindName("TitleBar") as Border;
                        真("检查更新 标题栏可拖动命中（背景非空）", 标题栏 != null && 标题栏.Background != null);
                        串("检查更新 当前信息", 取文本(根, "CurrentInfoText"),
                            "当前版本：" + s当前版本 + "（批次 " + s当前批次 + "）");
                        真("检查更新 检查一次", 服务.i检查次数 == 1);
                        if (s模式 == "updateerror")
                        {
                            断言检查更新失败(w, 根);
                            存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
                            try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); } catch { }
                            return;
                        }
                        if (s模式 == "uptodate")
                        {
                            断言检查更新无更新(w, 根);
                            存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
                            try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); } catch { }
                            return;
                        }
                        断言检查更新发现新版本(w, 根);
                        存截图(w, Environment.GetEnvironmentVariable("DPCOST_SHOT"));
                        // 触发下载，再等后台下载完成
                        Button 下载 = 根.FindName("DownloadButton") as Button;
                        if (下载 == null || !下载.IsEnabled) { 失败("下载按钮不可用"); return; }
                        下载.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        DispatcherTimer o二段 = new DispatcherTimer();
                        o二段.Interval = TimeSpan.FromMilliseconds(900);
                        o二段.Tick += delegate
                        {
                            o二段.Stop();
                            try
                            {
                                if (Application.Current.Windows.Count == 0) { 失败("下载后窗口已关闭"); return; }
                                Window w2 = Application.Current.Windows[0];
                                FrameworkElement 根2 = 找根(w2);
                                if (s模式 == "updatedownloaderror") 断言下载失败(w2, 根2, 服务);
                                else if (s模式 == "updateinstall") 断言下载后直接安装(w2, 根2, 服务, s根, i直接安装, s启动路径);
                                else 断言下载后等待关闭(w2, 根2, 服务, s根, i等待启动, s启动路径);
                                存截图(w2, Environment.GetEnvironmentVariable("DPCOST_SHOT2"));
                            }
                            catch (Exception ex)
                            {
                                失败("检查更新下载回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                            }
                            try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); } catch { }
                        };
                        o二段.Start();
                    }
                    catch (Exception ex)
                    {
                        失败("检查更新烟测回调异常：" + ex.GetType().FullName + " / " + ex.Message);
                        try { if (Application.Current.Windows.Count > 0) Application.Current.Windows[0].Close(); } catch { }
                    }
                };
                o计时.Start();
                using (DpWpfUpdateWindow 窗 = new DpWpfUpdateWindow(服务, s当前版本, s当前批次,
                    f宿主, f等待, f安装, true))
                    窗.ShowDialog();
                if (s模式 == "update")
                {
                    真("检查更新 等待安装守护调用一次", i等待启动 == 1 && i直接安装 == 0);
                    string s期望路径 = Path.Combine(s根, "更新", "2026.12.29.1", "HTSWToolbox_Setup.exe");
                    串("检查更新 守护等待安装包路径", s启动路径, s期望路径);
                    真("检查更新 等待期间关闭窗口写入取消文件", File.Exists(s取消路径)
                        && File.ReadAllText(s取消路径).Contains("cancel"));
                }
                else if (s模式 == "updateinstall")
                {
                    真("检查更新 未运行SW直接启动安装一次", i直接安装 == 1 && i等待启动 == 0);
                }
                else if (s模式 == "updatedownloaderror")
                {
                    真("检查更新 下载失败不启动安装", i直接安装 == 0 && i等待启动 == 0);
                }
                Console.WriteLine("断言：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
                Console.WriteLine(i失败 == 0 ? "结果：通过" : "结果：失败");
                try { Directory.Delete(s根, true); } catch { }
                return i失败 == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("结果：失败\r\n" + ex);
                return 1;
            }
        }

        static void 断言检查更新发现新版本(Window w, FrameworkElement 根)
        {
            ProgressBar 进度 = 根.FindName("CheckProgress") as ProgressBar;
            真("检查更新 完成后进度条隐藏", 进度 != null && 进度.Visibility == Visibility.Collapsed);
            真("检查更新 标题发现新版本", 取文本(根, "StatusTitleText").Contains("发现新版本")
                && 取文本(根, "StatusTitleText").Contains("2026.12.29.1"));
            串("检查更新 徽标发现新版本", 取文本(根, "StatusBadgeText"), "发现新版本");
            真("检查更新 最新信息", 取文本(根, "LatestInfoText").Contains("最新版本：2.1.7")
                && 取文本(根, "LatestInfoText").Contains("批次 2026.12.29.1")
                && 取文本(根, "LatestInfoText").Contains("2026-12-26"));
            真("检查更新 更新说明显示", 取文本(根, "NotesText").Contains("新增检查更新")
                && 取文本(根, "NotesText").Contains("下载安装包"));
            Button 下载 = 根.FindName("DownloadButton") as Button;
            真("检查更新 下载按钮可见可用", 下载 != null && 下载.Visibility == Visibility.Visible
                && 下载.IsEnabled && (string)下载.Content == "下载安装包");
            Button 打开发布页 = 根.FindName("OpenReleaseButton") as Button;
            真("检查更新 打开 Release 按钮可用", 打开发布页 != null && 打开发布页.IsEnabled);
            Button 打开目录 = 根.FindName("OpenFolderButton") as Button;
            真("检查更新 初始打开目录隐藏", 打开目录 != null && 打开目录.Visibility == Visibility.Collapsed);
            真("检查更新 下载提示含同名覆盖", 取文本(根, "DownloadHintText").Contains("SolidWorks")
                && 取文本(根, "DownloadHintText").Contains("同名覆盖"));
            真("检查更新 页脚提示有新版本", 取文本(根, "FooterStatusText").Contains("发现新版本"));
        }

        static void 断言检查更新无更新(Window w, FrameworkElement 根)
        {
            ProgressBar 进度 = 根.FindName("CheckProgress") as ProgressBar;
            真("检查更新 无更新进度条隐藏", 进度 != null && 进度.Visibility == Visibility.Collapsed);
            串("检查更新 无更新标题", 取文本(根, "StatusTitleText"), "已是最新版本");
            串("检查更新 无更新徽标", 取文本(根, "StatusBadgeText"), "已是最新");
            真("检查更新 无更新最新信息", 取文本(根, "LatestInfoText").Contains("批次 2026.12.29.1"));
            Button 下载 = 根.FindName("DownloadButton") as Button;
            真("检查更新 无更新下载按钮隐藏", 下载 != null && 下载.Visibility == Visibility.Collapsed);
            Button 打开发布页 = 根.FindName("OpenReleaseButton") as Button;
            真("检查更新 无更新仍可打开 Release", 打开发布页 != null && 打开发布页.IsEnabled);
            真("检查更新 无更新页脚", 取文本(根, "FooterStatusText").Contains("已是最新"));
        }

        static void 断言检查更新失败(Window w, FrameworkElement 根)
        {
            ProgressBar 进度 = 根.FindName("CheckProgress") as ProgressBar;
            真("检查更新 失败进度条隐藏", 进度 != null && 进度.Visibility == Visibility.Collapsed);
            串("检查更新 失败标题", 取文本(根, "StatusTitleText"), "检查更新失败");
            串("检查更新 失败徽标", 取文本(根, "StatusBadgeText"), "检查失败");
            真("检查更新 失败提示含错误与手动入口", 取文本(根, "DownloadHintText").Contains("HTTP 403")
                && 取文本(根, "DownloadHintText").Contains("打开 Release 页面"));
            Button 下载 = 根.FindName("DownloadButton") as Button;
            真("检查更新 失败隐藏下载按钮", 下载 != null && 下载.Visibility == Visibility.Collapsed);
            Button 打开发布页 = 根.FindName("OpenReleaseButton") as Button;
            真("检查更新 失败仍可打开 Release 页面", 打开发布页 != null && 打开发布页.IsEnabled);
            TextBlock 页脚 = 根.FindName("FooterStatusText") as TextBlock;
            SolidColorBrush 红刷 = 页脚 == null ? null : 页脚.Foreground as SolidColorBrush;
            真("检查更新 失败页脚红字", 页脚 != null && 页脚.Text.Contains("HTTP 403")
                && 红刷 != null && 红刷.Color == Color.FromRgb(0xC9, 0x3E, 0x3E));
        }

        static void 断言下载后等待关闭(Window w, FrameworkElement 根, 模拟更新服务 服务, string s根, int i等待启动, string s启动路径)
        {
            真("检查更新 下载调用一次", 服务.i下载次数 == 1);
            串("检查更新 等待关闭标题", 取文本(根, "StatusTitleText"), "请保存并关闭 SolidWorks");
            串("检查更新 等待关闭徽标", 取文本(根, "StatusBadgeText"), "等待关闭");
            string s期望路径 = Path.Combine(s根, "更新", "2026.12.29.1", "HTSWToolbox_Setup.exe");
            串("检查更新 下载路径", 服务.s下载目标根, Path.Combine(s根, "更新"));
            真("检查更新 下载路径文本可见", 取文本(根, "DownloadPathText").Contains(s期望路径)
                && 取文本(根, "DownloadPathText").Contains("ABC") && 取文本(根, "DownloadPathText").Contains("SHA256"));
            TextBlock 路径 = 根.FindName("DownloadPathText") as TextBlock;
            真("检查更新 路径控件可见", 路径 != null && 路径.Visibility == Visibility.Visible);
            Button 打开目录 = 根.FindName("OpenFolderButton") as Button;
            真("检查更新 打开目录按钮可见", 打开目录 != null && 打开目录.Visibility == Visibility.Visible && 打开目录.IsEnabled);
            Button 下载 = 根.FindName("DownloadButton") as Button;
            真("检查更新 等待关闭时下载按钮隐藏", 下载 != null && 下载.Visibility == Visibility.Collapsed);
            真("检查更新 等待提示自动安装并可取消", 取文本(根, "DownloadHintText").Contains("自动启动安装程序")
                && 取文本(根, "DownloadHintText").Contains("关闭本窗口将取消"));
            真("检查更新 等待页脚", 取文本(根, "FooterStatusText").Contains("等待 SolidWorks 关闭")
                && 取文本(根, "FooterStatusText").Contains("关闭本窗口取消"));
            ProgressBar 进度 = 根.FindName("CheckProgress") as ProgressBar;
            真("检查更新 下载完成进度条隐藏", 进度 != null && 进度.Visibility == Visibility.Collapsed);
        }

        static void 断言下载后直接安装(Window w, FrameworkElement 根, 模拟更新服务 服务, string s根, int i直接安装, string s启动路径)
        {
            真("检查更新 下载调用一次", 服务.i下载次数 == 1);
            串("检查更新 直接安装标题", 取文本(根, "StatusTitleText"), "安装程序已启动");
            串("检查更新 直接安装徽标", 取文本(根, "StatusBadgeText"), "已启动安装");
            string s期望路径 = Path.Combine(s根, "更新", "2026.12.29.1", "HTSWToolbox_Setup.exe");
            真("检查更新 直接启动安装程序一次", i直接安装 == 1 && s启动路径 == s期望路径);
            真("检查更新 直接安装提示", 取文本(根, "DownloadHintText").Contains("安装程序已启动")
                && 取文本(根, "DownloadHintText").Contains("重新打开 SolidWorks"));
            Button 下载 = 根.FindName("DownloadButton") as Button;
            真("检查更新 直接安装后下载按钮隐藏", 下载 != null && 下载.Visibility == Visibility.Collapsed);
            Button 打开目录 = 根.FindName("OpenFolderButton") as Button;
            真("检查更新 直接安装打开目录可见", 打开目录 != null && 打开目录.Visibility == Visibility.Visible);
            真("检查更新 直接安装页脚", 取文本(根, "FooterStatusText").Contains("安装程序已启动"));
            ProgressBar 进度 = 根.FindName("CheckProgress") as ProgressBar;
            真("检查更新 下载完成进度条隐藏", 进度 != null && 进度.Visibility == Visibility.Collapsed);
        }

        static void 断言下载失败(Window w, FrameworkElement 根, 模拟更新服务 服务)
        {
            真("检查更新 下载失败调用一次", 服务.i下载次数 == 1);
            串("检查更新 下载失败标题", 取文本(根, "StatusTitleText"), "下载安装包失败");
            串("检查更新 下载失败徽标", 取文本(根, "StatusBadgeText"), "下载失败");
            真("检查更新 下载失败提示可重试", 取文本(根, "DownloadHintText").Contains("SHA256 校验失败")
                && 取文本(根, "DownloadHintText").Contains("重试下载"));
            Button 下载 = 根.FindName("DownloadButton") as Button;
            真("检查更新 下载失败按钮恢复可用", 下载 != null && 下载.Visibility == Visibility.Visible && 下载.IsEnabled);
            TextBlock 页脚 = 根.FindName("FooterStatusText") as TextBlock;
            SolidColorBrush 红刷 = 页脚 == null ? null : 页脚.Foreground as SolidColorBrush;
            真("检查更新 下载失败页脚红字", 页脚 != null && 页脚.Text.Contains("SHA256 校验失败")
                && 红刷 != null && 红刷.Color == Color.FromRgb(0xC9, 0x3E, 0x3E));
        }

        sealed class 模拟更新服务 : Dp更新服务
        {
            public bool b检查失败 = false;
            public string s检查错误 = "";
            public bool b下载失败 = false;
            public string s下载错误 = "";
            public int i检查次数 = 0;
            public int i下载次数 = 0;
            public string s下载目标根 = "";

            public DpUpdateCheckResult 检查更新(string 当前版本, string 当前批次)
            {
                i检查次数++;
                DpUpdateCheckResult r = new DpUpdateCheckResult();
                r.当前版本 = 当前版本;
                r.当前批次 = 当前批次;
                if (b检查失败)
                {
                    r.成功 = false;
                    r.错误 = s检查错误;
                    return r;
                }
                DpReleaseInfo p = new DpReleaseInfo();
                p.标签 = "release-2026.12.29.1";
                p.批次 = "2026.12.29.1";
                p.标题 = "HTSW工具箱 2.1.7（发布批次 2026.12.29.1）";
                p.版本 = "2.1.7";
                p.说明 = "新增检查更新：读取项目批次 Release，下载安装包并校验 SHA256。\r\n以后统一走安装包同名覆盖。";
                p.页面地址 = "https://github.com/HTcamou/HTSW-Toolbox/releases/tag/release-2026.12.29.1";
                p.发布时间 = "2026-12-26T10:00:00Z";
                p.资产.Add(new DpReleaseAsset { 名称 = DpUpdateCore.安装包资产名, 下载地址 = "https://example.test/HTSWToolbox_Setup.exe", 大小 = 123456 });
                p.资产.Add(new DpReleaseAsset { 名称 = DpUpdateCore.校验资产名, 下载地址 = "https://example.test/SHA256SUMS.txt", 大小 = 80 });
                r.成功 = true;
                r.最新发布 = p;
                r.有更新 = DpUpdateCore.比较批次(p.批次, 当前批次) > 0;
                return r;
            }

            public DpUpdateDownloadResult 下载安装包(DpReleaseInfo 发布, string 下载根目录, Action<string> 进度)
            {
                i下载次数++;
                s下载目标根 = 下载根目录;
                DpUpdateDownloadResult r = new DpUpdateDownloadResult();
                if (进度 != null) 进度("正在下载安装包…");
                if (b下载失败)
                {
                    r.成功 = false;
                    r.错误 = s下载错误;
                    return r;
                }
                r.成功 = true;
                r.安装包路径 = Path.Combine(下载根目录, 发布.批次, DpUpdateCore.安装包资产名);
                r.校验值 = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";
                return r;
            }
        }

        sealed class 模拟表格宿主 : Dp表格宿主
        {
            public List<Dp表格数据> l表 = new List<Dp表格数据>();
            public int i写回次数 = 0, i整理次数 = 0, i最后格式索引 = -1;
            public int i字体写回次数 = 0, i最后字体修改数 = 0;
            public int i行列尺寸次数 = 0;
            public Dp表格尺寸调整 o最后行列尺寸;
            public bool b模拟应用后行高被撑高 = false;
            public int i插入行次数 = 0, i插入列次数 = 0, i删除行次数 = 0, i删除列次数 = 0, i合并次数 = 0, i拆分次数 = 0;
            public IList<Dp表格单元格修改> l最后修改;
            public Dp表格格式选项 o最后格式;
            public string s文档名 = "DP装配体.SLDDRW";

            public 模拟表格宿主()
            {
                Dp表格数据 普 = new Dp表格数据();
                普.信息.i索引 = 0; 普.信息.s名称 = "表格 1 · 普通表格 · 3行×4列"; 普.信息.s标题 = "明细";
                普.信息.s类型名 = "普通表格"; 普.信息.i类型 = DpTableCore.类型_普通;
                普.信息.i行数 = 3; 普.信息.i列数 = 4; 普.信息.i表头行数 = 1;
                普.信息.b可批量编辑 = true; 普.信息.b可整理格式 = true; 普.信息.s说明 = "可批量编辑，可一键整理格式";
                普.l文本.Add(new List<string>(new string[] { "序号", "名称", "规格", "备注" }));
                普.l文本.Add(new List<string>(new string[] { "1", "M6螺母", "M6", "Alpha" }));
                普.l文本.Add(new List<string>(new string[] { "2", "M8螺栓", "M8", "alpha-2" }));
                普.l可编辑.Add(new List<bool>(new bool[] { false, false, false, false }));
                普.l可编辑.Add(new List<bool>(new bool[] { true, true, true, true }));
                普.l可编辑.Add(new List<bool>(new bool[] { true, true, true, true }));
                for (int r = 0; r < 3; r++)
                {
                    普.l水平对齐.Add(new List<int>(new int[] { 1, 1, 1, 1 }));
                    普.l垂直对齐.Add(new List<int>(new int[] { 1, 1, 1, 1 }));
                }
                普.l字体.Add(new List<Dp表格字体>(new Dp表格字体[] {
                    new Dp表格字体 { s字体名 = "黑体", n字号pt = 12, b粗体 = true },
                    new Dp表格字体 { s字体名 = "黑体", n字号pt = 12, b粗体 = true },
                    new Dp表格字体 { s字体名 = "黑体", n字号pt = 12, b粗体 = true },
                    new Dp表格字体 { s字体名 = "黑体", n字号pt = 12, b粗体 = true } }));
                普.l字体.Add(new List<Dp表格字体>(new Dp表格字体[] {
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 },
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 },
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 },
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 } }));
                普.l字体.Add(new List<Dp表格字体>(new Dp表格字体[] {
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 },
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 },
                    new Dp表格字体 { s字体名 = "宋体", n字号pt = 9.5 },
                    new Dp表格字体 { s字体名 = "Arial", n字号pt = 8, b斜体 = true, b下划线 = true } }));
                for (int i = 0; i < 3; i++) { 普.l行高mm.Add(6); 普.l锁定行高.Add(false); }
                double[] a宽 = new double[] { 10, 30, 20, 40 };
                for (int i = 0; i < a宽.Length; i++) { 普.l列宽mm.Add(a宽[i]); 普.l锁定列宽.Add(false); }
                l表.Add(普);

                Dp表格数据 明 = new Dp表格数据();
                明.信息.i索引 = 1; 明.信息.s名称 = "表格 2 · 材料明细表 · 3行×3列"; 明.信息.s标题 = "材料明细表";
                明.信息.s类型名 = "材料明细表"; 明.信息.i类型 = DpTableCore.类型_材料明细;
                明.信息.i行数 = 3; 明.信息.i列数 = 3; 明.信息.i表头行数 = 1;
                明.信息.b可批量编辑 = false; 明.信息.b可整理格式 = true; 明.信息.s说明 = "只读（自动生成），可一键整理格式";
                明.l文本.Add(new List<string>(new string[] { "序号", "图号", "备注" }));
                明.l文本.Add(new List<string>(new string[] { "1", "DP-001", "自动" }));
                明.l文本.Add(new List<string>(new string[] { "2", "DP-002", "自动" }));
                明.l可编辑.Add(new List<bool>(new bool[] { false, false, false }));
                明.l可编辑.Add(new List<bool>(new bool[] { false, false, false }));
                明.l可编辑.Add(new List<bool>(new bool[] { false, false, false }));
                for (int r = 0; r < 3; r++)
                {
                    明.l水平对齐.Add(new List<int>(new int[] { 1, 1, 1 }));
                    明.l垂直对齐.Add(new List<int>(new int[] { 1, 1, 1 }));
                    明.l字体.Add(new List<Dp表格字体>(new Dp表格字体[] {
                        new Dp表格字体 { s字体名 = "仿宋", n字号pt = 10 },
                        new Dp表格字体 { s字体名 = "仿宋", n字号pt = 10 },
                        new Dp表格字体 { s字体名 = "仿宋", n字号pt = 10 } }));
                }
                for (int i = 0; i < 3; i++) { 明.l行高mm.Add(6); 明.l锁定行高.Add(false); }
                for (int i = 0; i < 3; i++) { 明.l列宽mm.Add(20); 明.l锁定列宽.Add(false); }
                l表.Add(明);
            }

            public Dp表格清单 读取清单()
            {
                Dp表格清单 r = new Dp表格清单();
                r.b成功 = true; r.s文档名 = s文档名;
                for (int i = 0; i < l表.Count; i++)
                {
                    Dp表格信息 信息 = l表[i].信息;
                    信息.i索引 = i;
                    信息.i行数 = l表[i].行数;
                    信息.i列数 = l表[i].列数;
                    r.l表.Add(信息);
                }
                return r;
            }

            public Dp表格读取结果 读取表格(int i索引)
            {
                Dp表格读取结果 r = new Dp表格读取结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                r.b成功 = true;
                r.数据 = DpTableCore.克隆(l表[i索引]);
                r.数据.信息.i索引 = i索引;
                return r;
            }

            public Dp表格写回结果 写回修改(int i索引, IList<Dp表格单元格修改> l修改)
            {
                i写回次数++;
                l最后修改 = l修改;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                int n = 0;
                if (l修改 != null)
                {
                    for (int i = 0; i < l修改.Count; i++)
                    {
                        Dp表格单元格修改 改 = l修改[i];
                        if (改 == null || !表.可编辑(改.i行, 改.i列)) continue;
                        表.设文本(改.i行, 改.i列, 改.s新文本);
                        n++;
                    }
                }
                r.b成功 = true; r.i修改数 = n;
                r.s摘要 = "已写回 " + n + " 个单元格（模拟，不自动保存）";
                return r;
            }

            public Dp表格写回结果 插入行(int i索引, int i参考行, bool b之后)
            {
                i插入行次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                if (!表.信息.b可批量编辑) { r.s错误 = "只读表格"; return r; }
                int 位置 = Math.Max(0, Math.Min(i参考行 + (b之后 ? 1 : 0), 表.行数));
                List<string> 新行 = new List<string>(); List<bool> 新编 = new List<bool>();
                for (int c = 0; c < 表.列数; c++) { 新行.Add(""); 新编.Add(true); }
                表.确保对齐数组();
                int i源 = Math.Min(i参考行, 表.行数 - 1);
                List<int> 新水 = new List<int>(); List<int> 新垂 = new List<int>();
                List<Dp表格字体> 新字 = new List<Dp表格字体>();
                for (int c = 0; c < 表.列数; c++)
                {
                    新水.Add(i源 >= 0 ? 表.取水平对齐(i源, c) : 0);
                    新垂.Add(i源 >= 0 ? 表.取垂直对齐(i源, c) : 1);
                    Dp表格字体 f = i源 >= 0 ? 表.取字体(i源, c) : null;
                    新字.Add(f == null ? null : f.克隆());
                }
                表.l文本.Insert(位置, 新行); 表.l可编辑.Insert(位置, 新编);
                表.l水平对齐.Insert(位置, 新水); 表.l垂直对齐.Insert(位置, 新垂);
                表.l字体.Insert(位置, 新字);
                表.l行高mm.Insert(位置, 表.l行高mm.Count > 0 ? 表.l行高mm[0] : 6);
                表.l锁定行高.Insert(位置, false);
                DpTableCore.插入行后调整合并(表.l合并, 位置);
                r.b成功 = true; r.i修改数 = 1; r.s摘要 = "已插入 1 行（模拟）；不自动保存。";
                return r;
            }

            public Dp表格写回结果 插入列(int i索引, int i参考列, bool b之后)
            {
                i插入列次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                if (!表.信息.b可批量编辑) { r.s错误 = "只读表格"; return r; }
                int 位置 = Math.Max(0, Math.Min(i参考列 + (b之后 ? 1 : 0), 表.列数));
                表.确保对齐数组();
                int i源列 = Math.Min(i参考列, 表.列数 - 1);
                for (int rr = 0; rr < 表.行数; rr++)
                {
                    int 水 = i源列 >= 0 ? 表.取水平对齐(rr, i源列) : 0;
                    int 垂 = i源列 >= 0 ? 表.取垂直对齐(rr, i源列) : 1;
                    Dp表格字体 f = i源列 >= 0 ? 表.取字体(rr, i源列) : null;
                    表.l文本[rr].Insert(位置, ""); 表.l可编辑[rr].Insert(位置, rr > 0);
                    表.l水平对齐[rr].Insert(位置, 水); 表.l垂直对齐[rr].Insert(位置, 垂);
                    表.l字体[rr].Insert(位置, f == null ? null : f.克隆());
                }
                表.l列宽mm.Insert(位置, 20); 表.l锁定列宽.Insert(位置, false);
                DpTableCore.插入列后调整合并(表.l合并, 位置);
                r.b成功 = true; r.i修改数 = 1; r.s摘要 = "已插入 1 列（模拟）；不自动保存。";
                return r;
            }

            public Dp表格写回结果 删除行(int i索引, int i行)
            {
                i删除行次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                if (!表.信息.b可批量编辑) { r.s错误 = "只读表格"; return r; }
                if (表.行数 <= 1) { r.s错误 = "表格至少保留 1 行"; return r; }
                if (i行 < 0 || i行 >= 表.行数) { r.s错误 = "行号越界"; return r; }
                表.确保对齐数组();
                表.l文本.RemoveAt(i行); 表.l可编辑.RemoveAt(i行); 表.l水平对齐.RemoveAt(i行); 表.l垂直对齐.RemoveAt(i行); 表.l字体.RemoveAt(i行);
                if (i行 < 表.l行高mm.Count) 表.l行高mm.RemoveAt(i行);
                if (i行 < 表.l锁定行高.Count) 表.l锁定行高.RemoveAt(i行);
                DpTableCore.删除行后调整合并(表.l合并, i行, 1);
                r.b成功 = true; r.i修改数 = 1; r.s摘要 = "已删除 1 行（模拟）；不自动保存。";
                return r;
            }

            public Dp表格写回结果 删除列(int i索引, int i列)
            {
                i删除列次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                if (!表.信息.b可批量编辑) { r.s错误 = "只读表格"; return r; }
                if (表.列数 <= 1) { r.s错误 = "表格至少保留 1 列"; return r; }
                if (i列 < 0 || i列 >= 表.列数) { r.s错误 = "列号越界"; return r; }
                表.确保对齐数组();
                for (int rr = 0; rr < 表.行数; rr++)
                {
                    if (i列 < 表.l文本[rr].Count) 表.l文本[rr].RemoveAt(i列);
                    if (i列 < 表.l可编辑[rr].Count) 表.l可编辑[rr].RemoveAt(i列);
                    if (i列 < 表.l水平对齐[rr].Count) 表.l水平对齐[rr].RemoveAt(i列);
                    if (i列 < 表.l垂直对齐[rr].Count) 表.l垂直对齐[rr].RemoveAt(i列);
                    if (i列 < 表.l字体[rr].Count) 表.l字体[rr].RemoveAt(i列);
                }
                if (i列 < 表.l列宽mm.Count) 表.l列宽mm.RemoveAt(i列);
                if (i列 < 表.l锁定列宽.Count) 表.l锁定列宽.RemoveAt(i列);
                DpTableCore.删除列后调整合并(表.l合并, i列, 1);
                r.b成功 = true; r.i修改数 = 1; r.s摘要 = "已删除 1 列（模拟）；不自动保存。";
                return r;
            }
            public Dp表格写回结果 合并单元格(int i索引, int i起始行, int i结束行, int i起始列, int i结束列)
            {
                i合并次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                string s错;
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                if (!DpTableCore.本地合并区域(l表[i索引], i起始行, i结束行, i起始列, i结束列, out s错)) { r.s错误 = s错; return r; }
                r.b成功 = true; r.i修改数 = 1; r.s摘要 = "已合并单元格（模拟）；不自动保存。";
                return r;
            }

            public Dp表格写回结果 拆分单元格(int i索引, int i行, int i列)
            {
                i拆分次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                if (!DpTableCore.本地取消合并(l表[i索引], i行, i列)) { r.s错误 = "当前单元格未合并"; return r; }
                r.b成功 = true; r.i修改数 = 1; r.s摘要 = "已取消合并（模拟）；不自动保存。";
                return r;
            }

            public Dp表格写回结果 写回整表文本(int i索引, Dp表格数据 目标)
            {
                i写回次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                if (目标 == null) { r.s错误 = "没有目标数据"; return r; }
                Dp表格数据 表 = l表[i索引];
                int n = 0;
                for (int rr = 0; rr < 表.行数 && rr < 目标.行数; rr++)
                {
                    for (int c = 0; c < 表.列数 && c < 目标.列数; c++)
                    {
                        if (!表.可编辑(rr, c) || !目标.可编辑(rr, c)) continue;
                        if (表.文本(rr, c) != 目标.文本(rr, c)) { 表.设文本(rr, c, 目标.文本(rr, c)); n++; }
                        表.确保对齐数组();
                        表.l水平对齐[rr][c] = 目标.取水平对齐(rr, c);
                        表.l垂直对齐[rr][c] = 目标.取垂直对齐(rr, c);
                    }
                }
                r.b成功 = true; r.i修改数 = n;
                r.s摘要 = "写回文本 " + n + " 格";
                return r;
            }

            public Dp表格写回结果 写回字体格式(int i索引, Dp表格数据 目标)
            {
                i字体写回次数++;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                if (目标 == null) { r.s错误 = "没有目标数据"; return r; }
                Dp表格数据 表 = l表[i索引];
                if (!表.信息.b可批量编辑) { r.s错误 = "只读表格不能修改字体"; return r; }
                if (表.行数 != 目标.行数 || 表.列数 != 目标.列数) { r.s错误 = "行列数不一致"; return r; }
                表.确保对齐数组();
                int n = 0;
                for (int rr = 0; rr < 表.行数; rr++)
                {
                    for (int c = 0; c < 表.列数; c++)
                    {
                        Dp表格合并区域 区 = DpTableCore.取合并区域(目标, rr, c);
                        if (区 != null && (rr != 区.i起始行 || c != 区.i起始列)) continue;
                        Dp表格字体 新字 = Dp表格字体.规范化(目标.取字体(rr, c));
                        if (!Dp表格字体.相同(表.取字体(rr, c), 新字))
                        {
                            表.l字体[rr][c] = 新字.克隆();
                            n++;
                        }
                    }
                }
                i最后字体修改数 = n;
                r.b成功 = true; r.i修改数 = n;
                r.s摘要 = "写回字体 " + n + " 格";
                return r;
            }
            public Dp表格写回结果 整理格式(int i索引, Dp表格格式选项 选项)
            {
                i整理次数++;
                i最后格式索引 = i索引;
                Dp表格格式选项 拷 = new Dp表格格式选项();
                if (选项 != null)
                {
                    拷.b设置行高 = 选项.b设置行高; 拷.n行高mm = 选项.n行高mm;
                    拷.b设置列宽 = 选项.b设置列宽; 拷.n列宽mm = 选项.n列宽mm;
                    拷.b设置末列宽 = 选项.b设置末列宽; 拷.n末列宽mm = 选项.n末列宽mm;
                    拷.b锁定行高 = 选项.b锁定行高; 拷.b锁定列宽 = 选项.b锁定列宽;
                    拷.b水平居中 = 选项.b水平居中; 拷.b垂直居中 = 选项.b垂直居中;
                }
                o最后格式 = 拷;
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                if (拷.b设置列宽 || 拷.b设置末列宽)
                {
                    for (int c = 0; c < 表.列数; c++)
                    {
                        double 宽 = 表.l列宽mm[c];
                        if (拷.b设置列宽) 宽 = 拷.n列宽mm;
                        if (c == 表.列数 - 1 && 拷.b设置末列宽) 宽 = 拷.n末列宽mm;
                        表.l列宽mm[c] = 宽;
                    }
                }
                if (拷.b锁定列宽) for (int c = 0; c < 表.列数; c++) 表.l锁定列宽[c] = true;
                if (拷.b设置行高) for (int rr = 0; rr < 表.行数; rr++) 表.l行高mm[rr] = 拷.n行高mm;
                if (拷.b锁定行高) for (int rr = 0; rr < 表.行数; rr++) 表.l锁定行高[rr] = true;
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已整理格式：" + DpTableCore.格式摘要(拷);
                return r;
            }

            public Dp表格写回结果 设置行列尺寸(int i索引, Dp表格尺寸调整 调整)
            {
                i行列尺寸次数++;
                o最后行列尺寸 = 调整 == null ? null : 调整.克隆();
                Dp表格写回结果 r = new Dp表格写回结果();
                if (i索引 < 0 || i索引 >= l表.Count) { r.s错误 = "找不到表格"; return r; }
                Dp表格数据 表 = l表[i索引];
                表.确保对齐数组();
                int n = 0;
                if (调整 != null)
                {
                    if (调整.l改行高 != null)
                        for (int rr = 0; rr < 表.行数 && rr < 调整.l改行高.Count; rr++)
                        {
                            if (!调整.l改行高[rr] || 调整.l行高mm == null || rr >= 调整.l行高mm.Count) continue;
                            if (rr < 表.l行高mm.Count) 表.l行高mm[rr] = 调整.l行高mm[rr];
                            n++;
                        }
                    if (调整.l改列宽 != null)
                        for (int c = 0; c < 表.列数 && c < 调整.l改列宽.Count; c++)
                        {
                            if (!调整.l改列宽[c] || 调整.l列宽mm == null || c >= 调整.l列宽mm.Count) continue;
                            if (c < 表.l列宽mm.Count) 表.l列宽mm[c] = 调整.l列宽mm[c];
                            n++;
                        }
                }
                r.b成功 = true;
                r.i修改数 = n;
                r.s摘要 = "已调整行列尺寸：" + (调整 == null ? "" : 调整.摘要());
                if (b模拟应用后行高被撑高 && 调整 != null && 调整.l改行高 != null)
                {
                    for (int rr = 0; rr < 表.行数 && rr < 调整.l改行高.Count; rr++)
                    {
                        if (!调整.l改行高[rr]) continue;
                        if (rr < 表.l行高mm.Count) 表.l行高mm[rr] += 1.5;
                    }
                }
                return r;
            }
        }

        sealed class 模拟配置改名宿主 : Dp配置改名宿主
        {
            public string s文档名 = "PDS120-JW针基座 - 零件1";
            public List<string> l配置名 = new List<string>();
            public string s活动 = "";
            public bool b读取失败 = false;
            public string s读取错误 = "当前文档没有读到配置。";
            public bool b执行失败 = false;
            public int i读取次数 = 0, i执行次数 = 0;

            public 模拟配置改名宿主(params string[] a配置名)
            {
                if (a配置名 != null)
                {
                    for (int i = 0; i < a配置名.Length; i++) l配置名.Add(a配置名[i]);
                    if (l配置名.Count > 0) s活动 = l配置名[0];
                }
            }

            public Dp配置快照 读取配置()
            {
                i读取次数++;
                Dp配置快照 快 = new Dp配置快照();
                if (b读取失败)
                {
                    快.b成功 = false;
                    快.s错误 = s读取错误;
                    return 快;
                }
                快.b成功 = true;
                快.s文档名 = s文档名;
                快.s活动配置 = s活动;
                for (int i = 0; i < l配置名.Count; i++) 快.l配置名.Add(l配置名[i]);
                return 快;
            }

            public Dp配置改名结果 执行改名(Dp配置快照 快照, IList<Dp配置改名项> l项)
            {
                i执行次数++;
                Dp配置改名结果 r = new Dp配置改名结果();
                Dp配置校验结果 校 = DpConfigRenameCore.校验(l项);
                if (!校.b可执行)
                {
                    r.s错误 = 校.l错误.Count > 0 ? 校.l错误[0] : "没有需要改名的配置。";
                    r.l最终配置名 = new List<string>(l配置名);
                    r.s活动配置 = s活动;
                    return r;
                }
                if (b执行失败)
                {
                    r.s错误 = "模拟改名失败";
                    r.l最终配置名 = new List<string>(l配置名);
                    r.s活动配置 = s活动;
                    return r;
                }
                int i活动 = l配置名.IndexOf(s活动);
                List<string> 当前 = new List<string>(l配置名);
                List<Dp配置改名步骤> l步 = DpConfigRenameCore.规划改名步骤(l项,
                    delegate { return "__SMOKE_TMP_" + Guid.NewGuid().ToString("N").Substring(0, 6); });
                int i已 = 0;
                for (int i = 0; i < l步.Count; i++)
                {
                    Dp配置改名步骤 步 = l步[i];
                    if (步.i配置序号 < 0 || 步.i配置序号 >= 当前.Count || 当前[步.i配置序号] != 步.s从)
                    {
                        r.s错误 = "模拟步骤起点不匹配";
                        r.l最终配置名 = new List<string>(l配置名);
                        r.s活动配置 = s活动;
                        return r;
                    }
                    当前[步.i配置序号] = 步.s到;
                    if (!步.b临时) i已++;
                }
                for (int i = 0; i < l项.Count; i++)
                {
                    bool b找到 = false;
                    for (int j = 0; j < 当前.Count; j++)
                        if (当前[j] == (l项[i].s新名称 ?? "")) { b找到 = true; break; }
                    if (!b找到)
                    {
                        r.s错误 = "模拟执行后缺少目标名：" + l项[i].s新名称;
                        r.l最终配置名 = new List<string>(l配置名);
                        r.s活动配置 = s活动;
                        return r;
                    }
                }
                l配置名 = 当前;
                if (i活动 >= 0 && i活动 < l配置名.Count) s活动 = l配置名[i活动];
                r.b成功 = true;
                r.i已改数 = i已;
                r.l最终配置名 = new List<string>(l配置名);
                r.s活动配置 = s活动;
                return r;
            }
        }

        sealed class 模拟宿主 : Dp成本宿主
        {
            public bool b失败;
            public bool b非回转体阻断;
            public double n外径 = 2.0;
            public double n表面积 = 0.01;
            public double n体积cm3指定 = -1;
            public double n模型质量指定 = -1;
            public double n注塑X = -1, n注塑Y = -1, n注塑Z = -1, n注塑体积 = -1, n注塑表面积 = -1;
            public string n注塑材质 = "PP";
            public string s诊断文本 = "";
            public Dp成本取数 取成本取数()
            {
                Dp成本取数 s = new Dp成本取数();
                if (b失败)
                {
                    s.b成功 = false;
                    s.s错误 = "当前没有打开的图纸或零件，请先打开零件/工程图。";
                    return s;
                }
                s.b成功 = true;
                s.s来源 = "当前零件";
                s.s当前文档标题 = "DP7.740.1025 JL9A-ZJB直针.SLDPRT";
                s.s当前文档路径 = @"C:\TuZhiTest\产品图纸库\3D\DP7.740.1025 JL9A-ZJB直针.SLDPRT";
                s.s零件标题 = "DP7.740.1025 JL9A-ZJB直针.SLDPRT";
                s.s零件路径 = s.s当前文档路径;
                s.s图号 = "DP7.740.1025";
                s.s材质名 = "紫铜";
                s.s材质来源 = "模型材质";
                s.n包围盒Xmm = n外径;
                s.n包围盒Ymm = n外径;
                s.n包围盒Zmm = 9.2;
                s.n外径mm = n外径;
                s.n零件长度mm = 9.2;
                s.b非回转体提示 = false;
                s.n模型质量g = n模型质量指定 > 0 ? n模型质量指定 : 0.048;
                s.n体积cm3 = n体积cm3指定 > 0 ? n体积cm3指定 : (0.048 / 8.9);
                s.n表面积dm2 = n表面积;
                if (n注塑X > 0)
                {
                    s.s材质名 = n注塑材质;
                    s.n包围盒Xmm = n注塑X;
                    s.n包围盒Ymm = n注塑Y;
                    s.n包围盒Zmm = n注塑Z;
                    s.n体积cm3 = n注塑体积;
                    s.n表面积dm2 = n注塑表面积;
                    s.n模型质量g = 0;
                }
                if (!string.IsNullOrEmpty(s诊断文本)) s.s诊断 = s诊断文本;
                if (b非回转体阻断)
                {
                    s.n外径mm = 0;
                    s.n零件长度mm = 0;
                    s.b已做回转校验 = true;
                    s.b是纯回转体 = false;
                    s.b非回转体提示 = true;
                    s.s回转结论 = "外圆柱面轴线方向不一致（与主轴夹角约 90°），疑似折弯/多向结构";
                    s.s回转提示 = "检测到非纯回转体：" + s.s回转结论
                        + "。未自动填入外径与零件长度；如确认可按车制毛坯估算，请手动填写料棒外径/零件长度（折弯/多向加工未计入）。";
                    s.s回转备注 = "";
                }
                else
                {
                    s.b已做回转校验 = true;
                    s.b是纯回转体 = true;
                    s.s回转结论 = "纯同轴回转体";
                }
                return s;
            }
        }
    }
}