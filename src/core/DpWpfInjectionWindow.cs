using System;
using System.Collections.Generic;
using System.ComponentModel;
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
using System.Xml;
using IoPath = System.IO.Path;

namespace DpCostSw
{
    // 注塑件成本计算主窗：独立入口，与车制件成本计算分开；读取当前零件/选中组件并实时估算单件净成本。
    public sealed partial class DpWpfInjectionWindow : IDisposable
    {
        readonly Dp成本宿主 宿主;
        readonly string s插件版本;
        readonly Window 窗;
        readonly Grid 根;
        readonly ScrollViewer MainScroll;
        readonly ScrollViewer ResultScroll;
        readonly Brush o正常边框 = new SolidColorBrush(Color.FromRgb(0xCB, 0xD9, 0xE8));
        readonly Brush o错误边框 = new SolidColorBrush(Color.FromRgb(0xD9, 0x53, 0x4F));

        readonly Border SourceBadge;
        readonly TextBlock SourceBadgeText;
        readonly TextBlock DocTitleText;
        readonly Button RereadButton;
        readonly TextBlock ReadStateText;
        readonly ComboBox MaterialBox;
        readonly TextBox PriceBox;
        readonly TextBlock PriceTag;
        readonly Button UseMarketButton;
        readonly Button RefreshPlasticButton;
        readonly TextBlock PlasticMarketText;
        readonly TextBox WeightBox;
        readonly TextBlock WeightTag;
        readonly TextBox VolumeBox;
        readonly TextBox AreaBox;
        readonly TextBox BBoxXBox;
        readonly TextBox BBoxYBox;
        readonly TextBox BBoxZBox;
        readonly TextBlock ReadNotice;

        readonly ComboBox ProjectionDirBox;
        readonly TextBox ProjectedAreaBox;
        readonly TextBlock ProjectedAreaTag;
        readonly Button ResetProjectedButton;
        readonly TextBox WallThicknessBox;
        readonly TextBlock WallThicknessTag;
        readonly Button ResetWallButton;
        readonly TextBox CavitiesBox;
        readonly TextBox PressureBox;
        readonly TextBox SafetyBox;
        readonly TextBox CoolingBox;
        readonly TextBox AuxTimeBox;
        readonly TextBox CycleBox;
        readonly TextBlock CycleTag;
        readonly Button ResetCycleButton;
        readonly ComboBox MachineBox;
        readonly TextBox MachineRateBox;
        readonly TextBlock MachineRateTag;
        readonly TextBlock LockForceText;
        readonly TextBlock MachineHintText;

        readonly TextBox TotalBox;
        readonly TextBox LossBox;
        readonly TextBox YieldBox;
        readonly TextBox ReuseRateBox;
        readonly TextBox ReuseFactorBox;
        readonly TextBox MoldCostBox;
        readonly TextBox MoldQtyBox;

        readonly StackPanel PostOpPanel;
        readonly Button AddPostOpButton;
        readonly TextBlock PostOpSumText;

        readonly CheckBox PlatingEnableBox;
        readonly ComboBox PlatingNameBox;
        readonly ComboBox PlatingModeBox;
        readonly TextBox PlatingPriceBox;
        readonly TextBlock PlatingUnitText;
        readonly TextBlock PlatingPriceTag;
        readonly TextBox PlatingAreaBox;
        readonly TextBlock PlatingAreaTag;
        readonly TextBox PlatingThicknessBox;
        readonly TextBox PlatingProcessBox;
        readonly TextBox PlatingMinBox;
        readonly TextBox PlatingRackBox;
        readonly Button PlatingApplyMarketButton;
        readonly TextBlock PlatingMarketText;
        readonly TextBlock PlatingHintText;
        readonly TextBox PlatingLossBox; // 界面不单独显示损耗系数，仅内部使用（复用镀种库默认值）

        readonly TextBlock UnitCostText;
        readonly TextBlock MoldUnitText;
        readonly TextBlock TotalCostText;
        readonly TextBlock TotalQtyText;
        readonly TextBlock MatCostText;
        readonly TextBlock MachineCostText;
        readonly TextBlock PostCostText;
        readonly TextBlock PlatingCostText;
        readonly TextBlock YieldCostText;
        readonly TextBlock MoldAmortText;
        readonly TextBlock ResultWarningText;
        readonly Button ExpandButton;
        readonly Border DetailPanel;
        readonly TextBlock DetailText;
        readonly TextBlock FooterStatusText;
        readonly Button CopyButton;
        readonly Button ExportButton;
        readonly Button SettingsButton;
        readonly Button CloseButton;

        DpCostStoreData o数据;
        Dp成本取数 o取数;
        DpInjectionResult o结果 = new DpInjectionResult();
        DpInjectionInput o当前输入 = new DpInjectionInput();
        string s图纸键 = "";
        bool b初始化中 = true;
        bool b程序改值 = false;
        bool b计算中 = false;
        bool b已关窗 = false;
        bool b单价手动 = false;
        bool b净重手动 = false;
        bool b投影手动 = false;
        bool b壁厚手动 = false;
        bool b周期手动 = false;
        bool b机台手动 = false;
        bool b费率手动 = false;
        bool b电镀面积手动 = false;
        bool b电镀单价随行情 = false;
        bool b塑料抓取中 = false;
        string s塑料行情错误 = "";
        System.Windows.Threading.DispatcherTimer o自动刷新计时;

        class 机台项
        {
            public double n吨位;
            public string s文本;
            public override string ToString() { return s文本; }
        }

        class 后处理行
        {
            public DpInjectionPostOp o;
            public TextBox 名框;
            public ComboBox 方式框;
            public TextBox 价框;
            public TextBox 工时框;
            public FrameworkElement 根;
        }
        readonly List<后处理行> l后处理行 = new List<后处理行>();

