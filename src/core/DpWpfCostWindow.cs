using System;
using System.Collections.Generic;
using System.Diagnostics;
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
using IoPath = System.IO.Path;

namespace DpCostSw
{
    // 车制件成本计算主窗：读当前图纸（或手工录入）→ 实时计算单只净成本与总价。
    // 复制/导出等输出逻辑拆分在同目录 DpWpfCostWindow.Output.cs（partial）。
    public sealed partial class DpWpfCostWindow : IDisposable
    {
        readonly Dp成本宿主 宿主;
        readonly string s插件版本;
        readonly Window 窗;
        readonly Grid 根;
        readonly ScrollViewer MainScroll;
        readonly Brush o正常边框 = new SolidColorBrush(Color.FromRgb(0xCB, 0xD9, 0xE8));
        readonly Brush o错误边框 = new SolidColorBrush(Color.FromRgb(0xD9, 0x53, 0x4F));

        // 控件
        readonly TextBlock SourceBadgeText;
        readonly Border SourceBadge;
        readonly TextBlock DocTitleText;
        readonly TextBlock DocSourceText;
        readonly Button RereadButton;
        readonly TextBlock ReadStateText;
        readonly ComboBox MaterialBox;
        readonly TextBox PriceBox;
        readonly TextBlock PriceTag;
        readonly Button ApplyMarketButton;
        readonly TextBlock MarketText;
        readonly Button RefreshMarketButton;
        readonly TextBox DiaBox;
        readonly ComboBox DiaModeBox;
        readonly TextBlock DiaTag;
        readonly TextBox LenBox;
        readonly TextBlock LenTag;
        readonly TextBox KerfBox;
        readonly TextBlock KerfHint;
        readonly TextBlock DiaStockHint;
        readonly TextBox WeightBox;
        readonly TextBlock WeightTag;
        readonly TextBlock ModelHintText;
        readonly TextBlock ReadNotice;
        readonly Button TrendButton;
        readonly TextBox TotalBox;
        readonly TextBox BarLenBox;
        readonly TextBox TailBox;
        readonly TextBox LossBox;
        readonly TextBox ScrapFactorBox;
        readonly TextBlock ScrapPriceText;
        readonly TextBox SpeedBox;
        readonly TextBox RateBox;
        readonly TextBox HoursBox;
        readonly TextBlock ProcessSumText;
        readonly StackPanel ProcessPanel;
        readonly Button AddProcessButton;
        readonly CheckBox PlatingEnableBox;
        readonly ComboBox PlatingNameBox;
        readonly ComboBox PlatingModeBox;
        readonly TextBox PlatingPriceBox;
        readonly TextBlock PlatingUnitText;
        readonly TextBlock PlatingPriceTag;
        readonly ComboBox PlatingThicknessBox;
        readonly TextBox PlatingProcessBox;
        readonly TextBox PlatingLossBox;
        readonly TextBlock PlatingMarketText;
        readonly Button PlatingTrendButton;
        readonly Button PlatingApplyButton;
        readonly Button PlatingRefreshButton;
        readonly TextBox PlatingAreaBox;
        readonly TextBlock PlatingAreaTag;
        readonly TextBox PlatingMinBox;
        readonly TextBox PlatingRackBox;
        readonly TextBlock PlatingHintText;
        readonly TextBlock PlatingSumText;
        readonly TextBlock UnitCostText;
        readonly TextBlock TotalCostText;
        readonly TextBlock TotalQtyText;
        readonly TextBlock MachiningCostTotalText;
        readonly TextBlock PlatingCostTotalText;
        readonly TextBlock MatCostText;
        readonly TextBlock MachCostText;
        readonly TextBlock ScrapCostText;
        readonly TextBlock ProcessCostText;
        readonly TextBlock PlatingCostText;
        readonly TextBlock ResultWarningText;
        readonly Button ExpandButton;
        readonly Border DetailPanel;
        readonly TextBlock DetailText;
        readonly TextBlock FooterStatusText;
        readonly Button CopyButton;
        readonly Button ExportButton;
        readonly Button SettingsButton;
        readonly Button CloseButton;
        readonly Button MaxButton;
        System.Windows.Threading.DispatcherTimer o自动刷新计时;
        bool b最大化 = false;
        double n还原左, n还原上, n还原宽, n还原高;

        // 业务状态
        DpCostStoreData o数据;
        Dp成本取数 o取数;
        string s图纸键 = "";
        bool b初始化中 = true;
        bool b程序改值 = false;
        bool b已关窗 = false;
        bool b大盘抓取中 = false;
        bool b单价手动 = false;
        bool b直径手动 = false;
        double n自动直径原始 = 0;   // 宿主读到的图纸原始外径（mm），按档位圆整前
        int i直径档位 = 1;          // 1=整数（最常见）、2=整0.5、3=整0.1（定制）
        bool b长度手动 = false;
        bool b净重手动 = false;
        bool b电镀面积手动 = false;
        bool b电镀单价随行情 = false;
        readonly double[] a电镀模式单价 = new double[3];       // 按重量/按面积/按件 各自保留单价，切换计价方式不串用
        readonly bool[] a电镀模式随行情 = new bool[3];
        int i上次计价 = -1;
        string s上次镀种 = "";
        DpCostMarketQuote o大盘;   // 当前所选材料按自己的“行情品种”匹配到的大盘报价
        
        class 工序行
        {
            public DpCostProcess o;
            public TextBox 名称框;
            public TextBox 单价框;
            public FrameworkElement 根;
        }

        sealed class 行情刷新结果
        {
            public DpCostMarketBatch o材料;
            public DpCostTrendFetchBatch o镀种;
        }
        readonly List<工序行> l工序行 = new List<工序行>();

        public DpWpfCostWindow(Dp成本宿主 宿主, string s插件版本)
        {
            this.宿主 = 宿主;
            this.s插件版本 = s插件版本 ?? "";
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 成本窗必须在 STA 线程打开。");

            根 = 加载界面();
            SourceBadgeText = 查找<TextBlock>("SourceBadgeText");
            SourceBadge = 查找<Border>("SourceBadge");
            DocTitleText = 查找<TextBlock>("DocTitleText");
            DocSourceText = 查找<TextBlock>("DocSourceText");
            RereadButton = 查找<Button>("RereadButton");
            ReadStateText = 查找<TextBlock>("ReadStateText");
            MaterialBox = 查找<ComboBox>("MaterialBox");
            PriceBox = 查找<TextBox>("PriceBox");
            PriceTag = 查找<TextBlock>("PriceTag");
            ApplyMarketButton = 查找<Button>("ApplyMarketButton");
            MarketText = 查找<TextBlock>("MarketText");
            MainScroll = 查找<ScrollViewer>("MainScroll");
            RefreshMarketButton = 查找<Button>("RefreshMarketButton");
            DiaBox = 查找<TextBox>("DiaBox");
            DiaModeBox = 查找<ComboBox>("DiaModeBox");
            DiaTag = 查找<TextBlock>("DiaTag");
            LenBox = 查找<TextBox>("LenBox");
            LenTag = 查找<TextBlock>("LenTag");
            KerfBox = 查找<TextBox>("KerfBox");
            KerfHint = 查找<TextBlock>("KerfHint");
            DiaStockHint = 查找<TextBlock>("DiaStockHint");
            WeightBox = 查找<TextBox>("WeightBox");
            WeightTag = 查找<TextBlock>("WeightTag");
            ModelHintText = 查找<TextBlock>("ModelHintText");
            ReadNotice = 查找<TextBlock>("ReadNotice");
            TrendButton = 查找<Button>("TrendButton");
            TotalBox = 查找<TextBox>("TotalBox");
            BarLenBox = 查找<TextBox>("BarLenBox");
            TailBox = 查找<TextBox>("TailBox");
            LossBox = 查找<TextBox>("LossBox");
            ScrapFactorBox = 查找<TextBox>("ScrapFactorBox");
            ScrapPriceText = 查找<TextBlock>("ScrapPriceText");
            SpeedBox = 查找<TextBox>("SpeedBox");
            RateBox = 查找<TextBox>("RateBox");
            HoursBox = 查找<TextBox>("HoursBox");
            ProcessSumText = 查找<TextBlock>("ProcessSumText");
            ProcessPanel = 查找<StackPanel>("ProcessPanel");
            AddProcessButton = 查找<Button>("AddProcessButton");
            PlatingEnableBox = 查找<CheckBox>("PlatingEnableBox");
            PlatingNameBox = 查找<ComboBox>("PlatingNameBox");
            PlatingModeBox = 查找<ComboBox>("PlatingModeBox");
            PlatingPriceBox = 查找<TextBox>("PlatingPriceBox");
            PlatingUnitText = 查找<TextBlock>("PlatingUnitText");
            PlatingPriceTag = 查找<TextBlock>("PlatingPriceTag");
            PlatingThicknessBox = 查找<ComboBox>("PlatingThicknessBox");
            PlatingProcessBox = 查找<TextBox>("PlatingProcessBox");
            PlatingLossBox = 查找<TextBox>("PlatingLossBox");
            PlatingMarketText = 查找<TextBlock>("PlatingMarketText");
            PlatingTrendButton = 查找<Button>("PlatingTrendButton");
            PlatingApplyButton = 查找<Button>("PlatingApplyButton");
            PlatingRefreshButton = 查找<Button>("PlatingRefreshButton");
            PlatingAreaBox = 查找<TextBox>("PlatingAreaBox");
            PlatingAreaTag = 查找<TextBlock>("PlatingAreaTag");
            PlatingMinBox = 查找<TextBox>("PlatingMinBox");
            PlatingRackBox = 查找<TextBox>("PlatingRackBox");
            PlatingHintText = 查找<TextBlock>("PlatingHintText");
            PlatingSumText = 查找<TextBlock>("PlatingSumText");
            UnitCostText = 查找<TextBlock>("UnitCostText");
            TotalCostText = 查找<TextBlock>("TotalCostText");
            TotalQtyText = 查找<TextBlock>("TotalQtyText");
            MachiningCostTotalText = 查找<TextBlock>("MachiningCostTotalText");
            PlatingCostTotalText = 查找<TextBlock>("PlatingCostTotalText");
            MatCostText = 查找<TextBlock>("MatCostText");
            MachCostText = 查找<TextBlock>("MachCostText");
            ScrapCostText = 查找<TextBlock>("ScrapCostText");
            ProcessCostText = 查找<TextBlock>("ProcessCostText");
            PlatingCostText = 查找<TextBlock>("PlatingCostText");
            ResultWarningText = 查找<TextBlock>("ResultWarningText");
            ExpandButton = 查找<Button>("ExpandButton");
            DetailPanel = 查找<Border>("DetailPanel");
            DetailText = 查找<TextBlock>("DetailText");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            CopyButton = 查找<Button>("CopyButton");
            ExportButton = 查找<Button>("ExportButton");
            SettingsButton = 查找<Button>("SettingsButton");
            CloseButton = 查找<Button>("CloseButton");
            MaxButton = 查找<Button>("MaxButton");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("车制成本计算");
            // 支持拖动边缘缩放：小屏/高 DPI 时按工作区自动收缩，最大仍为 1040×680；放大后右栏整栏滚动。
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(1040, Math.Max(480, n工作宽 - 24));
            double n初高 = Math.Min(680, Math.Max(420, n工作高 - 24));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(1000, n初宽);
            窗.MinHeight = Math.Min(560, n初高);
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.CanResize;
            // WindowStyle=None 直接开 CanResize 会多出系统顶层边框；改用 WindowChrome 提供四边缩放命中区。
            DpWpfWindowChrome.启用缩放(窗);
            // 不再使用 AllowsTransparency=true：透明分层窗口会强制软件渲染并关闭 ClearType，导致文字发虚。
            窗.AllowsTransparency = false;
            窗.Background = Brushes.White;
            窗.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            窗.ShowInTaskbar = false;
            窗.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { 关闭(false); e.Handled = true; }
            };

            Grid 画布 = new Grid();
            画布.Background = Brushes.White;
            画布.Children.Add(根);
            窗.Content = 画布;
            DpWpfWindowChrome.启用圆角(窗);
            DpCostWindowIcon.应用(窗, 根, "toolbox");

            IntPtr h宿主 = Process.GetCurrentProcess().MainWindowHandle;
            if (h宿主 != IntPtr.Zero)
            {
                new WindowInteropHelper(窗).Owner = h宿主;
                窗.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            绑定标题栏();
            绑定事件();
                        窗.Loaded += delegate
            {
                初始化(true);
                窗.Dispatcher.BeginInvoke(new Action(delegate { if (MainScroll != null) MainScroll.ScrollToTop(); }),
                    System.Windows.Threading.DispatcherPriority.Background);
                // 窗口长时间开着时每 15 分钟自动刷新一次行情；打开瞬间的首次刷新仍由 初始化→异步刷新大盘价 触发。
                if (o自动刷新计时 == null)
                {
                    o自动刷新计时 = new System.Windows.Threading.DispatcherTimer();
                    o自动刷新计时.Interval = TimeSpan.FromMinutes(15);
                    o自动刷新计时.Tick += delegate
                    {
                        if (b已关窗 || 窗 == null || !窗.IsVisible || b大盘抓取中) return;
                        异步刷新大盘价();
                    };
                }
                o自动刷新计时.Start();
            };
            窗.Closed += delegate
            {
                if (o自动刷新计时 != null) o自动刷新计时.Stop();
            };
            窗.Closing += delegate
            {
                if (b已关窗) return;
                b已关窗 = true;
                try { 保存记忆(); } catch { }
            };
        }

        public bool ShowDialog()
        {
            if (窗 == null) return false;
            bool b结果 = false;
            try
            {
                b结果 = 窗.ShowDialog() == true;
                return b结果;
            }
            finally
            {
                if (!b结果 && 窗 != null && 窗.IsVisible) 窗.Close();
            }
        }

        public void Dispose()
        {
            try { if (窗 != null && 窗.IsVisible) 窗.Close(); }
            catch { }
        }

        Grid 加载界面()
        {
            using (Stream s = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("WpfCostWindow.xaml"))
            {
                if (s == null)
                    throw new InvalidOperationException("缺少嵌入资源 WpfCostWindow.xaml。");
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
                    if (e.ClickCount == 2) { 切换最大化(); e.Handled = true; return; }
                    窗.DragMove();
                };
            }
            Button o最小化 = 根.FindName("MinButton") as Button;
            if (o最小化 != null)
                o最小化.Click += delegate { 窗.WindowState = WindowState.Minimized; };
            if (MaxButton != null)
                MaxButton.Click += delegate { 切换最大化(); };
            Button o关闭 = 根.FindName("WinCloseButton") as Button;
            if (o关闭 != null)
                o关闭.Click += delegate { 关闭(false); };
            窗.LocationChanged += delegate { 排队校验最大化状态(); };
            窗.SizeChanged += delegate { 排队校验最大化状态(); };
        }

        void 排队校验最大化状态()
        {
            if (b已关窗 || 窗 == null) return;
            窗.Dispatcher.BeginInvoke(new Action(校验最大化状态), System.Windows.Threading.DispatcherPriority.Background);
        }

