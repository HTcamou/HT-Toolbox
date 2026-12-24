using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml;

namespace DpCostSw
{
    // 材料与参数窗：材料库、默认工艺参数、二道工序模板。
    public sealed class DpWpfCostSettingsWindow : IDisposable
    {
        readonly Window 窗;
        readonly Grid 根;
        readonly Brush o正常边框 = new SolidColorBrush(Color.FromRgb(0xCB, 0xD9, 0xE8));
        readonly Brush o错误边框 = new SolidColorBrush(Color.FromRgb(0xD9, 0x53, 0x4F));

        readonly StackPanel MaterialPanel;
        readonly StackPanel PlatingPanel;
        readonly StackPanel ProcessPanel;
        readonly Button AddMaterialButton;
        readonly Button AddPlatingButton;
        readonly Button AddProcessButton;
        readonly Button ResetButton;
        readonly Button ExportConfigButton;
        readonly Button ImportConfigButton;
        readonly Button CancelButton;
        readonly Button SaveButton;
        readonly TextBlock SettingsStatusText;
        readonly ScrollViewer SettingsScroll;
        readonly TextBox TotalBox;
        readonly TextBox BarLenBox;
        readonly TextBox TailBox;
        readonly TextBox LossBox;
        readonly TextBox ScrapFactorBox;
        readonly TextBox KerfBox;
        readonly TextBox SpeedBox;
        readonly TextBox RateBox;
        readonly TextBox HoursBox;
        readonly CheckBox PlatingEnableBox;
        readonly ComboBox PlatingNameBox;
        readonly ComboBox PlatingModeBox;
        readonly TextBox PlatingPriceBox;
        readonly TextBox PlatingMinBox;
        readonly TextBox PlatingRackBox;
        readonly TextBlock PlatingUnitText;
        readonly Button InjectionParamsButton;

        DpCostStoreData o数据;
        bool b已关窗 = false;
        bool b脏 = false;
        bool b加载完成 = false;
        bool b填充中 = false;

        class 材料行
        {
            public TextBox 名框;
            public TextBox 价框;
            public TextBox 密度框;
            public TextBox 品种框;
            public TextBox 别名框;
            public FrameworkElement 根;
        }
        class 镀种行
        {
            public TextBox 名框;
            public TextBox 品种框;
            public TextBox 密度框;
            public TextBox 厚度框;
            public TextBox 加工费框;
            public TextBox 损耗框;
            public FrameworkElement 根;
            public string s原名; // 跟踪改名前的名称，用于改名时同步默认镀种
        }
        class 工序行
        {
            public TextBox 名框;
            public TextBox 价框;
            public FrameworkElement 根;
        }
        readonly List<材料行> l材料行 = new List<材料行>();
        readonly List<镀种行> l镀种行 = new List<镀种行>();
        readonly List<工序行> l工序行 = new List<工序行>();

        public DpWpfCostSettingsWindow()
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 参数窗必须在 STA 线程打开。");

