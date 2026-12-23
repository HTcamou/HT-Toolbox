using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml;

namespace DpCostSw
{
    // 大盘价格走势独立窗口：公开期货连续合约日线，仅作趋势参考。
    public sealed class DpWpfCostTrendWindow : IDisposable
    {
        sealed class 合约项
        {
            public string s代码 = "";
            public string s品种键 = "";
            public string s名称 = "";
            public string s单位 = "";
            public string s显示 = "";
            public override string ToString() { return s显示; }
        }

        static readonly 合约项[] 可选合约 = new 合约项[]
        {
            new 合约项 { s代码 = "CU0", s品种键 = "铜", s名称 = "沪铜连续", s单位 = "元/吨", s显示 = "沪铜连续（CU0 · 元/吨）" },
            new 合约项 { s代码 = "AU0", s品种键 = "黄金", s名称 = "沪金连续", s单位 = "元/克", s显示 = "沪金连续（AU0 · 元/克）" },
            new 合约项 { s代码 = "AG0", s品种键 = "白银", s名称 = "沪银连续", s单位 = "元/千克", s显示 = "沪银连续（AG0 · 元/千克）" },
            new 合约项 { s代码 = "NI0", s品种键 = "镍", s名称 = "沪镍连续", s单位 = "元/吨", s显示 = "沪镍连续（NI0 · 元/吨）" },
            new 合约项 { s代码 = "SN0", s品种键 = "锡", s名称 = "沪锡连续", s单位 = "元/吨", s显示 = "沪锡连续（SN0 · 元/吨）" },
            new 合约项 { s代码 = "ZN0", s品种键 = "锌", s名称 = "沪锌连续", s单位 = "元/吨", s显示 = "沪锌连续（ZN0 · 元/吨）" }
        };

        readonly Window 窗;
        readonly Grid 根;
        readonly ComboBox SeriesBox;
        readonly Button RefreshTrendButton;
        readonly Button CloseButton;
        readonly TextBlock MaterialHintText;
        readonly TextBlock TrendTitle;
        readonly TextBlock TrendMeta;
        readonly TextBlock TrendEmpty;
        readonly TextBlock TrendStatusText;
        readonly Canvas TrendCanvas;

        bool b已关窗 = false;
        bool b初始化中 = false;
        bool b加载中 = false;
        int i请求序号 = 0;
        DpCostTrendSeries o当前;
        readonly string s对象类别;
        readonly DpCostStoreData o数据;

        public DpWpfCostTrendWindow(string s材料名, string s行情品种, Window o主窗 = null,
            string s对象类别 = "材料", DpCostStoreData o共享数据 = null)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 走势窗必须在 STA 线程打开。");

            this.s对象类别 = string.IsNullOrWhiteSpace(s对象类别) ? "材料" : s对象类别.Trim();
            o数据 = o共享数据 ?? DpCostStore.加载();
            根 = 加载界面();
            SeriesBox = 查找<ComboBox>("SeriesBox");
            RefreshTrendButton = 查找<Button>("RefreshTrendButton");
            CloseButton = 查找<Button>("CloseButton");
            MaterialHintText = 查找<TextBlock>("MaterialHintText");
            TrendTitle = 查找<TextBlock>("TrendTitle");
            TrendMeta = 查找<TextBlock>("TrendMeta");
            TrendEmpty = 查找<TextBlock>("TrendEmpty");
            TrendStatusText = 查找<TextBlock>("TrendStatusText");
            TrendCanvas = 查找<Canvas>("TrendCanvas");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("大盘价格走势");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            窗.Width = Math.Min(860, Math.Max(480, n工作宽 - 24));
            窗.Height = Math.Min(620, Math.Max(360, n工作高 - 24));
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.NoResize;
            // 不再使用 AllowsTransparency=true：透明分层窗口会强制软件渲染并关闭 ClearType，导致文字发虚。
            窗.AllowsTransparency = false;
            窗.Background = Brushes.White;
            窗.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            窗.ShowInTaskbar = false;
            窗.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { 关闭(); e.Handled = true; }
            };