        // 最大化后如果用户拖动标题栏或拖边缘缩放，窗口已不再等于工作区，按钮状态要复位成“最大化”。
        void 校验最大化状态()
        {
            if (!b最大化 || 窗 == null) return;
            Rect r区 = 当前屏幕工作区();
            if (Math.Abs(窗.Left - r区.Left) > 2 || Math.Abs(窗.Top - r区.Top) > 2
                || Math.Abs(窗.Width - r区.Width) > 2 || Math.Abs(窗.Height - r区.Height) > 2)
            {
                b最大化 = false;
                if (MaxButton != null)
                {
                    MaxButton.Content = "□";
                    MaxButton.ToolTip = "最大化（也可双击标题栏，拖动窗口边缘可缩放）";
                }
            }
        }

        // 自定义标题栏没有系统最大化按钮，这里手动占满当前显示器工作区（不遮任务栏），再点还原。
        void 切换最大化()
        {
            if (窗 == null) return;
            if (b最大化)
            {
                窗.Left = n还原左;
                窗.Top = n还原上;
                窗.Width = n还原宽;
                窗.Height = n还原高;
                b最大化 = false;
                if (MaxButton != null) { MaxButton.Content = "□"; MaxButton.ToolTip = "最大化（也可双击标题栏，拖动窗口边缘可缩放）"; }
                return;
            }
            n还原左 = 窗.Left;
            n还原上 = 窗.Top;
            n还原宽 = 窗.Width;
            n还原高 = 窗.Height;
            Rect r区 = 当前屏幕工作区();
            窗.Left = r区.Left;
            窗.Top = r区.Top;
            窗.Width = r区.Width;
            窗.Height = r区.Height;
            b最大化 = true;
            if (MaxButton != null) { MaxButton.Content = "▣"; MaxButton.ToolTip = "还原窗口（也可双击标题栏）"; }
        }

        Rect 当前屏幕工作区()
        {
            try
            {
                IntPtr h = new WindowInteropHelper(窗).Handle;
                if (h != IntPtr.Zero)
                {
                    System.Drawing.Rectangle px = System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
                    DpiScale dpi = VisualTreeHelper.GetDpi(窗);
                    double sx = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1;
                    double sy = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1;
                    return new Rect(px.Left / sx, px.Top / sy, px.Width / sx, px.Height / sy);
                }
            }
            catch { }
            return SystemParameters.WorkArea;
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

        void 绑定事件()
        {
            RereadButton.Click += delegate
            {
                try
                {
                    // 重新读取图纸时清除本图号的手动记忆，避免旧的“手动 0/旧值”继续覆盖自动取数。
                    string s旧键 = s图纸键;
                    if (!string.IsNullOrWhiteSpace(s旧键) && o数据 != null)
                    {
                        DpCostStore.清除按图号(o数据, s旧键);
                        DpCostStore.保存(o数据);
                    }
                    初始化(true);
                    FooterStatusText.Text = "已重新读取当前图纸，并清除本图号手动记忆";
                }
                catch (Exception ex)
                {
                    FooterStatusText.Text = "重新读取失败：" + ex.Message;
                }
            };
            ApplyMarketButton.Click += delegate
            {
                DpCostMaterial m = 当前材料();
                if (m == null) { FooterStatusText.Text = "请先选择材料"; return; }
                if (string.IsNullOrWhiteSpace(m.s行情品种))
                {
                    o大盘 = null;
                    更新大盘显示();
                    更新标签();
                    FooterStatusText.Text = "当前材料未配置行情品种，请在「材料与参数」中填写并刷新大盘价";
                    return;
                }
                o大盘 = 当前材料行情();
                if (o大盘 == null || !o大盘.b成功)
                {
                    更新大盘显示();
                    更新标签();
                    FooterStatusText.Text = "还没有「" + m.s行情品种 + "」的大盘价，请先点「刷新大盘价」";
                    return;
                }
                b单价手动 = false;
                应用大盘价();
                更新标签();
                刷新计算();
                FooterStatusText.Text = "已按大盘价套用「" + m.s名称 + "」单价（" + DpCostCalc.数(o大盘.n元每公斤, 2) + " 元/kg）";
            };
            RefreshMarketButton.Click += delegate { 异步刷新大盘价(); };
            TrendButton.Click += delegate
            {
                DpCostMaterial m = 当前材料();
                打开走势窗(m == null ? "" : m.s名称, m == null ? "" : (m.s行情品种 ?? ""), "材料");
            };

            MaterialBox.SelectionChanged += delegate
            {
                if (b初始化中) return;
                材料已变更();
            };
            MaterialBox.LostKeyboardFocus += delegate
            {
                if (b初始化中 || o数据 == null) return;
                string s选 = MaterialBox.SelectedItem as string;
                if (string.IsNullOrEmpty(s选)) return;
                // 材料只能从下拉选择：手工输入的任何文字在失焦时回退到当前选中项，避免显示与计算不一致。
                if ((MaterialBox.Text ?? "") == s选) return;
                b初始化中 = true;
                try { MaterialBox.Text = s选; }
                finally { b初始化中 = false; }
            };
            PriceBox.TextChanged += delegate
            {
                if (b初始化中 || b程序改值) return;
                double n价;
                b单价手动 = DpCostCalc.试取数(PriceBox.Text, out n价) && n价 > 0;
                更新标签();
                刷新计算();
            };
            DiaBox.TextChanged += delegate
            {
                if (b初始化中 || b程序改值) return;
                double n直;
                b直径手动 = DpCostCalc.试取数(DiaBox.Text, out n直) && n直 > 0;
                更新标签();
                刷新计算();
            };
            DiaBox.LostKeyboardFocus += delegate
            {
                if (b初始化中 || o数据 == null) return;
                直径失焦规整();
            };
            DiaModeBox.SelectionChanged += delegate
            {
                if (b初始化中 || o数据 == null) return;
                直径档位已变更();
            };
            LenBox.TextChanged += delegate
            {
                if (b初始化中 || b程序改值) return;
                double n长;
                b长度手动 = DpCostCalc.试取数(LenBox.Text, out n长) && n长 > 0;
                更新标签();
                刷新计算();
            };
            WeightBox.TextChanged += delegate
            {
                if (b初始化中 || b程序改值) return;
                double n重;
                b净重手动 = DpCostCalc.试取数(WeightBox.Text, out n重) && n重 > 0;
                更新标签();
                刷新计算();
            };
            PlatingEnableBox.Checked += delegate
            {
                if (b初始化中) return;
                更新电镀可用状态();
                更新标签();
                刷新计算();
            };
            PlatingEnableBox.Unchecked += delegate
            {
                if (b初始化中) return;
                更新电镀可用状态();
                更新标签();
                刷新计算();
            };
            PlatingModeBox.SelectionChanged += delegate
            {
                if (b初始化中 || b程序改值 || o数据 == null) return;
                计价方式已变更();
                更新电镀可用状态();
                更新镀种行情显示();
                更新标签();
                刷新计算();
            };
            PlatingNameBox.SelectionChanged += delegate
            {
                if (b初始化中 || b程序改值 || o数据 == null) return;
                string s选 = PlatingNameBox.SelectedItem as string;
                if (!string.IsNullOrEmpty(s选) && (PlatingNameBox.Text ?? "") != s选)
                {
                    bool o旧 = b程序改值;
                    b程序改值 = true;
                    try { PlatingNameBox.Text = s选; }
                    finally { b程序改值 = o旧; }
                }
                镀种已变更();
            };
            PlatingNameBox.LostKeyboardFocus += delegate
            {
                if (b初始化中 || b程序改值 || o数据 == null) return;
                镀种已变更();
            };
            PlatingThicknessBox.SelectionChanged += delegate
            {
                if (b初始化中 || b程序改值 || o数据 == null) return;
                string s选 = PlatingThicknessBox.SelectedItem as string;
                if (!string.IsNullOrEmpty(s选) && (PlatingThicknessBox.Text ?? "") != s选)
                {
                    bool o旧 = b程序改值;
                    b程序改值 = true;
                    try { PlatingThicknessBox.Text = s选; }
                    finally { b程序改值 = o旧; }
                }
                电镀厚度已变更();
            };
            PlatingThicknessBox.LostKeyboardFocus += delegate
            {
                if (b初始化中 || b程序改值 || o数据 == null) return;
                电镀厚度已变更();
            };
            // 可编辑下拉框内嵌 TextBox 的手输厚度要即时重算，不能等失焦/下拉选择。
            PlatingThicknessBox.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
                new TextChangedEventHandler(delegate(object o发送者, TextChangedEventArgs e)
                {
                    if (b初始化中 || b程序改值 || o数据 == null) return;
                    电镀厚度已变更();
                }), true);
            PlatingPriceBox.TextChanged += delegate
            {
                if (b初始化中 || b程序改值) return;
                b电镀单价随行情 = false;
                记录当前模式价格();
                更新标签();
                刷新计算();
            };
            PlatingProcessBox.TextChanged += delegate { 电镀工艺参数已变更(); };
            PlatingLossBox.TextChanged += delegate { 电镀工艺参数已变更(); };
            PlatingTrendButton.Click += delegate
            {
                DpCostPlating p = 当前镀种行情();
                string s名 = 当前镀种文本();
                if (s名.Length == 0 && p != null) s名 = p.s名称;
                打开走势窗(s名, p == null ? "" : (p.s行情品种 ?? ""), "镀种");
            };
            PlatingApplyButton.Click += delegate
            {
                if (o数据 == null) return;
                b电镀单价随行情 = true;
                应用镀种行情价(true);
                更新电镀可用状态();
                更新镀种行情显示();
                更新标签();
                刷新计算();
            };
            PlatingRefreshButton.Click += delegate { 异步刷新大盘价(); };
            PlatingAreaBox.TextChanged += delegate
            {
                if (b初始化中 || b程序改值) return;
                double n面;
                b电镀面积手动 = DpCostCalc.试取数(PlatingAreaBox.Text, out n面) && n面 > 0;
                更新标签();
                刷新计算();
            };

            TextBox[] a数值框 = new TextBox[] { KerfBox, TotalBox, BarLenBox, TailBox, LossBox,
                ScrapFactorBox, SpeedBox, RateBox, HoursBox, PlatingMinBox, PlatingRackBox };
            for (int i = 0; i < a数值框.Length; i++)
            {
                a数值框[i].TextChanged += delegate
                {
                    if (b初始化中) return;
                    刷新计算();
                };
            }

            AddProcessButton.Click += delegate
            {
                添加工序行("新工序", 0, true);
                刷新计算();
            };
            ExpandButton.Click += delegate
            {
                bool b展开 = DetailPanel.Visibility != Visibility.Visible;
                DetailPanel.Visibility = b展开 ? Visibility.Visible : Visibility.Collapsed;
                ExpandButton.Content = b展开 ? "收起中间量 ▴" : "展开中间量 ▾";
            };
            CopyButton.Click += delegate { 复制结果(); };
            ExportButton.Click += delegate { 导出Csv(); };
            SettingsButton.Click += delegate { 打开参数窗(); };
            CloseButton.Click += delegate { 关闭(false); };
        }

        // ---- 初始化 / 读取 ----