            根 = 加载界面();
            MaterialPanel = 查找<StackPanel>("MaterialPanel");
            PlatingPanel = 查找<StackPanel>("PlatingPanel");
            ProcessPanel = 查找<StackPanel>("ProcessPanel");
            AddMaterialButton = 查找<Button>("AddMaterialButton");
            AddPlatingButton = 查找<Button>("AddPlatingButton");
            AddProcessButton = 查找<Button>("AddProcessButton");
            ResetButton = 查找<Button>("ResetButton");
            ExportConfigButton = 查找<Button>("ExportConfigButton");
            ImportConfigButton = 查找<Button>("ImportConfigButton");
            CancelButton = 查找<Button>("CancelButton");
            SaveButton = 查找<Button>("SaveButton");
            SettingsStatusText = 查找<TextBlock>("SettingsStatusText");
            SettingsScroll = 查找<ScrollViewer>("SettingsScroll");
            TotalBox = 查找<TextBox>("TotalBox");
            BarLenBox = 查找<TextBox>("BarLenBox");
            TailBox = 查找<TextBox>("TailBox");
            LossBox = 查找<TextBox>("LossBox");
            ScrapFactorBox = 查找<TextBox>("ScrapFactorBox");
            KerfBox = 查找<TextBox>("KerfBox");
            SpeedBox = 查找<TextBox>("SpeedBox");
            RateBox = 查找<TextBox>("RateBox");
            HoursBox = 查找<TextBox>("HoursBox");
            PlatingEnableBox = 查找<CheckBox>("PlatingEnableBox");
            PlatingNameBox = 查找<ComboBox>("PlatingNameBox");
            PlatingModeBox = 查找<ComboBox>("PlatingModeBox");
            PlatingPriceBox = 查找<TextBox>("PlatingPriceBox");
            PlatingMinBox = 查找<TextBox>("PlatingMinBox");
            PlatingRackBox = 查找<TextBox>("PlatingRackBox");
            PlatingUnitText = 查找<TextBlock>("PlatingUnitText");
            InjectionParamsButton = 查找<Button>("InjectionParamsButton");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("材料与参数");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            窗.Width = Math.Min(920, Math.Max(480, n工作宽 - 24));
            窗.Height = Math.Min(680, Math.Max(400, n工作高 - 24));
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.NoResize;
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
            DpCostWindowIcon.应用(窗, 根, "params");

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
                加载数据();
                // 数据装载时控件会触发布局滚动，打开参数窗统一回到顶部，避免标题/前几行被滚出视野。
                窗.Dispatcher.BeginInvoke(new Action(delegate { if (SettingsScroll != null) SettingsScroll.ScrollToTop(); }),
                    System.Windows.Threading.DispatcherPriority.Background);
            };
            窗.Closing += delegate(object o发送者, CancelEventArgs e)
            {
                if (!b已关窗 && b脏 && !确认放弃修改()) { e.Cancel = true; return; }
                b已关窗 = true;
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
                .GetManifestResourceStream("WpfCostSettingsWindow.xaml"))
            {
                if (s == null)
                    throw new InvalidOperationException("缺少嵌入资源 WpfCostSettingsWindow.xaml。");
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
                o关闭.Click += delegate { 关闭(false); };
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

        void 标记已改()
        {
            if (!b加载完成 || b填充中) return;
            b脏 = true;
        }

        void 挂修改(TextBox 框)
        {
            if (框 == null) return;
            框.TextChanged += delegate { 标记已改(); };
        }

        void 挂修改(ComboBox 框)
        {
            if (框 == null) return;
            框.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
                new TextChangedEventHandler(delegate { 标记已改(); }));
        }

