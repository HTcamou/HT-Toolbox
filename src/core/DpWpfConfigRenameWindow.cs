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
    // 配置改名窗口：列出当前打开的零件/装配体的全部配置，支持查找替换、加前后缀、逐行修改并应用改名。
    // 只改当前文档的配置名称，不修改关联工程图/装配体文件，也不自动保存文档。
    public sealed class DpWpfConfigRenameWindow : IDisposable
    {
        static Brush 冻结刷(byte r, byte g, byte b)
        {
            SolidColorBrush o刷 = new SolidColorBrush(Color.FromRgb(r, g, b));
            o刷.Freeze();
            return o刷;
        }
        static readonly Brush 刷错误 = 冻结刷(0xC9, 0x3E, 0x3E);
        static readonly Brush 刷待改 = 冻结刷(0x26, 0x6F, 0xD3);
        static readonly Brush 刷已改 = 冻结刷(0x2A, 0x8A, 0x4B);
        static readonly Brush 刷普通 = 冻结刷(0x7C, 0x8D, 0xA3);

        readonly Dp配置改名宿主 o宿主;
        readonly Window 窗;
        readonly Grid 根;
        readonly TextBlock DocTitleText, ActiveConfigText, ConfigCountText, FooterStatusText;
        readonly Border ActiveBadge;
        readonly TextBox FindBox, ReplaceBox, PrefixBox, SuffixBox;
        readonly CheckBox CaseCheckBox;
        readonly Button ReplaceButton, PrefixButton, SuffixButton, ResetButton, ApplyButton, CloseButton, MinButton,
            WinCloseButton;

        class 行控件
        {
            public Border 行框, 当前徽标;
            public TextBlock 序号, 原名称, 状态;
            public TextBox 新名称;
        }

        readonly StackPanel RowsPanel;
        readonly List<行控件> l行控件 = new List<行控件>();
        readonly List<Dp配置改名项> l项 = new List<Dp配置改名项>();
        Dp配置快照 o快照;
        bool b初始化中 = true;
        bool b执行中 = false;

        public DpWpfConfigRenameWindow(Dp配置改名宿主 o宿主)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 配置改名窗必须在 STA 线程打开。");
            if (o宿主 == null) throw new ArgumentNullException("o宿主");
            this.o宿主 = o宿主;

            根 = 加载界面();
            DocTitleText = 查找<TextBlock>("DocTitleText");
            ActiveConfigText = 查找<TextBlock>("ActiveConfigText");
            ActiveBadge = 查找<Border>("ActiveBadge");
            ConfigCountText = 查找<TextBlock>("ConfigCountText");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            FindBox = 查找<TextBox>("FindBox");
            ReplaceBox = 查找<TextBox>("ReplaceBox");
            PrefixBox = 查找<TextBox>("PrefixBox");
            SuffixBox = 查找<TextBox>("SuffixBox");
            CaseCheckBox = 查找<CheckBox>("CaseCheckBox");
            ReplaceButton = 查找<Button>("ReplaceButton");
            PrefixButton = 查找<Button>("PrefixButton");
            SuffixButton = 查找<Button>("SuffixButton");
            ResetButton = 查找<Button>("ResetButton");
            ApplyButton = 查找<Button>("ApplyButton");
            CloseButton = 查找<Button>("CloseButton");
            RowsPanel = 查找<StackPanel>("RowsPanel");
            MinButton = 查找<Button>("MinButton");
            WinCloseButton = 查找<Button>("WinCloseButton");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("配置改名");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(920, Math.Max(560, n工作宽 - 24));
            double n初高 = Math.Min(680, Math.Max(480, n工作高 - 24));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(780, n初宽);
            窗.MinHeight = Math.Min(540, n初高);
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
            DpCostWindowIcon.应用(窗, 根, "rename");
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
            WinCloseButton.Click += delegate { 窗.Close(); };
            CloseButton.Click += delegate { 窗.Close(); };

            ReplaceButton.Click += delegate { 执行查找替换(); };
            PrefixButton.Click += delegate { 执行前缀(); };
            SuffixButton.Click += delegate { 执行后缀(); };
            ResetButton.Click += delegate { 恢复原名(); };
            ApplyButton.Click += delegate { 应用改名(); };
            FindBox.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Return) { e.Handled = true; 执行查找替换(); }
            };
            ReplaceBox.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Return) { e.Handled = true; 执行查找替换(); }
            };
            PrefixBox.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Return) { e.Handled = true; 执行前缀(); }
            };
            SuffixBox.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Return) { e.Handled = true; 执行后缀(); }
            };

            窗.Loaded += delegate
            {
                try
                {
                    读取并重建(true);
                }
                catch (Exception ex)
                {
                    设页脚("读取配置异常：" + ex.Message, true);
                }
                finally
                {
                    b初始化中 = false;
                }
            };
            窗.Closing += delegate(object o发送者, CancelEventArgs e)
            {
                if (b执行中) e.Cancel = true;
            };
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
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfConfigRenameWindow.xaml"))
            {
                if (s == null) throw new InvalidOperationException("缺少嵌入资源 WpfConfigRenameWindow.xaml。");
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

        void 设置规则可用(bool b可用)
        {
            FindBox.IsEnabled = b可用;
            ReplaceBox.IsEnabled = b可用;
            PrefixBox.IsEnabled = b可用;
            SuffixBox.IsEnabled = b可用;
            CaseCheckBox.IsEnabled = b可用;
            ReplaceButton.IsEnabled = b可用;
            PrefixButton.IsEnabled = b可用;
            SuffixButton.IsEnabled = b可用;
            ResetButton.IsEnabled = b可用;
            if (!b可用) ApplyButton.IsEnabled = false;
        }

        void 设页脚(string s, bool b错误)
        {
            FooterStatusText.Text = s ?? "";
            FooterStatusText.Foreground = b错误 ? 刷错误 : 刷普通;
            FooterStatusText.ToolTip = s ?? "";
        }

        void 读取并重建(bool b更新页脚)
        {
            bool b旧初始化 = b初始化中;
            b初始化中 = true;
            try
            {
                o快照 = o宿主.读取配置();
                l项.Clear();
                清空行();
                if (o快照 == null) o快照 = new Dp配置快照();
                if (!o快照.b成功)
                {
                    string s错误 = string.IsNullOrEmpty(o快照.s错误) ? "未能读取当前文档的配置。" : o快照.s错误;
                    DocTitleText.Text = "未能读取当前文档的配置";
                    DocTitleText.ToolTip = null;
                    ActiveBadge.Visibility = Visibility.Collapsed;
                    ConfigCountText.Text = "";
                    设置规则可用(false);
                    if (b更新页脚) 设页脚(s错误, true);
                    return;
                }

                List<Dp配置改名项> l读 = DpConfigRenameCore.从快照(o快照);
                for (int i = 0; i < l读.Count; i++) l项.Add(l读[i]);
                string s文档名 = string.IsNullOrEmpty(o快照.s文档名) ? "当前模型" : o快照.s文档名;
                DocTitleText.Text = s文档名;
                DocTitleText.ToolTip = s文档名;
                ConfigCountText.Text = "共 " + l项.Count + " 个配置";
                string s活动 = o快照.s活动配置 ?? "";
                ActiveConfigText.Text = "当前：" + s活动;
                ActiveBadge.Visibility = s活动.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                设置规则可用(l项.Count > 0);
                建行();
            }
            finally
            {
                b初始化中 = b旧初始化;
            }
            刷新校验(b更新页脚);
        }

        void 清空行()
        {
            RowsPanel.Children.Clear();
            l行控件.Clear();
        }

        void 建行()
        {
            清空行();
            for (int i = 0; i < l项.Count; i++)
            {
                Dp配置改名项 项 = l项[i];
                Border 行框 = new Border();
                行框.Background = (i % 2 == 0) ? Brushes.White : new SolidColorBrush(Color.FromRgb(0xFA, 0xFC, 0xFF));
                行框.BorderBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0xF4, 0xF9));
                行框.BorderThickness = new Thickness(0, 0, 0, 1);

                Grid g = new Grid();
                g.Margin = new Thickness(12, 0, 12, 0);
                g.MinHeight = 40;
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });

                TextBlock 序号 = new TextBlock();
                序号.Text = (i + 1).ToString();
                序号.FontSize = 11.5;
                序号.Foreground = new SolidColorBrush(Color.FromRgb(0x7C, 0x8D, 0xA3));
                序号.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(序号, 0);

                Border 徽标 = new Border();
                徽标.Background = new SolidColorBrush(Color.FromRgb(0xEA, 0xF2, 0xFF));
                徽标.CornerRadius = new CornerRadius(9);
                徽标.Padding = new Thickness(6, 1, 6, 1);
                徽标.HorizontalAlignment = HorizontalAlignment.Left;
                徽标.VerticalAlignment = VerticalAlignment.Center;
                TextBlock 徽标文 = new TextBlock();
                徽标文.Text = "当前";
                徽标文.FontSize = 10;
                徽标文.Foreground = new SolidColorBrush(Color.FromRgb(0x26, 0x6F, 0xD3));
                徽标.Child = 徽标文;
                Grid.SetColumn(徽标, 1);

                TextBlock 原名称 = new TextBlock();
                原名称.Text = 项.s原名称 ?? "";
                原名称.FontSize = 12;
                原名称.Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0x4A, 0x66));
                原名称.VerticalAlignment = VerticalAlignment.Center;
                原名称.TextTrimming = TextTrimming.CharacterEllipsis;
                原名称.Margin = new Thickness(0, 0, 10, 0);
                原名称.ToolTip = 项.s原名称 ?? "";
                Grid.SetColumn(原名称, 2);

                TextBox 新名称 = new TextBox();
                新名称.Style = 根.FindResource("FieldBox") as Style;
                新名称.Text = 项.s新名称 ?? "";
                新名称.Height = 28;
                新名称.VerticalAlignment = VerticalAlignment.Center;
                新名称.Margin = new Thickness(0, 0, 10, 0);
                新名称.ToolTip = "可直接在表格中逐行修改";
                Grid.SetColumn(新名称, 3);

                TextBlock 状态 = new TextBlock();
                状态.Text = 项.s状态 ?? DpConfigRenameCore.s状态_未修改;
                状态.FontSize = 11;
                状态.Foreground = 刷普通;
                状态.VerticalAlignment = VerticalAlignment.Center;
                状态.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(状态, 4);

                g.Children.Add(序号);
                g.Children.Add(徽标);
                g.Children.Add(原名称);
                g.Children.Add(新名称);
                g.Children.Add(状态);
                行框.Child = g;
                RowsPanel.Children.Add(行框);

                行控件 行 = new 行控件();
                行.行框 = 行框;
                行.当前徽标 = 徽标;
                行.序号 = 序号;
                行.原名称 = 原名称;
                行.新名称 = 新名称;
                行.状态 = 状态;
                l行控件.Add(行);
                更新行徽标(行, 项);

                int i序号 = i;
                新名称.TextChanged += delegate
                {
                    if (b初始化中 || b执行中) return;
                    if (i序号 >= 0 && i序号 < l项.Count)
                    {
                        l项[i序号].s新名称 = 新名称.Text ?? "";
                        刷新校验(true);
                    }
                };
            }
        }

        void 更新行徽标(行控件 行, Dp配置改名项 项)
        {
            if (行 == null || 项 == null) return;
            行.当前徽标.Visibility = 项.b当前配置 ? Visibility.Visible : Visibility.Collapsed;
            行.原名称.Text = 项.s原名称 ?? "";
            行.原名称.ToolTip = 项.s原名称 ?? "";
        }

        void 同步新名称到行()
        {
            bool b旧初始化 = b初始化中;
            b初始化中 = true;
            try
            {
                for (int i = 0; i < l项.Count && i < l行控件.Count; i++)
                    l行控件[i].新名称.Text = l项[i].s新名称 ?? "";
            }
            finally
            {
                b初始化中 = b旧初始化;
            }
        }

        Dp配置校验结果 刷新校验(bool b更新页脚)
        {
            Dp配置校验结果 r = DpConfigRenameCore.校验(l项);
            for (int i = 0; i < l项.Count && i < l行控件.Count; i++)
            {
                Dp配置改名项 项 = l项[i];
                行控件 行 = l行控件[i];
                行.状态.Text = 项.s状态 ?? DpConfigRenameCore.s状态_未修改;
                行.状态.ToolTip = 行.状态.Text;
                if (项.b有错误) 行.状态.Foreground = 刷错误;
                else if (项.s状态 == DpConfigRenameCore.s状态_待改名) 行.状态.Foreground = 刷待改;
                else if (项.s状态 == DpConfigRenameCore.s状态_已改名) 行.状态.Foreground = 刷已改;
                else 行.状态.Foreground = 刷普通;
            }
            ApplyButton.IsEnabled = r.b可执行 && !b执行中;
            if (b更新页脚)
            {
                if (r.i错误数 > 0)
                {
                    string s错 = r.l错误.Count > 0 ? r.l错误[0] : "配置名称校验未通过。";
                    if (r.i错误数 > 1) s错 += "（共 " + r.i错误数 + " 处问题）";
                    设页脚(s错, true);
                }
                else if (r.i待改数 > 0)
                {
                    设页脚("待改名 " + r.i待改数 + " 个配置；点击「应用改名」后生效，不自动保存文件。", false);
                }
                else
                {
                    设页脚("没有需要改名的配置。", false);
                }
            }
            return r;
        }

        void 提示校验或成功(Dp配置校验结果 校, int i变更, string s成功提示)
        {
            if (校.i错误数 > 0)
            {
                string s错 = 校.l错误.Count > 0 ? 校.l错误[0] : "配置名称校验未通过。";
                if (校.i错误数 > 1) s错 += "（共 " + 校.i错误数 + " 处问题）";
                设页脚(s错, true);
            }
            else if (i变更 > 0)
            {
                设页脚(s成功提示, false);
            }
            else
            {
                设页脚("没有匹配的内容，未修改新配置名。", false);
            }
        }

        void 执行查找替换()
        {
            if (b执行中) return;
            string s查找 = FindBox.Text ?? "";
            if (s查找.Length == 0)
            {
                设页脚("请输入要查找的文字。", true);
                try { FindBox.Focus(); } catch { }
                return;
            }
            int n = DpConfigRenameCore.应用查找替换(l项, s查找, ReplaceBox.Text ?? "", CaseCheckBox.IsChecked == true);
            同步新名称到行();
            Dp配置校验结果 校 = 刷新校验(false);
            if (n > 0) 提示校验或成功(校, n, "已按查找替换更新 " + n + " 个配置的新名称，请核对后应用。");
            else 设页脚("没有匹配的内容，未修改新配置名。", false);
        }

        void 执行前缀()
        {
            if (b执行中) return;
            string s前缀 = PrefixBox.Text ?? "";
            if (s前缀.Length == 0)
            {
                设页脚("请输入要添加的前缀。", true);
                try { PrefixBox.Focus(); } catch { }
                return;
            }
            int n = DpConfigRenameCore.应用前缀(l项, s前缀);
            同步新名称到行();
            Dp配置校验结果 校 = 刷新校验(false);
            if (n > 0) 提示校验或成功(校, n, "已为 " + n + " 个配置加上前缀，请核对后应用。");
            else 设页脚("没有可添加前缀的配置。", false);
        }

        void 执行后缀()
        {
            if (b执行中) return;
            string s后缀 = SuffixBox.Text ?? "";
            if (s后缀.Length == 0)
            {
                设页脚("请输入要添加的后缀。", true);
                try { SuffixBox.Focus(); } catch { }
                return;
            }
            int n = DpConfigRenameCore.应用后缀(l项, s后缀);
            同步新名称到行();
            Dp配置校验结果 校 = 刷新校验(false);
            if (n > 0) 提示校验或成功(校, n, "已为 " + n + " 个配置加上后缀，请核对后应用。");
            else 设页脚("没有可添加后缀的配置。", false);
        }

        void 恢复原名()
        {
            if (b执行中) return;
            if (l项.Count == 0) { 设页脚("没有可恢复的配置。", false); return; }
            DpConfigRenameCore.恢复原名(l项);
            同步新名称到行();
            刷新校验(false);
            设页脚("已将「新配置名」恢复为当前原配置名；不会撤销已应用到模型的改名。", false);
        }

        void 应用改名()
        {
            if (b执行中) return;
            Dp配置校验结果 校 = 刷新校验(false);
            if (!校.b可执行)
            {
                if (校.i错误数 > 0)
                {
                    string s错 = 校.l错误.Count > 0 ? 校.l错误[0] : "配置名称校验未通过。";
                    if (校.i错误数 > 1) s错 += "（共 " + 校.i错误数 + " 处问题）";
                    设页脚(s错, true);
                }
                else
                {
                    设页脚("没有需要改名的配置。", false);
                }
                return;
            }

            int i项数 = l项.Count;
            bool[] l变 = new bool[i项数];
            for (int i = 0; i < i项数; i++)
                l变[i] = !string.Equals(l项[i].s原名称 ?? "", l项[i].s新名称 ?? "", StringComparison.Ordinal);

            b执行中 = true;
            ApplyButton.IsEnabled = false;
            设页脚("正在改名，请稍候…", false);
            try
            {
                Dp配置改名结果 结 = o宿主.执行改名(o快照, l项);
                if (结 == null)
                {
                    设页脚("改名失败：宿主没有返回结果。", true);
                    return;
                }
                if (结.b成功)
                {
                    for (int i = 0; i < i项数; i++)
                    {
                        Dp配置改名项 项 = l项[i];
                        bool b本次变化 = l变[i];
                        项.b已改 = 项.b已改 || b本次变化;
                        项.s原名称 = 项.s新名称 ?? "";
                        项.b当前配置 = string.Equals(项.s原名称, 结.s活动配置 ?? "", StringComparison.Ordinal);
                    }
                    if (o快照 == null) o快照 = new Dp配置快照();
                    o快照.s活动配置 = 结.s活动配置 ?? "";
                    if (结.l最终配置名 != null) o快照.l配置名 = new List<string>(结.l最终配置名);
                    string s文档名 = string.IsNullOrEmpty(o快照.s文档名) ? "当前模型" : o快照.s文档名;
                    DocTitleText.Text = s文档名;
                    DocTitleText.ToolTip = s文档名;
                    ActiveConfigText.Text = "当前：" + o快照.s活动配置;
                    ActiveBadge.Visibility = o快照.s活动配置.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                    ConfigCountText.Text = "共 " + l项.Count + " 个配置";
                    for (int i = 0; i < l项.Count && i < l行控件.Count; i++)
                    {
                        更新行徽标(l行控件[i], l项[i]);
                        l行控件[i].新名称.Text = l项[i].s新名称 ?? "";
                    }
                    刷新校验(false);
                    int i已 = 结.i已改数 > 0 ? 结.i已改数 : 1;
                    设页脚("已改名 " + i已 + " 个配置，尚未保存；请在 SolidWorks 中手动保存当前文件。", false);
                }
                else
                {
                    string s错误 = string.IsNullOrEmpty(结.s错误) ? "配置改名失败。" : 结.s错误;
                    try { 读取并重建(false); } catch { }
                    设页脚(s错误 + " 已刷新配置列表。", true);
                }
            }
            catch (Exception ex)
            {
                try { 读取并重建(false); } catch { }
                设页脚("改名异常：" + ex.Message + " 已刷新配置列表。", true);
            }
            finally
            {
                b执行中 = false;
                刷新校验(false);
            }
        }
    }
}