        void 初始化(bool b首次)
        {
            string s配置提示 = "";
            b初始化中 = true;
            try
            {
                o数据 = DpCostStore.加载(out s配置提示);
                try { o取数 = 宿主 != null ? 宿主.取成本取数() : null; }
                catch (Exception ex)
                {
                    o取数 = new Dp成本取数();
                    o取数.b成功 = false;
                    o取数.s错误 = "读取当前文档失败：" + ex.Message;
                }
                if (o取数 == null)
                {
                    o取数 = new Dp成本取数();
                    o取数.b成功 = false;
                    o取数.s错误 = "没有取数宿主。";
                }

                string s键源 = "";
                if (o取数.b成功)
                {
                    if (!string.IsNullOrWhiteSpace(o取数.s图号)) s键源 = o取数.s图号;
                    else if (!string.IsNullOrWhiteSpace(o取数.s零件标题)) s键源 = o取数.s零件标题;
                    else s键源 = o取数.s当前文档标题;
                }
                s图纸键 = o取数.b成功 ? DpCostCalc.取图号(s键源) : "手工录入";
                if (string.IsNullOrEmpty(s图纸键)) s图纸键 = "手工录入";
                DpCostSaved 记忆 = DpCostStore.取按图号(o数据, s图纸键);
                if (记忆 == null) 记忆 = new DpCostSaved();

                更新来源显示();
                if (!string.IsNullOrWhiteSpace(s配置提示))
                {
                    ReadNotice.Text = ReadNotice.Visibility == Visibility.Visible
                        ? (s配置提示 + " " + ReadNotice.Text) : s配置提示;
                    ReadNotice.Visibility = Visibility.Visible;
                    FooterStatusText.Text = s配置提示;
                }

                // 材料下拉
                MaterialBox.Items.Clear();
                if (o数据.a材料库 != null)
                    for (int i = 0; i < o数据.a材料库.Count; i++)
                    {
                        DpCostMaterial mm = o数据.a材料库[i];
                        if (mm != null) MaterialBox.Items.Add(mm.s名称);
                    }

                DpCostMaterial 选中 = null;
                if (!string.IsNullOrEmpty(记忆.s材料)) 选中 = DpCostCalc.找材料(o数据.a材料库, 记忆.s材料);
                if (选中 == null && o取数.b成功 && !string.IsNullOrWhiteSpace(o取数.s材质名))
                {
                    选中 = DpCostStore.匹配材质(o数据, o取数.s材质名);
                    if (选中 != null) DpCostStore.记住材质映射(o数据, o取数.s材质名, 选中.s名称);
                }
                if (选中 == null && o数据.a材料库 != null && o数据.a材料库.Count > 0) 选中 = o数据.a材料库[0];
                if (选中 != null)
                {
                    MaterialBox.SelectedItem = 选中.s名称;
                    MaterialBox.Text = 选中.s名称;
                }
                else
                {
                    MaterialBox.SelectedIndex = -1;
                    MaterialBox.Text = "";
                }

                // 材料单价：手改记忆优先，否则跟随大盘价/材料库价（0/负数视为无效记忆，不覆盖自动价）
                b单价手动 = 记忆.n材料单价 > 0;
                double n价 = b单价手动 ? 记忆.n材料单价 : (选中 != null ? 选中.n单价 : 0);
                设文本(PriceBox, n价);

                // 外径 / 长度：自动读数优先，手改记忆覆盖；棒料直径只能按整数 / 0.5 / 0.1 档向上取整。
                n自动直径原始 = (o取数.b成功 && o取数.n外径mm > 0) ? o取数.n外径mm : 0;
                b直径手动 = 记忆.n直径 > 0;
                i直径档位 = (记忆.n直径档位 == 2 || 记忆.n直径档位 == 3) ? 记忆.n直径档位 : 1;
                bool o旧初始 = b初始化中;
                b初始化中 = true;
                try { DiaModeBox.SelectedIndex = i直径档位 - 1; }
                finally { b初始化中 = o旧初始; }
                double n直径 = 0;
                if (b直径手动)
                {
                    n直径 = DpCostCalc.规整棒料直径(记忆.n直径, 3);
                    int i类 = DpCostCalc.棒料档位(n直径);
                    if (i类 >= 1 && i类 <= 3)
                    {
                        i直径档位 = i类;
                        b初始化中 = true;
                        try { DiaModeBox.SelectedIndex = i直径档位 - 1; }
                        finally { b初始化中 = o旧初始; }
                    }
                }
                else
                {
                    n直径 = DpCostCalc.规整棒料直径(n自动直径原始, i直径档位);
                }
                设文本(DiaBox, n直径 > 0 ? Math.Round(n直径, 3) : 0);

                double n自动长度 = (o取数.b成功 && o取数.n零件长度mm > 0) ? o取数.n零件长度mm : 0;
                b长度手动 = 记忆.n零件长度 > 0;
                double n长度 = b长度手动 ? 记忆.n零件长度 : n自动长度;
                设文本(LenBox, n长度 > 0 ? Math.Round(n长度, 3) : 0);

                // 刀宽：按图号记忆优先，否则默认工艺
                DpCostDefaults g = o数据.o默认工艺 ?? DpCostCalc.默认工艺();
                double n刀宽 = 记忆.n刀宽 >= 0 ? 记忆.n刀宽 : g.n刀宽;
                设文本(KerfBox, n刀宽);

                // 净重：自动 = 体积 × 材料库密度；手改记忆覆盖（4 位小数显示，避免小零件被 3 位截断）
                double n自动净重 = 0;
                if (选中 != null && o取数.b成功 && o取数.n体积cm3 > 0)
                    n自动净重 = o取数.n体积cm3 * 选中.n密度;
                b净重手动 = 记忆.n净重 > 0;
                double n净重 = b净重手动 ? 记忆.n净重 : n自动净重;
                设重量文本(WeightBox, n净重);

                // 电镀：按图号记忆优先，否则用电镀默认参数；面积自动读模型表面积（可手改）
                PlatingEnableBox.IsChecked = 记忆.i电镀启用 >= 0 ? 记忆.i电镀启用 == 1 : g.b电镀启用;
                PlatingNameBox.Items.Clear();
                if (o数据.a镀种库 != null)
                    for (int i = 0; i < o数据.a镀种库.Count; i++)
                    {
                        DpCostPlating pp = o数据.a镀种库[i];
                        if (pp != null && !string.IsNullOrWhiteSpace(pp.s名称)) PlatingNameBox.Items.Add(pp.s名称);
                    }
                string s镀名 = !string.IsNullOrEmpty(记忆.s电镀名称) ? 记忆.s电镀名称 : (g.s电镀名称 ?? "");
                {
                    bool o旧 = b程序改值;
                    b程序改值 = true;
                    try { PlatingNameBox.Text = s镀名; }
                    finally { b程序改值 = o旧; }
                }
                s上次镀种 = s镀名;
                int i电镀计 = 记忆.i电镀计价 >= 0 ? 记忆.i电镀计价 : g.i电镀计价;
                if (i电镀计 < 0 || i电镀计 > 2) i电镀计 = 0;
                PlatingModeBox.SelectedIndex = i电镀计;
                DpCostPlating 镀 = DpCostCalc.找镀种(o数据.a镀种库, s镀名);
                填充厚度预设(s镀名);
                double n厚度 = 记忆.n电镀厚度 >= 0 ? 记忆.n电镀厚度 : (镀 != null ? 镀.n默认厚度 : 0);
                设组合文本(PlatingThicknessBox, n厚度 > 0 ? DpCostCalc.输入文本(n厚度) : "");
                double n加工 = 记忆.n电镀加工费 >= 0 ? 记忆.n电镀加工费 : (镀 != null ? 镀.n加工费 : 0);
                设文本(PlatingProcessBox, n加工);
                double n损耗 = 记忆.n电镀损耗 >= 0 ? 记忆.n电镀损耗 : (镀 != null ? 镀.n损耗系数 : 1);
                if (n损耗 <= 0) n损耗 = 1;
                设文本(PlatingLossBox, n损耗);
                设文本(PlatingPriceBox, 记忆.n电镀单价 > 0 ? 记忆.n电镀单价 : g.n电镀单价);
                设文本(PlatingMinBox, 记忆.n电镀最低消费 >= 0 ? 记忆.n电镀最低消费 : g.n电镀最低消费);
                设文本(PlatingRackBox, 记忆.n电镀挂具费 >= 0 ? 记忆.n电镀挂具费 : g.n电镀挂具费);
                double n自动面积 = (o取数.b成功 && o取数.n表面积dm2 > 0) ? o取数.n表面积dm2 : 0;
                b电镀面积手动 = 记忆.n电镀面积 > 0;
                double n电镀面积 = b电镀面积手动 ? 记忆.n电镀面积 : n自动面积;
                设面积文本(PlatingAreaBox, n电镀面积 > 0 ? Math.Round(n电镀面积, 8) : 0);
                b电镀单价随行情 = false;
                if (i电镀计 == 1)
                {
                    if (记忆.i电镀用行情 == 1) b电镀单价随行情 = true;
                    else if (记忆.n电镀单价 > 0) b电镀单价随行情 = false;
                    else b电镀单价随行情 = (镀 != null && 当前镀种金属行情() != null && 读值(PlatingPriceBox) <= 0);
                }
                if (b电镀单价随行情 && i电镀计 == 1) 应用镀种行情价(false);
                for (int i = 0; i < 3; i++) { a电镀模式单价[i] = 0; a电镀模式随行情[i] = false; }
                i上次计价 = i电镀计;
                记录当前模式价格();
                更新电镀可用状态();
                更新镀种行情显示();

                // 工艺参数
                设文本(TotalBox, 记忆.n总量 >= 0 ? 记忆.n总量 : g.n总量);
                设文本(BarLenBox, 记忆.n料棒长度 >= 0 ? 记忆.n料棒长度 : g.n料棒长度);
                设文本(TailBox, 记忆.n料尾长度 >= 0 ? 记忆.n料尾长度 : g.n料尾长度);
                设文本(LossBox, 记忆.n损耗率 >= 0 ? 记忆.n损耗率 : g.n损耗率);
                设文本(ScrapFactorBox, 记忆.n废料系数 >= 0 ? 记忆.n废料系数 : g.n废料系数);
                设文本(SpeedBox, 记忆.n速度 >= 0 ? 记忆.n速度 : g.n速度);
                设文本(RateBox, 记忆.n工时价 >= 0 ? 记忆.n工时价 : g.n工时价);
                设文本(HoursBox, 记忆.n每天时长 >= 0 ? 记忆.n每天时长 : g.n每天时长);

                // 二道工序
                清空工序行();
                List<DpCostProcess> l源 = 记忆.a工序 != null ? 记忆.a工序 : (o数据.a工序模板 ?? DpCostCalc.默认工序模板());
                for (int i = 0; i < l源.Count; i++)
                {
                    DpCostProcess p = l源[i];
                    if (p != null) 添加工序行(p.s名称 ?? "", p.n单价, false);
                }

                // 大盘价：当前材料按自己的“行情品种”先取缓存，再后台一次刷新全品种报价
                o大盘 = 当前材料行情();
                if (o大盘 != null && !b单价手动) 应用大盘价();
                更新大盘显示();
                更新模型提示();
                更新标签();
            }
            finally
            {
                b初始化中 = false;
            }
            刷新计算();
            if (b首次) 异步刷新大盘价();
        }

        void 更新来源显示()
        {
            if (o取数 != null && o取数.b成功)
            {
                string s来源 = string.IsNullOrEmpty(o取数.s来源) ? "自动" : o取数.s来源;
                SourceBadgeText.Text = s来源;
                SourceBadge.Background = 刷("#EAF2FF");
                SourceBadgeText.Foreground = 刷("#2A68B7");

                if (s来源 == "工程图引用")
                {
                    DocTitleText.Text = 空替(o取数.s当前文档标题, s图纸键 + " 工程图");
                    DocSourceText.Text = "工程图 → 引用零件 " + 空替(o取数.s零件标题, "—")
                        + (string.IsNullOrEmpty(s图纸键) ? "" : " · 图号 " + s图纸键);
                }
                else if (s来源 == "装配体选中")
                {
                    DocTitleText.Text = 空替(o取数.s装配体标题, "装配体");
                    DocSourceText.Text = "装配体选中 · " + 空替(o取数.s实例名, "—")
                        + " → " + 空替(o取数.s零件标题, "—");
                }
                else
                {
                    DocTitleText.Text = 空替(o取数.s零件标题, 空替(o取数.s当前文档标题, s图纸键));
                    DocSourceText.Text = "当前零件 · 图号 " + (string.IsNullOrEmpty(s图纸键) ? "—" : s图纸键);
                }
                DocTitleText.ToolTip = DocTitleText.Text;
                DocSourceText.ToolTip = DocSourceText.Text;
                ReadStateText.Text = "自动读数可手改";
                ReadNotice.Visibility = Visibility.Collapsed;
                ReadNotice.Text = "";
                if (o取数.b已做回转校验 && !o取数.b是纯回转体)
                {
                    ReadStateText.Text = "非回转体警告";
                    ReadNotice.Text = "回转体校验未通过：" + 空替(o取数.s回转结论, "未识别为纯同轴回转体")
                        + "。已停止自动填入外径/零件长度；如确认按车制毛坯估算，请手动填写后再计算。";
                    ReadNotice.Visibility = Visibility.Visible;
                }
            }
            else
            {
                string s错 = o取数 != null && !string.IsNullOrEmpty(o取数.s错误)
                    ? o取数.s错误 : "未读取到当前图纸。";
                SourceBadgeText.Text = "手工录入";
                SourceBadge.Background = 刷("#FBF1DF");
                SourceBadgeText.Foreground = 刷("#A36A14");
                DocTitleText.Text = "未读取到当前图纸（可手工录入）";
                DocSourceText.Text = "未读取原因：" + s错;
                DocTitleText.ToolTip = DocTitleText.Text;
                DocSourceText.ToolTip = DocSourceText.Text;
                ReadStateText.Text = "手工录入";
                ReadNotice.Text = s错 + " 可直接在下方选材料、填尺寸后手工测算。";
                ReadNotice.Visibility = Visibility.Visible;
            }
        }

        void 更新模型提示()
        {
            DpCostMaterial m = 当前材料();
            if (o取数 != null && o取数.b成功)
            {
                string s材质 = string.IsNullOrWhiteSpace(o取数.s材质名) ? "未赋材质" : o取数.s材质名.Trim();
                string s = "模型材质：" + s材质;
                if (m != null && !string.IsNullOrWhiteSpace(o取数.s材质名) && DpCostCalc.归一(m.s名称) != DpCostCalc.归一(o取数.s材质名))
                    s += " → " + m.s名称;
                if (o取数.n体积cm3 > 0) s += " · 体积 " + DpCostCalc.数(o取数.n体积cm3, 4) + " cm³";
                if (o取数.n表面积dm2 > 0) s += " · 表面积 " + DpCostCalc.面积文本(o取数.n表面积dm2) + " dm²";
                if (o取数.n模型质量g > 0) s += " · 模型质量 " + DpCostCalc.重量文本(o取数.n模型质量g) + " g";
                if (o取数.b已做回转校验)
                {
                    if (o取数.b是纯回转体) s += " · 回转校验：纯同轴回转体";
                    else s += " · 回转校验：非回转体，已停自动取尺寸";
                }
                ModelHintText.Text = s;
            }
            else
            {
                ModelHintText.Text = "手工录入：请选择材料并填写直径、长度、净重";
            }
        }

        void 更新大盘显示()
        {
            MarketText.Foreground = 刷("#5B6F87");
            DpCostMaterial m = 当前材料();
            if (m == null)
            {
                MarketText.Text = "大盘价：请先选择材料";
                MarketText.ToolTip = MarketText.Text;
                return;
            }
            if (string.IsNullOrWhiteSpace(m.s行情品种))
            {
                MarketText.Text = "大盘价：材料「" + m.s名称 + "」未配置行情品种（点「材料与参数」填写）";
                MarketText.ToolTip = "在「材料与参数」里给该材料填写长江有色行情品种名（如 H62黄铜棒，或 H62黄铜棒@上海地区 指定市场），保存后点「刷新大盘价」。";
                return;
            }
            if (o大盘 != null && o大盘.b成功)
            {
                string s缓存说明 = "";
                bool b缓存过期 = DpCostMarket.缓存过期(o大盘.s抓取时间, DateTime.Now, out s缓存说明);
                StringBuilder sb = new StringBuilder();
                sb.Append("大盘价：").Append(o大盘.s显示名).Append(" ");
                sb.Append(DpCostCalc.数(o大盘.n元每吨, 0));
                sb.Append(" 元/吨 = ");
                sb.Append(DpCostCalc.数(o大盘.n元每公斤, 2));
                sb.Append(" 元/kg");
                string s时 = 短时间(o大盘.s行情时间);
                if (s时.Length > 0) sb.Append(" · 行情 ").Append(s时);
                if (b缓存过期) sb.Append(" · ").Append(s缓存说明);
                string s来源 = o大盘.s来源 ?? "";
                if (s来源.Length > 0) sb.Append(" · ").Append(s来源);
                MarketText.Text = sb.ToString();
                // 缓存跨天/超过 12 小时用橙字提醒，避免看着旧价当实时价用。
                if (b缓存过期) MarketText.Foreground = 刷("#B36B00");
                string s提示 = "当前材料：" + m.s名称 + "；行情品种：" + m.s行情品种
                    + "；市场：" + (string.IsNullOrEmpty(o大盘.s市场) ? "—" : o大盘.s市场)
                    + "；税价：" + (string.IsNullOrEmpty(o大盘.s备注) ? "未标注" : o大盘.s备注)
                    + "；来源：" + s来源 + " " + DpCostMarket.行情页;
                if (!string.IsNullOrWhiteSpace(o大盘.s行情时间)) s提示 += "；行情时间：" + o大盘.s行情时间;
                if (!string.IsNullOrWhiteSpace(o大盘.s抓取时间)) s提示 += "；抓取时间：" + o大盘.s抓取时间;
                if (s缓存说明.Length > 0) s提示 += "；缓存状态：" + s缓存说明;
                s提示 += "；窗口打开时及每 15 分钟自动刷新一次，也可随时点「刷新大盘价」。";
                MarketText.ToolTip = s提示;
            }
            else if (b大盘抓取中)
            {
                MarketText.Text = "正在抓取各材料大盘价（长江有色）…";
                MarketText.ToolTip = "从长江有色金属网拉取上海地区、佛山现货、广东有色行情，再按每种材料的行情品种分别取价。";
            }
            else
            {
                MarketText.Text = "大盘价：暂无「" + m.s行情品种 + "」行情（点「刷新大盘价」，或手改材料单价）";
                MarketText.ToolTip = "当前材料「" + m.s名称 + "」配置的行情品种为「" + m.s行情品种
                    + "」；点「刷新大盘价」拉取长江有色行情。";
            }
        }

        // 把当前材料自己的行情价套到材料单价框（不再乘系数；不改变“手动/随大盘”标记）。
        void 应用大盘价()
        {
            DpCostMaterial m = 当前材料();
            if (m == null) return;
            double n价;
            if (o大盘 != null && o大盘.b成功) n价 = Math.Round(o大盘.n元每公斤, 2);
            else n价 = m.n单价;
            设文本(PriceBox, n价);
        }

        void 材料已变更()
        {
            DpCostMaterial m = 当前材料();
            if (m == null) return;
            o大盘 = 当前材料行情();
            if (!b单价手动) 应用大盘价();
            if (!b净重手动 && o取数 != null && o取数.b成功 && o取数.n体积cm3 > 0)
            {
                double n净 = Math.Round(o取数.n体积cm3 * m.n密度, 4);
                设重量文本(WeightBox, n净);
            }
            if (o取数 != null && o取数.b成功 && !string.IsNullOrWhiteSpace(o取数.s材质名))
                DpCostStore.记住材质映射(o数据, o取数.s材质名, m.s名称);
            更新模型提示();
            更新大盘显示();
            更新标签();
            刷新计算();
        }

