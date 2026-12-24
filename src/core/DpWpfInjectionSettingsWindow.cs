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
    // 注塑参数窗：塑料材料库 / 注塑默认工艺 / 注塑机台费率；供「材料与参数」和新版注塑主窗打开。
    public sealed class DpWpfInjectionSettingsWindow : IDisposable
    {
        readonly Window 窗;
        readonly Grid 根;
        readonly TextBox TotalBox, CavitiesBox, PressureBox, SafetyBox, CoolingBox, AuxTimeBox, LossBox,
            ReuseRateBox, ReuseFactorBox, YieldBox, MoldCostBox, MoldQtyBox;
        readonly StackPanel MaterialRowsPanel, MachineRowsPanel;
        readonly Button AddMaterialButton, AddMachineButton, ResetDefaultsButton, SaveButton, CancelButton,
            CloseButton, MinButton;
        readonly TextBlock FooterStatusText;

        class 材料行
        {
            public TextBox 名, 价, 密度, 行情, 别名;
            public FrameworkElement 根;
        }
        class 机台行
        {
            public TextBox 吨位, 费率;
            public FrameworkElement 根;
        }

        readonly List<材料行> l材料行 = new List<材料行>();
        readonly List<机台行> l机台行 = new List<机台行>();
        DpCostStoreData o数据;
        bool b初始化中 = true;
        bool b脏 = false;
        bool b已保存 = false;

        public DpWpfInjectionSettingsWindow()
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 注塑参数窗必须在 STA 线程打开。");
            根 = 加载界面();
            TotalBox = 查找<TextBox>("TotalBox");
            CavitiesBox = 查找<TextBox>("CavitiesBox");
            PressureBox = 查找<TextBox>("PressureBox");
            SafetyBox = 查找<TextBox>("SafetyBox");
            CoolingBox = 查找<TextBox>("CoolingBox");
            AuxTimeBox = 查找<TextBox>("AuxTimeBox");
            LossBox = 查找<TextBox>("LossBox");
            ReuseRateBox = 查找<TextBox>("ReuseRateBox");
            ReuseFactorBox = 查找<TextBox>("ReuseFactorBox");
            YieldBox = 查找<TextBox>("YieldBox");
            MoldCostBox = 查找<TextBox>("MoldCostBox");
            MoldQtyBox = 查找<TextBox>("MoldQtyBox");
            MaterialRowsPanel = 查找<StackPanel>("MaterialRowsPanel");
            MachineRowsPanel = 查找<StackPanel>("MachineRowsPanel");
            AddMaterialButton = 查找<Button>("AddMaterialButton");
            AddMachineButton = 查找<Button>("AddMachineButton");
            ResetDefaultsButton = 查找<Button>("ResetDefaultsButton");
            SaveButton = 查找<Button>("SaveButton");
            CancelButton = 查找<Button>("CancelButton");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            CloseButton = 查找<Button>("WinCloseButton");
            MinButton = 查找<Button>("MinButton");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("注塑参数");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(920, Math.Max(520, n工作宽 - 24));
            double n初高 = Math.Min(660, Math.Max(440, n工作高 - 24));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(860, n初宽);
            窗.MinHeight = Math.Min(520, n初高);
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.CanResize;
            DpWpfWindowChrome.启用缩放(窗);
            窗.AllowsTransparency = false;
            窗.Background = Brushes.White;
            窗.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            窗.ShowInTaskbar = false;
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

            FrameworkElement o标题栏 = 根.FindName("TitleBar") as FrameworkElement;
            if (o标题栏 != null)
                o标题栏.MouseLeftButtonDown += delegate(object o发送者, MouseButtonEventArgs e)
                {
                    if (e.ButtonState != MouseButtonState.Pressed) return;
                    if (查找祖先<Button>(e.OriginalSource as DependencyObject) != null) return;
                    窗.DragMove();
                };
            MinButton.Click += delegate { 窗.WindowState = WindowState.Minimized; };
            CloseButton.Click += delegate { 请求关闭(); };
            CancelButton.Click += delegate { 请求关闭(); };
            AddMaterialButton.Click += delegate
            {
                添加材料行(new DpInjectionMaterial { s名称 = "新材料", n单价 = 0, n密度 = 1, s行情品种 = "" }, true);
                标记脏();
            };
            AddMachineButton.Click += delegate
            {
                添加机台行(new DpInjectionMachine { n吨位 = 0, n小时费率 = 0 }, true);
                标记脏();
            };
            ResetDefaultsButton.Click += delegate
            {
                if (MessageBox.Show("恢复注塑默认会把塑料材料库、注塑工艺和机台费率恢复为模板值，\n但不会改车制参数、按图号记忆和行情缓存。继续？",
                    "恢复注塑默认", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                载入数据(DpCostStore.默认数据(), true);
                标记脏();
                FooterStatusText.Text = "已恢复注塑默认值，点击「保存」后生效。";
            };
            SaveButton.Click += delegate { 保存并关闭(); };
            窗.Loaded += delegate
            {
                string s加载提示;
                载入数据(DpCostStore.加载(out s加载提示), false);
                b初始化中 = false;
            };
            窗.Closing += delegate(object o发送者, CancelEventArgs e)
            {
                if (!b已保存 && b脏)
                {
                    MessageBoxResult r = MessageBox.Show("注塑参数尚未保存，确定放弃修改？", "注塑参数",
                        MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
                }
            };
            foreach (TextBox b in new TextBox[] { TotalBox, CavitiesBox, PressureBox, SafetyBox, CoolingBox, AuxTimeBox, LossBox,
                ReuseRateBox, ReuseFactorBox, YieldBox, MoldCostBox, MoldQtyBox })
                b.TextChanged += delegate { if (!b初始化中) 标记脏(); };
        }

        public bool? ShowDialog()
        {
            return 窗.ShowDialog();
        }

        public void Dispose()
        {
            try { if (窗.IsVisible) 窗.Close(); } catch { }
        }

        Grid 加载界面()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfInjectionSettingsWindow.xaml"))
            {
                if (s == null) throw new InvalidOperationException("缺少嵌入资源 WpfInjectionSettingsWindow.xaml。");
                using (XmlReader r = XmlReader.Create(s)) return (Grid)XamlReader.Load(r);
            }
        }

        T 查找<T>(string s名) where T : class
        {
            T t = 根.FindName(s名) as T;
            if (t == null) throw new InvalidOperationException("WPF 缺少控件：" + s名);
            return t;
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

        void 标记脏()
        {
            b脏 = true;
        }

        void 请求关闭()
        {
            if (b脏 && !b已保存)
            {
                if (MessageBox.Show("注塑参数尚未保存，确定放弃修改？", "注塑参数",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            }
            b已保存 = true;
            try { 窗.Close(); } catch { }
        }

        void 载入数据(DpCostStoreData d, bool b替换)
        {
            bool b旧初始化 = b初始化中;
            b初始化中 = true;
            if (b替换 || o数据 == null) o数据 = d ?? DpCostStore.默认数据();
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

            l材料行.Clear();
            MaterialRowsPanel.Children.Clear();
            if (b替换)
            {
                List<DpInjectionMaterial> l默认 = DpInjectionCalc.默认塑料材料库();
                for (int i = 0; i < l默认.Count; i++) 添加材料行(l默认[i], false);
            }
            else
            {
                for (int i = 0; i < o数据.a塑料材料库.Count; i++) 添加材料行(o数据.a塑料材料库[i], false);
            }

            l机台行.Clear();
            MachineRowsPanel.Children.Clear();
            if (b替换)
            {
                List<DpInjectionMachine> l台 = DpInjectionCalc.默认机台表();
                for (int i = 0; i < l台.Count; i++) 添加机台行(l台[i], false);
            }
            else
            {
                for (int i = 0; i < o数据.a注塑机台.Count; i++) 添加机台行(o数据.a注塑机台[i], false);
            }
            b初始化中 = b旧初始化;
        }

        void 添加材料行(DpInjectionMaterial m, bool b聚焦)
        {
            if (m == null) m = new DpInjectionMaterial();
            Grid g = new Grid();
            g.Margin = new Thickness(0, 2, 0, 2);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });

            TextBox 名 = 建框(m.s名称 ?? "", 0);
            TextBox 价 = 建框(DpCostCalc.精度文本(m.n单价, 5), 1);
            TextBox 密度 = 建框(DpCostCalc.精度文本(m.n密度, 5), 2);
            TextBox 行情 = 建框(m.s行情品种 ?? "", 3);
            string s别名 = m.a别名 == null ? "" : string.Join(",", m.a别名.ToArray());
            TextBox 别名 = 建框(s别名, 4);

            Button 删 = new Button();
            删.Content = "×";
            删.Style = 根.FindResource("LinkButton") as Style;
            删.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0x3E, 0x3E));
            删.ToolTip = "删除该材料";
            Grid.SetColumn(删, 5);

            g.Children.Add(名); g.Children.Add(价); g.Children.Add(密度); g.Children.Add(行情); g.Children.Add(别名); g.Children.Add(删);
            材料行 行 = new 材料行 { 名 = 名, 价 = 价, 密度 = 密度, 行情 = 行情, 别名 = 别名, 根 = g };
            名.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            价.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            密度.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            行情.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            别名.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            删.Click += delegate
            {
                if (l材料行.Count <= 1)
                {
                    FooterStatusText.Text = "塑料材料库至少保留 1 种材料。";
                    return;
                }
                l材料行.Remove(行);
                MaterialRowsPanel.Children.Remove(g);
                标记脏();
            };
            l材料行.Add(行);
            MaterialRowsPanel.Children.Add(g);
            if (b聚焦) { try { 名.Focus(); 名.SelectAll(); } catch { } }
        }

        TextBox 建框(string s文本, int i列)
        {
            TextBox b = new TextBox();
            b.Style = 根.FindResource("FieldBox") as Style;
            b.Text = s文本 ?? "";
            b.Height = 26;
            b.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetColumn(b, i列);
            return b;
        }

        void 添加机台行(DpInjectionMachine m, bool b聚焦)
        {
            if (m == null) m = new DpInjectionMachine();
            Grid g = new Grid();
            g.Margin = new Thickness(0, 2, 0, 2);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            TextBox 吨 = 建框(DpCostCalc.精度文本(m.n吨位, 3), 0);
            TextBox 费 = 建框(DpCostCalc.精度文本(m.n小时费率, 3), 1);
            Button 删 = new Button();
            删.Content = "×";
            删.Style = 根.FindResource("LinkButton") as Style;
            删.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0x3E, 0x3E));
            删.ToolTip = "删除该机台";
            Grid.SetColumn(删, 3);
            g.Children.Add(吨); g.Children.Add(费); g.Children.Add(删);
            机台行 行 = new 机台行 { 吨位 = 吨, 费率 = 费, 根 = g };
            吨.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            费.TextChanged += delegate { if (!b初始化中) 标记脏(); };
            删.Click += delegate
            {
                if (l机台行.Count <= 1)
                {
                    FooterStatusText.Text = "注塑机台表至少保留 1 台。";
                    return;
                }
                l机台行.Remove(行);
                MachineRowsPanel.Children.Remove(g);
                标记脏();
            };
            l机台行.Add(行);
            MachineRowsPanel.Children.Add(g);
            if (b聚焦) { try { 吨.Focus(); 吨.SelectAll(); } catch { } }
        }

        static bool 试读(string s, out double n)
        {
            return double.TryParse((s ?? "").Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out n) && !double.IsNaN(n) && !double.IsInfinity(n);
        }

        void 保存并关闭()
        {
            double n总量, n压, n安, n冷, n辅, n损, n回, n系, n良, n模, n模量;
            int i模;
            if (!试读(TotalBox.Text, out n总量) || !int.TryParse(CavitiesBox.Text.Trim(), out i模)
                || !试读(PressureBox.Text, out n压) || !试读(SafetyBox.Text, out n安)
                || !试读(CoolingBox.Text, out n冷) || !试读(AuxTimeBox.Text, out n辅)
                || !试读(LossBox.Text, out n损) || !试读(ReuseRateBox.Text, out n回)
                || !试读(ReuseFactorBox.Text, out n系) || !试读(YieldBox.Text, out n良)
                || !试读(MoldCostBox.Text, out n模) || !试读(MoldQtyBox.Text, out n模量))
            {
                FooterStatusText.Text = "注塑默认工艺有字段不是有效数字，请检查后再保存。";
                return;
            }
            if (n总量 <= 0 || i模 < 1 || n压 < 0 || n安 < 0 || n冷 < 0 || n辅 < 0 || n良 <= 0 || n良 > 100
                || n损 < 0 || n损 > 100 || n回 < 0 || n回 > 100 || n系 < 0 || n模 < 0 || n模量 < 0)
            {
                FooterStatusText.Text = "请检查取值范围：总量/模穴数须大于 0，良率 1–100%，损耗率/回用率 0–100%，其余不得为负。";
                return;
            }
            List<DpInjectionMaterial> l材 = new List<DpInjectionMaterial>();
            HashSet<string> s材质名 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < l材料行.Count; i++)
            {
                材料行 行 = l材料行[i];
                string s名 = (行.名.Text ?? "").Trim();
                double n价, n密;
                if (s名.Length == 0 || !试读(行.价.Text, out n价) || !试读(行.密度.Text, out n密) || n价 < 0 || n密 <= 0)
                {
                    FooterStatusText.Text = "第 " + (i + 1) + " 行材料：名称不能为空，单价 ≥ 0，密度须大于 0。";
                    return;
                }
                if (!s材质名.Add(s名))
                {
                    FooterStatusText.Text = "材料名称重复：" + s名 + "。";
                    return;
                }
                DpInjectionMaterial m = new DpInjectionMaterial();
                m.s名称 = s名;
                m.n单价 = n价;
                m.n密度 = n密;
                m.s行情品种 = (行.行情.Text ?? "").Trim();
                string[] a别 = (行.别名.Text ?? "").Split(new char[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
                for (int j = 0; j < a别.Length; j++)
                {
                    string s别 = a别[j].Trim();
                    if (s别.Length > 0) m.a别名.Add(s别);
                }
                if (m.s行情品种.Length == 0) m.s行情品种 = DpInjectionCalc.默认塑料行情品种(m.s名称, m.a别名);
                l材.Add(m);
            }
            if (l材.Count == 0) { FooterStatusText.Text = "塑料材料库至少保留 1 种材料。"; return; }

            List<DpInjectionMachine> l台 = new List<DpInjectionMachine>();
            HashSet<string> s吨 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < l机台行.Count; i++)
            {
                机台行 行 = l机台行[i];
                double n吨, n费;
                if (!试读(行.吨位.Text, out n吨) || !试读(行.费率.Text, out n费) || n吨 <= 0 || n费 < 0)
                {
                    FooterStatusText.Text = "第 " + (i + 1) + " 行机台：吨位须大于 0，小时费率 ≥ 0。";
                    return;
                }
                string s键 = n吨.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                if (!s吨.Add(s键)) { FooterStatusText.Text = "机台吨位重复：" + s键 + " T。"; return; }
                l台.Add(new DpInjectionMachine { n吨位 = n吨, n小时费率 = n费 });
            }
            if (l台.Count == 0) { FooterStatusText.Text = "注塑机台表至少保留 1 台。"; return; }

            try
            {
                string s提示;
                DpCostStoreData o最新 = DpCostStore.加载(out s提示);
                if (o最新 == null) o最新 = DpCostStore.默认数据();
                o最新.a塑料材料库 = l材;
                DpInjectionDefaults g = new DpInjectionDefaults();
                g.n总量 = n总量;
                g.i模穴数 = i模;
                g.n型腔压力MPa = n压;
                g.n安全系数 = n安;
                g.n冷却系数 = n冷;
                g.n辅助时间s = n辅;
                g.n损耗率 = n损;
                g.n回用率 = n回;
                g.n回收系数 = n系;
                g.n良率 = n良;
                g.n模具费 = n模;
                g.n模具分摊数量 = n模量;
                o最新.o注塑默认 = g;
                l台.Sort(delegate(DpInjectionMachine a, DpInjectionMachine b) { return a.n吨位.CompareTo(b.n吨位); });
                o最新.a注塑机台 = l台;
                if (o最新.o塑料行情 == null) o最新.o塑料行情 = new DpCostMarketCache();
                if (o最新.d注塑按图号 == null) o最新.d注塑按图号 = new Dictionary<string, DpInjectionSaved>(StringComparer.OrdinalIgnoreCase);
                string s错误;
                if (!DpCostStore.试保存(o最新, out s错误))
                {
                    FooterStatusText.Text = "保存失败：" + s错误;
                    return;
                }
                b已保存 = true;
                b脏 = false;
                FooterStatusText.Text = "已保存：" + l材.Count + " 种塑料材料、" + l台.Count + " 台机台。";
                窗.DialogResult = true;
                窗.Close();
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "保存失败：" + ex.Message;
            }
        }
    }
}