        public DpWpfInjectionWindow(Dp成本宿主 宿主, string s插件版本)
        {
            this.宿主 = 宿主;
            this.s插件版本 = s插件版本 ?? "";
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 注塑成本窗必须在 STA 线程打开。");

            根 = 加载界面();
            SourceBadge = 查找<Border>("SourceBadge");
            SourceBadgeText = 查找<TextBlock>("SourceBadgeText");
            DocTitleText = 查找<TextBlock>("DocTitleText");
            RereadButton = 查找<Button>("RereadButton");
            ReadStateText = 查找<TextBlock>("ReadStateText");
            MaterialBox = 查找<ComboBox>("MaterialBox");
            PriceBox = 查找<TextBox>("PriceBox");
            PriceTag = 查找<TextBlock>("PriceTag");
            UseMarketButton = 查找<Button>("UseMarketButton");
            RefreshPlasticButton = 查找<Button>("RefreshPlasticButton");
            PlasticMarketText = 查找<TextBlock>("PlasticMarketText");
            WeightBox = 查找<TextBox>("WeightBox");
            WeightTag = 查找<TextBlock>("WeightTag");
            VolumeBox = 查找<TextBox>("VolumeBox");
            AreaBox = 查找<TextBox>("AreaBox");
            BBoxXBox = 查找<TextBox>("BBoxXBox");
            BBoxYBox = 查找<TextBox>("BBoxYBox");
            BBoxZBox = 查找<TextBox>("BBoxZBox");
            ReadNotice = 查找<TextBlock>("ReadNotice");
            MainScroll = 查找<ScrollViewer>("MainScroll");
            ResultScroll = 查找<ScrollViewer>("ResultScroll");

            ProjectionDirBox = 查找<ComboBox>("ProjectionDirBox");
            ProjectedAreaBox = 查找<TextBox>("ProjectedAreaBox");
            ProjectedAreaTag = 查找<TextBlock>("ProjectedAreaTag");
            ResetProjectedButton = 查找<Button>("ResetProjectedButton");
            WallThicknessBox = 查找<TextBox>("WallThicknessBox");
            WallThicknessTag = 查找<TextBlock>("WallThicknessTag");
            ResetWallButton = 查找<Button>("ResetWallButton");
            CavitiesBox = 查找<TextBox>("CavitiesBox");
            PressureBox = 查找<TextBox>("PressureBox");
            SafetyBox = 查找<TextBox>("SafetyBox");
            CoolingBox = 查找<TextBox>("CoolingBox");
            AuxTimeBox = 查找<TextBox>("AuxTimeBox");
            CycleBox = 查找<TextBox>("CycleBox");
            CycleTag = 查找<TextBlock>("CycleTag");
            ResetCycleButton = 查找<Button>("ResetCycleButton");
            MachineBox = 查找<ComboBox>("MachineBox");
            MachineRateBox = 查找<TextBox>("MachineRateBox");
            MachineRateTag = 查找<TextBlock>("MachineRateTag");
            LockForceText = 查找<TextBlock>("LockForceText");
            MachineHintText = 查找<TextBlock>("MachineHintText");

            TotalBox = 查找<TextBox>("TotalBox");
            LossBox = 查找<TextBox>("LossBox");
            YieldBox = 查找<TextBox>("YieldBox");
            ReuseRateBox = 查找<TextBox>("ReuseRateBox");
            ReuseFactorBox = 查找<TextBox>("ReuseFactorBox");
            MoldCostBox = 查找<TextBox>("MoldCostBox");
            MoldQtyBox = 查找<TextBox>("MoldQtyBox");

            PostOpPanel = 查找<StackPanel>("PostOpPanel");
            AddPostOpButton = 查找<Button>("AddPostOpButton");
            PostOpSumText = 查找<TextBlock>("PostOpSumText");

            PlatingEnableBox = 查找<CheckBox>("PlatingEnableBox");
            PlatingNameBox = 查找<ComboBox>("PlatingNameBox");
            PlatingModeBox = 查找<ComboBox>("PlatingModeBox");
            PlatingPriceBox = 查找<TextBox>("PlatingPriceBox");
            PlatingUnitText = 查找<TextBlock>("PlatingUnitText");
            PlatingPriceTag = 查找<TextBlock>("PlatingPriceTag");
            PlatingAreaBox = 查找<TextBox>("PlatingAreaBox");
            PlatingAreaTag = 查找<TextBlock>("PlatingAreaTag");
            PlatingThicknessBox = 查找<TextBox>("PlatingThicknessBox");
            PlatingProcessBox = 查找<TextBox>("PlatingProcessBox");
            PlatingMinBox = 查找<TextBox>("PlatingMinBox");
            PlatingRackBox = 查找<TextBox>("PlatingRackBox");
            PlatingApplyMarketButton = 查找<Button>("PlatingApplyMarketButton");
            PlatingMarketText = 查找<TextBlock>("PlatingMarketText");
            PlatingHintText = 查找<TextBlock>("PlatingHintText");

            UnitCostText = 查找<TextBlock>("UnitCostText");
            MoldUnitText = 查找<TextBlock>("MoldUnitText");
            TotalCostText = 查找<TextBlock>("TotalCostText");
            TotalQtyText = 查找<TextBlock>("TotalQtyText");
            MatCostText = 查找<TextBlock>("MatCostText");
            MachineCostText = 查找<TextBlock>("MachineCostText");
            PostCostText = 查找<TextBlock>("PostCostText");
            PlatingCostText = 查找<TextBlock>("PlatingCostText");
            YieldCostText = 查找<TextBlock>("YieldCostText");
            MoldAmortText = 查找<TextBlock>("MoldAmortText");
            ResultWarningText = 查找<TextBlock>("ResultWarningText");
            ExpandButton = 查找<Button>("ExpandButton");
            DetailPanel = 查找<Border>("DetailPanel");
            DetailText = 查找<TextBlock>("DetailText");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            CopyButton = 查找<Button>("CopyButton");
            ExportButton = 查找<Button>("ExportButton");
            SettingsButton = 查找<Button>("SettingsButton");
            CloseButton = 查找<Button>("CloseButton");

            // 复用现有电镀：损耗系数默认取 1，可从镀种库同步（此处无需额外界面控件）。
            PlatingLossBox = new TextBox();
            PlatingLossBox.Text = "1";

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("注塑成本计算");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(1040, Math.Max(520, n工作宽 - 24));
            double n初高 = Math.Min(680, Math.Max(440, n工作高 - 24));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(1000, n初宽);
            窗.MinHeight = Math.Min(560, n初高);
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.CanResize;
            DpWpfWindowChrome.启用缩放(窗);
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
            DpCostWindowIcon.应用(窗, 根, "stock");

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
                初始化();
                窗.Dispatcher.BeginInvoke(new Action(delegate { if (MainScroll != null) MainScroll.ScrollToTop(); }),
                    System.Windows.Threading.DispatcherPriority.Background);
                if (o自动刷新计时 == null)
                {
                    o自动刷新计时 = new System.Windows.Threading.DispatcherTimer();
                    o自动刷新计时.Interval = TimeSpan.FromMinutes(15);
                    o自动刷新计时.Tick += delegate
                    {
                        if (b已关窗 || 窗 == null || !窗.IsVisible || b塑料抓取中) return;
                        异步刷新塑料行情(false);
                    };
                }
                o自动刷新计时.Start();
            };
            窗.Closing += delegate(object o发送者, CancelEventArgs e)
            {
                if (!b已关窗)
                {
                    try { 保存记忆(); } catch { }
                }
                if (o自动刷新计时 != null) o自动刷新计时.Stop();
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
                .GetManifestResourceStream("WpfInjectionWindow.xaml"))
            {
                if (s == null)
                    throw new InvalidOperationException("缺少嵌入资源 WpfInjectionWindow.xaml。");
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

        void 绑定事件()
        {
            RereadButton.Click += delegate { 读取当前零件(true); };
            UseMarketButton.Click += delegate { 套用行情价(); };
            RefreshPlasticButton.Click += delegate { 异步刷新塑料行情(true); };
            MaterialBox.SelectionChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b单价手动 = false;
                b净重手动 = false;
                更新材料价格与重量();
                更新行情文本();
                重算();
            };
            PriceBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b单价手动 = true;
                PriceTag.Text = "手动";
                重算();
            };
            WeightBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b净重手动 = true;
                WeightTag.Text = "手动";
                重算();
            };
            foreach (TextBox b in new TextBox[] { VolumeBox, AreaBox, BBoxXBox, BBoxYBox, BBoxZBox })
                b.TextChanged += delegate { if (!b程序改值 && !b初始化中) 重算(); };