            Grid 画布 = new Grid();
            画布.Background = Brushes.White;
            画布.Children.Add(根);
            窗.Content = 画布;
            DpWpfWindowChrome.启用圆角(窗);
            DpCostWindowIcon.应用(窗, 根, "trend");

            if (o主窗 != null && o主窗.IsLoaded)
            {
                窗.Owner = o主窗;
                窗.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                IntPtr h宿主 = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if (h宿主 != IntPtr.Zero)
                {
                    new WindowInteropHelper(窗).Owner = h宿主;
                    窗.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }
            }

            绑定标题栏();
            初始化品种(s材料名 ?? "", s行情品种 ?? "");
            绑定事件();
            TrendCanvas.SizeChanged += delegate { 绘制趋势图(); };
            窗.Loaded += delegate { 异步刷新(true); };
            窗.Closing += delegate { b已关窗 = true; };
        }

        public bool ShowDialog()
        {
            if (窗 == null) return false;
            try { return 窗.ShowDialog() == true; }
            finally { if (窗 != null && 窗.IsVisible) 窗.Close(); }
        }

        public void Dispose()
        {
            try { if (窗 != null && 窗.IsVisible) 窗.Close(); }
            catch { }
        }

        Grid 加载界面()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfCostTrendWindow.xaml"))
            {
                if (s == null)
                    throw new InvalidOperationException("缺少嵌入资源 WpfCostTrendWindow.xaml。");
                using (XmlReader r = XmlReader.Create(s))
                    return (Grid)XamlReader.Load(r);
            }
        }

        T 查找<T>(string s名) where T : class
        {
            object o = 根.FindName(s名);
            T t = o as T;
            if (t == null) throw new InvalidOperationException("WPF 缺少控件：" + s名);
            return t;
        }

        void 绑定标题栏()
        {
            FrameworkElement o标题栏 = 根.FindName("TitleBar") as FrameworkElement;
            if (o标题栏 != null)
            {
                o标题栏.MouseLeftButtonDown += delegate(object o发送者, MouseButtonEventArgs e)
                {
                    if (e.ButtonState != MouseButtonState.Pressed) return;
                    if (查找祖先<Button>(e.OriginalSource as DependencyObject) != null) return;
                    窗.DragMove();
                };
            }
            Button o最小化 = 根.FindName("MinButton") as Button;
            if (o最小化 != null)
                o最小化.Click += delegate { 窗.WindowState = WindowState.Minimized; };
            Button o关闭 = 根.FindName("WinCloseButton") as Button;
            if (o关闭 != null)
                o关闭.Click += delegate { 关闭(); };
        }

        static T 查找祖先<T>(DependencyObject o) where T : DependencyObject
        {
            while (o != null)
            {
                T t = o as T;
                if (t != null) return t;
                o = VisualTreeHelper.GetParent(o);
            }
            return null;
        }

        void 初始化品种(string s材料名, string s行情品种)
        {
            b初始化中 = true;
            SeriesBox.Items.Clear();
            foreach (合约项 x in 可选合约) SeriesBox.Items.Add(x);
            string s代码 = DpCostMarket.查走势代码(s行情品种);
            int i选 = 0;
            bool b匹配 = false;
            for (int i = 0; i < 可选合约.Length; i++)
            {
                if (!string.IsNullOrEmpty(s代码) && 可选合约[i].s代码 == s代码)
                {
                    i选 = i;
                    b匹配 = true;
                    break;
                }
            }
            if (s代码 == "CU0")
            {
                // 铜族品种都映射 CU0，保持选中沪铜连续即可。
                b匹配 = true;
            }
            SeriesBox.SelectedIndex = i选;
            b初始化中 = false;

            string s材料显示 = string.IsNullOrWhiteSpace(s材料名) ? "—" : s材料名.Trim();
            bool b镀种 = s对象类别 == "镀种";
            string s对象称 = b镀种 ? "镀种" : "图纸材料";
            if (string.IsNullOrWhiteSpace(s行情品种))
            {
                MaterialHintText.Text = "当前未选择" + s对象称 + "或未配置行情品种，可在上方下拉选择品种查看走势；"
                    + (b镀种 ? "镀种金属价也可直接手填。" : "实际材料成本仍按长江有色现货行情计算。");
            }
            else if (b匹配)
            {
                MaterialHintText.Text = "当前" + s对象称 + "：" + s材料显示 + "（行情品种：" + s行情品种.Trim() + "）→ 对应 "
                    + 可选合约[i选].s名称 + "（" + 可选合约[i选].s代码 + " · " + 可选合约[i选].s单位 + "）。"
                    + (b镀种 ? "镀种金属价按该合约最新收盘价计算并本地缓存，断网也可查看曲线。"
                        : "实际材料采购价仍按长江有色现货行情，曲线仅作趋势参考。");
            }
            else
            {
                MaterialHintText.Text = "当前" + s对象称 + "「" + s材料显示 + "」的行情品种「" + s行情品种.Trim()
                    + "」暂无公开参考走势" + (b镀种 ? "（无对应期货连续合约，金属价请手填）" : "")
                    + "，已显示 " + 可选合约[i选].s显示 + "；可下拉切换其他品种查看。";
            }
        }

        void 绑定事件()
        {
            SeriesBox.SelectionChanged += delegate
            {
                if (b初始化中) return;
                合约项 项 = SeriesBox.SelectedItem as 合约项;
                if (项 == null) return;
                MaterialHintText.Text = "正在查看：" + 项.s显示 + "；仅作趋势参考，断网时显示本地缓存；材料现货价按长江有色，镀种金属价按对应连续合约最新收盘价。";
                异步刷新(true);
            };
            RefreshTrendButton.Click += delegate { 异步刷新(true); };
            CloseButton.Click += delegate { 关闭(); };
        }

        void 异步刷新(bool b强制)
        {
            if (b已关窗) return;
            int i选 = Math.Max(0, Math.Min(可选合约.Length - 1, SeriesBox.SelectedIndex));
            合约项 项 = 可选合约[i选];
            if (b加载中 && !b强制) return;
            if (!b强制 && o当前 != null && o当前.b成功 && o当前.s代码 == 项.s代码)
            {
                更新显示();
                return;
            }
            int i序 = ++i请求序号;
            b加载中 = true;
            RefreshTrendButton.IsEnabled = false;
            o当前 = null;
            TrendTitle.Text = 项.s名称 + " · 近30日";
            TrendTitle.ToolTip = null;
            TrendMeta.Text = "";
            TrendMeta.ToolTip = null;
            TrendEmpty.Text = "正在加载大盘参考走势…";
            TrendEmpty.Visibility = Visibility.Visible;
            TrendCanvas.Visibility = Visibility.Collapsed;
            TrendCanvas.Children.Clear();
            TrendStatusText.Text = "正在加载 " + 项.s名称 + " 走势…";

            try
            {
                Dictionary<string, DpCostTrendSeries> d缓存 = o数据 != null ? o数据.d走势缓存 : null;
                Task.Factory.StartNew(delegate
                {
                    DpCostTrendSeries o系列;
                    try { o系列 = DpCostMarket.抓走势或缓存(项.s品种键, 30, 8000, d缓存); }
                    catch (Exception ex)
                    {
                        o系列 = new DpCostTrendSeries();
                        o系列.b成功 = false;
                        o系列.s品种 = 项.s品种键;
                        o系列.s代码 = 项.s代码;
                        o系列.s名称 = 项.s名称;
                        o系列.s单位 = 项.s单位;
                        o系列.s错误 = "走势获取失败：" + ex.Message;
                    }
                    try
                    {
                        Window o窗 = 窗;
                        if (o窗 != null) o窗.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!b已关窗 && i序 == i请求序号) 走势已返回(o系列);
                        }));
                    }
                    catch { }
                });
            }
            catch (Exception ex)
            {
                b加载中 = false;
                RefreshTrendButton.IsEnabled = true;
                TrendEmpty.Text = "走势获取失败：" + ex.Message;
                TrendStatusText.Text = "走势获取失败：" + ex.Message;
            }
        }

        void 走势已返回(DpCostTrendSeries o系列)
        {
            b加载中 = false;
            if (b已关窗) return;
            RefreshTrendButton.IsEnabled = true;
            if (o系列 == null)
            {
                o系列 = new DpCostTrendSeries();
                o系列.b成功 = false;
                o系列.s错误 = "走势接口无返回";
            }
            // 网络抓取成功就写入共享缓存并落盘；断网时下回直接读缓存，曲线与镀种价不空白。
            if (o系列.b成功 && !o系列.b来自缓存 && o数据 != null && !string.IsNullOrWhiteSpace(o系列.s代码))
            {
                try
                {
                    if (o数据.d走势缓存 == null)
                        o数据.d走势缓存 = new Dictionary<string, DpCostTrendSeries>(StringComparer.OrdinalIgnoreCase);
                    DpCostTrendSeries c = DpCostMarket.克隆走势(o系列, 30);
                    c.b来自缓存 = false;
                    o数据.d走势缓存[o系列.s代码] = c;
                    DpCostStore.保存(o数据);
                }
                catch { }
            }
            o当前 = o系列;
            更新显示();
        }

        void 更新显示()
        {
            DpCostTrendSeries o = o当前;
            if (o == null) return;
            if (!o.b成功 || o.a点 == null || o.a点.Count == 0)
            {
                TrendTitle.Text = (string.IsNullOrEmpty(o.s名称) ? "走势" : o.s名称) + " · 近30日";
                TrendTitle.ToolTip = null;
                TrendMeta.Text = "";
                TrendMeta.ToolTip = null;
                string s错 = string.IsNullOrEmpty(o.s错误) ? "暂无走势数据" : o.s错误;
                TrendEmpty.Text = s错;
                TrendEmpty.Visibility = Visibility.Visible;
                TrendCanvas.Visibility = Visibility.Collapsed;
                TrendCanvas.Children.Clear();
                TrendStatusText.Foreground = 刷("#8B99AA");
                TrendStatusText.Text = s错;
                return;
            }
            int n点 = o.a点.Count;
            TrendTitle.Text = o.s名称 + " · 近" + n点 + "日" + (o.b来自缓存 ? "（缓存）" : "");
            string s提示 = "参考：" + o.s名称 + "（" + o.s代码 + "）日线；区间 " + o.a点[0].s日期 + " ~ " + o.a点[n点 - 1].s日期
                + "；仅作趋势参考：材料现货价按长江有色，镀种金属价按对应连续合约最新收盘价";
            if (o.b来自缓存)
                s提示 += "；当前为本地缓存（" + (string.IsNullOrEmpty(o.s抓取时间) ? "抓取时间未知" : o.s抓取时间 + " 抓取") + "）";
            TrendTitle.ToolTip = s提示;
            StringBuilder sb = new StringBuilder();
            sb.Append("最新 ").Append(走势价文本(o.n最新, o.s单位)).Append(" ").Append(o.s单位);
            sb.Append(" · 高 ").Append(走势价文本(o.n最高, o.s单位)).Append(" / 低 ").Append(走势价文本(o.n最低, o.s单位));
            if (n点 >= 2)
            {
                double n涨 = o.n涨跌;
                double n幅 = o.n涨跌幅;
                sb.Append(" · ").Append(n涨 >= 0 ? "+" : "").Append(走势价文本(n涨, o.s单位))
                    .Append(" (").Append(n幅 >= 0 ? "+" : "").Append(DpCostCalc.数(n幅, 2)).Append("%)");
            }
            TrendMeta.Text = sb.ToString();
            TrendMeta.ToolTip = s提示;
            TrendEmpty.Visibility = Visibility.Collapsed;
            TrendCanvas.Visibility = Visibility.Visible;
            if (o.b来自缓存)
            {
                string s错 = string.IsNullOrEmpty(o.s错误) ? "网络不可用" : o.s错误;
                if (s错.Length > 60) s错 = s错.Substring(0, 60) + "…";
                TrendStatusText.Foreground = 刷("#B36B00");
                TrendStatusText.Text = "显示上次缓存（" + (string.IsNullOrEmpty(o.s抓取时间) ? "抓取时间未知" : o.s抓取时间 + " 抓取")
                    + "） · " + o.s代码 + " 日线 · " + n点 + " 个交易日 · 网络失败：" + s错;
            }
            else
            {
                TrendStatusText.Foreground = 刷("#8B99AA");
                TrendStatusText.Text = "已更新 " + DateTime.Now.ToString("HH:mm:ss") + " · " + o.s代码 + " 日线 · " + n点 + " 个交易日";
            }
            绘制趋势图();
        }

        static string 走势价文本(double n值, string s单位)
        {
            if (s单位 == "元/克") return DpCostCalc.数(n值, 2);
            double n绝 = Math.Abs(n值);
            if (n绝 >= 1000) return DpCostCalc.数(n值, 0);
            if (n绝 >= 100) return DpCostCalc.数(n值, 2);
            return DpCostCalc.数(n值, 3);
        }

        static string 走势日期短(string s日期)
        {
            if (string.IsNullOrEmpty(s日期)) return "";
            string s = s日期.Trim();
            if (s.Length >= 10) return s.Substring(5, 5);
            return s;
        }

        void 绘制趋势图()
        {
            if (TrendCanvas == null) return;
            TrendCanvas.Children.Clear();
            DpCostTrendSeries o = o当前;
            if (o == null || !o.b成功 || o.a点 == null || o.a点.Count == 0) return;
            double n宽总 = TrendCanvas.ActualWidth;
            double n高总 = TrendCanvas.ActualHeight;
            if (n宽总 < 120 || n高总 < 70) return;

            double n左 = 66;
            double n右 = 18;
            double n上 = 12;
            double n下 = 26;
            double n宽 = Math.Max(10, n宽总 - n左 - n右);
            double n高 = Math.Max(10, n高总 - n上 - n下);
            int n点 = o.a点.Count;
            double n最低 = o.n最低;
            double n最高 = o.n最高;
            double n跨度 = n最高 - n最低;
            if (n跨度 < 1e-9)
            {
                double n补 = Math.Max(Math.Abs(n最高) * 0.002, 0.0001);
                n最低 -= n补;
                n最高 += n补;
            }
            else
            {
                double n补 = n跨度 * 0.08;
                n最低 -= n补;
                n最高 += n补;
            }
            double n幅 = Math.Max(1e-9, n最高 - n最低);

            Brush o网格刷 = 刷("#E7EEF7");
            Brush o轴字刷 = 刷("#8B99AA");
            Brush o线刷 = 刷("#266FD3");
            for (int i = 0; i < 5; i++)
            {
                double nY = n上 + n高 * i / 4.0;
                Line 线 = new Line();
                线.X1 = n左;
                线.X2 = n左 + n宽;
                线.Y1 = nY;
                线.Y2 = nY;
                线.Stroke = o网格刷;
                线.StrokeThickness = 1;
                线.SnapsToDevicePixels = true;
                TrendCanvas.Children.Add(线);

                double n值 = n最高 - (n最高 - n最低) * i / 4.0;
                TextBlock 标 = new TextBlock();
                标.Text = 走势价文本(n值, o.s单位);
                标.FontSize = 10.5;
                标.Foreground = o轴字刷;
                标.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(标, Math.Max(2, n左 - 8 - 标.DesiredSize.Width));
                Canvas.SetTop(标, nY - 标.DesiredSize.Height / 2.0);
                TrendCanvas.Children.Add(标);
            }

            PointCollection 点集 = new PointCollection();
            for (int i = 0; i < n点; i++)
            {
                double nX = n点 == 1 ? n左 + n宽 / 2.0 : n左 + n宽 * i / (n点 - 1.0);
                double nY = n上 + (n最高 - o.a点[i].n收盘) / n幅 * n高;
                点集.Add(new Point(nX, nY));
            }
            if (n点 >= 2)
            {
                Polygon 面 = new Polygon();
                PointCollection 面点 = new PointCollection();
                面点.Add(new Point(点集[0].X, n上 + n高));
                for (int i = 0; i < 点集.Count; i++) 面点.Add(点集[i]);
                面点.Add(new Point(点集[点集.Count - 1].X, n上 + n高));
                面.Points = 面点;
                面.Fill = new LinearGradientBrush(Color.FromArgb(54, 38, 111, 211), Color.FromArgb(2, 38, 111, 211), 90.0);
                TrendCanvas.Children.Add(面);

                Polyline 折线 = new Polyline();
                折线.Points = 点集;
                折线.Stroke = o线刷;
                折线.StrokeThickness = 2.1;
                折线.StrokeLineJoin = PenLineJoin.Round;
                折线.StrokeStartLineCap = PenLineCap.Round;
                折线.StrokeEndLineCap = PenLineCap.Round;
                TrendCanvas.Children.Add(折线);
            }
            Point p末 = 点集[点集.Count - 1];
            Ellipse 点 = new Ellipse();
            点.Width = 8;
            点.Height = 8;
            点.Fill = o线刷;
            点.Stroke = Brushes.White;
            点.StrokeThickness = 1.5;
            Canvas.SetLeft(点, p末.X - 4);
            Canvas.SetTop(点, p末.Y - 4);
            TrendCanvas.Children.Add(点);

            // 最新价标注（避免超出右边界）
            TextBlock 最新 = new TextBlock();
            最新.Text = 走势价文本(o.n最新, o.s单位);
            最新.FontSize = 10.5;
            最新.FontWeight = FontWeights.SemiBold;
            最新.Foreground = o线刷;
            最新.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double n最左 = Math.Max(n左, Math.Min(n左 + n宽 - 最新.DesiredSize.Width, p末.X - 最新.DesiredSize.Width / 2.0));
            double n最上 = p末.Y - 最新.DesiredSize.Height - 9;
            if (n最上 < 2) n最上 = Math.Min(n上 + n高 - 最新.DesiredSize.Height, p末.Y + 9);
            Canvas.SetLeft(最新, n最左);
            Canvas.SetTop(最新, n最上);
            TrendCanvas.Children.Add(最新);

            // 横轴日期：首日 / 中间 / 末日
            if (n点 >= 2)
            {
                TextBlock 首 = 建横轴字(走势日期短(o.a点[0].s日期), o轴字刷);
                Canvas.SetLeft(首, n左);
                Canvas.SetTop(首, n上 + n高 + 6);
                TrendCanvas.Children.Add(首);

                TextBlock 末 = 建横轴字(走势日期短(o.a点[n点 - 1].s日期), o轴字刷);
                Canvas.SetLeft(末, n左 + n宽 - 末.DesiredSize.Width);
                Canvas.SetTop(末, n上 + n高 + 6);
                TrendCanvas.Children.Add(末);
                if (n点 >= 8)
                {
                    TextBlock 中 = 建横轴字(走势日期短(o.a点[n点 / 2].s日期), o轴字刷);
                    Canvas.SetLeft(中, n左 + n宽 / 2.0 - 中.DesiredSize.Width / 2.0);
                    Canvas.SetTop(中, n上 + n高 + 6);
                    TrendCanvas.Children.Add(中);
                }
            }
            else
            {
                TextBlock 单 = 建横轴字(走势日期短(o.a点[0].s日期), o轴字刷);
                Canvas.SetLeft(单, n左 + n宽 / 2.0 - 单.DesiredSize.Width / 2.0);
                Canvas.SetTop(单, n上 + n高 + 6);
                TrendCanvas.Children.Add(单);
            }
        }

        static TextBlock 建横轴字(string s文本, Brush o刷)
        {
            TextBlock t = new TextBlock();
            t.Text = s文本;
            t.FontSize = 10.5;
            t.Foreground = o刷;
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return t;
        }

        void 关闭()
        {
            if (b已关窗) return;
            b已关窗 = true;
            try { if (窗 != null && 窗.IsVisible) 窗.Close(); }
            catch { }
        }

        static SolidColorBrush 刷(string s十六进制)
        {
            Color c = (Color)ColorConverter.ConvertFromString(s十六进制);
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}