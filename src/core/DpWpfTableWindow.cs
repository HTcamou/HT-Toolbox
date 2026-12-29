using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;

namespace DpCostSw
{
    public sealed class Dp对齐转换 : IValueConverter
    {
        public bool b垂直;
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int v = 0;
            try { v = System.Convert.ToInt32(value); } catch { }
            if (b垂直)
                return v == 0 ? VerticalAlignment.Top : (v == 2 ? VerticalAlignment.Bottom : VerticalAlignment.Center);
            return v == 1 ? TextAlignment.Center : (v == 2 ? TextAlignment.Right : TextAlignment.Left);
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    // 工程图表格批量编辑窗口：所有文本修改、插行/插列、合并/取消合并、格式整理都先在本地工作数据中完成，
    // 只有点击「应用到表格」才一次性写回 SolidWorks 并刷新一次；合并单元格用覆盖层按合并范围绘制显示。
    public sealed class DpWpfTableWindow : IDisposable
    {
        static Brush 冻结刷(byte r, byte g, byte b)
        {
            SolidColorBrush o刷 = new SolidColorBrush(Color.FromRgb(r, g, b));
            o刷.Freeze();
            return o刷;
        }
        static readonly Brush 刷错误 = 冻结刷(0xC9, 0x3E, 0x3E);
        static readonly Brush 刷普通 = 冻结刷(0x7C, 0x8D, 0xA3);
        static readonly Brush 刷成功 = 冻结刷(0x2A, 0x8A, 0x4B);
        static readonly Brush 刷合并边 = 冻结刷(0xA9, 0xC2, 0xDF);
        static readonly Brush 刷文字 = 冻结刷(0x34, 0x4A, 0x66);

        readonly Dp表格宿主 o宿主;
        readonly Window 窗;
        readonly Grid 根, GridHost;
        readonly Canvas MergedOverlay;
        readonly TextBlock DocTitleText, TableInfoText, GridHintText, FooterStatusText, FormatSummaryText;
        readonly ComboBox TableCombo;
        readonly Button RefreshButton, ReplaceButton, PasteButton, RevertButton, FormatButton, ApplyButton, CloseButton,
            MinButton, WinCloseButton;
        readonly Button InsertRowAboveButton, InsertRowBelowButton, InsertColLeftButton, InsertColRightButton,
            MergeCellsButton, UnmergeCellsButton;
        readonly TextBox FindBox, ReplaceBox, RowHeightBox, ColWidthBox, LastColWidthBox, CellEditBox;
        readonly CheckBox CaseCheckBox, LockRowCheck, LockColCheck, CenterHCheck, CenterVCheck;
        readonly DataGrid TableGrid;

        readonly List<Dp表格信息> l表 = new List<Dp表格信息>();
        Dp表格清单 o清单 = new Dp表格清单();
        Dp表格数据 o原始数据;
        Dp表格数据 o工作数据;
        DataTable o表;
        readonly List<Dp表格插入操作> l待插入 = new List<Dp表格插入操作>();
        List<Dp表格合并区域> l初始合并 = new List<Dp表格合并区域>();
        Dp表格格式选项 o待应用格式;
        bool b初始化中 = true;
        bool b执行中 = false;
        int i选中行 = -1, i选中列 = -1;
        bool b正在编辑 = false;
        const double 默认列宽 = 120;
        const double 默认行高 = 30;