        void 直径档位已变更()
        {
            if (o数据 == null) return;
            int i新 = Math.Max(0, Math.Min(2, DiaModeBox.SelectedIndex)) + 1;
            if (i新 == i直径档位)
            {
                更新标签();
                刷新计算();
                return;
            }
            i直径档位 = i新;
            double n原 = b直径手动 ? 读值(DiaBox) : n自动直径原始;
            if (n原 > 0)
            {
                double n规 = DpCostCalc.规整棒料直径(n原, i直径档位);
                设文本(DiaBox, n规);
            }
            更新标签();
            刷新计算();
            if (n原 > 0)
            {
                double n规算 = 读值(DiaBox);
                FooterStatusText.Text = "棒料按" + DpCostCalc.棒料圆整名(i直径档位) + "向上取整：Ø"
                    + DpCostCalc.输入文本(n规算) + " mm（" + DpCostCalc.棒料档位名(DpCostCalc.棒料档位(n规算)) + "）";
            }
        }

        void 直径失焦规整()
        {
            double n原 = 读值(DiaBox);
            if (n原 <= 0)
            {
                更新标签();
                刷新计算();
                return;
            }
            double n规 = DpCostCalc.规整棒料直径(n原, 3);
            if (Math.Abs(n规 - n原) > 1e-9) 设文本(DiaBox, n规);
            int i类 = DpCostCalc.棒料档位(n规);
            if (i类 >= 1 && i类 <= 3 && DiaModeBox.SelectedIndex != i类 - 1)
            {
                i直径档位 = i类;
                bool o旧 = b初始化中;
                b初始化中 = true;
                try { DiaModeBox.SelectedIndex = i类 - 1; }
                finally { b初始化中 = o旧; }
            }
            更新标签();
            刷新计算();
        }

        void 设文本(TextBox 框, double n值)
        {
            bool o旧 = b程序改值;
            b程序改值 = true;
            try { 框.Text = DpCostCalc.输入文本(n值); }
            finally { b程序改值 = o旧; }
        }

        void 设面积文本(TextBox 框, double n值)
        {
            bool o旧 = b程序改值;
            b程序改值 = true;
            try { 框.Text = DpCostCalc.面积文本(n值); }
            finally { b程序改值 = o旧; }
        }

        void 设重量文本(TextBox 框, double n值)
        {
            bool o旧 = b程序改值;
            b程序改值 = true;
            try { 框.Text = DpCostCalc.重量文本(n值); }
            finally { b程序改值 = o旧; }
        }

        int 当前计价索引()
        {
            if (PlatingModeBox == null) return 0;
            int i = PlatingModeBox.SelectedIndex;
            return (i < 0 || i > 2) ? 0 : i;
        }

        void 记录当前模式价格()
        {
            int i = 当前计价索引();
            a电镀模式单价[i] = 读值(PlatingPriceBox);
            a电镀模式随行情[i] = (i == 1 && b电镀单价随行情);
        }

        // 切换按重量/按面积/按件时，各模式各自保留单价与“随行情”标记，避免把上一模式的元/kg 或 元/dm² 数字直接沿用。
        void 计价方式已变更()
        {
            int i新 = 当前计价索引();
            int i旧 = (i上次计价 >= 0 && i上次计价 <= 2) ? i上次计价 : i新;
            if (i旧 != i新)
            {
                a电镀模式单价[i旧] = 读值(PlatingPriceBox);
                a电镀模式随行情[i旧] = (i旧 == 1 && b电镀单价随行情);
            }
            i上次计价 = i新;
            if (i新 == 1)
            {
                bool b旧随行情 = a电镀模式随行情[1];
                double n旧价 = a电镀模式单价[1];
                b电镀单价随行情 = b旧随行情;
                设文本(PlatingPriceBox, n旧价);
                if (b电镀单价随行情 || n旧价 <= 0)
                {
                    b电镀单价随行情 = true;
                    应用镀种行情价(false);
                }
            }
            else
            {
                b电镀单价随行情 = false;
                设文本(PlatingPriceBox, a电镀模式单价[i新]);
            }
            记录当前模式价格();
        }

        void 设组合文本(ComboBox 框, string s文本)
        {
            if (框 == null) return;
            bool o旧 = b程序改值;
            b程序改值 = true;
            try { 框.Text = s文本 ?? ""; }
            finally { b程序改值 = o旧; }
        }

        static double 读组合值(ComboBox 框)
        {
            if (框 == null) return 0;
            double n;
            if (DpCostCalc.试取数(框.Text, out n)) return n;
            return 0;
        }

        string 当前镀种文本()
        {
            string s = (PlatingNameBox.Text ?? "").Trim();
            if (s.Length == 0)
            {
                string s选 = PlatingNameBox.SelectedItem as string;
                if (!string.IsNullOrEmpty(s选)) s = s选.Trim();
            }
            return s;
        }

        DpCostPlating 当前镀种行情()
        {
            if (o数据 == null) return null;
            return DpCostCalc.找镀种(o数据.a镀种库, 当前镀种文本());
        }

        DpCostMarketQuote 当前镀种金属行情()
        {
            DpCostPlating p = 当前镀种行情();
            if (p == null || o数据 == null || string.IsNullOrWhiteSpace(p.s行情品种)) return null;
            // 镀种金属价与大盘走势共用新浪财经期货连续合约日线缓存，优先用最新收盘价；旧版长江有色缓存作兜底。
            DpCostMarketQuote q = DpCostMarket.从走势缓存(o数据.d走势缓存, p.s行情品种);
            if (q != null) return q;
            return DpCostMarket.从缓存(o数据.o大盘价, p.s行情品种);
        }

        double 当前电镀厚度()
        {
            return 读组合值(PlatingThicknessBox);
        }

        double 当前电镀加工费()
        {
            return 读值(PlatingProcessBox);
        }

        double 当前电镀损耗()
        {
            double n = 读值(PlatingLossBox);
            return n > 0 ? n : 1;
        }

        void 填充厚度预设(string s镀名)
        {
            if (PlatingThicknessBox == null) return;
            bool o旧 = b程序改值;
            b程序改值 = true;
            try
            {
                PlatingThicknessBox.Items.Clear();
                List<string> l = DpCostCalc.镀种厚度预设(s镀名);
                for (int i = 0; i < l.Count; i++) PlatingThicknessBox.Items.Add(l[i]);
                PlatingThicknessBox.Text = "";
            }
            finally { b程序改值 = o旧; }
        }

        bool 应用镀种行情价(bool b提示)
        {
            DpCostPlating p = 当前镀种行情();
            string s名 = 当前镀种文本();
            if (p == null)
            {
                // 自动行情失败必须清掉旧单价，不能把上一镀种/上次数值继续拿来算钱。
                设文本(PlatingPriceBox, 0);
                记录当前模式价格();
                if (b提示) FooterStatusText.Text = "镀种行情：当前镀种「" + (s名.Length > 0 ? s名 : "未选") + "」未在参数窗配置";
                更新镀种行情显示();
                return false;
            }
            if (string.IsNullOrWhiteSpace(p.s行情品种))
            {
                设文本(PlatingPriceBox, 0);
                记录当前模式价格();
                if (b提示) FooterStatusText.Text = "镀种「" + p.s名称 + "」未配置行情品种（参数窗可填写，如 99黄金@上海地区）";
                更新镀种行情显示();
                return false;
            }
            DpCostMarketQuote q = 当前镀种金属行情();
            if (q == null || !q.b成功 || q.n元每公斤 <= 0)
            {
                设文本(PlatingPriceBox, 0);
                记录当前模式价格();
                if (b提示) FooterStatusText.Text = "「" + p.s名称 + "」暂无行情（" + p.s行情品种 + "），点「刷新行情」或手改单价";
                更新镀种行情显示();
                return false;
            }
            double n厚 = 当前电镀厚度();
            double n加 = 当前电镀加工费();
            double n损 = 当前电镀损耗();
            double n价 = DpCostCalc.按行情电镀单价(q.n元每公斤, p.n密度, n厚, n加, n损);
            设文本(PlatingPriceBox, n价);
            记录当前模式价格();
            if (b提示)
                FooterStatusText.Text = "已用镀种行情：" + p.s名称 + " " + q.s价格显示 + "，厚 " + DpCostCalc.输入文本(n厚)
                    + " μm + 加工 " + DpCostCalc.数(n加, 2) + " = " + DpCostCalc.数(n价, 3) + " 元/dm²";
            return true;
        }

        void 镀种已变更()
        {
            if (b初始化中 || b程序改值 || o数据 == null) return;
            string s名 = 当前镀种文本();
            if (DpCostCalc.归一(s名) == DpCostCalc.归一(s上次镀种))
            {
                更新电镀可用状态();
                更新镀种行情显示();
                更新标签();
                刷新计算();
                return;
            }
            s上次镀种 = s名;
            DpCostPlating p = DpCostCalc.找镀种(o数据.a镀种库, s名);
            填充厚度预设(s名);
            if (p != null)
            {
                设组合文本(PlatingThicknessBox, p.n默认厚度 > 0 ? DpCostCalc.输入文本(p.n默认厚度) : "");
                设文本(PlatingProcessBox, p.n加工费);
                double n损 = p.n损耗系数 > 0 ? p.n损耗系数 : 1;
                设文本(PlatingLossBox, n损);
            }
            if (PlatingModeBox.SelectedIndex == 1 && (b电镀单价随行情 || 读值(PlatingPriceBox) <= 0))
            {
                b电镀单价随行情 = true;
                应用镀种行情价(false);
            }
            更新电镀可用状态();
            更新镀种行情显示();
            更新标签();
            刷新计算();
        }

        void 电镀厚度已变更()
        {
            if (b初始化中 || b程序改值 || o数据 == null) return;
            if (PlatingModeBox.SelectedIndex == 1 && b电镀单价随行情) 应用镀种行情价(false);
            更新镀种行情显示();
            更新标签();
            刷新计算();
        }

        void 电镀工艺参数已变更()
        {
            if (b初始化中 || b程序改值 || o数据 == null) return;
            if (PlatingModeBox.SelectedIndex == 1 && b电镀单价随行情) 应用镀种行情价(false);
            更新镀种行情显示();
            更新标签();
            刷新计算();
        }

        void 更新电镀可用状态()
        {
            if (PlatingEnableBox == null) return;
            bool b开 = PlatingEnableBox.IsChecked == true;
            int i计 = PlatingModeBox != null ? PlatingModeBox.SelectedIndex : 0;
            bool b面 = b开 && i计 == 1;
            PlatingNameBox.IsEnabled = b开;
            PlatingModeBox.IsEnabled = b开;
            PlatingPriceBox.IsEnabled = b开;
            PlatingThicknessBox.IsEnabled = b面;
            PlatingProcessBox.IsEnabled = b面;
            PlatingLossBox.IsEnabled = b面;
            PlatingMinBox.IsEnabled = b开;
            PlatingRackBox.IsEnabled = b开;
            PlatingAreaBox.IsEnabled = b面;
            if (PlatingApplyButton != null) PlatingApplyButton.IsEnabled = b面;
            if (PlatingRefreshButton != null) PlatingRefreshButton.IsEnabled = !b大盘抓取中;
            if (PlatingTrendButton != null) PlatingTrendButton.IsEnabled = o数据 != null;
            if (PlatingUnitText != null) PlatingUnitText.Text = DpCostCalc.电镀单位名(i计);
        }

        void 更新镀种行情显示()
        {
            if (PlatingMarketText == null || o数据 == null) return;
            PlatingMarketText.Foreground = 刷("#5B6F87");
            string s名 = 当前镀种文本();
            DpCostPlating p = 当前镀种行情();
            if (p == null)
            {
                PlatingMarketText.Text = "镀种行情：" + (s名.Length > 0 ? "未配置「" + s名 + "」" : "请选择镀种")
                    + "（参数窗可维护镀种；也可手填单价）";
                PlatingMarketText.ToolTip = "在「材料与参数」的镀种行情库里维护镀种名称、行情品种（黄金/白银/镍/锡/锌/铜映射期货连续合约）、密度、厚度、加工费与损耗系数。";
                return;
            }
            if (string.IsNullOrWhiteSpace(p.s行情品种))
            {
                PlatingMarketText.Text = "镀种行情：镀种「" + p.s名称 + "」未配置行情品种（参数窗可填 品种@市场）";
                PlatingMarketText.ToolTip = "行情品种仍沿用原写法，如 99黄金@上海地区、1#白银@上海地区、1#镍@上海地区；插件会自动映射到黄金/白银/镍/锡/锌/铜的期货连续合约并本地缓存。";
                return;
            }
            string s走势代码 = DpCostMarket.查走势代码(p.s行情品种);
            DpCostMarketQuote q = 当前镀种金属行情();
            if (q != null && q.b成功 && q.n元每公斤 > 0)
            {
                double n厚 = 当前电镀厚度();
                double n加 = 当前电镀加工费();
                double n损 = 当前电镀损耗();
                double n金属 = DpCostCalc.镀层材料成本(q.n元每公斤, p.n密度, n厚, n损);
                double n单价 = DpCostCalc.按行情电镀单价(q.n元每公斤, p.n密度, n厚, n加, n损);
                string s缓存说明;
                bool b缓存旧 = DpCostMarket.缓存过期(q.s抓取时间, DateTime.Now, out s缓存说明);
                string s来源 = string.IsNullOrWhiteSpace(q.s来源) ? "行情" : q.s来源.Trim();
                PlatingMarketText.Text = "镀种行情：" + q.s显示名 + " " + q.s价格显示 + " · 厚 " + DpCostCalc.输入文本(n厚)
                    + " μm → 金属 " + DpCostCalc.数(n金属, 2) + " + 加工 " + DpCostCalc.数(n加, 2)
                    + " = " + DpCostCalc.数(n单价, 2) + " 元/dm² · " + s来源;
                if (b缓存旧)
                {
                    PlatingMarketText.Text += " · " + s缓存说明;
                    PlatingMarketText.Foreground = 刷("#B36B00");
                }
                string s提示 = "镀种：" + p.s名称 + "；行情品种：" + p.s行情品种;
                if (!string.IsNullOrEmpty(s走势代码))
                    s提示 += "；对应期货连续合约 " + s走势代码 + "（新浪财经日线收盘价，取最新交易日，作镀种金属参考报价并本地缓存）";
                else
                    s提示 += "；无对应公开期货合约，当前为长江有色缓存兜底";
                s提示 += "；密度 " + DpCostCalc.输入文本(p.n密度) + " g/cm³"
                    + "；厚度 " + DpCostCalc.输入文本(n厚) + " μm；损耗系数 " + DpCostCalc.输入文本(n损)
                    + "；公式：厚度×密度×0.01×金属价(元/kg)/1000×损耗 + 加工费";
                if (!string.IsNullOrWhiteSpace(q.s行情时间)) s提示 += "；行情日期：" + q.s行情时间;
                if (!string.IsNullOrWhiteSpace(q.s抓取时间)) s提示 += "；抓取时间：" + q.s抓取时间;
                if (!string.IsNullOrWhiteSpace(q.s市场)) s提示 += "；市场：" + q.s市场;
                if (!string.IsNullOrWhiteSpace(q.s备注)) s提示 += "；备注：" + q.s备注;
                if (b缓存旧) s提示 += "；" + s缓存说明 + "，断网时保留上次缓存不空白";
                PlatingMarketText.ToolTip = s提示;
            }
            else if (b大盘抓取中)
            {
                PlatingMarketText.Text = "正在抓取镀种行情（新浪财经期货连续日线）…";
                PlatingMarketText.ToolTip = "随「刷新行情 / 刷新大盘价」抓取镀金/镀银/镀镍/镀锡/镀锌/镀铜对应的期货连续合约日线，并写入本地缓存；网络失败时继续使用上次缓存。";
            }
            else if (string.IsNullOrEmpty(s走势代码))
            {
                PlatingMarketText.Text = "镀种行情：「" + p.s名称 + "」暂无公开期货行情（无对应连续合约），请手填单价";
                PlatingMarketText.ToolTip = "当前镀种「" + p.s名称 + "」配置的行情品种「" + p.s行情品种 + "」没有对应的公开期货连续合约；可手填电镀单价，或在参数窗调整镀种行情品种。";
            }
            else
            {
                PlatingMarketText.Text = "镀种行情：暂无「" + p.s行情品种 + "」缓存（点「刷新行情」或手填单价）";
                PlatingMarketText.ToolTip = "当前镀种「" + p.s名称 + "」对应期货连续合约 " + s走势代码 + "；点「刷新行情」抓取新浪财经日线并写入本地缓存，抓取成功后断网也能显示曲线与上次价格。";
            }
        }