            ProjectionDirBox.SelectionChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b投影手动 = false;
                重算();
            };
            ProjectedAreaBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b投影手动 = true;
                ProjectedAreaTag.Text = "手动";
                重算();
            };
            ResetProjectedButton.Click += delegate { b投影手动 = false; 重算(); };

            WallThicknessBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b壁厚手动 = true;
                WallThicknessTag.Text = "手动";
                重算();
            };
            ResetWallButton.Click += delegate { b壁厚手动 = false; 重算(); };

            CycleBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b周期手动 = true;
                CycleTag.Text = "手动";
                重算();
            };
            ResetCycleButton.Click += delegate { b周期手动 = false; 重算(); };

            foreach (TextBox b in new TextBox[] { CavitiesBox, PressureBox, SafetyBox, CoolingBox, AuxTimeBox, TotalBox, LossBox,
                YieldBox, ReuseRateBox, ReuseFactorBox, MoldCostBox, MoldQtyBox })
                b.TextChanged += delegate { if (!b程序改值 && !b初始化中) 重算(); };

            MachineBox.SelectionChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b机台手动 = true;
                b费率手动 = false;
                机台项 项 = MachineBox.SelectedItem as 机台项;
                if (项 != null)
                {
                    double n费 = DpInjectionCalc.查机台费率(o数据.a注塑机台, 项.n吨位);
                    if (n费 > 0)
                    {
                        b程序改值 = true;
                        MachineRateBox.Text = DpCostCalc.精度文本(n费, 3);
                        b程序改值 = false;
                    }
                }
                MachineRateTag.Text = "手动选择";
                b费率手动 = false;
                重算();
            };
            MachineRateBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b机台手动 = true;
                b费率手动 = true;
                MachineRateTag.Text = "手动费率";
                重算();
            };

            AddPostOpButton.Click += delegate { 添加后处理行(new DpInjectionPostOp { s名称 = "新工序", i计价 = 0, n单价 = 0, n工时分钟 = 0 }, true); 重算(); };

            PlatingEnableBox.Checked += delegate { if (!b程序改值 && !b初始化中) 重算(); };
            PlatingEnableBox.Unchecked += delegate { if (!b程序改值 && !b初始化中) 重算(); };
            PlatingNameBox.SelectionChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                载入镀种默认参数();
                更新镀种行情文本();
                重算();
            };
            PlatingModeBox.SelectionChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                int i = PlatingModeBox.SelectedIndex < 0 ? 0 : PlatingModeBox.SelectedIndex;
                PlatingUnitText.Text = DpInjectionCalc.电镀单位名(i);
                b电镀单价随行情 = false;
                PlatingPriceTag.Text = "手填";
                if (i == 1) { 更新电镀面积(); 更新镀种行情文本(); }
                重算();
            };
            PlatingPriceBox.TextChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                b电镀单价随行情 = false;
                PlatingPriceTag.Text = "手填";
                重算();
            };
            foreach (TextBox b in new TextBox[] { PlatingAreaBox, PlatingThicknessBox, PlatingProcessBox, PlatingMinBox, PlatingRackBox })
                b.TextChanged += delegate
                {
                    if (b程序改值 || b初始化中) return;
                    if (b == PlatingAreaBox) { b电镀面积手动 = true; PlatingAreaTag.Text = "手动"; }
                    if (b == PlatingThicknessBox || b == PlatingProcessBox) { b电镀单价随行情 = false; PlatingPriceTag.Text = "手填"; }
                    重算();
                };
            PlatingApplyMarketButton.Click += delegate { 套用镀种行情单价(); };

            ExpandButton.Click += delegate
            {
                bool b显示 = DetailPanel.Visibility != Visibility.Visible;
                DetailPanel.Visibility = b显示 ? Visibility.Visible : Visibility.Collapsed;
                ExpandButton.Content = b显示 ? "收起计算明细" : "查看计算明细";
                if (b显示) 更新明细文本();
            };
            CopyButton.Click += delegate { 复制结果(); };
            ExportButton.Click += delegate { 导出CSV(); };
            SettingsButton.Click += delegate { 打开注塑参数(); };
            CloseButton.Click += delegate { 关闭(); };
        }

        void 初始化()
        {
            string s提示 = "";
            o数据 = DpCostStore.加载(out s提示);
            if (o数据 == null) o数据 = DpCostStore.默认数据();
            if (!string.IsNullOrEmpty(s提示)) ReadNotice.Text = s提示;

            // 材料库
            b程序改值 = true;
            MaterialBox.Items.Clear();
            for (int i = 0; i < o数据.a塑料材料库.Count; i++)
                MaterialBox.Items.Add(o数据.a塑料材料库[i].s名称);
            if (MaterialBox.Items.Count > 0) MaterialBox.SelectedIndex = 0;

            // 注塑默认工艺
            DpInjectionDefaults g = o数据.o注塑默认 ?? DpInjectionCalc.默认注塑参数();
            TotalBox.Text = DpCostCalc.精度文本(g.n总量, 3);
            CavitiesBox.Text = Math.Max(1, g.i模穴数).ToString();
            PressureBox.Text = DpCostCalc.精度文本(g.n型腔压力MPa, 3);
            SafetyBox.Text = DpCostCalc.精度文本(g.n安全系数, 3);
            CoolingBox.Text = DpCostCalc.精度文本(g.n冷却系数, 3);
            AuxTimeBox.Text = DpCostCalc.精度文本(g.n辅助时间s, 3);
            LossBox.Text = DpCostCalc.精度文本(g.n损耗率, 3);
            ReuseRateBox.Text = DpCostCalc.精度文本(g.n回用率, 3);
            ReuseFactorBox.Text = DpCostCalc.精度文本(g.n回收系数, 3);
            YieldBox.Text = DpCostCalc.精度文本(g.n良率, 3);
            MoldCostBox.Text = DpCostCalc.精度文本(g.n模具费, 3);
            MoldQtyBox.Text = DpCostCalc.精度文本(g.n模具分摊数量, 3);
            ProjectionDirBox.SelectedIndex = 0;

            // 机台列表
            填充机台列表(0);
            // 后处理默认模板
            l后处理行.Clear();
            PostOpPanel.Children.Clear();
            List<DpInjectionPostOp> l模板 = DpInjectionCalc.默认后处理模板();
            for (int i = 0; i < l模板.Count; i++) 添加后处理行(l模板[i], false);

            // 电镀默认参数复用现有默认工艺与镀种库
            DpCostDefaults dg = o数据.o默认工艺 ?? DpCostCalc.默认工艺();
            PlatingEnableBox.IsChecked = dg.b电镀启用;
            PlatingNameBox.Items.Clear();
            for (int i = 0; i < o数据.a镀种库.Count; i++) PlatingNameBox.Items.Add(o数据.a镀种库[i].s名称);
            string s镀名 = string.IsNullOrWhiteSpace(dg.s电镀名称) ? "镀镍" : dg.s电镀名称;
            选中文本(PlatingNameBox, s镀名);
            PlatingModeBox.SelectedIndex = dg.i电镀计价 < 0 || dg.i电镀计价 > 2 ? 0 : dg.i电镀计价;
            PlatingPriceBox.Text = DpCostCalc.精度文本(dg.n电镀单价, 4);
            PlatingMinBox.Text = DpCostCalc.精度文本(dg.n电镀最低消费, 3);
            PlatingRackBox.Text = DpCostCalc.精度文本(dg.n电镀挂具费, 3);
            PlatingUnitText.Text = DpInjectionCalc.电镀单位名(PlatingModeBox.SelectedIndex);
            PlatingPriceTag.Text = "手填";
            载入镀种默认参数();
            b程序改值 = false;

            读取当前零件(false);
            b初始化中 = false;
            重算();
            异步刷新塑料行情(false);
        }

        void 填充机台列表(double n选中吨位)
        {
            b程序改值 = true;
            MachineBox.Items.Clear();
            List<DpInjectionMachine> l = o数据.a注塑机台 ?? DpInjectionCalc.默认机台表();
            int i选 = -1;
            for (int i = 0; i < l.Count; i++)
            {
                DpInjectionMachine m = l[i];
                if (m == null || m.n吨位 <= 0) continue;
                机台项 项 = new 机台项();
                项.n吨位 = m.n吨位;
                项.s文本 = DpCostCalc.精度文本(m.n吨位, 0) + " T（¥" + DpCostCalc.精度文本(m.n小时费率, 2) + "/h）";
                MachineBox.Items.Add(项);
                if (n选中吨位 > 0 && Math.Abs(m.n吨位 - n选中吨位) < 1e-6) i选 = MachineBox.Items.Count - 1;
            }
            if (i选 < 0 && MachineBox.Items.Count > 0) i选 = 0;
            MachineBox.SelectedIndex = i选;
            b程序改值 = false;
        }

        static void 选中文本(ComboBox 框, string s文本)
        {
            if (框 == null) return;
            string s = s文本 ?? "";
            for (int i = 0; i < 框.Items.Count; i++)
            {
                string 项 = 框.Items[i] == null ? "" : 框.Items[i].ToString();
                if (string.Equals(项, s, StringComparison.OrdinalIgnoreCase)) { 框.SelectedIndex = i; return; }
            }
            if (框.IsEditable) 框.Text = s;
            else if (框.Items.Count > 0) 框.SelectedIndex = 0;
        }

        DpInjectionMaterial 当前材料()
        {
            if (o数据 == null || o数据.a塑料材料库 == null) return null;
            string s名 = MaterialBox.SelectedItem == null ? MaterialBox.Text : MaterialBox.SelectedItem.ToString();
            return DpInjectionCalc.找材料(o数据.a塑料材料库, s名);
        }

        DpCostPlating 当前镀种()
        {
            if (o数据 == null) return null;
            return DpCostCalc.找镀种(o数据.a镀种库, 当前镀种名());
        }

        string 当前镀种名()
        {
            if (PlatingNameBox == null) return "";
            if (PlatingNameBox.SelectedItem != null) return PlatingNameBox.SelectedItem.ToString();
            return PlatingNameBox.Text ?? "";
        }

        void 读取当前零件(bool b用户点击)
        {
            try
            {
                o取数 = 宿主 != null ? 宿主.取成本取数() : null;
            }
            catch (Exception ex)
            {
                o取数 = new Dp成本取数();
                o取数.s错误 = ex.Message;
            }
            if (o取数 == null) o取数 = new Dp成本取数();

            b程序改值 = true;
            if (o取数.b成功)
            {
                string s来源 = string.IsNullOrWhiteSpace(o取数.s来源) ? "当前零件" : o取数.s来源;
                SourceBadgeText.Text = s来源;
                DocTitleText.Text = !string.IsNullOrWhiteSpace(o取数.s零件标题) ? o取数.s零件标题
                    : (!string.IsNullOrWhiteSpace(o取数.s当前文档标题) ? o取数.s当前文档标题 : "当前零件");
                ReadStateText.Text = "已读取";
                string s键源;
                if (!string.IsNullOrWhiteSpace(o取数.s零件路径)) s键源 = o取数.s零件路径;
                else if (!string.IsNullOrWhiteSpace(o取数.s零件标题)) s键源 = o取数.s零件标题;
                else s键源 = o取数.s当前文档标题;
                s图纸键 = DpCostCalc.取图号(s键源);
                if (string.IsNullOrEmpty(s图纸键)) s图纸键 = "手工录入";

                VolumeBox.Text = DpCostCalc.精度文本(o取数.n体积cm3, 6);
                AreaBox.Text = DpCostCalc.面积文本(o取数.n表面积dm2);
                BBoxXBox.Text = DpCostCalc.精度文本(o取数.n包围盒Xmm, 3);
                BBoxYBox.Text = DpCostCalc.精度文本(o取数.n包围盒Ymm, 3);
                BBoxZBox.Text = DpCostCalc.精度文本(o取数.n包围盒Zmm, 3);
                WeightTag.Text = "自动";

                // 优先按模型材质匹配塑料材料库；匹配不到保留当前选择（默认 PP）。
                DpInjectionMaterial 匹配 = DpInjectionCalc.匹配材料(o数据.a塑料材料库, o取数.s材质名);
                if (匹配 != null) 选中文本(MaterialBox, 匹配.s名称);
                ReadNotice.Text = "";
                // 注塑只用体积/表面积/包围盒与材质，不展示车制回转体校验诊断，避免误导。
                if (匹配 == null && !string.IsNullOrWhiteSpace(o取数.s材质名))
                    ReadNotice.Text = "模型材质「" + o取数.s材质名 + "」未匹配到塑料材料库，请手选材料；材料库可在注塑参数中维护别名。";
                else if (o取数.n体积cm3 <= 0 || o取数.n表面积dm2 <= 0)
                    ReadNotice.Text = "未读取到有效体积/表面积，请在左侧手动填写体积、表面积、包围盒与净重进行估算。";
            }
            else
            {
                SourceBadgeText.Text = "手工";
                DocTitleText.Text = "未读取到零件";
                ReadStateText.Text = b用户点击 ? "读取失败" : "可手填";
                s图纸键 = "手工录入";
                ReadNotice.Text = (string.IsNullOrWhiteSpace(o取数.s错误)
                    ? "未打开零件或未选中组件。"
                    : o取数.s错误 + " ")
                    + "也可在左侧手动填写体积、表面积、包围盒与净重进行估算。";
            }
            b程序改值 = false;

            DpInjectionSaved 记忆 = DpCostStore.取注塑按图号(o数据, s图纸键);
            if (记忆 != null)
            {
                应用记忆(记忆);
                if (b用户点击) FooterStatusText.Text = "已重新读取，并载入该图号上次保存的注塑参数。";
            }
            else
            {
                // 未保存过：重置自动估算标记，沿用默认工艺与当前材料重新估算。
                b投影手动 = false;
                b壁厚手动 = false;
                b周期手动 = false;
                b机台手动 = false;
                b费率手动 = false;
                b电镀面积手动 = false;
                b净重手动 = false;
                if (b用户点击)
                {
                    MaterialBox.SelectedIndex = 0;
                    b单价手动 = false;
                }
            }
            更新材料价格与重量();
            更新行情文本();
            更新镀种行情文本();
            更新估算();
            if (!b初始化中) 重算();
        }

        void 应用记忆(DpInjectionSaved s)
        {
            if (s == null) return;
            b程序改值 = true;
            if (!string.IsNullOrEmpty(s.s材料)) 选中文本(MaterialBox, s.s材料);
            if (s.n材料单价 >= 0)
            {
                PriceBox.Text = DpCostCalc.精度文本(s.n材料单价, 6);
                b单价手动 = true;
                PriceTag.Text = "手动";
            }
            if (s.i投影方向 >= -1)
            {
                int i = s.i投影方向 + 1;
                if (i < 0 || i >= ProjectionDirBox.Items.Count) i = 0;
                ProjectionDirBox.SelectedIndex = i;
            }
            if (s.i投影面积手动 >= 0)
            {
                b投影手动 = s.i投影面积手动 == 1;
                if (s.n投影面积cm2 >= 0) ProjectedAreaBox.Text = DpCostCalc.精度文本(s.n投影面积cm2, 6);
            }
            if (s.i壁厚手动 >= 0)
            {
                b壁厚手动 = s.i壁厚手动 == 1;
                if (s.n壁厚mm >= 0) WallThicknessBox.Text = DpCostCalc.精度文本(s.n壁厚mm, 6);
            }
            if (s.i模穴数 >= 1) CavitiesBox.Text = s.i模穴数.ToString();
            if (s.i周期手动 >= 0)
            {
                b周期手动 = s.i周期手动 == 1;
                if (s.n周期s >= 0) CycleBox.Text = DpCostCalc.精度文本(s.n周期s, 6);
            }
            if (s.n损耗率 >= 0) LossBox.Text = DpCostCalc.精度文本(s.n损耗率, 3);
            if (s.n回用率 >= 0) ReuseRateBox.Text = DpCostCalc.精度文本(s.n回用率, 3);
            if (s.n回收系数 >= 0) ReuseFactorBox.Text = DpCostCalc.精度文本(s.n回收系数, 3);
            if (s.n良率 >= 0) YieldBox.Text = DpCostCalc.精度文本(s.n良率, 3);
            if (s.n总量 >= 0) TotalBox.Text = DpCostCalc.精度文本(s.n总量, 3);
            if (s.n模具费 >= 0) MoldCostBox.Text = DpCostCalc.精度文本(s.n模具费, 3);
            if (s.n模具分摊数量 >= 0) MoldQtyBox.Text = DpCostCalc.精度文本(s.n模具分摊数量, 3);
            if (s.i机台自动 >= 0) b机台手动 = s.i机台自动 == 0;
            if (s.n机台吨位 > 0) 填充机台列表(s.n机台吨位);
            if (s.n机台小时费率 > 0) { MachineRateBox.Text = DpCostCalc.精度文本(s.n机台小时费率, 3); b费率手动 = true; b机台手动 = true; }
            if (s.a后处理 != null)
            {
                l后处理行.Clear();
                PostOpPanel.Children.Clear();
                for (int i = 0; i < s.a后处理.Count; i++) 添加后处理行(s.a后处理[i], false);
            }
            if (s.i电镀启用 >= 0) PlatingEnableBox.IsChecked = s.i电镀启用 == 1;
            if (!string.IsNullOrEmpty(s.s电镀名称)) 选中文本(PlatingNameBox, s.s电镀名称);
            if (s.i电镀计价 >= 0)
            {
                PlatingModeBox.SelectedIndex = s.i电镀计价;
                PlatingUnitText.Text = DpInjectionCalc.电镀单位名(s.i电镀计价);
            }
            if (s.n电镀单价 >= 0)
            {
                PlatingPriceBox.Text = DpCostCalc.精度文本(s.n电镀单价, 6);
                b电镀单价随行情 = s.i电镀用行情 == 1;
                PlatingPriceTag.Text = b电镀单价随行情 ? "行情" : "手填";
            }
            if (s.i电镀面积手动 >= 0)
            {
                b电镀面积手动 = s.i电镀面积手动 == 1;
                if (s.n电镀面积 >= 0) PlatingAreaBox.Text = DpCostCalc.精度文本(s.n电镀面积, 8);
            }
            if (s.n电镀厚度 >= 0) PlatingThicknessBox.Text = DpCostCalc.精度文本(s.n电镀厚度, 5);
            if (s.n电镀加工费 >= 0) PlatingProcessBox.Text = DpCostCalc.精度文本(s.n电镀加工费, 5);
            if (s.n电镀损耗 >= 0) PlatingLossBox.Text = DpCostCalc.精度文本(s.n电镀损耗, 5);
            if (s.n电镀最低消费 >= 0) PlatingMinBox.Text = DpCostCalc.精度文本(s.n电镀最低消费, 3);
            if (s.n电镀挂具费 >= 0) PlatingRackBox.Text = DpCostCalc.精度文本(s.n电镀挂具费, 3);
            b程序改值 = false;
        }

        void 更新材料价格与重量()
        {
            DpInjectionMaterial m = 当前材料();
            b程序改值 = true;
            if (!b单价手动)
            {
                DpCostMarketQuote q = m == null ? null : DpPlasticMarket.查报价(o数据.o塑料行情, m.s行情品种);
                double n价 = q != null && q.n元每吨 > 0 ? q.n元每吨 / 1000.0 : (m != null ? m.n单价 : 0);
                PriceBox.Text = DpCostCalc.精度文本(n价, 6);
                PriceTag.Text = q != null ? "行情" : "库价";
            }
            if (!b净重手动)
            {
                double n体积 = DpCostCalc.取数(VolumeBox.Text);
                double n密度 = m != null ? Math.Max(0, m.n密度) : 0;
                double n重 = n体积 * n密度;
                if (n重 <= 0 && o取数 != null && o取数.b成功 && o取数.n模型质量g > 0) n重 = o取数.n模型质量g;
                WeightBox.Text = DpCostCalc.重量文本(n重);
                WeightTag.Text = "自动";
            }
            b程序改值 = false;
        }

        void 更新行情文本()
        {
            if (o数据 == null) return;
            DpInjectionMaterial m = 当前材料();
            string s时间 = o数据.o塑料行情 != null ? (o数据.o塑料行情.s抓取时间 ?? "") : "";
            if (m == null)
            {
                PlasticMarketText.Text = "塑料行情：请选择材料";
                return;
            }
            if (string.IsNullOrWhiteSpace(m.s行情品种))
            {
                PlasticMarketText.Text = "塑料行情：当前材料未配置生意社基准价品种，使用本地库价。";
                return;
            }
            DpCostMarketQuote q = DpPlasticMarket.查报价(o数据.o塑料行情, m.s行情品种);
            if (q != null)
            {
                PlasticMarketText.Text = "塑料行情：生意社 " + q.s品种 + " " + DpCostCalc.数(q.n元每吨, 2)
                    + " 元/吨（" + DpCostCalc.数(q.n元每公斤, 4) + " 元/kg，"
                    + (string.IsNullOrEmpty(q.s行情时间) ? s时间 : q.s行情时间) + "）";
            }
            else
            {
                string s错 = string.IsNullOrEmpty(s塑料行情错误) ? "" : ("；" + s塑料行情错误);
                PlasticMarketText.Text = "塑料行情：暂无「" + m.s行情品种 + "」报价" + (string.IsNullOrEmpty(s时间) ? "" : "（上次刷新 " + s时间 + "）")
                    + "，暂用库价" + s错;
            }
        }

        void 更新镀种行情文本()
        {
            DpCostPlating 镀 = 当前镀种();
            if (镀 == null)
            {
                PlatingMarketText.Text = "镀种行情：当前镀种不在镀种库中，按手填单价计算。";
                return;
            }
            if (PlatingModeBox.SelectedIndex != 1)
            {
                PlatingMarketText.Text = "镀种行情：当前按" + DpInjectionCalc.电镀方式名(PlatingModeBox.SelectedIndex) + "计价，直接使用单价。";
                return;
            }
            DpCostMarketQuote q = null;
            try { q = DpCostMarket.从缓存(o数据.o大盘价, 镀.s行情品种); }
            catch { }
            if (q != null && q.n元每公斤 > 0)
            {
                double n厚 = DpCostCalc.取数(PlatingThicknessBox.Text);
                double n加 = DpCostCalc.取数(PlatingProcessBox.Text);
                double n损 = DpCostCalc.取数(PlatingLossBox.Text);
                if (n损 <= 0) n损 = 1;
                double n单价 = DpCostCalc.按行情电镀单价(q.n元每公斤, 镀.n密度, n厚, n加, n损);
                PlatingMarketText.Text = "镀种行情：" + q.s品种 + " " + DpCostCalc.数(q.n元每公斤, 2) + " 元/kg（"
                    + (string.IsNullOrEmpty(q.s行情时间) ? "缓存" : q.s行情时间) + "）→ 按行情单价 " + DpCostCalc.数(n单价, 3)
                    + " 元/dm²（厚度 " + DpCostCalc.精度文本(n厚, 3) + " μm × 密度 " + DpCostCalc.精度文本(镀.n密度, 3)
                    + " + 加工费 " + DpCostCalc.精度文本(n加, 3) + "）";
            }
            else
            {
                PlatingMarketText.Text = "镀种行情：暂无「" + 镀.s行情品种 + "」金属报价；请先到车制成本计算的「刷新大盘价」更新，或手填单价。";
            }
        }

        void 更新电镀面积()
        {
            if (b电镀面积手动) return;
            b程序改值 = true;
            PlatingAreaBox.Text = DpCostCalc.精度文本(DpCostCalc.取数(AreaBox.Text), 8);
            PlatingAreaTag.Text = "自动";
            b程序改值 = false;
        }

        void 载入镀种默认参数()
        {
            DpCostPlating 镀 = 当前镀种();
            if (镀 == null) return;
            b程序改值 = true;
            PlatingThicknessBox.Text = DpCostCalc.精度文本(镀.n默认厚度, 5);
            PlatingProcessBox.Text = DpCostCalc.精度文本(镀.n加工费, 5);
            PlatingLossBox.Text = DpCostCalc.精度文本(镀.n损耗系数 > 0 ? 镀.n损耗系数 : 1, 5);
            b程序改值 = false;
        }

        void 套用行情价()
        {
            DpInjectionMaterial m = 当前材料();
            if (m == null) return;
            DpCostMarketQuote q = DpPlasticMarket.查报价(o数据.o塑料行情, m.s行情品种);
            if (q == null || q.n元每吨 <= 0)
            {
                FooterStatusText.Text = "当前材料暂无塑料行情报价，请点「刷新塑料行情」或手填单价。";
                return;
            }
            b程序改值 = true;
            PriceBox.Text = DpCostCalc.精度文本(q.n元每吨 / 1000.0, 6);
            PriceTag.Text = "行情";
            b程序改值 = false;
            b单价手动 = false;
            FooterStatusText.Text = "已套用生意社行情价：" + q.s品种 + " " + DpCostCalc.数(q.n元每吨, 2) + " 元/吨。";
            重算();
        }

        void 套用镀种行情单价()
        {
            DpCostPlating 镀 = 当前镀种();
            if (镀 == null) { FooterStatusText.Text = "当前镀种不在镀种库中，无法按行情算单价。"; return; }
            if (PlatingModeBox.SelectedIndex != 1)
            {
                FooterStatusText.Text = "仅「按面积」计价时可按镀种行情算单价（厚度×密度×金属价+加工费）。";
                return;
            }
            DpCostMarketQuote q = DpCostMarket.从缓存(o数据.o大盘价, 镀.s行情品种);
            if (q == null || q.n元每公斤 <= 0)
            {
                FooterStatusText.Text = "暂无「" + 镀.s名称 + "」金属行情，请先到车制成本计算点「刷新大盘价」或手填单价。";
                return;
            }
            double n厚 = DpCostCalc.取数(PlatingThicknessBox.Text);
            double n加 = DpCostCalc.取数(PlatingProcessBox.Text);
            double n损 = DpCostCalc.取数(PlatingLossBox.Text);
            if (n损 <= 0) n损 = 1;
            double n单价 = DpCostCalc.按行情电镀单价(q.n元每公斤, 镀.n密度, n厚, n加, n损);
            b程序改值 = true;
            PlatingPriceBox.Text = DpCostCalc.精度文本(n单价, 3);
            PlatingPriceTag.Text = "行情";
            b程序改值 = false;
            b电镀单价随行情 = true;
            FooterStatusText.Text = "已按镀种行情计算电镀单价：" + DpCostCalc.数(n单价, 3) + " 元/dm²。";
            更新镀种行情文本();
            重算();
        }

        void 异步刷新塑料行情(bool b用户点击)
        {
            if (b塑料抓取中) return;
            if (Environment.GetEnvironmentVariable("DPCOST_NO_NET") == "1")
            {
                s塑料行情错误 = "已禁用联网（测试）";
                if (b用户点击) FooterStatusText.Text = "塑料行情：已禁用联网（测试）。";
                更新行情文本();
                return;
            }
            b塑料抓取中 = true;
            RefreshPlasticButton.IsEnabled = false;
            if (b用户点击) FooterStatusText.Text = "正在刷新塑料行情（生意社基准价）...";
            Task.Factory.StartNew(delegate
            {
                DpPlasticMarketResult r;
                try { r = DpPlasticMarket.抓取(8000); }
                catch (Exception ex)
                {
                    r = new DpPlasticMarketResult();
                    r.s错误 = ex.Message;
                }
                窗.Dispatcher.BeginInvoke(new Action(delegate
                {
                    b塑料抓取中 = false;
                    RefreshPlasticButton.IsEnabled = true;
                    if (r.b成功 && r.o缓存.a报价.Count > 0)
                    {
                        o数据.o塑料行情 = r.o缓存;
                        s塑料行情错误 = "";
                        try { DpCostStore.保存(o数据); } catch { }
                        更新行情文本();
                        更新材料价格与重量();
                        FooterStatusText.Text = "已刷新塑料行情：" + r.o缓存.a报价.Count + " 个品种（生意社基准价）。";
                        重算();
                    }
                    else
                    {
                        s塑料行情错误 = string.IsNullOrEmpty(r.s错误) ? "抓取失败" : r.s错误;
                        更新行情文本();
                        FooterStatusText.Text = "塑料行情刷新失败，保留上次缓存/库价：" + s塑料行情错误;
                    }
                }));
            });
        }

        void 添加后处理行(DpInjectionPostOp o, bool b聚焦)
        {
            if (o == null) o = new DpInjectionPostOp();
            后处理行 行 = new 后处理行();
            行.o = o;
            Grid g = new Grid();
            g.Margin = new Thickness(0, 2, 0, 2);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });

            TextBox 名框 = new TextBox();
            名框.Style = 根.FindResource("FieldBox") as Style;
            名框.Text = o.s名称 ?? "";
            名框.Margin = new Thickness(0, 0, 6, 0);
            名框.Height = 26;
            Grid.SetColumn(名框, 0);

            ComboBox 方式框 = new ComboBox();
            方式框.Style = 根.FindResource("FieldCombo") as Style;
            方式框.Items.Add("按件");
            方式框.Items.Add("按工时");
            方式框.SelectedIndex = o.i计价 == 1 ? 1 : 0;
            方式框.Margin = new Thickness(0, 0, 6, 0);
            方式框.Height = 26;
            Grid.SetColumn(方式框, 1);

            TextBox 价框 = new TextBox();
            价框.Style = 根.FindResource("FieldBox") as Style;
            价框.Text = DpCostCalc.精度文本(o.n单价, 4);
            价框.Margin = new Thickness(0, 0, 6, 0);
            价框.Height = 26;
            Grid.SetColumn(价框, 2);

            TextBox 工时框 = new TextBox();
            工时框.Style = 根.FindResource("FieldBox") as Style;
            工时框.Text = DpCostCalc.精度文本(o.n工时分钟, 3);
            工时框.Margin = new Thickness(0, 0, 6, 0);
            工时框.Height = 26;
            工时框.IsEnabled = o.i计价 == 1;
            Grid.SetColumn(工时框, 3);

            Button 删 = new Button();
            删.Content = "×";
            删.Style = 根.FindResource("LinkButton") as Style;
            删.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0x3E, 0x3E));
            删.ToolTip = "删除此行";
            Grid.SetColumn(删, 5);

            g.Children.Add(名框); g.Children.Add(方式框); g.Children.Add(价框); g.Children.Add(工时框); g.Children.Add(删);
            行.名框 = 名框; 行.方式框 = 方式框; 行.价框 = 价框; 行.工时框 = 工时框; 行.根 = g;

            名框.TextChanged += delegate { if (!b程序改值 && !b初始化中) 重算(); };
            价框.TextChanged += delegate { if (!b程序改值 && !b初始化中) 重算(); };
            工时框.TextChanged += delegate { if (!b程序改值 && !b初始化中) 重算(); };
            方式框.SelectionChanged += delegate
            {
                if (b程序改值 || b初始化中) return;
                工时框.IsEnabled = 方式框.SelectedIndex == 1;
                重算();
            };
            删.Click += delegate
            {
                l后处理行.Remove(行);
                PostOpPanel.Children.Remove(g);
                重算();
            };
            l后处理行.Add(行);
            PostOpPanel.Children.Add(g);
            if (b聚焦) { try { 名框.Focus(); 名框.SelectAll(); } catch { } }
        }

        DpInjectionInput 收集输入(out bool b有非法数字)
        {
            bool b非法 = false;
            DpInjectionInput o = new DpInjectionInput();
            DpInjectionMaterial m = 当前材料();
            o.s材料名称 = m != null ? m.s名称 : "";
            o.n材料密度 = m != null ? Math.Max(0, m.n密度) : 0;
            o.n材料单价 = 读值(PriceBox, ref b非法);
            o.n体积cm3 = 读值(VolumeBox, ref b非法);
            o.n表面积dm2 = 读值(AreaBox, ref b非法);
            o.n包围盒Xmm = 读值(BBoxXBox, ref b非法);
            o.n包围盒Ymm = 读值(BBoxYBox, ref b非法);
            o.n包围盒Zmm = 读值(BBoxZBox, ref b非法);
            o.n净重 = 读值(WeightBox, ref b非法);
            o.n总量 = 读值(TotalBox, ref b非法);
            o.i投影方向 = ProjectionDirBox.SelectedIndex - 1;
            o.b投影面积手动 = b投影手动;
            o.n投影面积cm2 = 读值(ProjectedAreaBox, ref b非法);
            o.n投影填充系数 = 0.75;
            o.b壁厚手动 = b壁厚手动;
            o.n壁厚mm = 读值(WallThicknessBox, ref b非法);
            o.n型腔压力MPa = 读值(PressureBox, ref b非法);
            o.n安全系数 = 读值(SafetyBox, ref b非法);
            int i模;
            if (!int.TryParse(CavitiesBox.Text.Trim(), out i模) && !string.IsNullOrWhiteSpace(CavitiesBox.Text)) b非法 = true;
            else if (string.IsNullOrWhiteSpace(CavitiesBox.Text)) i模 = 1;
            o.i模穴数 = Math.Max(1, i模);
            o.n冷却系数 = 读值(CoolingBox, ref b非法);
            o.n辅助时间s = 读值(AuxTimeBox, ref b非法);
            o.b周期手动 = b周期手动;
            o.n周期s = 读值(CycleBox, ref b非法);
            o.n损耗率 = 读值(LossBox, ref b非法);
            o.n回用率 = 读值(ReuseRateBox, ref b非法);
            o.n回收系数 = 读值(ReuseFactorBox, ref b非法);
            o.n良率 = 读值(YieldBox, ref b非法);
            o.i机台自动 = b机台手动 ? 0 : 1;
            o.n机台小时费率 = 读值(MachineRateBox, ref b非法);
            o.a机台表 = o数据.a注塑机台;
            机台项 项 = MachineBox.SelectedItem as 机台项;
            o.n机台吨位 = 项 != null ? 项.n吨位 : 0;
            o.n模具费 = 读值(MoldCostBox, ref b非法);
            o.n模具分摊数量 = 读值(MoldQtyBox, ref b非法);

            o.a后处理 = new List<DpInjectionPostOp>();
            for (int i = 0; i < l后处理行.Count; i++)
            {
                后处理行 行 = l后处理行[i];
                DpInjectionPostOp p = new DpInjectionPostOp();
                p.s名称 = 行.名框.Text ?? "";
                p.i计价 = 行.方式框.SelectedIndex == 1 ? 1 : 0;
                p.n单价 = 读值(行.价框, ref b非法);
                p.n工时分钟 = 读值(行.工时框, ref b非法);
                o.a后处理.Add(p);
            }

            o.b电镀启用 = PlatingEnableBox.IsChecked == true;
            o.s电镀名称 = 当前镀种名();
            o.i电镀计价 = PlatingModeBox.SelectedIndex < 0 ? 0 : PlatingModeBox.SelectedIndex;
            o.n电镀单价 = 读值(PlatingPriceBox, ref b非法);
            o.n电镀面积 = 读值(PlatingAreaBox, ref b非法);
            o.n电镀厚度 = 读值(PlatingThicknessBox, ref b非法);
            o.n电镀加工费 = 读值(PlatingProcessBox, ref b非法);
            o.n电镀损耗 = 读值(PlatingLossBox, ref b非法);
            o.n电镀最低消费 = 读值(PlatingMinBox, ref b非法);
            o.n电镀挂具费 = 读值(PlatingRackBox, ref b非法);
            b有非法数字 = b非法;
            return o;
        }

        double 读值(TextBox 框, ref bool b非法)
        {
            if (框 == null) return 0;
            string s = (框.Text ?? "").Trim();
            double n;
            if (s.Length == 0)
            {
                框.BorderBrush = o正常边框;
                return 0;
            }
            if (!double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out n) ||
                double.IsNaN(n) || double.IsInfinity(n))
            {
                b非法 = true;
                框.BorderBrush = o错误边框;
                return 0;
            }
            框.BorderBrush = o正常边框;
            return n;
        }

        void 更新估算()
        {
            if (o数据 == null) return;
            b程序改值 = true;
            DpInjectionMaterial m = 当前材料();
            double n体积 = DpCostCalc.取数(VolumeBox.Text);
            double n面积 = DpCostCalc.取数(AreaBox.Text);
            double nX = DpCostCalc.取数(BBoxXBox.Text);
            double nY = DpCostCalc.取数(BBoxYBox.Text);
            double nZ = DpCostCalc.取数(BBoxZBox.Text);

            if (!b净重手动)
            {
                double n密度 = m != null ? Math.Max(0, m.n密度) : 0;
                double n重 = n体积 * n密度;
                if (n重 <= 0 && o取数 != null && o取数.b成功 && o取数.n模型质量g > 0) n重 = o取数.n模型质量g;
                WeightBox.Text = DpCostCalc.重量文本(n重);
                WeightTag.Text = "自动";
            }
            int i方向 = ProjectionDirBox.SelectedIndex - 1;
            double n投 = DpInjectionCalc.估算投影面积cm2(nX, nY, nZ, i方向, 0.75);
            if (!b投影手动)
            {
                if (n投 > 0) ProjectedAreaBox.Text = DpCostCalc.精度文本(n投, 6);
                ProjectedAreaTag.Text = "自动估算";
            }
            else ProjectedAreaTag.Text = "手动";

            double n最小盒 = 0;
            if (nX > 0 && nY > 0 && nZ > 0) n最小盒 = Math.Min(nX, Math.Min(nY, nZ));
            double n壁 = DpInjectionCalc.估算平均壁厚mm(n体积, n面积, n最小盒);
            if (!b壁厚手动)
            {
                if (n壁 > 0) WallThicknessBox.Text = DpCostCalc.精度文本(n壁, 6);
                WallThicknessTag.Text = "自动估算";
            }
            else WallThicknessTag.Text = "手动";

            double n厚 = DpCostCalc.取数(WallThicknessBox.Text);
            double n冷 = DpCostCalc.取数(CoolingBox.Text);
            double n辅 = DpCostCalc.取数(AuxTimeBox.Text);
            double n周 = DpInjectionCalc.估算周期s(n厚, n冷, n辅);
            if (!b周期手动)
            {
                if (n周 > 0) CycleBox.Text = DpCostCalc.精度文本(n周, 3);
                CycleTag.Text = "自动估算";
            }
            else CycleTag.Text = "手动";

            if (!b电镀面积手动)
            {
                PlatingAreaBox.Text = DpCostCalc.精度文本(n面积, 8);
                PlatingAreaTag.Text = "自动";
            }
            else PlatingAreaTag.Text = "手动";
            b程序改值 = false;
        }

        void 重算()
        {
            if (b初始化中 || b计算中 || o数据 == null) return;
            b计算中 = true;
            try
            {
                更新估算();
                bool b非法 = false;
                o当前输入 = 收集输入(out b非法);
                o结果 = DpInjectionCalc.计算(o当前输入);
                更新估算后控件();
                更新结果文本(b非法);
                更新明细文本();
            }
            finally { b计算中 = false; }
        }

        void 更新估算后控件()
        {
            // 自动机台：按推荐吨位联动机台下拉与费率，不覆盖用户的机台/费率选择。
            if (!b机台手动)
            {
                b程序改值 = true;
                double n推荐 = o结果.n推荐吨位;
                int i选 = -1;
                for (int i = 0; i < MachineBox.Items.Count; i++)
                {
                    机台项 项 = MachineBox.Items[i] as 机台项;
                    if (项 != null && n推荐 > 0 && Math.Abs(项.n吨位 - n推荐) < 1e-6) { i选 = i; break; }
                }
                if (i选 >= 0) MachineBox.SelectedIndex = i选;
                else if (MachineBox.Items.Count > 0 && MachineBox.SelectedIndex < 0) MachineBox.SelectedIndex = 0;
                MachineRateBox.Text = DpCostCalc.精度文本(o结果.n采用小时费率, 3);
                MachineRateTag.Text = "自动匹配";
                b程序改值 = false;
            }
            else
            {
                MachineRateTag.Text = b费率手动 ? "手动费率" : "手动选择";
            }
            string s吨 = o结果.n推荐吨位 > 0 ? (DpCostCalc.精度文本(o结果.n推荐吨位, 0) + " T") : "—";
            string s采用吨 = o结果.n选用吨位 > 0 ? (DpCostCalc.精度文本(o结果.n选用吨位, 0) + " T") : "—";
            LockForceText.Text = "锁模力 " + DpCostCalc.数(o结果.n锁模力T, 2) + " t · 推荐 " + s吨
                + " · 采用机台 " + s采用吨 + " / " + DpCostCalc.数(o结果.n采用小时费率, 2) + " 元/h"
                + (b机台手动 ? "（手动）" : "（自动匹配）");
        }

        void 更新结果文本(bool b非法)
        {
            DpInjectionResult r = o结果;
            UnitCostText.Text = "¥ " + DpCostCalc.数(r.n单件净成本, 4);
            MoldUnitText.Text = "¥ " + DpCostCalc.数(r.n含模具单件, 4);
            TotalCostText.Text = "¥ " + DpCostCalc.数(r.n总价, 2);
            TotalQtyText.Text = "总量 " + DpCostCalc.数(o当前输入.n总量, 0) + " 只";
            MatCostText.Text = DpCostCalc.数(r.n单件材料, 4) + " 元/只";
            MachineCostText.Text = DpCostCalc.数(r.n单件成型, 4) + " 元/只";
            PostCostText.Text = DpCostCalc.数(r.n单件后处理, 4) + " 元/只";
            PlatingCostText.Text = DpCostCalc.数(r.n单件电镀, 4) + " 元/只";
            YieldCostText.Text = DpCostCalc.数(r.n良率损失, 4) + " 元/只";
            MoldAmortText.Text = DpCostCalc.数(r.n单件模具摊销, 4) + " 元/只";
            PostOpSumText.Text = "合计 " + DpCostCalc.数(r.n单件后处理, 4) + " 元/只";

            List<string> l警 = new List<string>();
            if (b非法) l警.Add("部分输入不是有效数字，已按 0 处理（红框标出）");
            if (r.n净重g <= 0) l警.Add("净重/体积为 0，无法计算材料费；请读取零件或手填体积/净重");
            if (o当前输入.b壁厚手动 && o当前输入.n壁厚mm <= 0) l警.Add("平均壁厚为 0，周期仅按辅助时间估算");
            if (r.n投影面积cm2 <= 0) l警.Add("投影面积为 0，锁模力与机台匹配可能不准确");
            if (o当前输入.n材料单价 <= 0) l警.Add("材料单价为 0，请填写单价或刷新行情");
            if (o当前输入.n良率 <= 0 || o当前输入.n良率 > 100) l警.Add("良率应在 0–100% 之间，已按有效范围处理");
            if (o当前输入.n模具费 > 0 && o当前输入.n模具分摊数量 <= 0) l警.Add("模具分摊数量为 0，未计模具摊销");
            DpInjectionMachine o最大 = null;
            if (o数据.a注塑机台 != null)
                for (int i = 0; i < o数据.a注塑机台.Count; i++)
                {
                    DpInjectionMachine mc = o数据.a注塑机台[i];
                    if (mc != null && (o最大 == null || mc.n吨位 > o最大.n吨位)) o最大 = mc;
                }
            if (o最大 != null && r.n锁模力T > o最大.n吨位 + 1e-9)
                l警.Add("锁模力 " + DpCostCalc.数(r.n锁模力T, 2) + " t 超出机台表最大 " + DpCostCalc.数(o最大.n吨位, 0) + " T，按最大机台估算，请在注塑参数补充机台");
            ResultWarningText.Text = string.Join("\n", l警.ToArray());
            ResultWarningText.Visibility = l警.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void 打开注塑参数()
        {
            try
            {
                using (DpWpfInjectionSettingsWindow 窗参 = new DpWpfInjectionSettingsWindow())
                {
                    if (窗参.ShowDialog() == true)
                    {
                        string s提示;
                        o数据 = DpCostStore.加载(out s提示);
                        if (o数据 == null) o数据 = DpCostStore.默认数据();
                        // 保留当前图号已填数值，仅刷新材料/机台/默认行情相关数据。
                        string s旧材料 = MaterialBox.SelectedItem == null ? "" : MaterialBox.SelectedItem.ToString();
                        double n旧吨 = 0;
                        机台项 旧项 = MachineBox.SelectedItem as 机台项;
                        if (旧项 != null) n旧吨 = 旧项.n吨位;
                        b程序改值 = true;
                        MaterialBox.Items.Clear();
                        for (int i = 0; i < o数据.a塑料材料库.Count; i++) MaterialBox.Items.Add(o数据.a塑料材料库[i].s名称);
                        选中文本(MaterialBox, s旧材料);
                        填充机台列表(n旧吨);
                        b程序改值 = false;
                        更新行情文本();
                        更新镀种行情文本();
                        重算();
                        FooterStatusText.Text = "注塑参数已重新加载。";
                    }
                }
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "打开注塑参数失败：" + ex.Message;
            }
        }

        void 保存记忆()
        {
            if (o数据 == null || string.IsNullOrEmpty(s图纸键)) return;
            bool b非法 = false;
            DpInjectionInput 输入 = 收集输入(out b非法);
            DpInjectionSaved s = new DpInjectionSaved();
            s.s材料 = 输入.s材料名称;
            s.n材料单价 = b单价手动 ? 输入.n材料单价 : -1;
            s.i投影方向 = 输入.i投影方向;
            s.i投影面积手动 = b投影手动 ? 1 : 0;
            if (b投影手动) s.n投影面积cm2 = 输入.n投影面积cm2;
            s.i壁厚手动 = b壁厚手动 ? 1 : 0;
            if (b壁厚手动) s.n壁厚mm = 输入.n壁厚mm;
            s.i模穴数 = 输入.i模穴数;
            s.i周期手动 = b周期手动 ? 1 : 0;
            if (b周期手动) s.n周期s = 输入.n周期s;
            s.n损耗率 = 输入.n损耗率;
            s.n回用率 = 输入.n回用率;
            s.n回收系数 = 输入.n回收系数;
            s.n良率 = 输入.n良率;
            s.n总量 = 输入.n总量;
            s.i机台自动 = b机台手动 ? 0 : 1;
            s.n机台吨位 = 输入.n机台吨位;
            s.n机台小时费率 = b机台手动 ? 输入.n机台小时费率 : -1;
            s.a后处理 = new List<DpInjectionPostOp>();
            for (int i = 0; i < 输入.a后处理.Count; i++)
            {
                DpInjectionPostOp p = 输入.a后处理[i];
                s.a后处理.Add(new DpInjectionPostOp { s名称 = p.s名称, i计价 = p.i计价, n单价 = p.n单价, n工时分钟 = p.n工时分钟 });
            }
            s.n模具费 = 输入.n模具费;
            s.n模具分摊数量 = 输入.n模具分摊数量;
            s.i电镀启用 = 输入.b电镀启用 ? 1 : 0;
            s.s电镀名称 = 输入.s电镀名称;
            s.i电镀计价 = 输入.i电镀计价;
            s.n电镀单价 = 输入.n电镀单价;
            s.i电镀面积手动 = b电镀面积手动 ? 1 : 0;
            if (b电镀面积手动) s.n电镀面积 = 输入.n电镀面积;
            s.n电镀厚度 = 输入.n电镀厚度;
            s.n电镀加工费 = 输入.n电镀加工费;
            s.n电镀损耗 = 输入.n电镀损耗;
            s.n电镀最低消费 = 输入.n电镀最低消费;
            s.n电镀挂具费 = 输入.n电镀挂具费;
            s.i电镀用行情 = b电镀单价随行情 ? 1 : 0;
            DpCostStore.存注塑按图号(o数据, s图纸键, s);
            DpCostStore.保存(o数据);
        }

        void 关闭()
        {
            if (!b已关窗)
            {
                b已关窗 = true;
                try { 保存记忆(); } catch { }
            }
            try { if (窗 != null && 窗.IsVisible) 窗.Close(); }
            catch { }
        }
    }
}