        public DpWpfTableWindow(Dp表格宿主 o宿主)
        {
            if (System.Threading.Thread.CurrentThread.GetApartmentState() != System.Threading.ApartmentState.STA)
                throw new InvalidOperationException("WPF 工程图表格窗必须在 STA 线程打开。");
            if (o宿主 == null) throw new ArgumentNullException("o宿主");
            this.o宿主 = o宿主;

            根 = 加载界面();
            GridHost = 查找<Grid>("GridHost");
            MergedOverlay = 查找<Canvas>("MergedOverlay");
            DocTitleText = 查找<TextBlock>("DocTitleText");
            TableInfoText = 查找<TextBlock>("TableInfoText");
            GridHintText = 查找<TextBlock>("GridHintText");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            FormatSummaryText = 查找<TextBlock>("FormatSummaryText");
            TableCombo = 查找<ComboBox>("TableCombo");
            RefreshButton = 查找<Button>("RefreshButton");
            ReplaceButton = 查找<Button>("ReplaceButton");
            PasteButton = 查找<Button>("PasteButton");
            RevertButton = 查找<Button>("RevertButton");
            FormatButton = 查找<Button>("FormatButton");
            ApplyButton = 查找<Button>("ApplyButton");
            CloseButton = 查找<Button>("CloseButton");
            MinButton = 查找<Button>("MinButton");
            WinCloseButton = 查找<Button>("WinCloseButton");
            InsertRowAboveButton = 查找<Button>("InsertRowAboveButton");
            InsertRowBelowButton = 查找<Button>("InsertRowBelowButton");
            InsertColLeftButton = 查找<Button>("InsertColLeftButton");
            InsertColRightButton = 查找<Button>("InsertColRightButton");
            MergeCellsButton = 查找<Button>("MergeCellsButton");
            UnmergeCellsButton = 查找<Button>("UnmergeCellsButton");
            CellEditBox = 查找<TextBox>("CellEditBox");
            FindBox = 查找<TextBox>("FindBox");
            ReplaceBox = 查找<TextBox>("ReplaceBox");
            RowHeightBox = 查找<TextBox>("RowHeightBox");
            ColWidthBox = 查找<TextBox>("ColWidthBox");
            LastColWidthBox = 查找<TextBox>("LastColWidthBox");
            CaseCheckBox = 查找<CheckBox>("CaseCheckBox");
            LockRowCheck = 查找<CheckBox>("LockRowCheck");
            LockColCheck = 查找<CheckBox>("LockColCheck");
            CenterHCheck = 查找<CheckBox>("CenterHCheck");
            CenterVCheck = 查找<CheckBox>("CenterVCheck");
            TableGrid = 查找<DataGrid>("TableGrid");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("工程图表格");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(1160, Math.Max(900, n工作宽 - 24));
            double n初高 = Math.Min(740, Math.Max(560, n工作高 - 24));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(920, n初宽);
            窗.MinHeight = Math.Min(600, n初高);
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
            DpCostWindowIcon.应用(窗, 根, "read");
            IntPtr h宿主 = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
            if (h宿主 != IntPtr.Zero)
            {
                new WindowInteropHelper(窗).Owner = h宿主;
                窗.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            FrameworkElement o标题栏 = 根.FindName("TitleBar") as FrameworkElement;
            if (o标题栏 != null) DpWpfWindowChrome.启用标题栏拖动(窗, o标题栏, null);
            MinButton.Click += delegate { 窗.WindowState = WindowState.Minimized; };
            WinCloseButton.Click += delegate { 窗.Close(); };
            CloseButton.Click += delegate { 窗.Close(); };
            RefreshButton.Click += delegate { 刷新清单(false); };
            ReplaceButton.Click += delegate { 执行查找替换(); };
            PasteButton.Click += delegate { 粘贴剪贴板(); };
            RevertButton.Click += delegate { 重新载入当前表(true); };
            FormatButton.Click += delegate { 执行整理格式(); };
            ApplyButton.Click += delegate { 应用修改(); };
            InsertRowAboveButton.Click += delegate { 插入行(false); };
            InsertRowBelowButton.Click += delegate { 插入行(true); };
            InsertColLeftButton.Click += delegate { 插入列(false); };
            InsertColRightButton.Click += delegate { 插入列(true); };
            MergeCellsButton.Click += delegate { 合并选中单元格(); };
            UnmergeCellsButton.Click += delegate { 取消合并单元格(); };
            TableCombo.SelectionChanged += delegate
            {
                if (b初始化中 || b执行中) return;
                int i = TableCombo.SelectedIndex;
                if (i >= 0 && i < l表.Count) 载入表格(i, true);
            };
            // 不在 DataGrid 内联编辑（SW 宿主内 WPF DataGrid 自带的编辑 TextBox 会触发 TextStore FailFast 崩溃），
            // 改为在 DataGrid 上方用本窗口自己的 TextBox 覆盖当前单元格做“原单元格编辑”，位置与原单元格完全重合。
            TableGrid.SelectionChanged += delegate
            {
                if (b初始化中 || b执行中) return;
                if (b正在编辑) 结束原地编辑(true, false);
                同步选择状态();
            };
            TableGrid.CurrentCellChanged += delegate
            {
                if (b初始化中 || b执行中) return;
                if (b正在编辑) return;
                同步选择状态();
            };

            TableGrid.PreviewMouseLeftButtonDown += delegate(object o发送者, MouseButtonEventArgs e)
            {
                if (e.ClickCount != 2) return;
                if (b执行中 || b初始化中 || o工作数据 == null || !表可编辑(o工作数据.信息)) return;
                DataGridCell 格 = 找祖先<DataGridCell>(e.OriginalSource as DependencyObject);
                if (格 == null || 格.Column == null) return;
                DataGridRow 行 = 找祖先<DataGridRow>(格);
                if (行 == null) return;
                int r = 行.GetIndex();
                int c = TableGrid.Columns.IndexOf(格.Column);
                if (r < 0 || c < 0 || r >= o工作数据.行数 || c >= o工作数据.列数 || !o工作数据.可编辑(r, c)) return;
                if (b正在编辑) 结束原地编辑(true, false);
                try
                {
                    if (TableGrid.SelectedCells != null) TableGrid.SelectedCells.Clear();
                    DataGridCellInfo 新格 = new DataGridCellInfo(TableGrid.Items[r], TableGrid.Columns[c]);
                    TableGrid.CurrentCell = 新格;
                    TableGrid.SelectedCells.Add(新格);
                }
                catch { }
                i选中行 = r; i选中列 = c;
                e.Handled = true;
                开始原地编辑(false, null);
            };
            TableGrid.PreviewTextInput += delegate(object o发送者, TextCompositionEventArgs e)
            {
                if (b执行中 || b初始化中 || o工作数据 == null || !表可编辑(o工作数据.信息)) return;
                if (e.Text == null || e.Text.Length == 0) return;
                if (i选中行 < 0 || i选中列 < 0) 同步选择状态();
                if (i选中行 < 0 || i选中列 < 0 || !o工作数据.可编辑(i选中行, i选中列)) return;
                if (b正在编辑) 结束原地编辑(true, false);
                开始原地编辑(true, e.Text);
                e.Handled = true;
            };

            CellEditBox.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    结束原地编辑(true, true);
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    结束原地编辑(false, false);
                }
            };
            CellEditBox.LostKeyboardFocus += delegate
            {
                if (b正在编辑) 结束原地编辑(true, false);
            };
            TableGrid.PreviewKeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    e.Handled = true;
                    粘贴剪贴板();
                }
                else if (e.Key == Key.F2 && i选中行 >= 0 && i选中列 >= 0
                    && o工作数据 != null && o工作数据.可编辑(i选中行, i选中列))
                {
                    e.Handled = true;
                    开始原地编辑(false, null);
                }
            };            TableGrid.LoadingRow += delegate(object o发送者, DataGridRowEventArgs e)
            {
                try { e.Row.Header = (e.Row.GetIndex() + 1).ToString(); } catch { }
            };
            TableGrid.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate(object o发送者, ScrollChangedEventArgs e)
            {
                更新合并显示();
                if (b正在编辑) 定位编辑框();
            }));
            GridHost.SizeChanged += delegate { 更新合并显示(); if (b正在编辑) 定位编辑框(); };
            TableGrid.Loaded += delegate { 更新合并显示(); };

            窗.Loaded += delegate
            {
                try { 刷新清单(true); }
                catch (Exception ex) { 设页脚("读取工程图表格异常：" + ex.Message, true); }
                finally { b初始化中 = false; }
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
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfTableWindow.xaml"))
            {
                if (s == null) throw new InvalidOperationException("缺少嵌入资源 WpfTableWindow.xaml。");
                using (XmlReader r = XmlReader.Create(s)) return (Grid)XamlReader.Load(r);
            }
        }

        T 查找<T>(string s名) where T : class
        {
            T t = 根.FindName(s名) as T;
            if (t == null) throw new InvalidOperationException("WPF 缺少控件：" + s名);
            return t;
        }

        static bool 表可编辑(Dp表格信息 信息)
        {
            return 信息 != null && 信息.b可批量编辑;
        }

        static bool 表可整理格式(Dp表格信息 信息)
        {
            return 信息 != null && 信息.b可整理格式;
        }

        void 设页脚(string s, bool b错误)
        {
            设页脚(s, b错误, false);
        }

        void 设页脚(string s, bool b错误, bool b成功)
        {
            FooterStatusText.Text = s ?? "";
            FooterStatusText.Foreground = b错误 ? 刷错误 : (b成功 ? 刷成功 : 刷普通);
            FooterStatusText.ToolTip = s ?? "";
        }

        static List<Dp表格合并区域> 克隆合并(List<Dp表格合并区域> l)
        {
            List<Dp表格合并区域> 新 = new List<Dp表格合并区域>();
            if (l != null) for (int i = 0; i < l.Count; i++) if (l[i] != null) 新.Add(l[i].克隆());
            return 新;
        }

        void 重置待应用()
        {
            l待插入.Clear();
            l初始合并 = o原始数据 == null ? new List<Dp表格合并区域>() : 克隆合并(o原始数据.l合并);
            o待应用格式 = null;
            隐藏原地编辑();
            i选中行 = -1; i选中列 = -1;
            FormatSummaryText.Text = "";
        }

        void 刷新清单(bool 自动选表, List<Dp表格合并区域> l保留合并 = null)
        {
            if (b执行中) return;
            int i旧 = TableCombo.SelectedIndex;
            b初始化中 = true;
            try
            {
                o清单 = o宿主.读取清单();
                l表.Clear();
                TableCombo.Items.Clear();
                o原始数据 = null;
                o工作数据 = null;
                o表 = null;
                重置待应用();
                TableGrid.ItemsSource = null;
                TableGrid.Columns.Clear();
                MergedOverlay.Children.Clear();
                if (o清单 == null) o清单 = new Dp表格清单();
                string s文档 = string.IsNullOrEmpty(o清单.s文档名) ? "工程图表格" : o清单.s文档名;
                DocTitleText.Text = s文档;
                DocTitleText.ToolTip = s文档;
                if (!o清单.b成功)
                {
                    TableInfoText.Text = "";
                    GridHintText.Text = "";
                    TableCombo.IsEnabled = false;
                    禁用全部操作();
                    SetFormatInputsEnabled(false);
                    设页脚(string.IsNullOrEmpty(o清单.s错误) ? "未能读取当前工程图。" : o清单.s错误, true);
                    return;
                }
                for (int i = 0; i < o清单.l表.Count; i++)
                {
                    l表.Add(o清单.l表[i]);
                    TableCombo.Items.Add(o清单.l表[i].s名称);
                }
                if (l表.Count == 0)
                {
                    TableInfoText.Text = "当前工程图里没有找到表格。";
                    GridHintText.Text = "";
                    TableCombo.IsEnabled = false;
                    禁用全部操作();
                    SetFormatInputsEnabled(false);
                    设页脚("当前工程图里没有找到表格。", true);
                    return;
                }
                TableCombo.IsEnabled = true;
                int i选 = 自动选表 ? 0 : i旧;
                if (自动选表)
                {
                    for (int i = 0; i < l表.Count; i++)
                        if (表可编辑(l表[i])) { i选 = i; break; }
                }
                if (i选 < 0 || i选 >= l表.Count) i选 = 0;
                TableCombo.SelectedIndex = i选;
            }
            finally
            {
                b初始化中 = false;
            }
            int i当前 = TableCombo.SelectedIndex;
            if (i当前 >= 0 && i当前 < l表.Count)
            {
                载入表格(i当前, true);
                if (l保留合并 != null && o工作数据 != null && o原始数据 != null)
                {
                    // 刚在 SolidWorks 中应用过合并，若即时回读合并区域尚未同步或读数不完整，暂以本次应用结果为准显示。
                    o原始数据.l合并 = 克隆合并(l保留合并);
                    o工作数据.l合并 = 克隆合并(l保留合并);
                    重置待应用();
                    绑定网格();
                }
                if (自动选表 == false) 设页脚("已刷新表格列表与当前表格（未应用的修改已撤销）。", false);
            }
        }

        void 重新载入当前表(bool 提示)
        {
            if (b执行中) return;
            int i = TableCombo.SelectedIndex;
            if (i < 0 || i >= l表.Count) return;
            Dp表格读取结果 读 = o宿主.读取表格(l表[i].i索引);
            if (读 == null || !读.b成功 || 读.数据 == null)
            {
                string s = 读 == null || string.IsNullOrEmpty(读.s错误) ? "读取表格失败。" : 读.s错误;
                设页脚(s, true);
                return;
            }
            o原始数据 = 读.数据;
            o工作数据 = DpTableCore.克隆(o原始数据);
            重置待应用();
            绑定网格();
            if (提示) 设页脚("已重新读取当前表格，未应用的修改、插行插列与合并均已撤销。", false);
        }

        void 载入表格(int i列表, bool 显示状态)
        {
            if (b执行中 || i列表 < 0 || i列表 >= l表.Count) return;
            Dp表格信息 信息 = l表[i列表];
            TableInfoText.Text = 信息.s说明 + (string.IsNullOrEmpty(信息.s标题) ? "" : " · 标题：" + 信息.s标题);
            TableInfoText.ToolTip = TableInfoText.Text;
            Dp表格读取结果 读 = o宿主.读取表格(信息.i索引);
            if (读 == null || !读.b成功 || 读.数据 == null)
            {
                string s = 读 == null || string.IsNullOrEmpty(读.s错误) ? "读取表格失败。" : 读.s错误;
                o原始数据 = null;
                o工作数据 = null;
                o表 = null;
                重置待应用();
                TableGrid.ItemsSource = null;
                TableGrid.Columns.Clear();
                MergedOverlay.Children.Clear();
                禁用全部操作();
                SetFormatInputsEnabled(false);
                设页脚(s, true);
                return;
            }
            o原始数据 = 读.数据;
            o工作数据 = DpTableCore.克隆(o原始数据);
            重置待应用();
            绑定网格();
            if (显示状态)
                设页脚("已读取「" + 信息.s名称 + "」；" + (表可编辑(信息)
                    ? "所有修改先暂存在本窗口，点击「应用到表格」后一次性写回 SolidWorks。"
                    : "自动生成表格只读，仅支持「一键整理格式」。"), false);
        }

        void 绑定网格()
        {
            隐藏原地编辑();
            if (o工作数据 == null)
            {
                TableGrid.ItemsSource = null;
                TableGrid.Columns.Clear();
                MergedOverlay.Children.Clear();
                i选中行 = -1; i选中列 = -1;
                return;
            }
            int i行 = o工作数据.行数;
            int i列 = o工作数据.列数;
            o工作数据.确保对齐数组();
            o表 = new DataTable();
            for (int c = 0; c < i列; c++)
            {
                o表.Columns.Add("C" + c, typeof(string));
                o表.Columns.Add("H" + c, typeof(int));
                o表.Columns.Add("V" + c, typeof(int));
            }
            for (int r = 0; r < i行; r++)
            {
                DataRow 行 = o表.NewRow();
                for (int c = 0; c < i列; c++)
                {
                    行["C" + c] = 显示文本(r, c);
                    行["H" + c] = 预览水平对齐(r, c);
                    行["V" + c] = 预览垂直对齐(r, c);
                }
                o表.Rows.Add(行);
            }
            TableGrid.Columns.Clear();
            Dp对齐转换 水平转换 = new Dp对齐转换();
            水平转换.b垂直 = false;
            Dp对齐转换 垂直转换 = new Dp对齐转换();
            垂直转换.b垂直 = true;
            for (int c = 0; c < i列; c++)
            {
                DataGridTemplateColumn 列 = new DataGridTemplateColumn();
                列.Header = "列 " + (c + 1);
                列.Width = new DataGridLength(默认列宽);
                列.MinWidth = 54;
                DataTemplate 模板 = new DataTemplate();
                FrameworkElementFactory 文 = new FrameworkElementFactory(typeof(TextBlock));
                文.SetBinding(TextBlock.TextProperty, new Binding("C" + c));
                Binding 绑水 = new Binding("H" + c);
                绑水.Converter = 水平转换;
                文.SetBinding(TextBlock.TextAlignmentProperty, 绑水);
                Binding 绑垂 = new Binding("V" + c);
                绑垂.Converter = 垂直转换;
                文.SetBinding(TextBlock.VerticalAlignmentProperty, 绑垂);
                文.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
                文.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                模板.VisualTree = 文;
                列.CellTemplate = 模板;
                TableGrid.Columns.Add(列);
            }
            TableGrid.IsReadOnly = true;
            TableGrid.ItemsSource = o表.DefaultView;
            bool b编 = 表可编辑(o工作数据.信息);
            FindBox.IsEnabled = b编;
            ReplaceBox.IsEnabled = b编;
            CaseCheckBox.IsEnabled = b编;
            ReplaceButton.IsEnabled = b编;
            PasteButton.IsEnabled = b编;
            RevertButton.IsEnabled = true;
            ApplyButton.IsEnabled = 可应用();
            设置结构按钮可用(b编);
            SetFormatInputsEnabled(表可整理格式(o工作数据.信息));
            更新网格提示();
            同步选择状态();
            try { TableGrid.UpdateLayout(); } catch { }
            更新合并显示();
            try { 窗.Dispatcher.BeginInvoke(new Action(更新合并显示), DispatcherPriority.Loaded); } catch { }
        }

        string 显示文本(int r, int c)
        {
            if (o工作数据 == null) return "";
            Dp表格合并区域 区 = DpTableCore.取合并区域(o工作数据, r, c);
            if (区 != null && (r != 区.i起始行 || c != 区.i起始列)) return "";
            return o工作数据.文本(r, c);
        }

        int 预览水平对齐(int r, int c)
        {
            if (o工作数据 == null) return 0;
            if (o待应用格式 != null && o待应用格式.b水平居中) return 1;
            return o工作数据.取水平对齐(r, c);
        }

        int 预览垂直对齐(int r, int c)
        {
            if (o工作数据 == null) return 1;
            if (o待应用格式 != null && o待应用格式.b垂直居中) return 1;
            return o工作数据.取垂直对齐(r, c);
        }

        static TextAlignment 转文本对齐(int i对齐)
        {
            return i对齐 == 1 ? TextAlignment.Center : (i对齐 == 2 ? TextAlignment.Right : TextAlignment.Left);
        }

        static VerticalAlignment 转垂直对齐(int i对齐)
        {
            return i对齐 == 0 ? VerticalAlignment.Top : (i对齐 == 2 ? VerticalAlignment.Bottom : VerticalAlignment.Center);
        }

        void SetFormatInputsEnabled(bool b可用)
        {
            RowHeightBox.IsEnabled = b可用;
            ColWidthBox.IsEnabled = b可用;
            LastColWidthBox.IsEnabled = b可用;
            LockRowCheck.IsEnabled = b可用;
            LockColCheck.IsEnabled = b可用;
            CenterHCheck.IsEnabled = b可用;
            CenterVCheck.IsEnabled = b可用;
            FormatButton.IsEnabled = b可用 && !b执行中;
        }

        void 禁用全部操作()
        {
            FindBox.IsEnabled = false;
            ReplaceBox.IsEnabled = false;
            CaseCheckBox.IsEnabled = false;
            ReplaceButton.IsEnabled = false;
            PasteButton.IsEnabled = false;
            RevertButton.IsEnabled = false;
            FormatButton.IsEnabled = false;
            ApplyButton.IsEnabled = false;
            隐藏原地编辑();
            i选中行 = -1; i选中列 = -1;
            设置结构按钮可用(false);
        }

        void 设置结构按钮可用(bool b可用)
        {
            InsertRowAboveButton.IsEnabled = b可用 && !b执行中;
            InsertRowBelowButton.IsEnabled = b可用 && !b执行中;
            InsertColLeftButton.IsEnabled = b可用 && !b执行中;
            InsertColRightButton.IsEnabled = b可用 && !b执行中;
            MergeCellsButton.IsEnabled = b可用 && !b执行中;
            UnmergeCellsButton.IsEnabled = b可用 && !b执行中;
        }

        static bool 合并列表相同(List<Dp表格合并区域> a, List<Dp表格合并区域> b)
        {
            if (a == null) a = new List<Dp表格合并区域>();
            if (b == null) b = new List<Dp表格合并区域>();
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (!DpTableCore.包含合并区域(b, a[i])) return false;
            return true;
        }

        bool 有待应用修改()
        {
            if (o原始数据 == null || o工作数据 == null) return false;
            if (l待插入.Count > 0) return true;
            if (o待应用格式 != null) return true;
            if (o原始数据.行数 != o工作数据.行数 || o原始数据.列数 != o工作数据.列数) return true;
            if (!合并列表相同(l初始合并, o工作数据.l合并)) return true;
            if (!合并列表相同(o原始数据.l合并, o工作数据.l合并)) return true;
            return DpTableCore.统计差异(o原始数据, o工作数据) > 0;
        }

        void 更新网格提示()
        {
            if (o工作数据 == null)
            {
                GridHintText.Text = "";
                return;
            }
            string s = o工作数据.行数 + " 行 × " + o工作数据.列数 + " 列";
            if (!表可编辑(o工作数据.信息)) s += " · 只读（自动生成）";
            else
            {
                int i格式 = o待应用格式 == null ? 0 : 1;
                bool b待 = 有待应用修改();
                if (b待)
                {
                    List<string> l = new List<string>();
                    int n格 = (o原始数据 != null && o原始数据.行数 == o工作数据.行数 && o原始数据.列数 == o工作数据.列数)
                        ? DpTableCore.统计差异(o原始数据, o工作数据) : 0;
                    int i插行 = 0, i插列 = 0;
                    for (int i = 0; i < l待插入.Count; i++) { if (l待插入[i].b列) i插列++; else i插行++; }
                    int i合并差 = 0;
                    for (int i = 0; i < o工作数据.l合并.Count; i++)
                        if (!DpTableCore.包含合并区域(l初始合并, o工作数据.l合并[i])) i合并差++;
                    for (int i = 0; i < l初始合并.Count; i++)
                        if (!DpTableCore.包含合并区域(o工作数据.l合并, l初始合并[i])) i合并差++;
                    if (n格 > 0) l.Add(n格 + " 格文本");
                    if (i插行 > 0) l.Add("插入 " + i插行 + " 行");
                    if (i插列 > 0) l.Add("插入 " + i插列 + " 列");
                    if (i合并差 > 0) l.Add("合并变更 " + i合并差 + " 处");
                    if (i格式 > 0) l.Add("待整理格式");
                    if (l.Count == 0) l.Add("待应用");
                    s += " · 待应用（" + string.Join("、", l.ToArray()) + "）";
                }
                else s += " · 未修改";
            }
            GridHintText.Text = s;
            GridHintText.ToolTip = s;
        }

        void 更新合并显示()
        {
            if (MergedOverlay == null) return;
            MergedOverlay.Children.Clear();
            if (o工作数据 == null || TableGrid.Columns.Count == 0)
            {
                MergedOverlay.Visibility = Visibility.Collapsed;
                return;
            }
            MergedOverlay.Visibility = Visibility.Visible;
            if (o工作数据.l合并 == null || o工作数据.l合并.Count == 0) return;
            double hOff = 0, vOff = 0;
            try
            {
                ScrollViewer sv = 找子<ScrollViewer>(TableGrid);
                if (sv != null) { hOff = sv.HorizontalOffset; vOff = sv.VerticalOffset; }
            }
            catch { }
            double[] a宽 = new double[TableGrid.Columns.Count];
            for (int c = 0; c < a宽.Length; c++)
            {
                double w = 0;
                try { w = TableGrid.Columns[c].ActualWidth; } catch { }
                a宽[c] = w > 1 ? w : 默认列宽;
            }
            for (int i = 0; i < o工作数据.l合并.Count; i++)
            {
                Dp表格合并区域 区 = o工作数据.l合并[i];
                if (区 == null) continue;
                int r1 = Math.Max(0, 区.i起始行), r2 = Math.Min(o工作数据.行数 - 1, 区.i结束行);
                int c1 = Math.Max(0, 区.i起始列), c2 = Math.Min(o工作数据.列数 - 1, 区.i结束列);
                if (r2 < r1 || c2 < c1 || (r2 == r1 && c2 == c1)) continue;
                double x = 0, w总 = 0;
                for (int c = 0; c < c1 && c < a宽.Length; c++) x += a宽[c];
                for (int c = c1; c <= c2 && c < a宽.Length; c++) w总 += a宽[c];
                double y = r1 * 默认行高, h总 = (r2 - r1 + 1) * 默认行高;
                Border bd = new Border();
                bd.Background = Brushes.White;
                bd.BorderBrush = 刷合并边;
                bd.BorderThickness = new Thickness(1);
                bd.Width = w总;
                bd.Height = h总;
                TextBlock tb = new TextBlock();
                tb.Text = o工作数据.文本(r1, c1) ?? "";
                tb.FontFamily = new FontFamily("Microsoft YaHei UI");
                tb.FontSize = 12;
                tb.Foreground = 刷文字;
                tb.TextTrimming = TextTrimming.CharacterEllipsis;
                tb.TextAlignment = 转文本对齐(预览水平对齐(r1, c1));
                int i垂 = 预览垂直对齐(r1, c1);
                tb.VerticalAlignment = 转垂直对齐(i垂);
                tb.Margin = new Thickness(6, i垂 == 0 ? 3 : 0, 6, i垂 == 2 ? 3 : 0);
                bd.Child = tb;
                Canvas.SetLeft(bd, x - hOff);
                Canvas.SetTop(bd, y - vOff);
                MergedOverlay.Children.Add(bd);
            }
        }

        static T 找祖先<T>(DependencyObject o) where T : DependencyObject
        {
            while (o != null)
            {
                T t = o as T;
                if (t != null) return t;
                try { o = VisualTreeHelper.GetParent(o); } catch { o = null; }
            }
            return null;
        }

        static T 找子<T>(DependencyObject o) where T : DependencyObject
        {
            if (o == null) return null;
            int n = VisualTreeHelper.GetChildrenCount(o);
            for (int i = 0; i < n; i++)
            {
                DependencyObject 子 = VisualTreeHelper.GetChild(o, i);
                T t = 子 as T;
                if (t != null) return t;
                T 深 = 找子<T>(子);
                if (深 != null) return 深;
            }
            return null;
        }

        void 隐藏原地编辑()
        {
            b正在编辑 = false;
            CellEditBox.Visibility = Visibility.Collapsed;
        }

        void 同步选择状态()
        {
            if (o工作数据 == null || !表可编辑(o工作数据.信息))
            {
                i选中行 = -1; i选中列 = -1;
                return;
            }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2) || r1 != r2 || c1 != c2)
            {
                i选中行 = -1; i选中列 = -1;
                return;
            }
            i选中行 = r1; i选中列 = c1;
        }

        internal void 开始原地编辑(bool b带初值, string s初值)
        {
            if (b执行中 || o工作数据 == null || !表可编辑(o工作数据.信息)) return;
            if (i选中行 < 0 || i选中列 < 0) 同步选择状态();
            if (i选中行 < 0 || i选中列 < 0 || !o工作数据.可编辑(i选中行, i选中列)) return;
            if (b正在编辑) return;
            b正在编辑 = true;
            CellEditBox.Text = b带初值 ? (s初值 ?? "") : (o工作数据.文本(i选中行, i选中列) ?? "");
            CellEditBox.TextAlignment = 转文本对齐(预览水平对齐(i选中行, i选中列));
            CellEditBox.VerticalContentAlignment = 转垂直对齐(预览垂直对齐(i选中行, i选中列));
            CellEditBox.IsEnabled = true;
            CellEditBox.Visibility = Visibility.Visible;
            定位编辑框();
            try
            {
                CellEditBox.Focus();
                if (b带初值) CellEditBox.CaretIndex = CellEditBox.Text.Length;
                else CellEditBox.SelectAll();
            }
            catch { }
        }

        void 定位编辑框()
        {
            if (o工作数据 == null) return;
            int r = i选中行, c = i选中列;
            if (r < 0 || r >= o工作数据.行数 || c < 0 || c >= o工作数据.列数) return;
            double hOff = 0, vOff = 0;
            try
            {
                ScrollViewer sv = 找子<ScrollViewer>(TableGrid);
                if (sv != null) { hOff = sv.HorizontalOffset; vOff = sv.VerticalOffset; }
            }
            catch { }
            double[] a宽 = new double[TableGrid.Columns.Count];
            for (int i = 0; i < a宽.Length; i++)
            {
                double w = 0;
                try { w = TableGrid.Columns[i].ActualWidth; } catch { }
                a宽[i] = w > 1 ? w : 默认列宽;
            }
            int c2 = c, r2 = r;
            Dp表格合并区域 区 = DpTableCore.取合并区域(o工作数据, r, c);
            if (区 != null && r == 区.i起始行 && c == 区.i起始列)
            {
                c2 = Math.Min(区.i结束列, o工作数据.列数 - 1);
                r2 = Math.Min(区.i结束行, o工作数据.行数 - 1);
            }
            double x = 0, w总 = 0;
            for (int i = 0; i < c && i < a宽.Length; i++) x += a宽[i];
            for (int i = c; i <= c2 && i < a宽.Length; i++) w总 += a宽[i];
            if (w总 <= 1) w总 = 默认列宽;
            double y = r * 默认行高, h总 = (r2 - r + 1) * 默认行高;
            // GridHost 原点在左上角，需加上行头宽度 44 与列头高度 30，编辑框才能与 DataGrid 单元格精确重合。
            CellEditBox.Margin = new Thickness(44 + x - hOff, 30 + y - vOff, 0, 0);
            CellEditBox.Width = Math.Max(40, w总);
            CellEditBox.Height = Math.Max(30, h总);
        }

        internal void 结束原地编辑(bool b提交, bool b下移)
        {
            if (!b正在编辑) return;
            int r = i选中行, c = i选中列;
            string s = CellEditBox.Text ?? "";
            bool b可编 = !b执行中 && o工作数据 != null && 表可编辑(o工作数据.信息)
                && r >= 0 && c >= 0 && o工作数据.可编辑(r, c);
            b正在编辑 = false;
            CellEditBox.Visibility = Visibility.Collapsed;
            if (!b提交 || !b可编)
            {
                同步选择状态();
                return;
            }
            o工作数据.设文本(r, c, s);
            同步工作数据到网格();
            if (b下移 && r + 1 < o工作数据.行数)
            {
                try
                {
                    if (TableGrid.Items.Count > r + 1 && c < TableGrid.Columns.Count)
                    {
                        DataGridCellInfo 新格 = new DataGridCellInfo(TableGrid.Items[r + 1], TableGrid.Columns[c]);
                        if (TableGrid.SelectedCells != null) TableGrid.SelectedCells.Clear();
                        TableGrid.CurrentCell = 新格;
                        TableGrid.SelectedCells.Add(新格);
                        TableGrid.Focus();
                    }
                }
                catch { }
            }
            设页脚("已暂存第 " + (r + 1) + " 行第 " + (c + 1) + " 列文本，点击「应用到表格」后写回 SolidWorks。", false);
        }

        void 提交编辑框待写()
        {
            if (b正在编辑) 结束原地编辑(true, false);
        }
        void 同步工作数据到网格()
        {
            if (o工作数据 == null || o表 == null) return;
            for (int r = 0; r < o工作数据.行数 && r < o表.Rows.Count; r++)
            {
                for (int c = 0; c < o工作数据.列数; c++)
                {
                    o表.Rows[r]["C" + c] = 显示文本(r, c);
                    if (o表.Columns.Contains("H" + c)) o表.Rows[r]["H" + c] = 预览水平对齐(r, c);
                    if (o表.Columns.Contains("V" + c)) o表.Rows[r]["V" + c] = 预览垂直对齐(r, c);
                }
            }
            更新网格提示();
            更新合并显示();
            if (!b执行中 && !b正在编辑) 同步选择状态();
        }

        void 执行查找替换()
        {
            if (b执行中 || o工作数据 == null || !表可编辑(o工作数据.信息)) return;

            提交编辑框待写();
            string s查找 = FindBox.Text ?? "";
            if (s查找.Length == 0)
            {
                设页脚("请输入要查找的文字。", true);
                try { FindBox.Focus(); } catch { }
                return;
            }
            int n = DpTableCore.应用查找替换(o工作数据, s查找, ReplaceBox.Text ?? "", CaseCheckBox.IsChecked == true);
            同步工作数据到网格();
            if (n > 0) 设页脚("已在本地替换 " + n + " 个单元格，核对后点击「应用到表格」一次性写回。", false, true);
            else 设页脚("没有匹配的可编辑单元格。", false);
        }

        void 粘贴剪贴板()
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息))
            {
                设页脚("当前表格为只读（自动生成），不能粘贴修改。", true);
                return;
            }
            string s文本 = "";
            Exception o最后错 = null;
            for (int i试 = 0; i试 < 3; i试++)
            {
                try
                {
                    s文本 = Clipboard.ContainsText() ? Clipboard.GetText() : "";
                    o最后错 = null;
                    break;
                }
                catch (Exception ex)
                {
                    o最后错 = ex;
                    try { System.Threading.Thread.Sleep(60); } catch { }
                }
            }
            if (o最后错 != null)
            {
                设页脚("读取剪贴板失败：" + o最后错.Message, true);
                return;
            }
            粘贴文本(s文本);
        }

        // 从剪贴板文本（或测试直接传入的制表符文本）粘贴到当前选中/当前单元格起始位置。
        internal void 粘贴文本(string s文本)
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息))
            {
                设页脚("当前表格为只读（自动生成），不能粘贴修改。", true);
                return;
            }
            if (string.IsNullOrEmpty(s文本))
            {
                设页脚("剪贴板里没有可粘贴的文字。", true);
                return;
            }
            List<List<string>> l矩阵 = DpTableCore.解析剪贴板表格(s文本);
            if (l矩阵.Count == 0)
            {
                设页脚("剪贴板内容为空。", true);
                return;
            }

            提交编辑框待写();
            int i起始行 = 0, i起始列 = 0;
            try
            {
                if (TableGrid.SelectedCells != null && TableGrid.SelectedCells.Count > 0)
                {
                    i起始行 = int.MaxValue;
                    i起始列 = int.MaxValue;
                    for (int i = 0; i < TableGrid.SelectedCells.Count; i++)
                    {
                        DataGridCellInfo 格 = TableGrid.SelectedCells[i];
                        DataRowView drv = 格.Item as DataRowView;
                        int c = 格.Column == null ? -1 : TableGrid.Columns.IndexOf(格.Column);
                        if (drv == null || c < 0) continue;
                        int r = o表.Rows.IndexOf(drv.Row);
                        if (r >= 0 && r < i起始行) i起始行 = r;
                        if (c < i起始列) i起始列 = c;
                    }
                    if (i起始行 == int.MaxValue) i起始行 = 0;
                    if (i起始列 == int.MaxValue) i起始列 = 0;
                }
                else if (TableGrid.CurrentCell.Item is DataRowView && TableGrid.CurrentCell.Column != null)
                {
                    int r = o表.Rows.IndexOf(((DataRowView)TableGrid.CurrentCell.Item).Row);
                    int c = TableGrid.Columns.IndexOf(TableGrid.CurrentCell.Column);
                    if (r >= 0) i起始行 = r;
                    if (c >= 0) i起始列 = c;
                }
            }
            catch { }
            int i跳过;
            int n = DpTableCore.应用粘贴(o工作数据, i起始行, i起始列, l矩阵, out i跳过);
            同步工作数据到网格();
            string s = "已粘贴 " + l矩阵.Count + " 行 × " + l矩阵[0].Count + " 列：更新 " + n + " 格";
            if (i跳过 > 0) s += "，跳过 " + i跳过 + " 格（越界或只读）";
            s += "；核对后点击「应用到表格」。";
            设页脚(s, false, n > 0);
        }

        bool 解析尺寸(TextBox 框, string 名称, out bool b已设, out double n毫米, out string s错误)
        {
            b已设 = false;
            n毫米 = 0;
            s错误 = "";
            string s = (框.Text ?? "").Trim();
            if (s.Length == 0) return true;
            double n;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n)
                && !double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out n))
            {
                s错误 = 名称 + "需要填写数字（单位 mm）。";
                return false;
            }
            b已设 = true;
            n毫米 = n;
            return true;
        }

        Dp表格格式选项 读取格式选项(out string s错误)
        {
            s错误 = "";
            Dp表格格式选项 o = new Dp表格格式选项();
            o.b锁定行高 = LockRowCheck.IsChecked == true;
            o.b锁定列宽 = LockColCheck.IsChecked == true;
            o.b水平居中 = CenterHCheck.IsChecked == true;
            o.b垂直居中 = CenterVCheck.IsChecked == true;
            if (!解析尺寸(RowHeightBox, "行高", out o.b设置行高, out o.n行高mm, out s错误)) return null;
            if (!解析尺寸(ColWidthBox, "列宽", out o.b设置列宽, out o.n列宽mm, out s错误)) return null;
            if (!解析尺寸(LastColWidthBox, "末列宽", out o.b设置末列宽, out o.n末列宽mm, out s错误)) return null;
            if (!DpTableCore.校验格式选项(o, out s错误)) return null;
            return o;
        }

        void 执行整理格式()
        {
            if (b执行中 || o工作数据 == null) return;
            if (表可编辑(o工作数据.信息)) 提交编辑框待写();
            if (!表可整理格式(o工作数据.信息))
            {
                设页脚("当前表格类型不支持一键整理格式（仅普通表格与材料明细表）。", true);
                return;
            }
            string s错误;
            Dp表格格式选项 选项 = 读取格式选项(out s错误);
            if (选项 == null)
            {
                FormatSummaryText.Text = s错误 ?? "";
                设页脚(string.IsNullOrEmpty(s错误) ? "格式参数无效。" : s错误, true);
                return;
            }
            o待应用格式 = 选项;
            string s摘 = DpTableCore.格式摘要(选项);
            FormatSummaryText.Text = "待应用：" + s摘;
            ApplyButton.IsEnabled = 可应用();
            同步工作数据到网格();
            设页脚("格式整理已加入待应用：" + s摘 + "；点击「应用到表格」后与其他修改一次性写回，不自动保存。", false);
        }

        bool 可应用()
        {
            if (o工作数据 == null) return false;
            if (表可编辑(o工作数据.信息)) return true;
            return 表可整理格式(o工作数据.信息) && o待应用格式 != null;
        }

        int 取当前表索引()
        {
            return o工作数据 == null ? -1 : o工作数据.信息.i索引;
        }

        void 开始执行态(string s提示)
        {
            b执行中 = true;
            ApplyButton.IsEnabled = false;
            FormatButton.IsEnabled = false;
            RefreshButton.IsEnabled = false;
            ReplaceButton.IsEnabled = false;
            PasteButton.IsEnabled = false;
            隐藏原地编辑();
            设置结构按钮可用(false);
            SetFormatInputsEnabled(false);
            设页脚(s提示, false);
        }

        void 恢复编辑状态()
        {
            b执行中 = false;
            RefreshButton.IsEnabled = true;
            if (o工作数据 == null) return;
            bool b编 = 表可编辑(o工作数据.信息);
            FindBox.IsEnabled = b编; ReplaceBox.IsEnabled = b编; CaseCheckBox.IsEnabled = b编;
            ReplaceButton.IsEnabled = b编; PasteButton.IsEnabled = b编; ApplyButton.IsEnabled = 可应用();
            RevertButton.IsEnabled = true;
            设置结构按钮可用(b编);
            SetFormatInputsEnabled(表可整理格式(o工作数据.信息));
            同步选择状态();
        }

        bool 取选择范围(out int i最小行, out int i最小列, out int i最大行, out int i最大列)
        {
            i最小行 = int.MaxValue; i最小列 = int.MaxValue; i最大行 = -1; i最大列 = -1;
            bool b有 = false;
            if (o表 == null || TableGrid == null) return false;
            try
            {
                if (TableGrid.SelectedCells != null)
                {
                    for (int i = 0; i < TableGrid.SelectedCells.Count; i++)
                    {
                        DataGridCellInfo 格 = TableGrid.SelectedCells[i];
                        DataRowView drv = 格.Item as DataRowView;
                        int c = 格.Column == null ? -1 : TableGrid.Columns.IndexOf(格.Column);
                        if (drv == null || c < 0) continue;
                        int r = o表.Rows.IndexOf(drv.Row);
                        if (r < 0 || c < 0) continue;
                        b有 = true;
                        if (r < i最小行) i最小行 = r;
                        if (r > i最大行) i最大行 = r;
                        if (c < i最小列) i最小列 = c;
                        if (c > i最大列) i最大列 = c;
                    }
                }
                if (!b有 && TableGrid.CurrentCell.Item is DataRowView && TableGrid.CurrentCell.Column != null)
                {
                    int r = o表.Rows.IndexOf(((DataRowView)TableGrid.CurrentCell.Item).Row);
                    int c = TableGrid.Columns.IndexOf(TableGrid.CurrentCell.Column);
                    if (r >= 0 && c >= 0)
                    {
                        i最小行 = i最大行 = r; i最小列 = i最大列 = c; b有 = true;
                    }
                }
            }
            catch { }
            return b有;
        }

        void 插入行(bool b之后)
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能插入行。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中一行或一个单元格，再插入行。", true); return; }

            提交编辑框待写();
            int i位置 = Math.Max(0, Math.Min(b之后 ? r2 + 1 : r1, o工作数据.行数));
            int i列 = o工作数据.列数;
            o工作数据.确保对齐数组();
            List<string> l新文本 = new List<string>();
            List<bool> l新编 = new List<bool>();
            List<int> l新水 = new List<int>();
            List<int> l新垂 = new List<int>();
            int i对齐源行 = Math.Min(r1, o工作数据.行数 - 1);
            for (int c = 0; c < i列; c++)
            {
                l新文本.Add(""); l新编.Add(true);
                l新水.Add(i对齐源行 >= 0 ? o工作数据.取水平对齐(i对齐源行, c) : 0);
                l新垂.Add(i对齐源行 >= 0 ? o工作数据.取垂直对齐(i对齐源行, c) : 1);
            }
            o工作数据.l文本.Insert(i位置, l新文本);
            o工作数据.l可编辑.Insert(i位置, l新编);
            if (o工作数据.l水平对齐.Count > i位置) o工作数据.l水平对齐.Insert(i位置, l新水); else o工作数据.l水平对齐.Add(l新水);
            if (o工作数据.l垂直对齐.Count > i位置) o工作数据.l垂直对齐.Insert(i位置, l新垂); else o工作数据.l垂直对齐.Add(l新垂);
            double n高 = 6;
            if (o工作数据.l行高mm.Count > 0)
            {
                int i源 = Math.Min(r1, o工作数据.l行高mm.Count - 1);
                if (i源 >= 0) n高 = o工作数据.l行高mm[i源];
            }
            if (o工作数据.l行高mm.Count > i位置) o工作数据.l行高mm.Insert(i位置, n高); else o工作数据.l行高mm.Add(n高);
            if (o工作数据.l锁定行高.Count > i位置) o工作数据.l锁定行高.Insert(i位置, false); else o工作数据.l锁定行高.Add(false);
            DpTableCore.插入行后调整合并(o工作数据.l合并, i位置);
            DpTableCore.插入行后调整合并(l初始合并, i位置);
            Dp表格插入操作 op = new Dp表格插入操作();
            op.b列 = false; op.i插入前索引 = i位置;
            l待插入.Add(op);
            绑定网格();
            设页脚("已在本地插入 1 行（未应用，点击「应用到表格」后一次性写回）。", false);
        }

        void 插入列(bool b之后)
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能插入列。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中一列或一个单元格，再插入列。", true); return; }

            提交编辑框待写();
            int i位置 = Math.Max(0, Math.Min(b之后 ? c2 + 1 : c1, o工作数据.列数));
            o工作数据.确保对齐数组();
            int i对齐源列 = Math.Min(c1, Math.Max(0, o工作数据.列数 - 1));
            for (int r = 0; r < o工作数据.行数; r++)
            {
                int i水 = o工作数据.取水平对齐(r, i对齐源列);
                int i垂 = o工作数据.取垂直对齐(r, i对齐源列);
                o工作数据.l文本[r].Insert(i位置, "");
                List<bool> l编 = o工作数据.l可编辑[r];
                if (l编.Count > i位置) l编.Insert(i位置, true); else l编.Add(true);
                List<int> l水 = o工作数据.l水平对齐[r];
                List<int> l垂 = o工作数据.l垂直对齐[r];
                if (l水 == null) { l水 = new List<int>(); o工作数据.l水平对齐[r] = l水; }
                if (l垂 == null) { l垂 = new List<int>(); o工作数据.l垂直对齐[r] = l垂; }
                if (l水.Count > i位置) l水.Insert(i位置, i水); else l水.Add(i水);
                if (l垂.Count > i位置) l垂.Insert(i位置, i垂); else l垂.Add(i垂);
            }
            if (o工作数据.l列宽mm.Count > i位置) o工作数据.l列宽mm.Insert(i位置, 20); else o工作数据.l列宽mm.Add(20);
            if (o工作数据.l锁定列宽.Count > i位置) o工作数据.l锁定列宽.Insert(i位置, false); else o工作数据.l锁定列宽.Add(false);
            DpTableCore.插入列后调整合并(o工作数据.l合并, i位置);
            DpTableCore.插入列后调整合并(l初始合并, i位置);
            Dp表格插入操作 op = new Dp表格插入操作();
            op.b列 = true; op.i插入前索引 = i位置;
            l待插入.Add(op);
            绑定网格();
            设页脚("已在本地插入 1 列（未应用，点击「应用到表格」后一次性写回）。", false);
        }

        void 合并选中单元格()
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能合并单元格。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中要合并的单元格区域，再点击合并。", true); return; }

            提交编辑框待写();
            string s错误;
            if (!DpTableCore.本地合并区域(o工作数据, r1, r2, c1, c2, out s错误)) { 设页脚(s错误, true); return; }
            绑定网格();
            设页脚("已在本地合并单元格（第 " + (Math.Min(r1, r2) + 1) + "～" + (Math.Max(r1, r2) + 1) + " 行，第 "
                + (Math.Min(c1, c2) + 1) + "～" + (Math.Max(c1, c2) + 1) + " 列）；未应用，点击「应用到表格」后一次性写回。", false);
        }

        void 取消合并单元格()
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能取消合并。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中已合并的单元格，再点击取消合并。", true); return; }

            提交编辑框待写();
            if (!DpTableCore.本地取消合并(o工作数据, r1, c1))
            {
                设页脚("所选单元格当前没有合并。", true);
                return;
            }
            绑定网格();
            设页脚("已在本地取消合并；未应用，点击「应用到表格」后一次性写回。", false);
        }

        void 应用修改()
        {
            if (b执行中 || o工作数据 == null) return;
            bool b编 = 表可编辑(o工作数据.信息);
            if (!b编 && (o待应用格式 == null || !表可整理格式(o工作数据.信息)))
            {
                设页脚("当前表格为只读（自动生成），仅支持「一键整理格式」后应用。", true);
                return;
            }
            if (b编)
            {

            提交编辑框待写();
            }
            if (!有待应用修改())
            {
                设页脚("没有需要应用的修改。", false);
                return;
            }
            int i索引 = 取当前表索引();
            开始执行态("正在一次性应用到表格，请稍候…");
            try
            {
                List<string> l摘要 = new List<string>();
                if (b编)
                {
                    int i插行 = 0, i插列 = 0;
                    for (int i = 0; i < l待插入.Count; i++)
                    {
                        Dp表格插入操作 op = l待插入[i];
                        Dp表格写回结果 结 = op.b列
                            ? o宿主.插入列(i索引, op.i插入前索引, false)
                            : o宿主.插入行(i索引, op.i插入前索引, false);
                        if (结 == null || !结.b成功)
                            throw new Exception(结 == null ? "宿主没有返回结果。" : 结.s错误);
                        if (op.b列) i插列++; else i插行++;
                    }
                    if (i插行 > 0 || i插列 > 0)
                    {
                        string s插 = "";
                        if (i插行 > 0) s插 += "插入 " + i插行 + " 行";
                        if (i插列 > 0) { if (s插.Length > 0) s插 += "、"; s插 += "插入 " + i插列 + " 列"; }
                        l摘要.Add(s插);
                    }
                    int i取消 = 0, i合并 = 0;
                    for (int i = 0; i < l初始合并.Count; i++)
                    {
                        Dp表格合并区域 旧 = l初始合并[i];
                        if (DpTableCore.包含合并区域(o工作数据.l合并, 旧)) continue;
                        Dp表格写回结果 结 = o宿主.拆分单元格(i索引, 旧.i起始行, 旧.i起始列);
                        if (结 == null || !结.b成功) throw new Exception(结 == null ? "取消合并宿主没有返回结果。" : 结.s错误);
                        i取消++;
                    }
                    for (int i = 0; i < o工作数据.l合并.Count; i++)
                    {
                        Dp表格合并区域 新 = o工作数据.l合并[i];
                        if (DpTableCore.包含合并区域(l初始合并, 新)) continue;
                        Dp表格写回结果 结 = o宿主.合并单元格(i索引, 新.i起始行, 新.i结束行, 新.i起始列, 新.i结束列);
                        if (结 == null || !结.b成功) throw new Exception(结 == null ? "合并单元格宿主没有返回结果。" : 结.s错误);
                        i合并++;
                    }
                    if (i取消 > 0) l摘要.Add("取消合并 " + i取消 + " 处");
                    if (i合并 > 0) l摘要.Add("合并 " + i合并 + " 处");

                    Dp表格写回结果 文 = o宿主.写回整表文本(i索引, o工作数据);
                    if (文 == null || !文.b成功) throw new Exception(文 == null ? "写回文本宿主没有返回结果。" : 文.s错误);
                    if (文.i修改数 > 0) l摘要.Add("文本 " + 文.i修改数 + " 格");
                }

                if (o待应用格式 != null)
                {
                    Dp表格写回结果 格 = o宿主.整理格式(i索引, o待应用格式);
                    if (格 == null || !格.b成功) throw new Exception(格 == null ? "整理格式宿主没有返回结果。" : 格.s错误);
                    l摘要.Add("格式：" + DpTableCore.格式摘要(o待应用格式));
                }
                string s摘要 = "已应用：" + (l摘要.Count > 0 ? string.Join("、", l摘要.ToArray()) : "无变化")
                    + "；不自动保存，请在 SolidWorks 中手动保存图纸。";
                b执行中 = false;
                刷新清单(false, 克隆合并(o工作数据.l合并));
                设页脚(s摘要, false, true);
            }
            catch (Exception ex)
            {
                string s错 = ex.Message;
                b执行中 = false;
                try { 刷新清单(false); } catch { }
                设页脚("应用失败：" + s错 + "（已重新读取表格当前状态，请核对）", true);
            }
            finally
            {
                恢复编辑状态();
            }
        }
    }
}