        bool 确认放弃修改()
        {
            return MessageBox.Show(窗, "材料与参数有未保存的修改，确定放弃并关闭？", DpBrand.窗口标题("材料与参数"),
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        void 绑定事件()
        {
            AddMaterialButton.Click += delegate
            {
                填材料行("新材料", 0, 8.9, "", "");
                b脏 = true;
                SettingsStatusText.Text = "已添加空白材料行；保存后生效";
            };
            AddPlatingButton.Click += delegate
            {
                填镀种行("新镀种", "", 8.9, 2, 0, 1);
                刷新镀种名下拉();
                b脏 = true;
                SettingsStatusText.Text = "已添加空白镀种行；保存后生效";
            };
            AddProcessButton.Click += delegate { 填工序行("新工序", 0, true); b脏 = true; };
            ResetButton.Click += delegate
            {
                恢复模板默认到界面();
                b脏 = true;
                SettingsStatusText.Text = "已恢复模板默认（尚未保存）；点「保存」后生效";
            };
            ExportConfigButton.Click += delegate { 导出配置(); };
            ImportConfigButton.Click += delegate { 导入配置(); };
            CancelButton.Click += delegate { 关闭(false); };
            SaveButton.Click += delegate { 保存并关闭(); };
            InjectionParamsButton.Click += delegate
            {
                try
                {
                    using (DpWpfInjectionSettingsWindow 注塑窗 = new DpWpfInjectionSettingsWindow())
                    {
                        if (注塑窗.ShowDialog() == true)
                        {
                            string s加载提示;
                            DpCostStoreData 最新 = DpCostStore.加载(out s加载提示);
                            if (最新 != null && o数据 != null)
                            {
                                o数据.a塑料材料库 = 最新.a塑料材料库;
                                o数据.o注塑默认 = 最新.o注塑默认;
                                o数据.a注塑机台 = 最新.a注塑机台;
                                o数据.o塑料行情 = 最新.o塑料行情;
                                o数据.d注塑按图号 = 最新.d注塑按图号;
                                SettingsStatusText.Text = "注塑参数已更新；当前窗口的车制修改仍保留，点「保存」后一并写入。";
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    SettingsStatusText.Text = "打开注塑参数失败：" + ex.Message;
                }
            };
            PlatingModeBox.SelectionChanged += delegate
            {
                if (PlatingUnitText != null) PlatingUnitText.Text = DpCostCalc.电镀单位名(PlatingModeBox.SelectedIndex);
                标记已改();
            };
            PlatingNameBox.SelectionChanged += delegate { 标记已改(); };
            挂修改(PlatingNameBox);
            PlatingEnableBox.Checked += delegate { 标记已改(); };
            PlatingEnableBox.Unchecked += delegate { 标记已改(); };
            TextBox[] a默认框 = new TextBox[] { TotalBox, BarLenBox, TailBox, LossBox, ScrapFactorBox,
                KerfBox, SpeedBox, RateBox, HoursBox, PlatingPriceBox, PlatingMinBox, PlatingRackBox };
            for (int i = 0; i < a默认框.Length; i++) 挂修改(a默认框[i]);
        }

        void 加载数据()
        {
            b加载完成 = false;
            b填充中 = true;
            try
            {
                string s提示;
                DpCostStoreData o载 = DpCostStore.加载(out s提示);
                填充界面(o载);
                if (!string.IsNullOrWhiteSpace(s提示))
                    SettingsStatusText.Text = s提示 + "｜配置文件：" + DpCostStore.参数路径();
            }
            finally
            {
                b填充中 = false;
                b加载完成 = true;
                b脏 = false;
            }
        }

        void 填充界面(DpCostStoreData o)
        {
            b填充中 = true;
            try
            {
                o数据 = o ?? DpCostStore.默认数据();
                MaterialPanel.Children.Clear();
                l材料行.Clear();
                for (int i = 0; i < o数据.a材料库.Count; i++)
                {
                    DpCostMaterial m = o数据.a材料库[i];
                    if (m == null) continue;
                    string s别名 = m.a别名 != null ? string.Join("，", m.a别名.ToArray()) : "";
                    填材料行(m.s名称, m.n单价, m.n密度, m.s行情品种 ?? "", s别名);
                }

                PlatingPanel.Children.Clear();
                l镀种行.Clear();
                if (o数据.a镀种库 != null)
                {
                    for (int i = 0; i < o数据.a镀种库.Count; i++)
                    {
                        DpCostPlating p = o数据.a镀种库[i];
                        if (p == null) continue;
                        填镀种行(p.s名称, p.s行情品种 ?? "", p.n密度, p.n默认厚度, p.n加工费, p.n损耗系数 > 0 ? p.n损耗系数 : 1);
                    }
                }
                刷新镀种名下拉();

                ProcessPanel.Children.Clear();
                l工序行.Clear();
                for (int i = 0; i < o数据.a工序模板.Count; i++)
                {
                    DpCostProcess p = o数据.a工序模板[i];
                    if (p == null) continue;
                    填工序行(p.s名称, p.n单价, false);
                }

                DpCostDefaults g = o数据.o默认工艺 ?? DpCostCalc.默认工艺();
                TotalBox.Text = DpCostCalc.输入文本(g.n总量);
                BarLenBox.Text = DpCostCalc.输入文本(g.n料棒长度);
                TailBox.Text = DpCostCalc.输入文本(g.n料尾长度);
                LossBox.Text = DpCostCalc.输入文本(g.n损耗率);
                ScrapFactorBox.Text = DpCostCalc.输入文本(g.n废料系数);
                KerfBox.Text = DpCostCalc.输入文本(g.n刀宽);
                SpeedBox.Text = DpCostCalc.输入文本(g.n速度);
                RateBox.Text = DpCostCalc.输入文本(g.n工时价);
                HoursBox.Text = DpCostCalc.输入文本(g.n每天时长);
                装电镀默认(g);
                SettingsStatusText.Text = "配置文件：" + DpCostStore.参数路径();
            }
            finally
            {
                b填充中 = false;
            }
        }

        void 装电镀默认(DpCostDefaults g)
        {
            if (g == null) g = DpCostCalc.默认工艺();
            PlatingEnableBox.IsChecked = g.b电镀启用;
            string s镀 = g.s电镀名称 ?? "";
            if (s镀.Length == 0 && PlatingNameBox.Items.Count > 0)
                s镀 = Convert.ToString(PlatingNameBox.Items[0]);
            PlatingNameBox.Text = s镀;
            int i计 = g.i电镀计价;
            if (i计 < 0 || i计 > 2) i计 = 0;
            PlatingModeBox.SelectedIndex = i计;
            PlatingPriceBox.Text = DpCostCalc.输入文本(g.n电镀单价);
            PlatingMinBox.Text = DpCostCalc.输入文本(g.n电镀最低消费);
            PlatingRackBox.Text = DpCostCalc.输入文本(g.n电镀挂具费);
            if (PlatingUnitText != null) PlatingUnitText.Text = DpCostCalc.电镀单位名(i计);
        }

        void 填材料行(string s名称, double n价, double n密度, string s行情品种, string s别名)
        {
            Grid 行 = new Grid();
            行.Margin = new Thickness(0, 0, 0, 4);
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(164) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });

            Style o框样式 = 根.FindResource("FieldBox") as Style;
            Style o链样式 = 根.FindResource("LinkButton") as Style;

            TextBox 名框 = 建框(o框样式, s名称, 4);
            TextBox 价框 = 建框(o框样式, DpCostCalc.输入文本(n价), 4);
            TextBox 密度框 = 建框(o框样式, DpCostCalc.输入文本(n密度), 4);
            TextBox 品种框 = 建框(o框样式, s行情品种 ?? "", 4);
            品种框.ToolTip = "长江有色金属网移动行情（m.ccmn.cn/mhangqing/）中的品种名，如 H62黄铜棒、H59黄铜棒、T2紫铜棒、磷铜带；同品种多市场写 品种@市场（如 H62黄铜棒@广东有色）；留空则只用库价。";
            TextBox 别名框 = 建框(o框样式, s别名 ?? "", 4);

            Button 删按钮 = new Button();
            删按钮.Content = "×";
            if (o链样式 != null) 删按钮.Style = o链样式;
            删按钮.Width = 24;
            删按钮.Height = 26;
            删按钮.Foreground = 刷("#9AA9BA");
            删按钮.ToolTip = "删除这种材料";

            Grid.SetColumn(名框, 0);
            Grid.SetColumn(价框, 1);
            Grid.SetColumn(密度框, 2);
            Grid.SetColumn(品种框, 3);
            Grid.SetColumn(别名框, 4);
            Grid.SetColumn(删按钮, 5);
            行.Children.Add(名框);
            行.Children.Add(价框);
            行.Children.Add(密度框);
            行.Children.Add(品种框);
            行.Children.Add(别名框);
            行.Children.Add(删按钮);

            材料行 记 = new 材料行();
            记.名框 = 名框;
            记.价框 = 价框;
            记.密度框 = 密度框;
            记.品种框 = 品种框;
            记.别名框 = 别名框;
            记.根 = 行;
            l材料行.Add(记);

            删按钮.Click += delegate
            {
                l材料行.Remove(记);
                MaterialPanel.Children.Remove(行);
                b脏 = true;
            };

            MaterialPanel.Children.Add(行);
        }

        void 刷新镀种名下拉()
        {
            if (PlatingNameBox == null) return;
            string s当前 = (PlatingNameBox.Text ?? "").Trim();
            PlatingNameBox.Items.Clear();
            for (int i = 0; i < l镀种行.Count; i++)
            {
                string s名 = (l镀种行[i].名框.Text ?? "").Trim();
                if (s名.Length > 0 && !PlatingNameBox.Items.Contains(s名)) PlatingNameBox.Items.Add(s名);
            }
            if (s当前.Length == 0 || !PlatingNameBox.Items.Contains(s当前))
                s当前 = PlatingNameBox.Items.Count > 0 ? Convert.ToString(PlatingNameBox.Items[0]) : "";
            bool o旧 = b填充中;
            b填充中 = true;
            try { PlatingNameBox.Text = s当前; }
            finally { b填充中 = o旧; }
        }

        void 填镀种行(string s名称, string s行情品种, double n密度, double n厚度, double n加工费, double n损耗)
        {
            Grid 行 = new Grid();
            行.Margin = new Thickness(0, 0, 0, 4);
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(156) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });

            Style o框样式 = 根.FindResource("FieldBox") as Style;
            Style o链样式 = 根.FindResource("LinkButton") as Style;

            TextBox 名框 = 建框(o框样式, s名称 ?? "", 4);
            TextBox 品种框 = 建框(o框样式, s行情品种 ?? "", 4);
            品种框.ToolTip = "长江有色行情品种名，如 99黄金、1#白银、1#镍、1#锡、0#锌、1#铬、1#铜；可写 品种@市场（如 99黄金@上海地区）；留空则该镀种不自动抓金属行情。";
            TextBox 密度框 = 建框(o框样式, DpCostCalc.输入文本(n密度), 4);
            密度框.ToolTip = "镀层金属密度 g/cm³：金 19.32、银 10.5、镍 8.9、锡 7.28、锌 7.14、铬 7.19、铜 8.96";
            TextBox 厚度框 = 建框(o框样式, DpCostCalc.输入文本(n厚度), 4);
            厚度框.ToolTip = "该镀种默认厚度 μm；镀金常用 0.025~2 μm，主窗按面积计价时可切换厚度档或手输";
            TextBox 加工费框 = 建框(o框样式, DpCostCalc.输入文本(n加工费), 4);
            加工费框.ToolTip = "参考加工费 元/dm²（不含金属材料），按实际镀厂报价维护";
            TextBox 损耗框 = 建框(o框样式, DpCostCalc.输入文本(n损耗), 4);
            损耗框.ToolTip = "损耗/金盐利用系数：1=理论金属用量，1.2=多计 20%";

            Button 删按钮 = new Button();
            删按钮.Content = "×";
            if (o链样式 != null) 删按钮.Style = o链样式;
            删按钮.Width = 24;
            删按钮.Height = 26;
            删按钮.Foreground = 刷("#9AA9BA");
            删按钮.ToolTip = "删除这种镀种行情";

            Grid.SetColumn(名框, 0);
            Grid.SetColumn(品种框, 1);
            Grid.SetColumn(密度框, 2);
            Grid.SetColumn(厚度框, 3);
            Grid.SetColumn(加工费框, 4);
            Grid.SetColumn(损耗框, 5);
            Grid.SetColumn(删按钮, 7);
            行.Children.Add(名框);
            行.Children.Add(品种框);
            行.Children.Add(密度框);
            行.Children.Add(厚度框);
            行.Children.Add(加工费框);
            行.Children.Add(损耗框);
            行.Children.Add(删按钮);

            镀种行 记 = new 镀种行();
            记.名框 = 名框;
            记.品种框 = 品种框;
            记.密度框 = 密度框;
            记.厚度框 = 厚度框;
            记.加工费框 = 加工费框;
            记.损耗框 = 损耗框;
            记.根 = 行;
            记.s原名 = (s名称 ?? "").Trim();
            l镀种行.Add(记);

            // 改名时：如果改名的是当前默认镀种，同步默认镀种文本；并刷新默认镀种下拉。
            名框.TextChanged += delegate
            {
                if (!b加载完成 || b填充中) return;
                string s新 = (名框.Text ?? "").Trim();
                string s旧 = 记.s原名 ?? "";
                if (s旧.Length > 0)
                {
                    string s当前默认 = (PlatingNameBox.Text ?? "").Trim();
                    if (s当前默认 == s旧)
                    {
                        bool o旧填 = b填充中;
                        b填充中 = true;
                        try { PlatingNameBox.Text = s新; }
                        finally { b填充中 = o旧填; }
                    }
                }
                记.s原名 = s新;
                刷新镀种名下拉();
            };

            删按钮.Click += delegate
            {
                l镀种行.Remove(记);
                PlatingPanel.Children.Remove(行);
                刷新镀种名下拉();
                b脏 = true;
            };

            PlatingPanel.Children.Add(行);
        }

        void 填工序行(string s名称, double n价, bool b聚焦)
        {
            Grid 行 = new Grid();
            行.Margin = new Thickness(0, 0, 0, 4);
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            行.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });

            Style o框样式 = 根.FindResource("FieldBox") as Style;
            Style o链样式 = 根.FindResource("LinkButton") as Style;

            TextBox 名框 = 建框(o框样式, s名称 ?? "", 6);
            TextBox 价框 = 建框(o框样式, DpCostCalc.输入文本(n价), 0);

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

            Grid.SetColumn(名框, 0);
            Grid.SetColumn(价框, 1);
            Grid.SetColumn(单位, 2);
            Grid.SetColumn(删按钮, 3);
            行.Children.Add(名框);
            行.Children.Add(价框);
            行.Children.Add(单位);
            行.Children.Add(删按钮);

            工序行 记 = new 工序行();
            记.名框 = 名框;
            记.价框 = 价框;
            记.根 = 行;
            l工序行.Add(记);

            删按钮.Click += delegate
            {
                l工序行.Remove(记);
                ProcessPanel.Children.Remove(行);
                b脏 = true;
            };

            ProcessPanel.Children.Add(行);
            if (b聚焦) 名框.Focus();
        }

        TextBox 建框(Style o样式, string s文本, double n右距)
        {
            TextBox 框 = new TextBox();
            if (o样式 != null) 框.Style = o样式;
            框.Margin = new Thickness(0, 0, n右距, 0);
            框.Text = s文本 ?? "";
            挂修改(框);
            return 框;
        }

        void 恢复模板默认到界面()
        {
            MaterialPanel.Children.Clear();
            l材料行.Clear();
            List<DpCostMaterial> l材 = DpCostCalc.默认材料库();
            for (int i = 0; i < l材.Count; i++)
            {
                DpCostMaterial m = l材[i];
                填材料行(m.s名称, m.n单价, m.n密度, m.s行情品种 ?? "", string.Join("，", m.a别名.ToArray()));
            }
            PlatingPanel.Children.Clear();
            l镀种行.Clear();
            List<DpCostPlating> l镀 = DpCostCalc.默认镀种库();
            for (int i = 0; i < l镀.Count; i++)
            {
                DpCostPlating p = l镀[i];
                填镀种行(p.s名称, p.s行情品种 ?? "", p.n密度, p.n默认厚度, p.n加工费, p.n损耗系数);
            }
            刷新镀种名下拉();
            ProcessPanel.Children.Clear();
            l工序行.Clear();
            List<DpCostProcess> l工 = DpCostCalc.默认工序模板();
            for (int i = 0; i < l工.Count; i++)
                填工序行(l工[i].s名称, l工[i].n单价, false);
            DpCostDefaults g = DpCostCalc.默认工艺();
            TotalBox.Text = DpCostCalc.输入文本(g.n总量);
            BarLenBox.Text = DpCostCalc.输入文本(g.n料棒长度);
            TailBox.Text = DpCostCalc.输入文本(g.n料尾长度);
            LossBox.Text = DpCostCalc.输入文本(g.n损耗率);
            ScrapFactorBox.Text = DpCostCalc.输入文本(g.n废料系数);
            KerfBox.Text = DpCostCalc.输入文本(g.n刀宽);
            SpeedBox.Text = DpCostCalc.输入文本(g.n速度);
            RateBox.Text = DpCostCalc.输入文本(g.n工时价);
            HoursBox.Text = DpCostCalc.输入文本(g.n每天时长);
            装电镀默认(g);
            SettingsStatusText.Text = "已填入模板默认值，点「保存」后生效（按图号记忆不受影响）";
        }

        double 读数值(TextBox 框, out bool b有效)
        {
            string s = (框.Text ?? "").Trim();
            if (s.Length == 0) { 框.BorderBrush = o正常边框; b有效 = true; return 0; }
            double n;
            if (DpCostCalc.试取数(s, out n))
            {
                框.BorderBrush = o正常边框;
                b有效 = true;
                return n;
            }
            框.BorderBrush = o错误边框;
            b有效 = false;
            return 0;
        }

        bool 收集界面配置(out DpCostStoreData o新)
        {
            o新 = null;
            const string s数字提示 = "不是有效数字（请用英文小数点，如 1.5）";
            try
            {
                List<DpCostMaterial> l材料 = new List<DpCostMaterial>();
                HashSet<string> h材料名 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < l材料行.Count; i++)
                {
                    材料行 行 = l材料行[i];
                    string s名 = (行.名框.Text ?? "").Trim();
                    if (s名.Length == 0) continue;
                    string s归纳 = DpCostCalc.归一(s名);
                    if (s归纳.Length == 0) s归纳 = s名.ToLowerInvariant();
                    if (!h材料名.Add(s归纳))
                    {
                        SettingsStatusText.Text = "材料库里有重复材料「" + s名 + "」（名称忽略大小写和符号后相同）";
                        行.名框.Focus();
                        return false;
                    }
                    bool b1, b2;
                    double n价 = 读数值(行.价框, out b1);
                    double n密度 = 读数值(行.密度框, out b2);
                    if (!b1 || !b2)
                    {
                        SettingsStatusText.Text = "材料「" + s名 + "」的单价/密度" + s数字提示;
                        (!b1 ? 行.价框 : 行.密度框).Focus();
                        return false;
                    }
                    if (n价 < 0)
                    {
                        SettingsStatusText.Text = "材料「" + s名 + "」的单价不能为负数";
                        行.价框.Focus();
                        return false;
                    }
                    if (n密度 <= 0)
                    {
                        SettingsStatusText.Text = "材料「" + s名 + "」的密度必须大于 0";
                        行.密度框.Focus();
                        return false;
                    }
                    string s行情品种 = (行.品种框.Text ?? "").Trim();
                    DpCostMaterial m = new DpCostMaterial();
                    m.s名称 = s名;
                    m.n单价 = n价;
                    m.n密度 = n密度;
                    m.s行情品种 = s行情品种;
                    m.a别名 = new List<string>();
                    string[] a别名 = (行.别名框.Text ?? "").Split(new char[] { ',', '，', ';', '；', '、' });
                    for (int j = 0; j < a别名.Length; j++)
                    {
                        string s别 = a别名[j].Trim();
                        if (s别.Length > 0) m.a别名.Add(s别);
                    }
                    l材料.Add(m);
                }
                if (l材料.Count == 0)
                {
                    SettingsStatusText.Text = "材料库至少要保留一种材料";
                    return false;
                }

                List<DpCostPlating> l镀种 = new List<DpCostPlating>();
                List<string> l镀种名 = new List<string>();
                for (int i = 0; i < l镀种行.Count; i++)
                {
                    镀种行 行 = l镀种行[i];
                    string s名 = (行.名框.Text ?? "").Trim();
                    if (s名.Length == 0) continue;
                    if (l镀种名.Contains(s名))
                    {
                        SettingsStatusText.Text = "镀种行情库里有重复镀种「" + s名 + "」";
                        行.名框.Focus();
                        return false;
                    }
                    bool b1, b2, b3, b4;
                    double n密度 = 读数值(行.密度框, out b1);
                    double n厚度 = 读数值(行.厚度框, out b2);
                    double n加工 = 读数值(行.加工费框, out b3);
                    double n损耗 = 读数值(行.损耗框, out b4);
                    if (!b1 || !b2 || !b3 || !b4)
                    {
                        SettingsStatusText.Text = "镀种「" + s名 + "」的密度/默认厚度/加工费/损耗" + s数字提示;
                        (!b1 ? 行.密度框 : !b2 ? 行.厚度框 : !b3 ? 行.加工费框 : 行.损耗框).Focus();
                        return false;
                    }
                    if (n密度 <= 0)
                    {
                        SettingsStatusText.Text = "镀种「" + s名 + "」的密度必须大于 0";
                        行.密度框.Focus();
                        return false;
                    }
                    if (n厚度 < 0 || n加工 < 0 || n损耗 < 0)
                    {
                        SettingsStatusText.Text = "镀种「" + s名 + "」的默认厚度/加工费/损耗不能为负数";
                        return false;
                    }
                    DpCostPlating p = new DpCostPlating();
                    p.s名称 = s名;
                    p.s行情品种 = (行.品种框.Text ?? "").Trim();
                    p.n密度 = n密度;
                    p.n默认厚度 = n厚度;
                    p.n加工费 = n加工;
                    p.n损耗系数 = n损耗 > 0 ? n损耗 : 1;
                    l镀种.Add(p);
                    l镀种名.Add(s名);
                }
                if (l镀种.Count == 0)
                {
                    SettingsStatusText.Text = "镀种行情库至少要保留一种镀种（可点「恢复模板」补回默认「镀金~镀铜」）";
                    return false;
                }
                string s默认镀种 = (PlatingNameBox.Text ?? "").Trim();
                DpCostPlating p默认镀种 = DpCostCalc.找镀种(l镀种, s默认镀种);
                if (p默认镀种 == null)
                {
                    SettingsStatusText.Text = s默认镀种.Length == 0
                        ? "请选择默认电镀镀种（从上方镀种行情库中选择）"
                        : "默认电镀镀种「" + s默认镀种 + "」不在镀种行情库中，请重新选择";
                    PlatingNameBox.Focus();
                    return false;
                }

                List<DpCostProcess> l工序 = new List<DpCostProcess>();
                for (int i = 0; i < l工序行.Count; i++)
                {
                    工序行 行 = l工序行[i];
                    string s名 = (行.名框.Text ?? "").Trim();
                    if (s名.Length == 0) continue;
                    bool b有效;
                    double n价 = 读数值(行.价框, out b有效);
                    if (!b有效)
                    {
                        SettingsStatusText.Text = "二道工序「" + s名 + "」的单价" + s数字提示;
                        行.价框.Focus();
                        return false;
                    }
                    if (n价 < 0)
                    {
                        SettingsStatusText.Text = "二道工序「" + s名 + "」的单价不能为负数";
                        行.价框.Focus();
                        return false;
                    }
                    DpCostProcess p = new DpCostProcess();
                    p.s名称 = s名;
                    p.n单价 = n价;
                    l工序.Add(p);
                }

                TextBox[] a框 = new TextBox[] { TotalBox, BarLenBox, TailBox, LossBox, ScrapFactorBox,
                    KerfBox, SpeedBox, RateBox, HoursBox, PlatingPriceBox, PlatingMinBox, PlatingRackBox };
                string[] a名 = new string[] { "总量", "料棒长度", "料尾长度", "废料损耗率", "废料折算系数",
                    "刀宽余量", "加工速度", "工时价", "每天时长", "电镀单价", "电镀最低消费", "电镀挂具/开缸费" };
                double[] a值 = new double[a框.Length];
                for (int i = 0; i < a框.Length; i++)
                {
                    bool b有效;
                    a值[i] = 读数值(a框[i], out b有效);
                    if (!b有效)
                    {
                        SettingsStatusText.Text = "默认工艺参数「" + a名[i] + "」" + s数字提示;
                        a框[i].Focus();
                        return false;
                    }
                    if (a值[i] < 0)
                    {
                        SettingsStatusText.Text = "默认工艺参数「" + a名[i] + "」不能为负数";
                        a框[i].Focus();
                        return false;
                    }
                    if (a名[i] == "废料损耗率" && a值[i] > 100)
                    {
                        SettingsStatusText.Text = "默认工艺参数「废料损耗率」应在 0~100 之间";
                        a框[i].Focus();
                        return false;
                    }
                    if (a名[i] == "每天时长" && a值[i] > 24)
                    {
                        SettingsStatusText.Text = "默认工艺参数「每天时长」应在 0~24 小时之间";
                        a框[i].Focus();
                        return false;
                    }
                }
                if (a值[2] >= a值[1])
                {
                    SettingsStatusText.Text = "料尾长度必须小于料棒长度（否则扣除料尾后单根产量为 0，材料成本会按 0 计算）";
                    TailBox.Focus();
                    return false;
                }

                DpCostStoreData o结果 = new DpCostStoreData();
                o结果.a材料库 = l材料;
                o结果.a镀种库 = l镀种;
                o结果.a工序模板 = l工序;
                o结果.d材质映射 = o数据 != null ? o数据.d材质映射 : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                o结果.d按图号 = o数据 != null ? o数据.d按图号 : new Dictionary<string, DpCostSaved>(StringComparer.OrdinalIgnoreCase);
                o结果.o大盘价 = o数据 != null ? o数据.o大盘价 : new DpCostMarketCache();

                DpCostDefaults g = new DpCostDefaults();
                g.n总量 = a值[0];
                g.n料棒长度 = a值[1];
                g.n料尾长度 = a值[2];
                g.n损耗率 = Math.Min(100, a值[3]);
                g.n废料系数 = a值[4];
                g.n刀宽 = a值[5];
                g.n速度 = a值[6];
                g.n工时价 = a值[7];
                g.n每天时长 = a值[8];
                g.b电镀启用 = PlatingEnableBox.IsChecked == true;
                g.s电镀名称 = p默认镀种.s名称;
                int i电镀计 = PlatingModeBox.SelectedIndex;
                if (i电镀计 < 0 || i电镀计 > 2) i电镀计 = 0;
                g.i电镀计价 = i电镀计;
                g.n电镀单价 = a值[9];
                g.n电镀最低消费 = a值[10];
                g.n电镀挂具费 = a值[11];
                o结果.o默认工艺 = g;
                o新 = o结果;
                return true;
            }
            catch (Exception ex)
            {
                SettingsStatusText.Text = "读取界面配置失败：" + ex.Message;
                return false;
            }
        }

        void 保存并关闭()
        {
            DpCostStoreData o新;
            if (!收集界面配置(out o新)) return;
            string s错误;
            if (!DpCostStore.试保存(o新, out s错误))
            {
                SettingsStatusText.Text = "保存失败：" + s错误;
                return;
            }
            b脏 = false;
            b已关窗 = true;
            窗.DialogResult = true;
            窗.Close();
        }

        void 导出配置()
        {
            DpCostStoreData o导出;
            if (!收集界面配置(out o导出)) return;
            Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
            dlg.Title = "导出成本参数";
            dlg.Filter = "成本参数文件 (*.json)|*.json|所有文件 (*.*)|*.*";
            dlg.DefaultExt = ".json";
            dlg.FileName = DpBrand.产品名 + "_参数_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json";
            if (dlg.ShowDialog(窗) != true) return;
            string s错误;
            if (!DpCostStore.导出文件(dlg.FileName, o导出, out s错误))
            {
                SettingsStatusText.Text = "导出失败：" + s错误;
                return;
            }
            SettingsStatusText.Text = "已导出参数：" + dlg.FileName + "（当前界面未保存的修改仍保留，点「保存」才写入配置）";
        }

        void 导入配置()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Title = "导入成本参数";
            dlg.Filter = "成本参数文件 (*.json)|*.json|所有文件 (*.*)|*.*";
            if (dlg.ShowDialog(窗) != true) return;
            DpCostStoreData o导入;
            string s错误;
            if (!DpCostStore.导入文件(dlg.FileName, out o导入, out s错误))
            {
                SettingsStatusText.Text = "导入失败：" + s错误;
                return;
            }
            if (MessageBox.Show(窗, "将用所选文件替换当前界面中的材料库、镀种库、工序模板、默认工艺及按图号记忆（尚未写入配置，点「保存」后生效）。是否继续？",
                "导入成本参数", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            填充界面(o导入);
            b脏 = true;
            if (SettingsScroll != null) SettingsScroll.ScrollToTop();
            SettingsStatusText.Text = "已导入：" + System.IO.Path.GetFileName(dlg.FileName) + "（" + o导入.a材料库.Count
                + " 种材料 / " + o导入.a镀种库.Count + " 种镀种）；点「保存」后生效";
        }

        void 关闭(bool b结果)
        {
            if (b已关窗) return;
            if (!b结果 && b脏 && !确认放弃修改()) return;
            b已关窗 = true;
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

        static SolidColorBrush 刷(string s十六进制)
        {
            Color c = (Color)ColorConverter.ConvertFromString(s十六进制);
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}