        DpCostMaterial 当前材料()
        {
            if (o数据 == null || o数据.a材料库 == null) return null;
            if (MaterialBox != null)
            {
                string s选 = MaterialBox.SelectedItem as string;
                if (!string.IsNullOrEmpty(s选))
                {
                    DpCostMaterial m选 = DpCostCalc.找材料(o数据.a材料库, s选);
                    if (m选 != null) return m选;
                }
                DpCostMaterial m = DpCostCalc.找材料(o数据.a材料库, (MaterialBox.Text ?? "").Trim());
                if (m != null) return m;
            }
            return o数据.a材料库.Count > 0 ? o数据.a材料库[0] : null;
        }

        DpCostMarketQuote 当前材料行情()
        {
            DpCostMaterial m = 当前材料();
            if (m == null || o数据 == null) return null;
            return DpCostMarket.从缓存(o数据.o大盘价, m.s行情品种);
        }

        // ---- 工序行 ----

        void 清空工序行()
        {
            l工序行.Clear();
            ProcessPanel.Children.Clear();
        }

        void 添加工序行(string s名称, double n单价, bool b聚焦)
        {
            DpCostProcess o = new DpCostProcess();
            o.s名称 = s名称 ?? "";
            o.n单价 = Math.Max(0, n单价);

            Grid 行 = new Grid();
            行.Margin = new Thickness(0, 0, 0, 4);
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });

            Style o框样式 = 根.FindResource("FieldBox") as Style;
            Style o链样式 = 根.FindResource("LinkButton") as Style;

            TextBox 名框 = new TextBox();
            if (o框样式 != null) 名框.Style = o框样式;
            名框.Height = 28;
            名框.Margin = new Thickness(0, 0, 6, 0);
            名框.Text = o.s名称;

            TextBox 价框 = new TextBox();
            if (o框样式 != null) 价框.Style = o框样式;
            价框.Height = 28;
            价框.Text = DpCostCalc.输入文本(Math.Max(0, n单价));

            TextBlock 单位 = new TextBlock();
            单位.Text = "元/只";
            单位.Style = 根.FindResource("HintText") as Style;
            单位.VerticalAlignment = VerticalAlignment.Center;

            Button 删按钮 = new Button();
            删按钮.Content = "×";
            if (o链样式 != null) 删按钮.Style = o链样式;
            删按钮.Width = 24;
            删按钮.Height = 26;
            删按钮.Foreground = 刷("#9AA9BA");
            删按钮.ToolTip = "删除这道工序";

            Grid.SetColumn(名框, 0);
            Grid.SetColumn(价框, 1);
            Grid.SetColumn(单位, 2);
            Grid.SetColumn(删按钮, 3);
            行.Children.Add(名框);
            行.Children.Add(价框);
            行.Children.Add(单位);
            行.Children.Add(删按钮);

            工序行 行记录 = new 工序行();
            行记录.o = o;
            行记录.名称框 = 名框;
            行记录.单价框 = 价框;
            行记录.根 = 行;
            l工序行.Add(行记录);

            名框.TextChanged += delegate
            {
                if (b初始化中) return;
                行记录.o.s名称 = 名框.Text ?? "";
            };
            价框.TextChanged += delegate
            {
                if (b初始化中) return;
                double n; bool b可解析 = DpCostCalc.试取数(价框.Text, out n);
                bool b有效;
                if (string.IsNullOrWhiteSpace(价框.Text)) { 价框.BorderBrush = o正常边框; n = 0; b有效 = true; }
                else
                {
                    // 二道工序负单价会把成本冲减成负数，按无效输入处理（标红并按 0 计）。
                    b有效 = b可解析 && n >= 0;
                    价框.BorderBrush = b有效 ? o正常边框 : o错误边框;
                }
                行记录.o.n单价 = b有效 ? Math.Max(0, n) : 0;
                刷新计算();
            };
            删按钮.Click += delegate
            {
                l工序行.Remove(行记录);
                ProcessPanel.Children.Remove(行);
                刷新计算();
            };

            ProcessPanel.Children.Add(行);
            if (b聚焦) 名框.Focus();
        }

        // ---- 计算 / 展示 ----

        double 读框(TextBox 框)
        {
            string s = 框.Text;
            if (string.IsNullOrWhiteSpace(s)) { 框.BorderBrush = o正常边框; return 0; }
            double n;
            if (DpCostCalc.试取数(s, out n))
            {
                框.BorderBrush = o正常边框;
                return n;
            }
            框.BorderBrush = o错误边框;
            return 0;
        }

        double 读组合框(ComboBox 框)
        {
            if (框 == null) return 0;
            string s = 框.Text;
            if (string.IsNullOrWhiteSpace(s)) { 框.BorderBrush = o正常边框; return 0; }
            double n;
            if (DpCostCalc.试取数(s, out n))
            {
                框.BorderBrush = o正常边框;
                return n;
            }
            框.BorderBrush = o错误边框;
            return 0;
        }

        DpCostInput 收集输入(out DpCostMaterial o材料)
        {
            o材料 = 当前材料();
            DpCostInput o = new DpCostInput();
            o.s材料名称 = o材料 != null ? o材料.s名称 : "";
            o.n材料单价 = 读框(PriceBox);
            o.n材料密度 = o材料 != null ? o材料.n密度 : 0;
            double n直输入 = 读框(DiaBox);
            o.n直径 = n直输入 > 0 ? DpCostCalc.规整棒料直径(n直输入, 3) : n直输入;
            o.n零件长度 = 读框(LenBox);
            o.n刀宽 = 读框(KerfBox);
            o.n净重 = 读框(WeightBox);
            o.n总量 = 读框(TotalBox);
            o.n料棒长度 = 读框(BarLenBox);
            o.n料尾长度 = 读框(TailBox);
            o.n损耗率 = 读框(LossBox);
            o.n废料系数 = 读框(ScrapFactorBox);
            o.n速度 = 读框(SpeedBox);
            o.n工时价 = 读框(RateBox);
            o.n每天时长 = 读框(HoursBox);
            o.a工序 = new List<DpCostProcess>();
            for (int i = 0; i < l工序行.Count; i++)
            {
                DpCostProcess p = l工序行[i].o;
                if (p != null) o.a工序.Add(p);
            }
            o.b电镀启用 = PlatingEnableBox.IsChecked == true;
            o.s电镀名称 = 当前镀种文本();
            int i电镀计 = PlatingModeBox.SelectedIndex;
            if (i电镀计 < 0 || i电镀计 > 2) i电镀计 = 0;
            o.i电镀计价 = i电镀计;
            o.n电镀单价 = 读框(PlatingPriceBox);
            o.n电镀厚度 = 读组合框(PlatingThicknessBox);
            o.n电镀加工费 = 读框(PlatingProcessBox);
            o.n电镀损耗 = 读框(PlatingLossBox);
            o.n电镀面积 = 读框(PlatingAreaBox);
            o.n电镀最低消费 = 读框(PlatingMinBox);
            o.n电镀挂具费 = 读框(PlatingRackBox);
            return o;
        }

        void 刷新计算()
        {
            if (b初始化中 || o数据 == null) return;
            DpCostMaterial m;
            DpCostInput o输入 = 收集输入(out m);
            DpCostResult r = DpCostCalc.计算(o输入);

            UnitCostText.Text = DpCostCalc.数(r.n单价, 4);
            TotalCostText.Text = "¥ " + DpCostCalc.数(r.n总价, 2);
            TotalQtyText.Text = " / " + DpCostCalc.数(Math.Max(0, o输入.n总量), 0) + " 只";
            MachiningCostTotalText.Text = DpCostCalc.数(r.n单件加工 + r.n工序合计, 4);
            PlatingCostTotalText.Text = DpCostCalc.数(r.n单件电镀, 4);
            MatCostText.Text = DpCostCalc.数(r.n单件材料, 4);
            MachCostText.Text = DpCostCalc.数(r.n单件加工, 4);
            ScrapCostText.Text = "−" + DpCostCalc.数(Math.Abs(r.n单件废料), 4);
            ProcessCostText.Text = "+" + DpCostCalc.数(r.n工序合计, 4);
            ProcessSumText.Text = "合计 " + DpCostCalc.数(r.n工序合计, 4) + " 元/只";
            PlatingCostText.Text = "+" + DpCostCalc.数(r.n单件电镀, 4);
            PlatingSumText.Text = "计入 " + DpCostCalc.数(r.n单件电镀, 4) + " 元/只";
            更新电镀提示(o输入, r);
            ScrapPriceText.Text = DpCostCalc.数(r.n废料单价, 2);
            KerfHint.Text = "下料长度 " + DpCostCalc.数(r.n下料长度, 2) + " mm（零件 " + DpCostCalc.数(o输入.n零件长度, 2)
                + " + 刀宽 " + DpCostCalc.数(o输入.n刀宽, 2) + "）";

            if (o输入.n直径 > 0)
            {
                int i类 = DpCostCalc.棒料档位(o输入.n直径);
                string s棒 = "棒料：";
                if (!b直径手动 && n自动直径原始 > 0 && Math.Abs(n自动直径原始 - o输入.n直径) > 1e-9)
                    s棒 += "图纸外径 Ø" + DpCostCalc.输入文本(Math.Round(n自动直径原始, 3)) + " → 按" + DpCostCalc.棒料圆整名(i直径档位) + "向上取整 ";
                s棒 += "Ø" + DpCostCalc.输入文本(o输入.n直径) + " mm（" + DpCostCalc.棒料档位名(i类) + (b直径手动 ? "，手动" : "") + "）";
                if (i类 == 3) s棒 += " · 0.1 档需定制采购";
                DiaStockHint.Text = s棒;
            }
            else
            {
                DiaStockHint.Text = "棒料：请填写直径（整数最常见，0.5 档其次，0.1 档需定制）";
            }

            StringBuilder sb = new StringBuilder();
            加细节(sb, "截面积", DpCostCalc.数(r.n截面积, 4) + " mm²");
            加细节(sb, "料棒段重量", DpCostCalc.数(r.n段重量, 4) + " g");
            加细节(sb, "单根料棒重量", DpCostCalc.数(r.n棒重量, 2) + " g");
            加细节(sb, "单根料棒单价", DpCostCalc.数(r.n棒单价, 4) + " 元");
            加细节(sb, "单根产量", DpCostCalc.数(r.n单根产量, 2) + " 只");
            加细节(sb, "所需根数", DpCostCalc.数(r.n所需根数, 2) + " 根");
            if (r.n整根采购根数 > 0)
                加细节(sb, "整根采购参考", "理论 " + DpCostCalc.数(r.n所需根数, 2) + " 根 → 取整 " + DpCostCalc.数(r.n整根采购根数, 0)
                    + " 根，整根摊薄单件材料 " + DpCostCalc.数(r.n整根单件材料, 4) + " 元/只（仅参考，不改单只成本口径）");
            加细节(sb, "料棒总成本", DpCostCalc.数(r.n棒总成本, 2) + " 元");
            加细节(sb, "废料单价", DpCostCalc.数(r.n废料单价, 2) + " 元/kg");
            加细节(sb, "废料占比", DpCostCalc.数(r.n废料占比 * 100, 1) + " %");
            加细节(sb, "单件废料重量", DpCostCalc.数(r.n废料重量, 4) + " g");
            加细节(sb, "加工工时", DpCostCalc.数(r.n加工小时, 2) + " h");
            加细节(sb, "加工工期", DpCostCalc.数(r.n加工天数, 2) + " 天");
            加细节(sb, "日产量", DpCostCalc.数(r.n日产量, 0) + " 只");
            加细节(sb, "单件废料价值", DpCostCalc.数(r.n单件废料, 4) + " 元");
            加细节(sb, "加工成本", DpCostCalc.数(r.n单件加工 + r.n工序合计, 4) + " 元/只（车削 "
                + DpCostCalc.数(r.n单件加工, 4) + " + 二道工序 " + DpCostCalc.数(r.n工序合计, 4) + "）");
            加细节(sb, "电镀成本", DpCostCalc.数(r.n单件电镀, 4) + " 元/只");
            if (o输入.b电镀启用)
            {
                string s镀名 = string.IsNullOrWhiteSpace(o输入.s电镀名称) ? "电镀" : o输入.s电镀名称.Trim();
                加细节(sb, "电镀", s镀名 + " · " + DpCostCalc.电镀方式名(o输入.i电镀计价));
                加细节(sb, "电镀单价", DpCostCalc.数(o输入.n电镀单价, 3) + " " + DpCostCalc.电镀单位名(o输入.i电镀计价));
                if (o输入.i电镀计价 == 1)
                {
                    加细节(sb, "电镀面积", DpCostCalc.面积文本(o输入.n电镀面积) + " dm²" + (b电镀面积手动 ? "（手动）" : "（自动）"));
                    加细节(sb, "镀层厚度", DpCostCalc.输入文本(当前电镀厚度()) + " μm");
                    加细节(sb, "电镀加工费", DpCostCalc.数(当前电镀加工费(), 2) + " 元/dm²");
                    加细节(sb, "电镀损耗系数", DpCostCalc.输入文本(当前电镀损耗()));
                    DpCostPlating 镀细 = 当前镀种行情();
                    DpCostMarketQuote 行情细 = 当前镀种金属行情();
                    if (镀细 != null && 行情细 != null)
                        加细节(sb, "镀种行情", 行情细.s显示名 + " " + 行情细.s价格显示
                            + (b电镀单价随行情 ? "（自动算单价）" : "（当前手填单价）"));
                    else
                        加细节(sb, "电镀单价来源", b电镀单价随行情 ? "镀种行情（缺行情）" : "手动");
                }
                加细节(sb, "单件电镀裸费", DpCostCalc.数(r.n电镀裸费, 4) + " 元");
                加细节(sb, "电镀批量费用", DpCostCalc.数(r.n电镀批量, 2) + " 元/批（最低消费 "
                    + DpCostCalc.数(Math.Max(0, o输入.n电镀最低消费), 2) + "，挂具/开缸 " + DpCostCalc.数(Math.Max(0, o输入.n电镀挂具费), 2) + "）");
                加细节(sb, "单件电镀", DpCostCalc.数(r.n单件电镀, 4) + " 元");
            }
            else
            {
                加细节(sb, "电镀", "未启用");
            }
            DetailText.Text = sb.ToString().TrimEnd();

            // 提示
            StringBuilder warn = new StringBuilder();
            string s输入错 = 输入无效提示();
            if (s输入错.Length > 0)
                AppendLine(warn, s输入错);
            if (o取数 != null && o取数.b成功)
            {
                if (o取数.b已做回转校验 && !o取数.b是纯回转体)
                {
                    string s回转 = string.IsNullOrWhiteSpace(o取数.s回转提示)
                        ? "检测到非纯回转体（折弯/多轴/扁位等），未自动填入外径与零件长度；如确认按车制毛坯估算，请手动填写后再计算（折弯/多向加工未计入）。"
                        : o取数.s回转提示;
                    AppendLine(warn, s回转);
                }
                else if (o取数.b已做回转校验 && o取数.b是纯回转体 && !string.IsNullOrWhiteSpace(o取数.s回转备注))
                {
                    AppendLine(warn, o取数.s回转备注);
                }
                else if (o取数.b非回转体提示)
                {
                    AppendLine(warn, "自动判断可能为非回转体或轴向未对齐（包围盒三向不等，或体积明显大于同尺寸圆柱），请确认料棒外径是否按最大回转直径填写、长度是否准确。");
                }
            }
            if (o取数 != null && o取数.b成功 && o取数.n模型质量g > 0 && o输入.n净重 > 0)
            {
                double n差 = Math.Abs(o输入.n净重 - o取数.n模型质量g) / o取数.n模型质量g;
                if (n差 > 0.05)
                    AppendLine(warn, "按材料库密度换算净重 " + DpCostCalc.数(o输入.n净重, 4) + " g 与模型质量 "
                        + DpCostCalc.数(o取数.n模型质量g, 4) + " g 相差 " + DpCostCalc.数(n差 * 100, 0)
                        + "%，请确认模型材质或密度。");
            }
            if (r.n段重量 > 0 && o输入.n净重 > r.n段重量)
                AppendLine(warn, "零件净重超过料棒段重量，请检查直径、长度、刀宽与密度。");
            if (r.n段重量 <= 0)
                AppendLine(warn, "料棒直径、零件长度或材料密度为 0，材料成本按 0 计算，请检查输入。");
            if (o输入.n料棒长度 <= 0)
                AppendLine(warn, "料棒长度为 0：单根产量为 0，材料成本按 0 计算。");
            else if (o输入.n料尾长度 >= o输入.n料棒长度)
                AppendLine(warn, "料尾长度不小于料棒长度：扣除料尾后单根产量为 0，材料成本按 0 计算，请检查料棒/料尾长度。");
            else if (r.n下料长度 > 0 && (o输入.n料棒长度 - o输入.n料尾长度) < r.n下料长度)
                AppendLine(warn, "料棒扣除料尾后不足一件下料长度（单根产量不足 1 只），请确认料棒/料尾/下料长度。");
            if (o输入.n直径 > 0 && DpCostCalc.棒料档位(o输入.n直径) == 3)
                AppendLine(warn, "棒料 Ø" + DpCostCalc.输入文本(o输入.n直径) + " mm 属 0.1 档（非整数 / 0.5 档），通常需要定制采购，请按实际定制价确认材料单价与交期。");
            if (o输入.b电镀启用 && o输入.i电镀计价 == 1 && o输入.n电镀面积 <= 0)
                AppendLine(warn, "电镀按面积计价，但电镀面积为 0：模型未读到表面积或未填写，请手动填写电镀面积（dm²）。");
            if (o输入.b电镀启用 && o输入.i电镀计价 == 0 && o输入.n净重 <= 0)
                AppendLine(warn, "电镀按重量计价，但零件净重为 0，电镀成本按 0 计算，请填写净重。");
            if (o输入.b电镀启用 && o输入.i电镀计价 == 1 && b电镀单价随行情 && 当前镀种金属行情() == null)
            {
                PlatingPriceBox.BorderBrush = o错误边框;
                DpCostPlating p无行情 = 当前镀种行情();
                string s无行情原因 = "暂无期货行情缓存";
                if (p无行情 == null || string.IsNullOrWhiteSpace(p无行情.s行情品种)) s无行情原因 = "未配置行情品种";
                else if (string.IsNullOrEmpty(DpCostMarket.查走势代码(p无行情.s行情品种))) s无行情原因 = "暂无公开期货行情（无对应期货连续合约）";
                AppendLine(warn, "电镀单价设为按镀种行情自动计算，但当前镀种「" + (string.IsNullOrWhiteSpace(o输入.s电镀名称) ? "电镀" : o输入.s电镀名称.Trim())
                    + "」" + s无行情原因 + "：已清空电镀单价（不会沿用上一镀种价格），请点「刷新行情」，或在参数窗检查行情品种，也可手改单价。");
            }
            if (o输入.n电镀厚度 < 0) PlatingThicknessBox.BorderBrush = o错误边框;
            if (o输入.n电镀加工费 < 0) PlatingProcessBox.BorderBrush = o错误边框;
            if (o输入.n电镀损耗 < 0) PlatingLossBox.BorderBrush = o错误边框;
            if (o输入.b电镀启用 && o输入.i电镀计价 == 1 && 当前电镀厚度() <= 0)
                AppendLine(warn, "电镀厚度为 0：按面积+镀种行情算单价时金属成本为 0，请填写镀层厚度（μm）。");
            if (o输入.b电镀启用 && o输入.n电镀单价 <= 0 && o输入.n电镀最低消费 <= 0 && o输入.n电镀挂具费 <= 0)
                AppendLine(warn, "已启用「" + (string.IsNullOrWhiteSpace(o输入.s电镀名称) ? "电镀" : o输入.s电镀名称.Trim()) + "」，但电镀单价为 0，电镀成本按 0 计算。");
            string s警告 = warn.ToString().TrimEnd();
            ResultWarningText.Text = s警告;
            ResultWarningText.Visibility = s警告.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            更新标签();
        }

        void 更新电镀提示(DpCostInput o, DpCostResult r)
        {
            if (PlatingHintText == null) return;
            if (!o.b电镀启用)
            {
                PlatingHintText.Text = "未启用；勾选「启用」并设置镀种与单价后计入单只成本。";
                return;
            }
            string s名 = string.IsNullOrWhiteSpace(o.s电镀名称) ? "电镀" : o.s电镀名称.Trim();
            string s;
            if (o.i电镀计价 == 1)
            {
                s = s名 + "：按面积 " + DpCostCalc.面积文本(o.n电镀面积) + " dm² × " + DpCostCalc.数(o.n电镀单价, 3)
                    + " 元/dm² = 裸费 " + DpCostCalc.数(r.n电镀裸费, 4) + " 元/只";
                double n厚 = 当前电镀厚度();
                double n加 = 当前电镀加工费();
                double n损 = 当前电镀损耗();
                if (n厚 > 0)
                {
                    s += "（厚 " + DpCostCalc.输入文本(n厚) + " μm";
                    DpCostPlating 镀 = 当前镀种行情();
                    DpCostMarketQuote q = 当前镀种金属行情();
                    if (b电镀单价随行情 && 镀 != null && q != null)
                    {
                        double n金属 = DpCostCalc.镀层材料成本(q.n元每公斤, 镀.n密度, n厚, n损);
                        s += "，金属 " + DpCostCalc.数(n金属, 2) + " + 加工 " + DpCostCalc.数(n加, 2)
                            + "，行情 " + q.s品种 + " " + q.s价格显示 + "，损耗×" + DpCostCalc.输入文本(n损);
                    }
                    else if (n加 > 0 || Math.Abs(n损 - 1) > 1e-9)
                    {
                        s += "，加工费 " + DpCostCalc.数(n加, 2) + " 元/dm²" + (Math.Abs(n损 - 1) > 1e-9 ? "，损耗×" + DpCostCalc.输入文本(n损) : "");
                    }
                    s += "）";
                }
            }
            else if (o.i电镀计价 == 2)
                s = s名 + "：按件 " + DpCostCalc.数(o.n电镀单价, 2) + " 元/只 = 裸费 " + DpCostCalc.数(r.n电镀裸费, 4) + " 元/只";
            else
                s = s名 + "：按净重 " + DpCostCalc.数(o.n净重, 4) + " g × " + DpCostCalc.数(o.n电镀单价, 2)
                    + " 元/kg = 裸费 " + DpCostCalc.数(r.n电镀裸费, 4) + " 元/只";
            if (o.n总量 > 0)
            {
                if (o.n电镀最低消费 > 0 || o.n电镀挂具费 > 0)
                    s += "；批量 max(裸费×" + DpCostCalc.数(o.n总量, 0) + ", 最低 " + DpCostCalc.数(Math.Max(0, o.n电镀最低消费), 2)
                        + ") + 挂具 " + DpCostCalc.数(Math.Max(0, o.n电镀挂具费), 2) + " = " + DpCostCalc.数(r.n电镀批量, 2)
                        + " 元/批 → 单件 " + DpCostCalc.数(r.n单件电镀, 4) + " 元";
                else
                    s += "；单件电镀 " + DpCostCalc.数(r.n单件电镀, 4) + " 元";
            }
            else
            {
                s += "；总量为 0，仅按单件裸费显示";
            }
            PlatingHintText.Text = s;
        }

        static void 加细节(StringBuilder sb, string s名, string s值)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(s名).Append("：").Append(s值);
        }

        static void AppendLine(StringBuilder sb, string s)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(s);
        }

        void 更新标签()
        {
            double n直标签 = 读值(DiaBox);
            if (n直标签 > 0)
            {
                int i类 = DpCostCalc.棒料档位(n直标签);
                设标签(DiaTag, DpCostCalc.棒料档位名(i类), i类 == 3 ? 1 : 0);
                string s说明 = b直径手动
                    ? "手动填写棒料直径"
                    : (n自动直径原始 > 0
                        ? "自动读取图纸外径 Ø" + DpCostCalc.输入文本(Math.Round(n自动直径原始, 3)) + " mm，按「" + DpCostCalc.棒料圆整名(i直径档位) + "」档向上取整"
                        : "图纸未取到外径，按「" + DpCostCalc.棒料圆整名(i直径档位) + "」档");
                s说明 += "，棒料取 Ø" + DpCostCalc.输入文本(n直标签) + " mm（" + DpCostCalc.棒料档位名(i类) + "）";
                if (i类 == 3) s说明 += "；0.1 mm 档通常需定制采购";
                DiaTag.ToolTip = s说明;
                DiaBox.ToolTip = s说明;
            }
            else
            {
                设标签(DiaTag, "待填", 2);
                DiaTag.ToolTip = "请填写棒料直径：整数最常见，0.5 档其次，0.1 档需定制";
            }
            设标签(LenTag, b长度手动 ? "手动" : (读值(LenBox) > 0 ? "自动" : "待填"), b长度手动 ? 1 : (读值(LenBox) > 0 ? 0 : 2));
            设标签(WeightTag, b净重手动 ? "手动" : (读值(WeightBox) > 0 ? "自动" : "待填"), b净重手动 ? 1 : (读值(WeightBox) > 0 ? 0 : 2));
            int i价类型;
            string s价;
            string s价原 = (PriceBox.Text ?? "").Trim();
            double n价读;
            bool b价可解析 = DpCostCalc.试取数(s价原, out n价读);
            if (s价原.Length == 0 || (b价可解析 && n价读 <= 0))
            { s价 = "待填"; i价类型 = 2; }
            else if (!b价可解析) { s价 = "无效"; i价类型 = 1; }
            else if (b单价手动) { s价 = "手动"; i价类型 = 1; }
            else if (o大盘 != null && o大盘.b成功) { s价 = "大盘价"; i价类型 = 0; }
            else { s价 = "库价"; i价类型 = 2; }
            设标签(PriceTag, s价, i价类型);

            if (PlatingAreaTag != null)
            {
                double n面 = 读值(PlatingAreaBox);
                double n自动面 = (o取数 != null && o取数.b成功 && o取数.n表面积dm2 > 0) ? o取数.n表面积dm2 : 0;
                if (b电镀面积手动)
                {
                    设标签(PlatingAreaTag, "手动", 1);
                    PlatingAreaTag.ToolTip = "手动填写的电镀面积（dm²）";
                }
                else if (n面 > 0)
                {
                    设标签(PlatingAreaTag, "自动", 0);
                    PlatingAreaTag.ToolTip = "自动读取模型表面积 " + DpCostCalc.面积文本(n自动面) + " dm²，可手改";
                }
                else
                {
                    设标签(PlatingAreaTag, "待填", 2);
                    PlatingAreaTag.ToolTip = "未读取到模型表面积；按面积计价时请手动填写电镀面积（dm²）";
                }
            }
            if (PlatingPriceTag != null)
            {
                int i镀价计 = PlatingModeBox != null ? PlatingModeBox.SelectedIndex : 0;
                bool b镀行情 = i镀价计 == 1 && b电镀单价随行情;
                if (b镀行情)
                {
                    if (当前镀种金属行情() != null) { 设标签(PlatingPriceTag, "行情", 0); PlatingPriceTag.ToolTip = "单价由当前镀种金属行情（期货连续最新收盘价/本地缓存）× 厚度 + 加工费自动算出；手改单价会切回手动"; }
                    else { 设标签(PlatingPriceTag, "缺行情", 2); PlatingPriceTag.ToolTip = "当前镀种暂无行情（点「刷新行情」抓取期货日线缓存），可手改单价"; }
                }
                else if (读值(PlatingPriceBox) <= 0)
                {
                    设标签(PlatingPriceTag, "待填", 2);
                    PlatingPriceTag.ToolTip = "电镀单价未填写；按面积计价时可点「用镀种行情」自动算，或手填单价";
                }
                else
                {
                    设标签(PlatingPriceTag, "手动", 1);
                    PlatingPriceTag.ToolTip = i镀价计 == 1 ? "手动填写的电镀单价；点「用镀种行情」可按行情×厚度自动算" : "按重量/按件计价的电镀单价（手填）";
                }
            }
            if (PlatingMarketText != null) 更新镀种行情显示();
        }

        static double 读值(TextBox 框)
        {
            double n;
            if (DpCostCalc.试取数(框.Text, out n)) return n;
            return 0;
        }

        // 主窗数值校验：非空但解析失败的框在输入时已标红，同时把字段名集中写进结果区警告。
        string 输入无效提示()
        {
            List<string> l错 = new List<string>();
            收集无效框(l错, "材料单价", PriceBox);
            收集无效框(l错, "棒料直径", DiaBox);
            收集无效框(l错, "零件长度", LenBox);
            收集无效框(l错, "刀宽余量", KerfBox);
            收集无效框(l错, "单件毛重", WeightBox);
            收集无效框(l错, "总量", TotalBox);
            收集无效框(l错, "料棒长度", BarLenBox);
            收集无效框(l错, "料尾长度", TailBox);
            收集无效框(l错, "废料损耗率", LossBox);
            收集无效框(l错, "废料折算系数", ScrapFactorBox);
            收集无效框(l错, "加工速度", SpeedBox);
            收集无效框(l错, "工时价", RateBox);
            收集无效框(l错, "每天时长", HoursBox);
            收集无效框(l错, "电镀单价", PlatingPriceBox);
            收集无效框(l错, "电镀最低消费", PlatingMinBox);
            收集无效框(l错, "电镀挂具/开缸费", PlatingRackBox);
            收集无效框(l错, "电镀面积", PlatingAreaBox);
            收集无效框(l错, "电镀加工费", PlatingProcessBox);
            收集无效框(l错, "电镀损耗系数", PlatingLossBox);
            收集组合无效框(l错, "电镀厚度", PlatingThicknessBox);
            收集负值框(l错, "电镀加工费", PlatingProcessBox);
            收集负值框(l错, "电镀损耗系数", PlatingLossBox);
            收集组合负值框(l错, "电镀厚度", PlatingThicknessBox);
            for (int i = 0; i < l工序行.Count; i++)
            {
                工序行 行 = l工序行[i];
                string s名 = (行.名称框.Text ?? "").Trim();
                string s工序项 = "工序" + (s名.Length > 0 ? "「" + s名 + "」" : "") + "单价";
                string s工序值 = (行.单价框.Text ?? "").Trim();
                if (s工序值.Length == 0) continue;
                double n工序价;
                if (!DpCostCalc.试取数(s工序值, out n工序价)) l错.Add(s工序项);
                else if (n工序价 < 0) l错.Add(s工序项 + "不能为负");
            }
            if (l错.Count == 0) return "";
            return "以下输入不是有效数字或为负数，已按 0 处理（请改用英文小数点，如 1.5）：" + string.Join("、", l错.ToArray());
        }

        static void 收集组合无效框(List<string> l错, string s名, ComboBox 框)
        {
            if (框 == null) return;
            string s = (框.Text ?? "").Trim();
            if (s.Length == 0) return;
            double n;
            if (!DpCostCalc.试取数(s, out n)) l错.Add(s名);
        }

        static void 收集负值框(List<string> l错, string s名, TextBox 框)
        {
            if (框 == null) return;
            string s = (框.Text ?? "").Trim();
            if (s.Length == 0) return;
            double n;
            if (DpCostCalc.试取数(s, out n) && n < 0) l错.Add(s名 + "不能为负");
        }

        static void 收集组合负值框(List<string> l错, string s名, ComboBox 框)
        {
            if (框 == null) return;
            string s = (框.Text ?? "").Trim();
            if (s.Length == 0) return;
            double n;
            if (DpCostCalc.试取数(s, out n) && n < 0) l错.Add(s名 + "不能为负");
        }

        static void 收集无效框(List<string> l错, string s名, TextBox 框)
        {
            if (框 == null) return;
            string s = (框.Text ?? "").Trim();
            if (s.Length == 0) return;
            double n;
            if (!DpCostCalc.试取数(s, out n)) l错.Add(s名);
        }

        static void 设标签(TextBlock 标签, string s文本, int i类型)
        {
            if (标签 == null) return;
            标签.Text = s文本;
            if (i类型 == 0) { 标签.Foreground = 刷("#2A68B7"); 标签.Background = 刷("#EAF2FF"); }
            else if (i类型 == 1) { 标签.Foreground = 刷("#A36A14"); 标签.Background = 刷("#FBF1DF"); }
            else { 标签.Foreground = 刷("#7C8FA6"); 标签.Background = 刷("#EEF2F7"); }
        }

        static SolidColorBrush 刷(string s十六进制)
        {
            Color c = (Color)ColorConverter.ConvertFromString(s十六进制);
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        static string 空替(string s, string s缺省)
        {
            return string.IsNullOrWhiteSpace(s) ? s缺省 : s.Trim();
        }

        static string 短时间(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            DateTime t;
            if (DateTime.TryParse(s.Trim(), out t))
                return t.ToString("MM-dd HH:mm");
            return s.Trim();
        }

        // ---- 行情走势 / 大盘价 ----

        void 打开走势窗(string s对象名, string s行情品种, string s类别)
        {
            try
            {
                using (DpWpfCostTrendWindow 走势窗 = new DpWpfCostTrendWindow(
                    s对象名 ?? "", s行情品种 ?? "", 窗, s类别 ?? "材料", o数据))
                {
                    走势窗.ShowDialog();
                }
                // 走势窗抓取的新合约可能刚写入共享缓存；镀种按行情自动算单价时同步重算。
                if (b电镀单价随行情 && PlatingModeBox.SelectedIndex == 1) 应用镀种行情价(false);
                更新大盘显示();
                更新镀种行情显示();
                更新电镀可用状态();
                更新标签();
                刷新计算();
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "打开价格走势窗口失败：" + ex.Message;
            }
        }

        void 异步刷新大盘价()
        {
            if (b大盘抓取中) return;
            b大盘抓取中 = true;
            更新大盘显示();
            更新镀种行情显示();
            更新电镀可用状态();
            RefreshMarketButton.IsEnabled = false;
            List<DpCostPlating> l镀 = new List<DpCostPlating>();
            if (o数据 != null && o数据.a镀种库 != null) l镀.AddRange(o数据.a镀种库);
            try
            {
                Task.Factory.StartNew(delegate
                {
                    行情刷新结果 r = new 行情刷新结果();
                    try { r.o材料 = DpCostMarket.抓全部(6000); }
                    catch (Exception ex)
                    {
                        r.o材料 = new DpCostMarketBatch();
                        r.o材料.s错误 = ex.Message;
                    }
                    try { r.o镀种 = DpCostMarket.抓镀种走势(l镀, 30, 6000); }
                    catch (Exception ex)
                    {
                        r.o镀种 = new DpCostTrendFetchBatch();
                        r.o镀种.s错误 = ex.Message;
                    }
                    try
                    {
                        Window o窗 = 窗;
                        if (o窗 != null) o窗.Dispatcher.BeginInvoke(new Action(delegate { 大盘已返回(r); }));
                    }
                    catch { }
                });
            }
            catch (Exception ex)
            {
                b大盘抓取中 = false;
                RefreshMarketButton.IsEnabled = true;
                更新电镀可用状态();
                更新镀种行情显示();
                FooterStatusText.Text = "行情刷新失败：" + ex.Message;
            }
        }

        void 大盘已返回(行情刷新结果 r)
        {
            b大盘抓取中 = false;
            RefreshMarketButton.IsEnabled = true;
            if (b已关窗 || o数据 == null) return;
            DpCostMarketBatch o批次 = r != null ? r.o材料 : null;
            DpCostTrendFetchBatch o镀批 = r != null ? r.o镀种 : null;
            bool b材料成功 = o批次 != null && o批次.b成功 && o批次.a报价 != null && o批次.a报价.Count > 0;
            bool b镀成功 = o镀批 != null && o镀批.d序列 != null && o镀批.d序列.Count > 0;

            if (b材料成功) DpCostMarket.写入缓存(o数据.o大盘价, o批次);
            if (b镀成功)
            {
                if (o数据.d走势缓存 == null)
                    o数据.d走势缓存 = new Dictionary<string, DpCostTrendSeries>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, DpCostTrendSeries> kv in o镀批.d序列)
                {
                    if (kv.Value == null || kv.Value.a点 == null || kv.Value.a点.Count == 0) continue;
                    DpCostTrendSeries c = DpCostMarket.克隆走势(kv.Value, 30);
                    c.b来自缓存 = false;
                    o数据.d走势缓存[kv.Key] = c;
                }
            }
            if (b材料成功 || b镀成功) DpCostStore.保存(o数据);

            o大盘 = 当前材料行情();
            if (!b初始化中 && b材料成功 && !b单价手动) 应用大盘价();
            bool b镀重算 = false;
            if (!b初始化中 && b电镀单价随行情 && PlatingModeBox.SelectedIndex == 1)
                b镀重算 = 应用镀种行情价(false);

            string s错 = "";
            if (o批次 != null && !b材料成功 && !string.IsNullOrEmpty(o批次.s错误))
                s错 = "材料：" + o批次.s错误;
            if (o镀批 != null && o镀批.n请求 > 0 && o镀批.n成功 < o镀批.n请求)
            {
                string s镀错 = string.IsNullOrEmpty(o镀批.s错误)
                    ? ("成功 " + o镀批.n成功 + "/" + o镀批.n请求)
                    : o镀批.s错误;
                if (s镀错.Length > 110) s镀错 = s镀错.Substring(0, 110) + "…";
                if (s错.Length > 0) s错 += "；";
                s错 += "镀种：" + s镀错;
            }

            if (b材料成功 || b镀成功)
            {
                List<string> l状态 = new List<string>();
                if (b材料成功)
                {
                    DpCostMaterial m = 当前材料();
                    string s当前 = (m != null && o大盘 != null && o大盘.b成功)
                        ? "已套用「" + m.s名称 + "」大盘价 " + DpCostCalc.数(o大盘.n元每公斤, 2) + " 元/kg"
                        : "当前材料暂无对应行情";
                    if (m != null && string.IsNullOrWhiteSpace(m.s行情品种)) s当前 = "当前材料未配置行情品种";
                    l状态.Add("已刷新 " + o批次.a报价.Count + " 条材料行情，" + s当前
                        + (b单价手动 ? "（当前材料单价为手动，未覆盖）" : ""));
                }
                else if (o批次 != null)
                {
                    l状态.Add("材料行情未刷新" + (o大盘 != null && o大盘.b成功 ? "（继续用本地缓存）" : ""));
                }
                if (b镀成功)
                {
                    DpCostPlating p镀 = 当前镀种行情();
                    DpCostMarketQuote q镀 = 当前镀种金属行情();
                    string s镀 = "已更新 " + o镀批.n成功 + " 个镀种期货走势" + (o镀批.n请求 > o镀批.n成功 ? "（部分失败保留缓存）" : "");
                    if (p镀 != null && q镀 != null && q镀.b成功)
                        s镀 += "；" + p镀.s名称 + "行情 " + q镀.s价格显示
                            + (b镀重算 ? "（已重算单价 " + DpCostCalc.数(读值(PlatingPriceBox), 3) + " 元/dm²）" : "");
                    l状态.Add(s镀);
                }
                else if (o镀批 != null && o镀批.n请求 > 0)
                {
                    DpCostPlating p镀 = 当前镀种行情();
                    DpCostMarketQuote q镀 = 当前镀种金属行情();
                    l状态.Add("镀种走势未刷新" + (p镀 != null && q镀 != null && q镀.b成功 ? "（继续用本地缓存）" : ""));
                }
                string s页脚 = string.Join("；", l状态.ToArray());
                if (s错.Length > 0) s页脚 += "；部分失败：" + s错;
                FooterStatusText.Text = s页脚;
            }
            else
            {
                string s全部错 = s错.Length > 0 ? s错 : "网络不可用";
                bool b有材料缓存 = o大盘 != null && o大盘.b成功;
                DpCostPlating p镀 = 当前镀种行情();
                DpCostMarketQuote q镀 = 当前镀种金属行情();
                bool b有镀缓存 = p镀 != null && q镀 != null && q镀.b成功;
                if (!b有材料缓存 && !b有镀缓存)
                    FooterStatusText.Text = "行情获取失败（" + s全部错 + "），可直接手改材料单价/电镀单价";
                else
                {
                    string s说明材 = "", s说明镀 = "";
                    bool b材旧 = false, b镀旧 = false;
                    if (b有材料缓存) b材旧 = DpCostMarket.缓存过期(o大盘.s抓取时间, DateTime.Now, out s说明材);
                    if (b有镀缓存) b镀旧 = DpCostMarket.缓存过期(q镀.s抓取时间, DateTime.Now, out s说明镀);
                    bool b过期 = b材旧 || b镀旧;
                    string s缓存说明 = b材旧 ? s说明材 : (b镀旧 ? s说明镀 : (!string.IsNullOrEmpty(s说明材) ? s说明材 : s说明镀));
                    if (b过期)
                        FooterStatusText.Text = "行情刷新失败（" + s全部错 + "），继续使用上次缓存：" + s缓存说明 + "；可稍后点「刷新行情」重试";
                    else
                        FooterStatusText.Text = "行情刷新失败（" + s全部错 + "），继续使用上次缓存（" + s缓存说明 + "）";
                }
            }
            更新大盘显示();
            更新镀种行情显示();
            更新电镀可用状态();
            更新标签();
            刷新计算();
        }

        // ---- 设置 / 记忆 / 关闭 ----

        void 打开参数窗()
        {
            try
            {
                保存记忆();
                using (DpWpfCostSettingsWindow 设置窗 = new DpWpfCostSettingsWindow())
                {
                    if (设置窗.ShowDialog()) 重载参数();
                }
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "打开材料与参数失败：" + ex.Message;
            }
        }

        bool 工序与模板一致(List<DpCostProcess> l模板)
        {
            if (l模板 == null) l模板 = new List<DpCostProcess>();
            if (l模板.Count != l工序行.Count) return false;
            for (int i = 0; i < l工序行.Count; i++)
            {
                DpCostProcess p = l工序行[i].o;
                DpCostProcess q = l模板[i];
                if (p == null || q == null) return false;
                if ((p.s名称 ?? "") != (q.s名称 ?? "") || 不同(p.n单价, q.n单价)) return false;
            }
            return true;
        }

        // 参数窗保存后同步主窗：材料/密度/大盘价立即更新；工艺默认只在“当前值仍等于旧默认”时跟随新默认，
        // 图号手改过的值保留；电镀镀种重建下拉，厚度/加工费/损耗/单价按“旧默认或镀种变化”规则同步。
        void 重载参数()
        {
            b初始化中 = true;
            DpCostMaterial 旧材料 = 当前材料();
            string s当前材料名 = 旧材料 != null ? 旧材料.s名称 : "";
            string s配置提示 = "";
            DpCostStoreData o旧 = o数据;
            DpCostDefaults g旧 = (o旧 != null && o旧.o默认工艺 != null) ? o旧.o默认工艺 : DpCostCalc.默认工艺();
            string s旧镀名 = 当前镀种文本();
            DpCostPlating 旧镀 = o旧 != null ? DpCostCalc.找镀种(o旧.a镀种库, s旧镀名) : null;
            double n旧刀宽 = 读值(KerfBox), n旧总量 = 读值(TotalBox), n旧棒长 = 读值(BarLenBox), n旧尾 = 读值(TailBox);
            double n旧损 = 读值(LossBox), n旧废 = 读值(ScrapFactorBox), n旧速 = 读值(SpeedBox), n旧时价 = 读值(RateBox), n旧时长 = 读值(HoursBox);
            double n旧厚 = 当前电镀厚度(), n旧加 = 读值(PlatingProcessBox), n旧损电 = 读值(PlatingLossBox);
            bool b旧开 = PlatingEnableBox.IsChecked == true;
            int i旧计 = 当前计价索引();
            double n旧镀价 = 读值(PlatingPriceBox);
            bool b旧随行情 = b电镀单价随行情;
            double n旧镀低 = 读值(PlatingMinBox), n旧镀挂 = 读值(PlatingRackBox);
            bool b旧工序同模板 = 工序与模板一致(o旧 != null ? o旧.a工序模板 : null);
            try
            {
                o数据 = DpCostStore.加载(out s配置提示);
                DpCostDefaults g = o数据.o默认工艺 ?? DpCostCalc.默认工艺();

                // 材料库
                MaterialBox.Items.Clear();
                if (o数据.a材料库 != null)
                    for (int i = 0; i < o数据.a材料库.Count; i++)
                    {
                        DpCostMaterial mm = o数据.a材料库[i];
                        if (mm != null) MaterialBox.Items.Add(mm.s名称);
                    }
                DpCostMaterial 选中 = DpCostCalc.找材料(o数据.a材料库, s当前材料名);
                if (选中 == null && o数据.a材料库 != null && o数据.a材料库.Count > 0) 选中 = o数据.a材料库[0];
                if (选中 != null) { MaterialBox.SelectedItem = 选中.s名称; MaterialBox.Text = 选中.s名称; }
                o大盘 = 当前材料行情();
                if (!b单价手动) 应用大盘价();
                if (!b净重手动 && 选中 != null && o取数 != null && o取数.b成功 && o取数.n体积cm3 > 0)
                    设重量文本(WeightBox, Math.Round(o取数.n体积cm3 * 选中.n密度, 4));

                // 工艺默认（只更新仍等于旧默认的项）
                if (!不同(n旧刀宽, g旧.n刀宽)) 设文本(KerfBox, g.n刀宽);
                if (!不同(n旧总量, g旧.n总量)) 设文本(TotalBox, g.n总量);
                if (!不同(n旧棒长, g旧.n料棒长度)) 设文本(BarLenBox, g.n料棒长度);
                if (!不同(n旧尾, g旧.n料尾长度)) 设文本(TailBox, g.n料尾长度);
                if (!不同(n旧损, g旧.n损耗率)) 设文本(LossBox, g.n损耗率);
                if (!不同(n旧废, g旧.n废料系数)) 设文本(ScrapFactorBox, g.n废料系数);
                if (!不同(n旧速, g旧.n速度)) 设文本(SpeedBox, g.n速度);
                if (!不同(n旧时价, g旧.n工时价)) 设文本(RateBox, g.n工时价);
                if (!不同(n旧时长, g旧.n每天时长)) 设文本(HoursBox, g.n每天时长);

                // 工序模板：当前行仍与旧模板一致时同步新模板；图号手改过的工序保留
                if (b旧工序同模板)
                {
                    清空工序行();
                    List<DpCostProcess> l模板 = o数据.a工序模板 ?? DpCostCalc.默认工序模板();
                    for (int i = 0; i < l模板.Count; i++)
                    {
                        DpCostProcess p = l模板[i];
                        if (p != null) 添加工序行(p.s名称 ?? "", p.n单价, false);
                    }
                }

                // 电镀启用与镀种下拉
                PlatingEnableBox.IsChecked = (b旧开 == g旧.b电镀启用) ? g.b电镀启用 : b旧开;
                PlatingNameBox.Items.Clear();
                if (o数据.a镀种库 != null)
                    for (int i = 0; i < o数据.a镀种库.Count; i++)
                    {
                        DpCostPlating pp = o数据.a镀种库[i];
                        if (pp != null && !string.IsNullOrWhiteSpace(pp.s名称)) PlatingNameBox.Items.Add(pp.s名称);
                    }
                string s目标镀名 = s旧镀名;
                bool b旧镀是默认 = DpCostCalc.归一(s旧镀名) == DpCostCalc.归一(g旧.s电镀名称 ?? "");
                if (b旧镀是默认 && !string.IsNullOrWhiteSpace(g.s电镀名称)
                    && DpCostCalc.找镀种(o数据.a镀种库, g.s电镀名称) != null)
                    s目标镀名 = g.s电镀名称;
                if (string.IsNullOrWhiteSpace(s目标镀名) || DpCostCalc.找镀种(o数据.a镀种库, s目标镀名) == null)
                {
                    string s默认 = g.s电镀名称 ?? "";
                    if (!string.IsNullOrWhiteSpace(s默认) && DpCostCalc.找镀种(o数据.a镀种库, s默认) != null)
                        s目标镀名 = s默认;
                    else if (o数据.a镀种库 != null)
                    {
                        s目标镀名 = "";
                        for (int i = 0; i < o数据.a镀种库.Count; i++)
                        {
                            DpCostPlating pp = o数据.a镀种库[i];
                            if (pp != null && !string.IsNullOrWhiteSpace(pp.s名称)) { s目标镀名 = pp.s名称; break; }
                        }
                    }
                }
                DpCostPlating p新 = DpCostCalc.找镀种(o数据.a镀种库, s目标镀名);
                bool b镀种改变 = DpCostCalc.归一(s目标镀名) != DpCostCalc.归一(s旧镀名);
                {
                    bool o旧程序 = b程序改值;
                    b程序改值 = true;
                    try { PlatingNameBox.Text = s目标镀名 ?? ""; }
                    finally { b程序改值 = o旧程序; }
                }
                s上次镀种 = s目标镀名 ?? "";

                int i目标计 = i旧计;
                if (i旧计 == g旧.i电镀计价) i目标计 = g.i电镀计价;
                if (i目标计 < 0 || i目标计 > 2) i目标计 = 0;
                bool b模式改变 = i目标计 != i旧计;
                PlatingModeBox.SelectedIndex = i目标计;

                填充厚度预设(s目标镀名);
                double n旧默认厚 = 旧镀 != null ? 旧镀.n默认厚度 : 0;
                double n新默认厚 = p新 != null ? p新.n默认厚度 : 0;
                double n目标厚;
                if (b镀种改变 || 旧镀 == null) n目标厚 = n新默认厚;
                else n目标厚 = 不同(n旧厚, n旧默认厚) ? n旧厚 : n新默认厚;
                设组合文本(PlatingThicknessBox, n目标厚 > 0 ? DpCostCalc.输入文本(n目标厚) : "");

                double n旧默认加 = 旧镀 != null ? 旧镀.n加工费 : 0;
                double n新默认加 = p新 != null ? p新.n加工费 : 0;
                double n目标加;
                if (b镀种改变 || 旧镀 == null) n目标加 = n新默认加;
                else n目标加 = 不同(n旧加, n旧默认加) ? n旧加 : n新默认加;
                设文本(PlatingProcessBox, n目标加);

                double n旧默认损 = 旧镀 != null && 旧镀.n损耗系数 > 0 ? 旧镀.n损耗系数 : 1;
                double n新默认损 = p新 != null && p新.n损耗系数 > 0 ? p新.n损耗系数 : 1;
                double n目标损;
                if (b镀种改变 || 旧镀 == null) n目标损 = n新默认损;
                else n目标损 = (不同(n旧损电, n旧默认损) && n旧损电 > 0) ? n旧损电 : n新默认损;
                if (n目标损 <= 0) n目标损 = 1;
                设文本(PlatingLossBox, n目标损);

                bool b目标随行情 = false;
                if (b模式改变)
                {
                    // 默认计价方式变化：切到新模式的默认单价，不沿用旧模式数字
                    设文本(PlatingPriceBox, i目标计 == 1 ? g.n电镀单价 : 0);
                }
                else if (i目标计 == 1)
                {
                    b目标随行情 = b旧随行情;
                    bool b旧价等默认 = !不同(n旧镀价, g旧.n电镀单价);
                    设文本(PlatingPriceBox, b旧价等默认 ? g.n电镀单价 : n旧镀价);
                }
                else
                {
                    bool b旧价等默认 = !不同(n旧镀价, g旧.n电镀单价);
                    设文本(PlatingPriceBox, b旧价等默认 ? g.n电镀单价 : n旧镀价);
                }
                if (!不同(n旧镀低, g旧.n电镀最低消费)) 设文本(PlatingMinBox, g.n电镀最低消费);
                else 设文本(PlatingMinBox, n旧镀低);
                if (!不同(n旧镀挂, g旧.n电镀挂具费)) 设文本(PlatingRackBox, g.n电镀挂具费);
                else 设文本(PlatingRackBox, n旧镀挂);

                b电镀单价随行情 = (i目标计 == 1) && b目标随行情;
                for (int i = 0; i < 3; i++) { a电镀模式单价[i] = 0; a电镀模式随行情[i] = false; }
                i上次计价 = i目标计;
                if (b电镀单价随行情) 应用镀种行情价(false);
                记录当前模式价格();

                更新电镀可用状态();
                更新镀种行情显示();
                更新模型提示();
                更新大盘显示();
                更新标签();
            }
            finally
            {
                b初始化中 = false;
            }
            刷新计算();
            FooterStatusText.Text = string.IsNullOrWhiteSpace(s配置提示) ? "材料与参数已更新" : s配置提示;
        }

        void 保存记忆()
        {
            if (o数据 == null || string.IsNullOrEmpty(s图纸键) || b初始化中) return;
            DpCostSaved s = new DpCostSaved();
            DpCostMaterial m = 当前材料();
            // 材料：仅当与自动匹配结果不同时按图号记忆（手工录入模式恒记）。
            string s自动材料名 = "";
            if (o取数 != null && o取数.b成功 && !string.IsNullOrWhiteSpace(o取数.s材质名))
            {
                DpCostMaterial 自动 = DpCostStore.匹配材质(o数据, o取数.s材质名);
                if (自动 != null) s自动材料名 = 自动.s名称;
            }
            if (m != null && (s自动材料名.Length == 0
                || DpCostCalc.归一(m.s名称) != DpCostCalc.归一(s自动材料名)))
                s.s材料 = m.s名称;

            double n手价 = 读值(PriceBox);
            if (b单价手动 && n手价 > 0) s.n材料单价 = n手价;
            double n手径 = DpCostCalc.规整棒料直径(读值(DiaBox), 3);
            if (b直径手动 && n手径 > 0) s.n直径 = n手径;
            if (i直径档位 != 1) s.n直径档位 = i直径档位;
            double n手长 = 读值(LenBox);
            if (b长度手动 && n手长 > 0) s.n零件长度 = n手长;
            double n手重 = 读值(WeightBox);
            if (b净重手动 && n手重 > 0) s.n净重 = n手重;

            // 工艺参数：只记与默认工艺不同的项，未改动的继续跟随默认工艺。
            DpCostDefaults g = o数据.o默认工艺 ?? DpCostCalc.默认工艺();
            double n刀宽 = 读值(KerfBox);
            if (不同(n刀宽, g.n刀宽)) s.n刀宽 = n刀宽;
            double n总量 = 读值(TotalBox);
            if (不同(n总量, g.n总量)) s.n总量 = n总量;
            double n料棒长度 = 读值(BarLenBox);
            if (不同(n料棒长度, g.n料棒长度)) s.n料棒长度 = n料棒长度;
            double n料尾长度 = 读值(TailBox);
            if (不同(n料尾长度, g.n料尾长度)) s.n料尾长度 = n料尾长度;
            double n损耗率 = 读值(LossBox);
            if (不同(n损耗率, g.n损耗率)) s.n损耗率 = n损耗率;
            double n废料系数 = 读值(ScrapFactorBox);
            if (不同(n废料系数, g.n废料系数)) s.n废料系数 = n废料系数;
            double n速度 = 读值(SpeedBox);
            if (不同(n速度, g.n速度)) s.n速度 = n速度;
            double n工时价 = 读值(RateBox);
            if (不同(n工时价, g.n工时价)) s.n工时价 = n工时价;
            double n每天时长 = 读值(HoursBox);
            if (不同(n每天时长, g.n每天时长)) s.n每天时长 = n每天时长;

            // 二道工序：与工序模板比较，不同才保存。
            List<DpCostProcess> l模板 = o数据.a工序模板 ?? new List<DpCostProcess>();
            bool b工序不同 = l模板.Count != l工序行.Count;
            if (!b工序不同)
            {
                for (int i = 0; i < l工序行.Count; i++)
                {
                    DpCostProcess p = l工序行[i].o;
                    DpCostProcess q = l模板[i];
                    if (p == null || q == null) { b工序不同 = true; break; }
                    if ((p.s名称 ?? "") != (q.s名称 ?? "") || 不同(p.n单价, q.n单价)) { b工序不同 = true; break; }
                }
            }
            if (b工序不同)
            {
                s.a工序 = new List<DpCostProcess>();
                for (int i = 0; i < l工序行.Count; i++)
                {
                    DpCostProcess p = l工序行[i].o;
                    if (p == null) continue;
                    DpCostProcess q = new DpCostProcess();
                    q.s名称 = p.s名称 ?? "";
                    q.n单价 = p.n单价;
                    s.a工序.Add(q);
                }
            }

            // 电镀：只记与默认电镀参数不同的项。
            bool b镀开 = PlatingEnableBox.IsChecked == true;
            if (b镀开 != g.b电镀启用) s.i电镀启用 = b镀开 ? 1 : 0;
            string s镀名 = 当前镀种文本();
            if (s镀名 != (g.s电镀名称 ?? "")) s.s电镀名称 = s镀名;
            int i镀计 = PlatingModeBox.SelectedIndex;
            if (i镀计 < 0 || i镀计 > 2) i镀计 = 0;
            if (i镀计 != g.i电镀计价) s.i电镀计价 = i镀计;
            double n镀价 = 读值(PlatingPriceBox);
            // 按面积且跟随行情：单价由大盘+厚度/加工费/损耗实时推导，不把瞬时数字写死进记忆；
            // 其余情况只在手填了正数时保存，空/0 不覆盖默认或行情价。
            if (!(i镀计 == 1 && b电镀单价随行情) && n镀价 > 0 && 不同(n镀价, g.n电镀单价)) s.n电镀单价 = n镀价;
            double n镀低 = 读值(PlatingMinBox);
            if (不同(n镀低, g.n电镀最低消费)) s.n电镀最低消费 = n镀低;
            double n镀挂 = 读值(PlatingRackBox);
            if (不同(n镀挂, g.n电镀挂具费)) s.n电镀挂具费 = n镀挂;
            double n手积 = 读值(PlatingAreaBox);
            if (b电镀面积手动 && n手积 > 0) s.n电镀面积 = n手积;
            if (b镀开)
            {
                s.i电镀用行情 = b电镀单价随行情 ? 1 : 0;
                DpCostPlating 镀 = 当前镀种行情();
                double n厚 = 当前电镀厚度();
                double n加 = 当前电镀加工费();
                double n损 = 当前电镀损耗();
                if (镀 == null || 不同(n厚, 镀.n默认厚度)) s.n电镀厚度 = n厚;
                if (镀 == null || 不同(n加, 镀.n加工费)) s.n电镀加工费 = n加;
                double n镀损 = 镀 != null && 镀.n损耗系数 > 0 ? 镀.n损耗系数 : 1;
                if (镀 == null || 不同(n损, n镀损)) s.n电镀损耗 = n损;
            }
            DpCostStore.存按图号(o数据, s图纸键, s);
            DpCostStore.保存(o数据);
        }

        static bool 不同(double a, double b)
        {
            return Math.Abs(a - b) > 1e-9;
        }

        void 关闭(bool b结果)
        {
            if (!b已关窗)
            {
                b已关窗 = true;
                try { 保存记忆(); } catch { }
            }
            try
            {
                if (窗 != null && 窗.IsVisible)
                {
                    if (b结果) 窗.DialogResult = true;
                    else 窗.Close();
                }
            }
            catch { }
        }
    }
}
