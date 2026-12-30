using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;
using unvell.ReoGrid;
using unvell.ReoGrid.Actions;
using unvell.ReoGrid.Events;

namespace DpCostSw
{
    // 工程图表格窗口（ReoGrid 版）：编辑体验直接复用 MIT 协议的 ReoGrid 3.3.0 WPF 表格控件，
    // 支持原生拖选、填充柄、复制粘贴、撤销重做、行列宽高拖拽、合并与右键菜单；
    // 所有改动仍先停留在 ReoGrid 工作表，点击「应用到表格」才一次性写回 SolidWorks。
    public sealed class DpReoTableWindow : IDisposable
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

        readonly Dp表格宿主 o宿主;
        readonly Window 窗;
        readonly Grid 根, ReoHost;
        readonly TextBlock DocTitleText, TableInfoText, GridHintText, TableSizeHintText, FooterStatusText, FormatSummaryText;
        readonly ComboBox TableCombo;
        readonly Button RefreshButton, ReplaceButton, PasteButton, RevertButton, FormatButton, ApplyButton, CloseButton,
            MinButton, WinCloseButton;
        readonly Button InsertRowAboveButton, InsertRowBelowButton, InsertColLeftButton, InsertColRightButton,
            MergeCellsButton, UnmergeCellsButton, CopyButton, CutButton, DeleteRowButton, DeleteColButton,
            FillDownButton, FillRightButton, UndoButton, RedoButton;
        readonly TextBox FindBox, ReplaceBox, RowHeightBox, ColWidthBox, LastColWidthBox;
        readonly CheckBox CaseCheckBox, LockRowCheck, LockColCheck, CenterHCheck, CenterVCheck;
        readonly ReoGridControl ReoGrid;
        readonly ContextMenu 右键菜单;
        Worksheet o已挂载WS;

        readonly List<Dp表格信息> l表 = new List<Dp表格信息>();
        Dp表格清单 o清单 = new Dp表格清单();
        Dp表格数据 o原始数据;
        readonly List<Dp表格插入操作> l结构镜像 = new List<Dp表格插入操作>();
        Dp表格格式选项 o待应用格式;
        bool b初始化中 = true;
        bool b执行中 = false;
        bool b加载中 = false;
        bool b表可编辑 = false;
        int i撤销数 = 0, i重做数 = 0;
        bool b刚撤销 = false, b刚重做 = false;
        bool b待更新计数 = false;

        public DpReoTableWindow(Dp表格宿主 o宿主)
        {
            if (System.Threading.Thread.CurrentThread.GetApartmentState() != System.Threading.ApartmentState.STA)
                throw new InvalidOperationException("WPF 工程图表格窗必须在 STA 线程打开。");
            if (o宿主 == null) throw new ArgumentNullException("o宿主");
            this.o宿主 = o宿主;

            根 = 加载界面();
            ReoHost = 查找<Grid>("ReoHost");
            DocTitleText = 查找<TextBlock>("DocTitleText");
            TableInfoText = 查找<TextBlock>("TableInfoText");
            GridHintText = 查找<TextBlock>("GridHintText");
            TableSizeHintText = 查找<TextBlock>("TableSizeHintText");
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
            CopyButton = 查找<Button>("CopyButton");
            CutButton = 查找<Button>("CutButton");
            DeleteRowButton = 查找<Button>("DeleteRowButton");
            DeleteColButton = 查找<Button>("DeleteColButton");
            FillDownButton = 查找<Button>("FillDownButton");
            FillRightButton = 查找<Button>("FillRightButton");
            UndoButton = 查找<Button>("UndoButton");
            RedoButton = 查找<Button>("RedoButton");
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
            // 注意：ReoGridControl 必须在 Window 实例与 Content 建立之后再构造，否则窗口初始化状态会被提前改动导致 ShowDialog 直接返回。
            ReoGrid = new ReoGridControl();
            ReoGrid.SheetTabVisible = false;
            ReoGrid.SheetTabNewButtonVisible = false;
            ReoGrid.ShowScrollEndSpacing = false;
            ReoGrid.Background = Brushes.White;
            ReoGrid.BeforeActionPerform += OnBeforeAction;
            ReoGrid.ActionPerformed += OnActionPerformed;
            ReoGrid.Undid += OnUndid;
            ReoGrid.Redid += OnRedid;
            ReoGrid.ExceptionHappened += delegate(object o发送者, ExceptionHappenEventArgs ex)
            {
                if (!b初始化中 && !b加载中)
                    设页脚("表格操作失败：" + ex.Exception.Message, true);
            };
            // ReoGrid 的 WPF 控件会按区域选择 CellsContextMenu / RowHeaderContextMenu 等菜单，
            // 直接把菜单赋给 FrameworkElement.ContextMenu 会被控件在右键时清掉，导致 ContextMenuOpening 里空引用。
            右键菜单 = 创建右键菜单();
            ReoGrid.CellsContextMenu = 右键菜单;
            ReoGrid.ContextMenuOpening += delegate(object o发送者, ContextMenuEventArgs e)
            {
                bool b编 = o原始数据 != null && !b执行中 && !b初始化中 && b表可编辑;
                foreach (object o项 in 右键菜单.Items)
                {
                    MenuItem 项 = o项 as MenuItem;
                    if (项 == null) continue;
                    string s标 = 项.Tag as string;
                    if (s标 == "编辑") 项.IsEnabled = b编;
                    else if (s标 == "复制") 项.IsEnabled = o原始数据 != null && !b执行中;
                    else if (s标 == "粘贴") 项.IsEnabled = b编;
                    else if (s标 == "撤销") 项.IsEnabled = b编 && i撤销数 > 0;
                    else if (s标 == "重做") 项.IsEnabled = b编 && i重做数 > 0;
                }
            };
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
            CopyButton.Click += delegate { 复制选区(); };
            CutButton.Click += delegate { 剪切选区(); };
            DeleteRowButton.Click += delegate { 删除选中行(); };
            DeleteColButton.Click += delegate { 删除选中列(); };
            FillDownButton.Click += delegate { 向下填充(); };
            FillRightButton.Click += delegate { 向右填充(); };
            UndoButton.Click += delegate { 执行撤销(); };
            RedoButton.Click += delegate { 执行重做(); };
            TableCombo.SelectionChanged += delegate
            {
                if (b初始化中 || b执行中) return;
                int i = TableCombo.SelectedIndex;
                if (i >= 0 && i < l表.Count) 载入表格(i, true);
            };

            ReoHost.SizeChanged += delegate { if (!b加载中) 更新显示比例(); };
            窗.Loaded += delegate
            {
                if (!ReoHost.Children.Contains(ReoGrid)) ReoHost.Children.Add(ReoGrid);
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
            bool? r = 窗.ShowDialog();
            return r;
        }

        public void Dispose()
        {
            try { if (窗.IsVisible) 窗.Close(); } catch { }
        }

        Grid 加载界面()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfReoTableWindow.xaml"))
            {
                if (s == null) throw new InvalidOperationException("缺少嵌入资源 WpfReoTableWindow.xaml。");
                using (XmlReader r = XmlReader.Create(s)) return (Grid)XamlReader.Load(r);
            }
        }

        T 查找<T>(string s名称) where T : class
        {
            object o = 根.FindName(s名称);
            T t = o as T;
            if (t == null) throw new InvalidOperationException("表格窗口缺少控件：" + s名称);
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

        static List<Dp表格合并区域> 克隆合并(List<Dp表格合并区域> l源)
        {
            List<Dp表格合并区域> l = new List<Dp表格合并区域>();
            if (l源 == null) return l;
            for (int i = 0; i < l源.Count; i++)
            {
                Dp表格合并区域 区 = l源[i];
                if (区 == null) continue;
                l.Add(new Dp表格合并区域
                {
                    i起始行 = 区.i起始行, i结束行 = 区.i结束行,
                    i起始列 = 区.i起始列, i结束列 = 区.i结束列
                });
            }
            return l;
        }

        void 设页脚(string s, bool b错误)
        {
            设页脚(s, b错误, false);
        }

        void 设页脚(string s, bool b错误, bool b成功)
        {
            FooterStatusText.Foreground = b错误 ? 刷错误 : (b成功 ? 刷成功 : 刷普通);
            FooterStatusText.Text = s ?? "";
        }

        void 重置待应用()
        {
            l结构镜像.Clear();
            o待应用格式 = null;
            i撤销数 = 0; i重做数 = 0;
            FormatSummaryText.Text = "";
        }

        void 清空工作表()
        {
            b加载中 = true;
            try
            {
                ReoGrid.Reset();
                Worksheet ws = ReoGrid.CurrentWorksheet;
                if (ws != null)
                {
                    try { ws.SetRows(1); ws.SetCols(1); } catch { }
                }
            }
            catch { }
            finally { b加载中 = false; }
        }

        void 刷新清单(bool 自动选表)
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
                重置待应用();
                清空工作表();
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
                if (!自动选表) 设页脚("已刷新表格列表与当前表格（未应用的修改已撤销）。", false);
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
            装入数据(读.数据);
            if (提示) 设页脚("已重新读取当前表格，未应用的修改、插删行列与合并均已撤销。", false);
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
                b表可编辑 = false;
                重置待应用();
                清空工作表();
                禁用全部操作();
                SetFormatInputsEnabled(false);
                设页脚(s, true);
                return;
            }
            装入数据(读.数据);
            if (显示状态)
                设页脚("已读取「" + 信息.s名称 + "」；" + (表可编辑(信息)
                    ? "ReoGrid 类 Excel 编辑，所有修改先暂存在本窗口，点击「应用到表格」后一次性写回 SolidWorks。"
                    : "自动生成表格只读，仅支持「一键整理格式」。"), false);
        }

        void 装入数据(Dp表格数据 数据)
        {
            o原始数据 = 数据;
            b表可编辑 = 表可编辑(o原始数据.信息);
            重置待应用();
            加载到ReoGrid();
            更新操作按钮();
            更新状态提示();
        }

        // 按 96 DPI 将毫米换算为 WPF/ReoGrid 逻辑像素（1 mm = 96/25.4 DIP），
        // 列宽与行高使用同一比例，保证预览中的宽高比例与 SolidWorks 原表一致。
        const double 毫米到像素 = 96.0 / 25.4;

        static string 尺寸文本(double n)
        {
            if (double.IsNaN(n) || double.IsInfinity(n)) return "0";
            return n.ToString(Math.Abs(n - Math.Round(n)) < 0.005 ? "0" : "0.##", CultureInfo.InvariantCulture);
        }

        static double 平均有效尺寸(List<double> l, double n默认)
        {
            if (l == null) return n默认;
            double n和 = 0; int n数 = 0;
            for (int i = 0; i < l.Count; i++)
            {
                double v = l[i];
                if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) continue;
                n和 += v; n数++;
            }
            return n数 > 0 ? n和 / n数 : n默认;
        }

        static double 取有效尺寸(List<double> l, int i索引, double n默认)
        {
            if (l != null && i索引 >= 0 && i索引 < l.Count)
            {
                double v = l[i索引];
                if (!double.IsNaN(v) && !double.IsInfinity(v) && v > 0) return v;
            }
            return n默认;
        }

        static ushort 毫米转像素宽(double n毫米)
        {
            if (double.IsNaN(n毫米) || double.IsInfinity(n毫米) || n毫米 <= 0) n毫米 = 20;
            double v = n毫米 * 毫米到像素;
            if (v < 12) v = 12;
            if (v > 2000) v = 2000;
            return (ushort)Math.Round(v);
        }

        static ushort 毫米转像素高(double n毫米)
        {
            if (double.IsNaN(n毫米) || double.IsInfinity(n毫米) || n毫米 <= 0) n毫米 = 6;
            double v = n毫米 * 毫米到像素;
            if (v < 10) v = 10;
            if (v > 600) v = 600;
            return (ushort)Math.Round(v);
        }

        // 按当前预览区大小等比缩放整张表；小表不过度放大，长表保留可滚动下限，
        // 始终让列宽/行高比例与 SolidWorks 原表一致。
        void 更新显示比例()
        {
            Worksheet ws = 当前WS();
            if (ws == null) return;
            double n总宽 = 0, n总高 = 30; // 30 约等于列头高度
            try { n总宽 += Math.Max(0, ws.RowHeaderWidth); } catch { }
            for (int c = 0; c < ws.ColumnCount; c++)
            {
                try { n总宽 += ws.GetColumnWidth(c); } catch { }
            }
            for (int r = 0; r < ws.RowCount; r++)
            {
                try { n总高 += ws.GetRowHeight(r); } catch { }
            }
            if (n总宽 <= 1 || n总高 <= 1) return;
            double n可宽 = (ReoHost.ActualWidth > 80 ? ReoHost.ActualWidth : 850) - 18;
            double n可高 = (ReoHost.ActualHeight > 80 ? ReoHost.ActualHeight : 330) - 18;
            double n比例 = Math.Min(n可宽 / n总宽, n可高 / n总高);
            if (double.IsNaN(n比例) || double.IsInfinity(n比例) || n比例 <= 0) n比例 = 1;
            if (n比例 > 1.25) n比例 = 1.25;
            if (n比例 < 0.8) n比例 = 0.8;
            try
            {
                if (Math.Abs(ws.ScaleFactor - n比例) >= 0.005) ws.SetScale(n比例);
            }
            catch { }
            更新尺寸提示();
        }

        void 更新尺寸提示()
        {
            if (TableSizeHintText == null) return;
            if (o原始数据 == null || o原始数据.行数 <= 0 || o原始数据.列数 <= 0)
            {
                TableSizeHintText.Text = "";
                TableSizeHintText.ToolTip = null;
                return;
            }
            double n默认宽 = 平均有效尺寸(o原始数据.l列宽mm, 20);
            double n默认高 = 平均有效尺寸(o原始数据.l行高mm, 6);
            List<string> l宽 = new List<string>(), l高 = new List<string>();
            double n总宽 = 0, n总高 = 0;
            bool b高全同 = true; string s首高 = "";
            for (int c = 0; c < o原始数据.列数; c++)
            {
                double v = 取有效尺寸(o原始数据.l列宽mm, c, n默认宽);
                n总宽 += v; l宽.Add(尺寸文本(v));
            }
            for (int r = 0; r < o原始数据.行数; r++)
            {
                double v = 取有效尺寸(o原始数据.l行高mm, r, n默认高);
                n总高 += v; string s = 尺寸文本(v); l高.Add(s);
                if (r == 0) s首高 = s; else if (s != s首高) b高全同 = false;
            }
            string s宽;
            if (l宽.Count <= 8) s宽 = "列宽 " + string.Join(" / ", l宽.ToArray()) + " mm";
            else s宽 = "列宽 " + l宽[0] + " / " + l宽[1] + " / … / " + l宽[l宽.Count - 1] + " mm（" + l宽.Count + " 列）";
            string s高;
            if (b高全同) s高 = "行高 " + s首高 + " mm";
            else if (l高.Count <= 5) s高 = "行高 " + string.Join(" / ", l高.ToArray()) + " mm";
            else s高 = "行高 " + l高[0] + " / … / " + l高[l高.Count - 1] + " mm（" + l高.Count + " 行）";
            double n比例 = 1; Worksheet ws = 当前WS(); if (ws != null) { try { n比例 = ws.ScaleFactor; } catch { } }
            TableSizeHintText.Text = "SW 原表：总尺寸 " + 尺寸文本(n总宽) + " × " + 尺寸文本(n总高) + " mm\n"
                + s宽 + "\n" + s高 + " · 显示比例 " + Math.Round(n比例 * 100) + "%";
            TableSizeHintText.ToolTip = "列宽（mm）：" + string.Join("、", l宽.ToArray())
                + "\n行高（mm）：" + string.Join("、", l高.ToArray());
        }

        static ReoGridHorAlign 转水平枚举(int i)
        {
            return i == 1 ? ReoGridHorAlign.Center : (i == 2 ? ReoGridHorAlign.Right : ReoGridHorAlign.Left);
        }

        static ReoGridVerAlign 转垂直枚举(int i)
        {
            return i == 0 ? ReoGridVerAlign.Top : (i == 2 ? ReoGridVerAlign.Bottom : ReoGridVerAlign.Middle);
        }

        static int 转水平代码(ReoGridHorAlign a)
        {
            if (a == ReoGridHorAlign.Center) return 1;
            if (a == ReoGridHorAlign.Right) return 2;
            return 0;
        }

        static int 转垂直代码(ReoGridVerAlign a)
        {
            if (a == ReoGridVerAlign.Top) return 0;
            if (a == ReoGridVerAlign.Bottom) return 2;
            return 1;
        }

        void 加载到ReoGrid()
        {
            if (o原始数据 == null) return;
            b加载中 = true;
            try
            {
                ReoGrid.Reset();
                if (ReoGrid.CellsContextMenu == null) ReoGrid.CellsContextMenu = 右键菜单;
                Worksheet ws = ReoGrid.CurrentWorksheet;
                if (ws == null) throw new InvalidOperationException("ReoGrid 工作表未初始化。");
                if (!ReferenceEquals(ws, o已挂载WS))
                {
                    挂载工作表事件(ws);
                    o已挂载WS = ws;
                }
                ws.DisableSettings(WorksheetSettings.Edit_AutoFormatCell);
                ws.DisableSettings(WorksheetSettings.Edit_FriendlyPercentInput);
                ws.EnableSettings(WorksheetSettings.Edit_DragSelectionToFillSerial);
                ws.EnableSettings(WorksheetSettings.Edit_AllowAdjustRowHeight);
                ws.EnableSettings(WorksheetSettings.Edit_AllowAdjustColumnWidth);
                ws.DisableSettings(WorksheetSettings.View_ShowPageBreaks);
                int i行 = Math.Max(1, o原始数据.行数);
                int i列 = Math.Max(1, o原始数据.列数);
                ws.SetRows(i行);
                ws.SetCols(i列);
                o原始数据.确保对齐数组();

                double n默认宽 = 平均有效尺寸(o原始数据.l列宽mm, 20);
                double n默认高 = 平均有效尺寸(o原始数据.l行高mm, 6);
                for (int c = 0; c < i列; c++)
                {
                    double n宽 = 取有效尺寸(o原始数据.l列宽mm, c, n默认宽);
                    ws.SetColumnsWidth(c, 1, 毫米转像素宽(n宽));
                }
                for (int r = 0; r < i行; r++)
                {
                    double n高 = 取有效尺寸(o原始数据.l行高mm, r, n默认高);
                    ws.SetRowsHeight(r, 1, 毫米转像素高(n高));
                }

                WorksheetRangeStyle 基础 = new WorksheetRangeStyle();
                基础.Flag = PlainStyleFlag.FontName | PlainStyleFlag.FontSize | PlainStyleFlag.TextColor;
                基础.FontName = "Microsoft YaHei UI";
                基础.FontSize = 10.5f;
                基础.TextColor = new unvell.ReoGrid.Graphics.SolidColor("#000000");
                ws.SetRangeStyles(0, 0, i行, i列, 基础);

                for (int r = 0; r < i行; r++)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        string s文本 = o原始数据.文本(r, c) ?? "";
                        try { ws.SetCellData(r, c, s文本); } catch { ws.SetCellData(r, c, "'" + s文本); }
                        bool b原可编 = true;
                        if (o原始数据.l可编辑 != null && r < o原始数据.l可编辑.Count && o原始数据.l可编辑[r] != null && c < o原始数据.l可编辑[r].Count)
                            b原可编 = o原始数据.l可编辑[r][c];
                        bool b可编 = b表可编辑 && b原可编;
                        try { Cell 格 = 创建取格(ws, r, c); if (格 != null) 格.IsReadOnly = !b可编; } catch { }
                        WorksheetRangeStyle 格样式 = new WorksheetRangeStyle();
                        PlainStyleFlag 样式标志 = PlainStyleFlag.AlignAll;
                        格样式.HAlign = 转水平枚举(o原始数据.取水平对齐(r, c));
                        格样式.VAlign = 转垂直枚举(o原始数据.取垂直对齐(r, c));
                        Dp表格字体 字体 = o原始数据.取字体(r, c);
                        if (字体 != null)
                        {
                            if (!string.IsNullOrWhiteSpace(字体.s字体名))
                            {
                                样式标志 |= PlainStyleFlag.FontName;
                                格样式.FontName = 字体.s字体名.Trim();
                            }
                            if (字体.n字号pt > 0.1 && 字体.n字号pt < 500.0)
                            {
                                样式标志 |= PlainStyleFlag.FontSize;
                                格样式.FontSize = (float)字体.n字号pt;
                            }
                            样式标志 |= PlainStyleFlag.FontStyleAll;
                            格样式.Bold = 字体.b粗体;
                            格样式.Italic = 字体.b斜体;
                            格样式.Underline = 字体.b下划线;
                            格样式.Strikethrough = 字体.b删除线;
                        }
                        格样式.Flag = 样式标志;
                        try { ws.SetRangeStyles(r, c, 1, 1, 格样式); } catch { }
                    }
                }
                if (o原始数据.l合并 != null)
                {
                    for (int i = 0; i < o原始数据.l合并.Count; i++)
                    {
                        Dp表格合并区域 区 = o原始数据.l合并[i];
                        if (区 == null) continue;
                        if (区.i起始行 == 区.i结束行 && 区.i起始列 == 区.i结束列) continue;
                        try { ws.MergeRange(区.i起始行, 区.i起始列, 区.i结束行 - 区.i起始行 + 1, 区.i结束列 - 区.i起始列 + 1); } catch { }
                    }
                }
                if (b表可编辑 || 表可整理格式(o原始数据.信息)) ws.DisableSettings(WorksheetSettings.Edit_Readonly);
                else ws.EnableSettings(WorksheetSettings.Edit_Readonly);
                try
                {
                    ws.FocusPos = new CellPosition(0, 0);
                    ws.SelectRange(0, 0, 0, 0);
                }
                catch { }
                更新显示比例();
            }
            finally
            {
                b加载中 = false;
            }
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
            CopyButton.IsEnabled = false;
            CutButton.IsEnabled = false;
            DeleteRowButton.IsEnabled = false;
            DeleteColButton.IsEnabled = false;
            FillDownButton.IsEnabled = false;
            FillRightButton.IsEnabled = false;
            UndoButton.IsEnabled = false;
            RedoButton.IsEnabled = false;
            设置结构按钮可用(false);
        }

        void 设置结构按钮可用(bool b可用)
        {
            bool b = b可用 && !b执行中;
            InsertRowAboveButton.IsEnabled = b;
            InsertRowBelowButton.IsEnabled = b;
            InsertColLeftButton.IsEnabled = b;
            InsertColRightButton.IsEnabled = b;
            MergeCellsButton.IsEnabled = b;
            UnmergeCellsButton.IsEnabled = b;
        }

        void 更新操作按钮()
        {
            bool b有 = o原始数据 != null && !b执行中;
            bool b编 = b有 && b表可编辑;
            FindBox.IsEnabled = b编;
            ReplaceBox.IsEnabled = b编;
            CaseCheckBox.IsEnabled = b编;
            ReplaceButton.IsEnabled = b编;
            PasteButton.IsEnabled = b编;
            RevertButton.IsEnabled = b有;
            设置结构按钮可用(b编);
            CopyButton.IsEnabled = b有;
            CutButton.IsEnabled = b编;
            DeleteRowButton.IsEnabled = b编;
            DeleteColButton.IsEnabled = b编;
            FillDownButton.IsEnabled = b编;
            FillRightButton.IsEnabled = b编;
            UndoButton.IsEnabled = b编 && i撤销数 > 0;
            RedoButton.IsEnabled = b编 && i重做数 > 0;
            SetFormatInputsEnabled(o原始数据 != null && 表可整理格式(o原始数据.信息));
            ApplyButton.IsEnabled = b有 && (b编 || (表可整理格式(o原始数据 != null ? o原始数据.信息 : null) && 有待应用修改()));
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

        void 开始执行态(string s提示)
        {
            b执行中 = true;
            更新操作按钮();
            RefreshButton.IsEnabled = false;
            设页脚(s提示, false);
        }

        void 恢复编辑状态()
        {
            b执行中 = false;
            RefreshButton.IsEnabled = true;
            更新操作按钮();
        }

        // ===== ReoGrid 事件 =====
        void OnBeforeAction(object sender, WorkbookActionEventArgs e)
        {
            if (b加载中 || b初始化中) return;
            if (!b表可编辑)
            {
                bool b仅尺寸动作 = e.Action is SetRowsHeightAction || e.Action is SetColumnsWidthAction;
                if (b仅尺寸动作 && o原始数据 != null && 表可整理格式(o原始数据.信息)) return;
                BeforeActionPerformEventArgs 取消参数 = e as BeforeActionPerformEventArgs;
                if (取消参数 != null) 取消参数.IsCancelled = true;
                设页脚("当前表格为只读（自动生成），不能修改单元格。", true);
                return;
            }
        }

        void OnActionPerformed(object sender, WorkbookActionEventArgs e)
        {
            if (b加载中 || b初始化中) return;
            调度计数更新();
            try { 更新状态提示(); } catch { }
        }

        void OnUndid(object sender, WorkbookActionEventArgs e)
        {
            if (b加载中 || b初始化中) return;
            b刚撤销 = true; b刚重做 = false;
            调度计数更新();
            try { 更新状态提示(); } catch { }
        }

        void OnRedid(object sender, WorkbookActionEventArgs e)
        {
            if (b加载中 || b初始化中) return;
            b刚重做 = true; b刚撤销 = false;
            调度计数更新();
            try { 更新状态提示(); } catch { }
        }

        void 调度计数更新()
        {
            if (b待更新计数) return;
            b待更新计数 = true;
            try
            {
                窗.Dispatcher.BeginInvoke(new Action(delegate
                {
                    b待更新计数 = false;
                    if (b刚重做)
                    {
                        i重做数 = Math.Max(0, i重做数 - 1);
                        i撤销数++;
                    }
                    else if (b刚撤销)
                    {
                        i撤销数 = Math.Max(0, i撤销数 - 1);
                        i重做数++;
                    }
                    else
                    {
                        i撤销数++;
                        i重做数 = 0;
                    }
                    b刚撤销 = false; b刚重做 = false;
                    更新操作按钮();
                    更新状态提示();
                }), DispatcherPriority.Background);
            }
            catch { b待更新计数 = false; }
        }

        void 挂载工作表事件(Worksheet ws)
        {
            if (ws == null) return;
            ws.RowsInserted += delegate(object s, RowsInsertedEventArgs e) { 记录结构变化(false, false, e.Row, e.Count); };
            ws.RowsDeleted += delegate(object s, RowsDeletedEventArgs e) { 记录结构变化(false, true, e.Row, e.Count); };
            ws.ColumnsInserted += delegate(object s, ColumnsInsertedEventArgs e) { 记录结构变化(true, false, e.Index, e.Count); };
            ws.ColumnsDeleted += delegate(object s, ColumnsDeletedEventArgs e) { 记录结构变化(true, true, e.Index, e.Count); };
            ws.RowsHeightChanged += delegate(object s, RowsHeightChangedEventArgs e)
            {
                if (b加载中 || b初始化中) return;
                try { 更新状态提示(); } catch { }
            };
            ws.ColumnsWidthChanged += delegate(object s, ColumnsWidthChangedEventArgs e)
            {
                if (b加载中 || b初始化中) return;
                try { 更新状态提示(); } catch { }
            };
            ws.CellMouseDown += delegate(object s, CellMouseEventArgs e)
            {
                if (b执行中 || b初始化中 || o原始数据 == null) return;
                if (e.Buttons == unvell.ReoGrid.Interaction.MouseButtons.Right)
                {
                    RangePosition 选 = ws.SelectionRange;
                    if (选.IsEmpty || !选.Contains(e.CellPosition))
                    {
                        try { ws.SelectRange(e.CellPosition.Row, e.CellPosition.Col, 1, 1); } catch { }
                    }
                }
            };
        }

        ContextMenu 创建右键菜单()
        {
            ContextMenu m = new ContextMenu();
            m.Items.Add(创建菜单项("剪切 (Ctrl+X)", "编辑", delegate { 剪切选区(); }));
            m.Items.Add(创建菜单项("复制 (Ctrl+C)", "复制", delegate { 复制选区(); }));
            m.Items.Add(创建菜单项("粘贴 (Ctrl+V)", "粘贴", delegate { 粘贴剪贴板(); }));
            m.Items.Add(创建菜单项("清除内容 (Delete)", "编辑", delegate { 清除选区内容(); }));
            m.Items.Add(new Separator());
            m.Items.Add(创建菜单项("上方插入行", "编辑", delegate { 插入行(false); }));
            m.Items.Add(创建菜单项("下方插入行", "编辑", delegate { 插入行(true); }));
            m.Items.Add(创建菜单项("左侧插入列", "编辑", delegate { 插入列(false); }));
            m.Items.Add(创建菜单项("右侧插入列", "编辑", delegate { 插入列(true); }));
            m.Items.Add(创建菜单项("删除选中行", "编辑", delegate { 删除选中行(); }));
            m.Items.Add(创建菜单项("删除选中列", "编辑", delegate { 删除选中列(); }));
            m.Items.Add(new Separator());
            m.Items.Add(创建菜单项("合并单元格", "编辑", delegate { 合并选中单元格(); }));
            m.Items.Add(创建菜单项("取消合并", "编辑", delegate { 取消合并单元格(); }));
            m.Items.Add(new Separator());
            m.Items.Add(创建菜单项("向下填充 (Ctrl+D)", "编辑", delegate { 向下填充(); }));
            m.Items.Add(创建菜单项("向右填充 (Ctrl+R)", "编辑", delegate { 向右填充(); }));
            m.Items.Add(new Separator());
            m.Items.Add(创建菜单项("撤销 (Ctrl+Z)", "撤销", delegate { 执行撤销(); }));
            m.Items.Add(创建菜单项("重做 (Ctrl+Y)", "重做", delegate { 执行重做(); }));
            m.Items.Add(创建菜单项("还原初始", "编辑", delegate { 重新载入当前表(true); }));
            return m;
        }

        MenuItem 创建菜单项(string s标题, string s标, Action 动作)
        {
            MenuItem 项 = new MenuItem();
            项.Header = s标题;
            项.Tag = s标;
            项.Click += delegate { try { 动作(); } catch (Exception ex) { 设页脚("操作失败：" + ex.Message, true); } };
            return 项;
        }

        void 清除选区内容()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            if (选.IsEmpty) { 设页脚("请先选中要清除内容的单元格区域。", true); return; }
            try
            {
                ReoGrid.DoAction(ws, new RemoveRangeDataAction(选));
                更新状态提示();
                设页脚("已清除选中区域内容（未应用，点击「应用到表格」后写回）。", false, true);
            }
            catch (Exception ex) { 设页脚("清除内容失败：" + ex.Message, true); }
        }

        void 记录结构变化(bool b列, bool b删除, int i索引, int i数量)
        {
            if (b加载中 || b初始化中) return;
            if (i数量 <= 0) return;
            // ReoGrid 的撤销/重做也会触发这些事件；相邻的插入/删除互逆操作直接抵消，
            // 剩下的就是相对初始表格需要回放到 SolidWorks 的结构操作。
            bool b抵消 = false;
            if (l结构镜像.Count >= i数量)
            {
                bool b匹配 = true;
                for (int i = l结构镜像.Count - i数量; i < l结构镜像.Count; i++)
                {
                    Dp表格插入操作 op = l结构镜像[i];
                    if (op == null || op.b列 != b列 || op.b删除 == b删除 || op.i插入前索引 != i索引)
                    {
                        b匹配 = false;
                        break;
                    }
                }
                if (b匹配)
                {
                    l结构镜像.RemoveRange(l结构镜像.Count - i数量, i数量);
                    b抵消 = true;
                }
            }
            if (!b抵消)
            {
                for (int i = 0; i < i数量; i++)
                {
                    Dp表格插入操作 op = new Dp表格插入操作();
                    op.b列 = b列;
                    op.b删除 = b删除;
                    op.i插入前索引 = i索引;
                    l结构镜像.Add(op);
                }
            }
        }

        Worksheet 当前WS()
        {
            return ReoGrid.CurrentWorksheet;
        }

        internal ReoGridControl 测试控件 { get { return ReoGrid; } }
        internal Worksheet 测试工作表 { get { return 当前WS(); } }
        internal bool 测试表可编辑 { get { return b表可编辑; } }
        internal Dp表格数据 测试原始数据 { get { return o原始数据; } }
        internal List<Dp表格插入操作> 测试结构镜像 { get { return l结构镜像; } }

        static string 取单元文本(Worksheet ws, int r, int c)
        {
            if (ws == null) return "";
            try
            {
                object o = ws.GetCellData(r, c);
                if (o == null) return "";
                if (o is string) return (string)o;
                if (o is double) return ((double)o).ToString("0.##########", CultureInfo.InvariantCulture);
                if (o is float) return ((float)o).ToString("0.##########", CultureInfo.InvariantCulture);
                if (o is decimal) return ((decimal)o).ToString("0.##########", CultureInfo.InvariantCulture);
                return Convert.ToString(o, CultureInfo.InvariantCulture) ?? "";
            }
            catch { return ""; }
        }

        static bool 取只读(Worksheet ws, int r, int c)
        {
            if (ws == null) return true;
            try
            {
                Cell cell = ws.GetCell(r, c);
                return cell != null && cell.IsReadOnly;
            }
            catch { return false; }
        }

        static Cell 创建取格(Worksheet ws, int r, int c)
        {
            if (ws == null) return null;
            Cell cell = ws.GetCell(r, c);
            if (cell == null) cell = ws.CreateAndGetCell(r, c);
            return cell;
        }

        List<Dp表格合并区域> 读取工作表合并(Worksheet ws)
        {
            List<Dp表格合并区域> l = new List<Dp表格合并区域>();
            if (ws == null) return l;
            int i行 = ws.RowCount, i列 = ws.ColumnCount;
            for (int r = 0; r < i行; r++)
            {
                for (int c = 0; c < i列; c++)
                {
                    try
                    {
                        RangePosition 区 = ws.GetRangeIfMergedCell(new CellPosition(r, c));
                        if (区.Rows <= 1 && 区.Cols <= 1) continue;
                        if (区.Row != r || 区.Col != c) continue;
                        int r2 = Math.Min(i行 - 1, 区.EndRow);
                        int c2 = Math.Min(i列 - 1, 区.EndCol);
                        if (r2 <= r && c2 <= c) continue;
                        l.Add(new Dp表格合并区域 { i起始行 = r, i结束行 = r2, i起始列 = c, i结束列 = c2 });
                    }
                    catch { }
                }
            }
            return l;
        }

        Dp表格数据 读取当前表格数据(Worksheet ws)
        {
            if (ws == null || o原始数据 == null) return null;
            int i行 = ws.RowCount, i列 = ws.ColumnCount;
            Dp表格数据 数据 = new Dp表格数据();
            数据.信息 = o原始数据.信息;
            数据.信息.i行数 = i行;
            数据.信息.i列数 = i列;
            for (int r = 0; r < i行; r++)
            {
                List<string> l文 = new List<string>();
                List<bool> l编 = new List<bool>();
                List<int> l水 = new List<int>();
                List<int> l垂 = new List<int>();
                for (int c = 0; c < i列; c++)
                {
                    l文.Add(取单元文本(ws, r, c));
                    bool b可编 = false;
                    b可编 = !取只读(ws, r, c);
                    l编.Add(b可编);
                    int iH = 0, iV = 1;
                    try
                    {
                        WorksheetRangeStyle st = ws.GetCellStyles(r, c);
                        iH = 转水平代码(st.HAlign);
                        iV = 转垂直代码(st.VAlign);
                    }
                    catch { }
                    l水.Add(iH); l垂.Add(iV);
                }
                数据.l文本.Add(l文);
                数据.l可编辑.Add(l编);
                数据.l水平对齐.Add(l水);
                数据.l垂直对齐.Add(l垂);
                数据.l行高mm.Add(r < o原始数据.l行高mm.Count ? o原始数据.l行高mm[r] : 6);
                数据.l锁定行高.Add(false);
            }
            for (int c = 0; c < i列; c++)
            {
                数据.l列宽mm.Add(c < o原始数据.l列宽mm.Count ? o原始数据.l列宽mm[c] : 20);
                数据.l锁定列宽.Add(false);
            }
            数据.l合并 = 读取工作表合并(ws);
            return 数据;
        }

        static bool 合并集合相同(List<Dp表格合并区域> a, List<Dp表格合并区域> b)
        {
            if (a == null) a = new List<Dp表格合并区域>();
            if (b == null) b = new List<Dp表格合并区域>();
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (!DpTableCore.包含合并区域(b, a[i])) return false;
            return true;
        }

        // 将当前结构操作回放到原表索引上：结果项为原始行/列号，-1 表示新插入的行/列。
        static List<int> 构造原始映射(List<Dp表格插入操作> l操作, bool b列, int i原始数量, int i当前数量)
        {
            List<int> l = new List<int>();
            for (int i = 0; i < i原始数量; i++) l.Add(i);
            if (l操作 != null)
            {
                for (int i = 0; i < l操作.Count; i++)
                {
                    Dp表格插入操作 op = l操作[i];
                    if (op == null || op.b列 != b列) continue;
                    int i位置 = op.i插入前索引;
                    if (i位置 < 0) i位置 = 0;
                    if (i位置 > l.Count) i位置 = l.Count;
                    if (op.b删除) { if (i位置 < l.Count) l.RemoveAt(i位置); }
                    else l.Insert(i位置, -1);
                }
            }
            while (l.Count < i当前数量) l.Add(-1);
            while (l.Count > i当前数量) l.RemoveAt(l.Count - 1);
            return l;
        }

        // 逐行逐列比对预览区实际尺寸与基准尺寸：只有被手动拖拽过或结构变化新增的行列才标为待写回；
        // 未被拖动过的原始行列保持原表精确毫米值，避免像素取整误差反复写回导致尺寸漂移。
        Dp表格尺寸调整 计算尺寸调整(Worksheet ws)
        {
            Dp表格尺寸调整 o = new Dp表格尺寸调整();
            if (ws == null || o原始数据 == null) return o;
            int i行 = ws.RowCount, i列 = ws.ColumnCount;
            List<int> l行映射 = 构造原始映射(l结构镜像, false, o原始数据.行数, i行);
            List<int> l列映射 = 构造原始映射(l结构镜像, true, o原始数据.列数, i列);
            double n默认高 = 平均有效尺寸(o原始数据.l行高mm, 6);
            double n默认宽 = 平均有效尺寸(o原始数据.l列宽mm, 20);
            for (int r = 0; r < i行; r++)
            {
                double n当前px = 0;
                try { n当前px = ws.GetRowHeight(r); } catch { }
                double n毫米 = Math.Round(n当前px / 毫米到像素, 2);
                int i源 = r < l行映射.Count ? l行映射[r] : -1;
                bool b改;
                if (o待应用格式 != null && o待应用格式.b设置行高)
                {
                    double n期px = 毫米转像素高(o待应用格式.n行高mm);
                    b改 = Math.Abs(n当前px - n期px) > 0.01;
                    if (!b改) n毫米 = o待应用格式.n行高mm;
                }
                else if (i源 < 0 || i源 >= o原始数据.行数)
                {
                    b改 = true;
                    // 新插入行若沿用相邻行高度，按相邻行原始毫米值写回，避免 6mm→23px→6.09mm 的取整漂移。
                    int i邻源 = -1;
                    for (int k = r - 1; k >= 0; k--)
                        if (k < l行映射.Count && l行映射[k] >= 0 && l行映射[k] < o原始数据.行数) { i邻源 = l行映射[k]; break; }
                    if (i邻源 < 0)
                        for (int k = r + 1; k < i行; k++)
                            if (k < l行映射.Count && l行映射[k] >= 0 && l行映射[k] < o原始数据.行数) { i邻源 = l行映射[k]; break; }
                    if (i邻源 >= 0)
                    {
                        double n邻高 = 取有效尺寸(o原始数据.l行高mm, i邻源, n默认高);
                        if (Math.Abs(n当前px - 毫米转像素高(n邻高)) <= 0.01) n毫米 = n邻高;
                    }
                }
                else
                {
                    double n原高 = 取有效尺寸(o原始数据.l行高mm, i源, n默认高);
                    double n期px = 毫米转像素高(n原高);
                    b改 = Math.Abs(n当前px - n期px) > 0.01;
                    if (!b改) n毫米 = n原高;
                }
                o.l行高mm.Add(n毫米);
                o.l改行高.Add(b改);
            }
            for (int c = 0; c < i列; c++)
            {
                double n当前px = 0;
                try { n当前px = ws.GetColumnWidth(c); } catch { }
                double n毫米 = Math.Round(n当前px / 毫米到像素, 2);
                int i源 = c < l列映射.Count ? l列映射[c] : -1;
                bool b改;
                double? n格式宽 = null;
                if (o待应用格式 != null)
                {
                    if (o待应用格式.b设置列宽) n格式宽 = o待应用格式.n列宽mm;
                    if (c == i列 - 1 && o待应用格式.b设置末列宽) n格式宽 = o待应用格式.n末列宽mm;
                }
                if (n格式宽.HasValue)
                {
                    double n期px = 毫米转像素宽(n格式宽.Value);
                    b改 = Math.Abs(n当前px - n期px) > 0.01;
                    if (!b改) n毫米 = n格式宽.Value;
                }
                else if (i源 < 0 || i源 >= o原始数据.列数)
                {
                    b改 = true;
                    int i邻源 = -1;
                    for (int k = c - 1; k >= 0; k--)
                        if (k < l列映射.Count && l列映射[k] >= 0 && l列映射[k] < o原始数据.列数) { i邻源 = l列映射[k]; break; }
                    if (i邻源 < 0)
                        for (int k = c + 1; k < i列; k++)
                            if (k < l列映射.Count && l列映射[k] >= 0 && l列映射[k] < o原始数据.列数) { i邻源 = l列映射[k]; break; }
                    if (i邻源 >= 0)
                    {
                        double n邻宽 = 取有效尺寸(o原始数据.l列宽mm, i邻源, n默认宽);
                        if (Math.Abs(n当前px - 毫米转像素宽(n邻宽)) <= 0.01) n毫米 = n邻宽;
                    }
                }
                else
                {
                    double n原宽 = 取有效尺寸(o原始数据.l列宽mm, i源, n默认宽);
                    double n期px = 毫米转像素宽(n原宽);
                    b改 = Math.Abs(n当前px - n期px) > 0.01;
                    if (!b改) n毫米 = n原宽;
                }
                o.l列宽mm.Add(n毫米);
                o.l改列宽.Add(b改);
            }
            return o;
        }

        bool 有待应用修改()
        {
            if (o原始数据 == null) return false;
            if (o待应用格式 != null) return true;
            if (l结构镜像.Count > 0) return true;
            Worksheet ws = 当前WS();
            if (ws == null) return false;
            if (ws.RowCount != o原始数据.行数 || ws.ColumnCount != o原始数据.列数) return true;
            Dp表格尺寸调整 o尺寸 = 计算尺寸调整(ws);
            if (o尺寸.有修改) return true;
            if (!合并集合相同(读取工作表合并(ws), o原始数据.l合并)) return true;
            for (int r = 0; r < o原始数据.行数; r++)
            {
                for (int c = 0; c < o原始数据.列数; c++)
                {
                    if (DpTableCore.取合并区域(o原始数据, r, c) != null)
                    {
                        Dp表格合并区域 区 = DpTableCore.取合并区域(o原始数据, r, c);
                        if (r != 区.i起始行 || c != 区.i起始列) continue;
                    }
                    string s新 = 取单元文本(ws, r, c) ?? "";
                    string s旧 = o原始数据.文本(r, c) ?? "";
                    if (!string.Equals(s新, s旧, StringComparison.Ordinal)) return true;
                }
            }
            return false;
        }

        void 更新状态提示()
        {
            Worksheet ws = 当前WS();
            if (ws == null || o原始数据 == null)
            {
                GridHintText.Text = "";
                return;
            }
            string s = ws.RowCount + " 行 × " + ws.ColumnCount + " 列";
            bool b可整理格式 = 表可整理格式(o原始数据.信息);
            if (!b表可编辑) s += " · 只读（自动生成）";
            if ((b表可编辑 || b可整理格式) && 有待应用修改())
            {
                List<string> l = new List<string>();
                if (o待应用格式 != null) l.Add("待整理格式");
                int i插行 = 0, i插列 = 0, i删行 = 0, i删列 = 0;
                for (int i = 0; i < l结构镜像.Count; i++)
                {
                    Dp表格插入操作 op = l结构镜像[i];
                    if (op.b删除) { if (op.b列) i删列++; else i删行++; }
                    else { if (op.b列) i插列++; else i插行++; }
                }
                if (i插行 > 0) l.Add("插入 " + i插行 + " 行");
                if (i插列 > 0) l.Add("插入 " + i插列 + " 列");
                if (i删行 > 0) l.Add("删除 " + i删行 + " 行");
                if (i删列 > 0) l.Add("删除 " + i删列 + " 列");
                int n文本 = 0;
                if (ws.RowCount == o原始数据.行数 && ws.ColumnCount == o原始数据.列数)
                {
                    for (int r = 0; r < o原始数据.行数; r++)
                        for (int c = 0; c < o原始数据.列数; c++)
                        {
                            Dp表格合并区域 区 = DpTableCore.取合并区域(o原始数据, r, c);
                            if (区 != null && (r != 区.i起始行 || c != 区.i起始列)) continue;
                            if (!string.Equals(取单元文本(ws, r, c) ?? "", o原始数据.文本(r, c) ?? "", StringComparison.Ordinal)) n文本++;
                        }
                }
                if (n文本 > 0) l.Add(n文本 + " 格文本");
                Dp表格尺寸调整 o尺寸 = 计算尺寸调整(ws);
                if (o尺寸.改行高数量 > 0) l.Add("行高 " + o尺寸.改行高数量 + " 行");
                if (o尺寸.改列宽数量 > 0) l.Add("列宽 " + o尺寸.改列宽数量 + " 列");
                if (l.Count == 0) l.Add("待应用");
                s += " · 待应用（" + string.Join("、", l.ToArray()) + "）";
            }
            else if (b表可编辑) s += " · 未修改";
            GridHintText.Text = s;
            GridHintText.ToolTip = s;
            更新尺寸提示();
            ApplyButton.IsEnabled = b表可编辑 || (b可整理格式 && 有待应用修改());
        }

        // ===== 工具栏操作 =====
        bool 检查可编辑()
        {
            if (b执行中 || o原始数据 == null) return false;
            if (!b表可编辑)
            {
                设页脚("当前表格为只读（自动生成），不能修改。", true);
                return false;
            }
            return true;
        }

        void 执行撤销()
        {
            if (!检查可编辑()) return;
            ReoGrid.Undo();
            try { 更新状态提示(); } catch { }
        }

        void 执行重做()
        {
            if (!检查可编辑()) return;
            ReoGrid.Redo();
            try { 更新状态提示(); } catch { }
        }

        void 复制选区()
        {
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try
            {
                ws.EndEdit(EndEditReason.NormalFinish);
                ws.Copy();
                设页脚("已复制选中区域，可粘贴到当前表格或 Excel/WPS。", false, true);
            }
            catch (Exception ex) { 设页脚("复制失败：" + ex.Message, true); }
        }

        void 剪切选区()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try
            {
                ws.EndEdit(EndEditReason.NormalFinish);
                ws.Cut(true);
                设页脚("已剪切选中区域，在目标位置按 Ctrl+V 粘贴。", false, true);
            }
            catch (Exception ex) { 设页脚("剪切失败：" + ex.Message, true); }
        }

        void 粘贴剪贴板()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try
            {
                ws.EndEdit(EndEditReason.NormalFinish);
                ws.Paste();
                设页脚("已从剪贴板粘贴；核对后点击「应用到表格」写回 SolidWorks。", false, true);
            }
            catch (Exception ex) { 设页脚("粘贴失败：" + ex.Message, true); }
        }

        void 执行查找替换()
        {
            if (b执行中 || o原始数据 == null || !b表可编辑) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            string s查找 = FindBox.Text ?? "";
            if (s查找.Length == 0)
            {
                设页脚("请输入要查找的文字。", true);
                try { FindBox.Focus(); } catch { }
                return;
            }
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            string s替换 = ReplaceBox.Text ?? "";
            bool b区分 = CaseCheckBox.IsChecked == true;
            int n = 0;
            List<BaseWorksheetAction> l动作 = new List<BaseWorksheetAction>();
            int i行 = ws.RowCount, i列 = ws.ColumnCount;
            for (int r = 0; r < i行; r++)
            {
                for (int c = 0; c < i列; c++)
                {
                    try
                    {
                        if (取只读(ws, r, c)) continue;
                        string s旧 = 取单元文本(ws, r, c);
                        if (s旧.Length == 0) continue;
                        string s新;
                        if (b区分) s新 = s旧.Replace(s查找, s替换);
                        else
                        {
                            s新 = s旧;
                            int i查找 = 0;
                            while (true)
                            {
                                int i位 = s新.IndexOf(s查找, i查找, StringComparison.OrdinalIgnoreCase);
                                if (i位 < 0) break;
                                s新 = s新.Substring(0, i位) + s替换 + s新.Substring(i位 + s查找.Length);
                                i查找 = i位 + s替换.Length;
                                if (i查找 > s新.Length) break;
                            }
                        }
                        if (s新 == s旧) continue;
                        l动作.Add(new SetCellDataAction(r, c, s新));
                        n++;
                    }
                    catch { }
                }
            }
            if (n == 0)
            {
                设页脚("没有匹配的可编辑单元格。", false);
                return;
            }
            try
            {
                if (l动作.Count == 1) ReoGrid.DoAction(ws, l动作[0]);
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l动作.Count; i++) 组.Actions.Add(l动作[i]);
                    ReoGrid.DoAction(ws, 组);
                }
            }
            catch (Exception ex)
            {
                设页脚("替换失败：" + ex.Message, true);
                return;
            }
            try { 更新状态提示(); } catch { }
            设页脚("已在本地替换 " + n + " 个单元格，核对后点击「应用到表格」一次性写回。", false, true);
        }

        void 插入行(bool b之后)
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            int i位置 = b之后 ? 选.EndRow + 1 : 选.Row;
            if (选.IsEmpty) i位置 = ws.FocusPos.Row + (b之后 ? 1 : 0);
            i位置 = Math.Max(0, Math.Min(ws.RowCount, i位置));
            try
            {
                ReoGrid.DoAction(ws, new InsertRowsAction(i位置, 1));
                // 新插入行保持可编辑，并对齐到相邻行样式
                int i对齐行 = i位置 > 0 ? Math.Min(i位置 - 1, ws.RowCount - 1) : Math.Min(i位置 + 1, ws.RowCount - 1);
                for (int c = 0; c < ws.ColumnCount; c++)
                {
                    try
                    {
                        Cell 新格 = 创建取格(ws, i位置, c); if (新格 != null) 新格.IsReadOnly = false;
                        if (i对齐行 >= 0 && i对齐行 != i位置)
                        {
                            WorksheetRangeStyle st = ws.GetCellStyles(i对齐行, c);
                            WorksheetRangeStyle 新 = new WorksheetRangeStyle();
                            新.Flag = PlainStyleFlag.AlignAll | PlainStyleFlag.FontAll;
                            新.HAlign = st.HAlign; 新.VAlign = st.VAlign;
                            新.FontName = st.FontName; 新.FontSize = st.FontSize;
                            新.Bold = st.Bold; 新.Italic = st.Italic;
                            新.Underline = st.Underline; 新.Strikethrough = st.Strikethrough;
                            ws.SetRangeStyles(i位置, c, 1, 1, 新);
                        }
                    }
                    catch { }
                }
                更新状态提示();
                设页脚("已在本地插入 1 行（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("插入行失败：" + ex.Message, true); }
        }

        void 插入列(bool b之后)
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            int i位置 = b之后 ? 选.EndCol + 1 : 选.Col;
            if (选.IsEmpty) i位置 = ws.FocusPos.Col + (b之后 ? 1 : 0);
            i位置 = Math.Max(0, Math.Min(ws.ColumnCount, i位置));
            try
            {
                ReoGrid.DoAction(ws, new InsertColumnsAction(i位置, 1));
                int i对齐列 = i位置 > 0 ? Math.Min(i位置 - 1, ws.ColumnCount - 1) : Math.Min(i位置 + 1, ws.ColumnCount - 1);
                for (int r = 0; r < ws.RowCount; r++)
                {
                    try
                    {
                        Cell 新格 = 创建取格(ws, r, i位置); if (新格 != null) 新格.IsReadOnly = false;
                        if (i对齐列 >= 0 && i对齐列 != i位置)
                        {
                            WorksheetRangeStyle st = ws.GetCellStyles(r, i对齐列);
                            WorksheetRangeStyle 新 = new WorksheetRangeStyle();
                            新.Flag = PlainStyleFlag.AlignAll | PlainStyleFlag.FontAll;
                            新.HAlign = st.HAlign; 新.VAlign = st.VAlign;
                            新.FontName = st.FontName; 新.FontSize = st.FontSize;
                            新.Bold = st.Bold; 新.Italic = st.Italic;
                            新.Underline = st.Underline; 新.Strikethrough = st.Strikethrough;
                            ws.SetRangeStyles(r, i位置, 1, 1, 新);
                        }
                    }
                    catch { }
                }
                更新状态提示();
                设页脚("已在本地插入 1 列（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("插入列失败：" + ex.Message, true); }
        }

        void 删除选中行()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            int i起 = 选.IsEmpty ? ws.FocusPos.Row : 选.Row;
            int i数量 = 选.IsEmpty ? 1 : 选.Rows;
            if (i起 < 0) i起 = 0;
            if (i数量 < 1) i数量 = 1;
            if (i数量 >= ws.RowCount)
            {
                设页脚("表格至少需要保留 1 行，不能把全部行删除。", true);
                return;
            }
            try
            {
                ReoGrid.DoAction(ws, new RemoveRowsAction(i起, i数量));
                更新状态提示();
                设页脚("已在本地删除 " + i数量 + " 行（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("删除行失败：" + ex.Message, true); }
        }

        void 删除选中列()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            int i起 = 选.IsEmpty ? ws.FocusPos.Col : 选.Col;
            int i数量 = 选.IsEmpty ? 1 : 选.Cols;
            if (i起 < 0) i起 = 0;
            if (i数量 < 1) i数量 = 1;
            if (i数量 >= ws.ColumnCount)
            {
                设页脚("表格至少需要保留 1 列，不能把全部列删除。", true);
                return;
            }
            try
            {
                ReoGrid.DoAction(ws, new RemoveColumnsAction(i起, i数量));
                更新状态提示();
                设页脚("已在本地删除 " + i数量 + " 列（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("删除列失败：" + ex.Message, true); }
        }

        void 合并选中单元格()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            if (选.IsEmpty || (选.Rows <= 1 && 选.Cols <= 1))
            {
                设页脚("请先选中至少两个单元格，再合并。", true);
                return;
            }
            if (ws.HasIntersectedMergingRange(选))
            {
                设页脚("选中区域与已有合并单元格重叠，不能合并。", true);
                return;
            }
            try
            {
                ReoGrid.DoAction(ws, new MergeRangeAction(选));
                更新状态提示();
                设页脚("已在本地合并单元格（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("合并失败：" + ex.Message, true); }
        }

        void 取消合并单元格()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            CellPosition 起 = 选.IsEmpty ? ws.FocusPos : new CellPosition(选.Row, 选.Col);
            RangePosition 区 = ws.GetRangeIfMergedCell(起);
            if (区.Rows <= 1 && 区.Cols <= 1)
            {
                设页脚("所选单元格当前没有合并。", true);
                return;
            }
            try
            {
                ReoGrid.DoAction(ws, new UnmergeRangeAction(区));
                更新状态提示();
                设页脚("已在本地取消合并（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("取消合并失败：" + ex.Message, true); }
        }

        void 向下填充()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            if (选.IsEmpty || 选.Rows <= 1)
            {
                设页脚("向下填充需要选中至少两行（首行为源内容，其余行为填充目标）。", true);
                return;
            }
            int n = 0;
            WorksheetActionGroup 组 = new WorksheetActionGroup();
            for (int c = 选.Col; c <= 选.EndCol && c < ws.ColumnCount; c++)
            {
                string s源 = 取单元文本(ws, 选.Row, c);
                for (int r = 选.Row + 1; r <= 选.EndRow && r < ws.RowCount; r++)
                {
                    try
                    {
                        if (取只读(ws, r, c)) continue;
                        if (取单元文本(ws, r, c) == s源) continue;
                        组.Actions.Add(new SetCellDataAction(r, c, s源));
                        n++;
                    }
                    catch { }
                }
            }
            if (n == 0) { 设页脚("向下填充没有产生变化。", false); return; }
            try
            {
                if (组.Actions.Count == 1) ReoGrid.DoAction(ws, 组.Actions[0]);
                else ReoGrid.DoAction(ws, 组);
                更新状态提示();
                设页脚("已按首行向下填充 " + n + " 格（未应用，点击「应用到表格」后写回）。", false, true);
            }
            catch (Exception ex) { 设页脚("向下填充失败：" + ex.Message, true); }
        }

        void 向右填充()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            if (选.IsEmpty || 选.Cols <= 1)
            {
                设页脚("向右填充需要选中至少两列（首列为源内容，其余列为填充目标）。", true);
                return;
            }
            int n = 0;
            WorksheetActionGroup 组 = new WorksheetActionGroup();
            for (int r = 选.Row; r <= 选.EndRow && r < ws.RowCount; r++)
            {
                string s源 = 取单元文本(ws, r, 选.Col);
                for (int c = 选.Col + 1; c <= 选.EndCol && c < ws.ColumnCount; c++)
                {
                    try
                    {
                        if (取只读(ws, r, c)) continue;
                        if (取单元文本(ws, r, c) == s源) continue;
                        组.Actions.Add(new SetCellDataAction(r, c, s源));
                        n++;
                    }
                    catch { }
                }
            }
            if (n == 0) { 设页脚("向右填充没有产生变化。", false); return; }
            try
            {
                if (组.Actions.Count == 1) ReoGrid.DoAction(ws, 组.Actions[0]);
                else ReoGrid.DoAction(ws, 组);
                更新状态提示();
                设页脚("已按首列向右填充 " + n + " 格（未应用，点击「应用到表格」后写回）。", false, true);
            }
            catch (Exception ex) { 设页脚("向右填充失败：" + ex.Message, true); }
        }

        // ===== 格式整理 =====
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

        void 应用格式对齐预览(Dp表格格式选项 旧格式)
        {
            Worksheet ws = 当前WS();
            if (ws == null || o待应用格式 == null) return;
            bool b预居中 = o待应用格式.b水平居中, b预垂中 = o待应用格式.b垂直居中;
            for (int r = 0; r < ws.RowCount; r++)
            {
                for (int c = 0; c < ws.ColumnCount; c++)
                {
                    try
                    {
                        WorksheetRangeStyle 原 = ws.GetCellStyles(r, c);
                        WorksheetRangeStyle st = new WorksheetRangeStyle();
                        st.Flag = PlainStyleFlag.AlignAll;
                        st.HAlign = b预居中 ? ReoGridHorAlign.Center : 原.HAlign;
                        st.VAlign = b预垂中 ? ReoGridVerAlign.Middle : 原.VAlign;
                        ws.SetRangeStyles(r, c, 1, 1, st);
                    }
                    catch { }
                }
            }
            // 行列尺寸预览：本次格式选了行高/列宽就用格式值；没选的维度保留当前预览（含用户拖拽）；
            // 若上一次「一键整理格式」曾改过该维度而本次不再改，则把未手动拖拽过的行列恢复到原表尺寸。
            int i行 = ws.RowCount, i列 = ws.ColumnCount;
            List<int> l行映射 = o原始数据 == null ? new List<int>() : 构造原始映射(l结构镜像, false, o原始数据.行数, i行);
            List<int> l列映射 = o原始数据 == null ? new List<int>() : 构造原始映射(l结构镜像, true, o原始数据.列数, i列);
            double n默认宽 = o原始数据 != null ? 平均有效尺寸(o原始数据.l列宽mm, 20) : 20;
            double n默认高 = o原始数据 != null ? 平均有效尺寸(o原始数据.l行高mm, 6) : 6;
            bool b旧设行高 = 旧格式 != null && 旧格式.b设置行高;
            for (int r = 0; r < i行; r++)
            {
                if (o待应用格式.b设置行高)
                {
                    try { ws.SetRowsHeight(r, 1, 毫米转像素高(o待应用格式.n行高mm)); } catch { }
                    continue;
                }
                if (!b旧设行高) continue;
                double n当前 = 0;
                try { n当前 = ws.GetRowHeight(r); } catch { }
                double n旧px = 毫米转像素高(旧格式.n行高mm);
                if (Math.Abs(n当前 - n旧px) > 0.01) continue; // 用户在旧格式预览后又手动拖过这一行
                int i源 = r < l行映射.Count ? l行映射[r] : -1;
                if (o原始数据 != null && i源 >= 0 && i源 < o原始数据.行数)
                {
                    double n原高 = 取有效尺寸(o原始数据.l行高mm, i源, n默认高);
                    try { ws.SetRowsHeight(r, 1, 毫米转像素高(n原高)); } catch { }
                }
            }
            for (int c = 0; c < i列; c++)
            {
                double? n新宽 = null;
                if (o待应用格式.b设置列宽) n新宽 = o待应用格式.n列宽mm;
                if (c == i列 - 1 && o待应用格式.b设置末列宽) n新宽 = o待应用格式.n末列宽mm;
                if (n新宽.HasValue)
                {
                    try { ws.SetColumnsWidth(c, 1, 毫米转像素宽(n新宽.Value)); } catch { }
                    continue;
                }
                if (旧格式 == null) continue;
                double? n旧宽 = null;
                if (旧格式.b设置列宽) n旧宽 = 旧格式.n列宽mm;
                if (c == i列 - 1 && 旧格式.b设置末列宽) n旧宽 = 旧格式.n末列宽mm;
                if (!n旧宽.HasValue) continue;
                double n当前 = 0;
                try { n当前 = ws.GetColumnWidth(c); } catch { }
                if (Math.Abs(n当前 - 毫米转像素宽(n旧宽.Value)) > 0.01) continue; // 用户在旧格式预览后又手动拖过这一列
                int i源 = c < l列映射.Count ? l列映射[c] : -1;
                if (o原始数据 != null && i源 >= 0 && i源 < o原始数据.列数)
                {
                    double n原宽 = 取有效尺寸(o原始数据.l列宽mm, i源, n默认宽);
                    try { ws.SetColumnsWidth(c, 1, 毫米转像素宽(n原宽)); } catch { }
                }
            }
            更新显示比例();
        }

        void 执行整理格式()
        {
            if (b执行中 || o原始数据 == null) return;
            if (!表可整理格式(o原始数据.信息))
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
            Dp表格格式选项 旧格式 = o待应用格式;
            o待应用格式 = 选项;
            string s摘 = DpTableCore.格式摘要(选项);
            FormatSummaryText.Text = "待应用：" + s摘;
            应用格式对齐预览(旧格式);
            更新操作按钮();
            更新状态提示();
            设页脚("格式整理已加入待应用：" + s摘 + "；点击「应用到表格」后与其他修改一次性写回，不自动保存。", false);
        }

        // ===== 应用修改 =====
        List<Dp表格插入操作> 克隆结构(List<Dp表格插入操作> l源)
        {
            List<Dp表格插入操作> l = new List<Dp表格插入操作>();
            for (int i = 0; i < l源.Count; i++)
            {
                Dp表格插入操作 op = l源[i];
                l.Add(new Dp表格插入操作 { b列 = op.b列, b删除 = op.b删除, i插入前索引 = op.i插入前索引 });
            }
            return l;
        }

        void 应用修改()
        {
            if (b执行中 || o原始数据 == null) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            if (!有待应用修改())
            {
                设页脚("没有需要应用的修改。", false);
                return;
            }
            bool b可整理格式 = 表可整理格式(o原始数据.信息);
            Dp表格尺寸调整 尺寸调整 = 计算尺寸调整(ws);
            bool b有尺寸调整 = 尺寸调整 != null && 尺寸调整.有修改;
            if (!b表可编辑)
            {
                bool b允许格式 = b可整理格式 && o待应用格式 != null;
                bool b允许尺寸 = b可整理格式 && b有尺寸调整;
                if (!b允许格式 && !b允许尺寸)
                {
                    设页脚("当前表格为只读（自动生成），仅支持调整行列尺寸和「一键整理格式」后应用。", true);
                    return;
                }
            }
            int i索引 = o原始数据.信息.i索引;
            Dp表格数据 最终 = b表可编辑 ? 读取当前表格数据(ws) : DpTableCore.克隆(o原始数据);
            if (最终 == null)
            {
                设页脚("读取当前工作表失败。", true);
                return;
            }
            List<Dp表格合并区域> l初始合并 = 克隆合并(o原始数据.l合并);
            for (int i = 0; i < l结构镜像.Count; i++)
            {
                Dp表格插入操作 op = l结构镜像[i];
                if (op.b删除)
                {
                    if (op.b列) DpTableCore.删除列后调整合并(l初始合并, op.i插入前索引, 1);
                    else DpTableCore.删除行后调整合并(l初始合并, op.i插入前索引, 1);
                }
                else
                {
                    if (op.b列) DpTableCore.插入列后调整合并(l初始合并, op.i插入前索引);
                    else DpTableCore.插入行后调整合并(l初始合并, op.i插入前索引);
                }
            }
            开始执行态("正在一次性应用到表格，请稍候…");
            try
            {
                List<string> l摘要 = new List<string>();
                if (b表可编辑)
                {
                    int i插行 = 0, i插列 = 0, i删行 = 0, i删列 = 0;
                    for (int i = 0; i < l结构镜像.Count; i++)
                    {
                        Dp表格插入操作 op = l结构镜像[i];
                        Dp表格写回结果 结;
                        if (op.b删除)
                            结 = op.b列 ? o宿主.删除列(i索引, op.i插入前索引) : o宿主.删除行(i索引, op.i插入前索引);
                        else
                            结 = op.b列 ? o宿主.插入列(i索引, op.i插入前索引, false) : o宿主.插入行(i索引, op.i插入前索引, false);
                        if (结 == null || !结.b成功)
                            throw new Exception(结 == null ? "宿主没有返回结果。" : 结.s错误);
                        if (op.b删除) { if (op.b列) i删列++; else i删行++; }
                        else { if (op.b列) i插列++; else i插行++; }
                    }
                    if (i插行 > 0 || i插列 > 0 || i删行 > 0 || i删列 > 0)
                    {
                        string s插 = "";
                        if (i插行 > 0) s插 += "插入 " + i插行 + " 行";
                        if (i插列 > 0) { if (s插.Length > 0) s插 += "、"; s插 += "插入 " + i插列 + " 列"; }
                        if (i删行 > 0) { if (s插.Length > 0) s插 += "、"; s插 += "删除 " + i删行 + " 行"; }
                        if (i删列 > 0) { if (s插.Length > 0) s插 += "、"; s插 += "删除 " + i删列 + " 列"; }
                        l摘要.Add(s插);
                    }
                    int i取消 = 0, i合并 = 0;
                    for (int i = 0; i < l初始合并.Count; i++)
                    {
                        Dp表格合并区域 旧 = l初始合并[i];
                        if (DpTableCore.包含合并区域(最终.l合并, 旧)) continue;
                        Dp表格写回结果 结 = o宿主.拆分单元格(i索引, 旧.i起始行, 旧.i起始列);
                        if (结 == null || !结.b成功) throw new Exception(结 == null ? "取消合并宿主没有返回结果。" : 结.s错误);
                        i取消++;
                    }
                    for (int i = 0; i < 最终.l合并.Count; i++)
                    {
                        Dp表格合并区域 新 = 最终.l合并[i];
                        if (DpTableCore.包含合并区域(l初始合并, 新)) continue;
                        Dp表格写回结果 结 = o宿主.合并单元格(i索引, 新.i起始行, 新.i结束行, 新.i起始列, 新.i结束列);
                        if (结 == null || !结.b成功) throw new Exception(结 == null ? "合并单元格宿主没有返回结果。" : 结.s错误);
                        i合并++;
                    }
                    if (i取消 > 0) l摘要.Add("取消合并 " + i取消 + " 处");
                    if (i合并 > 0) l摘要.Add("合并 " + i合并 + " 处");

                    Dp表格写回结果 文 = o宿主.写回整表文本(i索引, 最终);
                    if (文 == null || !文.b成功) throw new Exception(文 == null ? "写回文本宿主没有返回结果。" : 文.s错误);
                    if (文.i修改数 > 0) l摘要.Add("文本 " + 文.i修改数 + " 格");
                }

                if (o待应用格式 != null)
                {
                    Dp表格写回结果 格 = o宿主.整理格式(i索引, o待应用格式);
                    if (格 == null || !格.b成功) throw new Exception(格 == null ? "整理格式宿主没有返回结果。" : 格.s错误);
                    l摘要.Add("格式：" + DpTableCore.格式摘要(o待应用格式));
                }
                if (b有尺寸调整)
                {
                    Dp表格写回结果 尺 = o宿主.设置行列尺寸(i索引, 尺寸调整);
                    if (尺 == null || !尺.b成功) throw new Exception(尺 == null ? "调整行列尺寸宿主没有返回结果。" : 尺.s错误);
                    if (尺.i修改数 > 0) l摘要.Add("行列尺寸：" + 尺寸调整.摘要());
                }
                string s摘要 = "已应用：" + (l摘要.Count > 0 ? string.Join("、", l摘要.ToArray()) : "无变化")
                    + "；不自动保存，请在 SolidWorks 中手动保存图纸。";
                b执行中 = false;
                刷新清单(false);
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
                if (b执行中) b执行中 = false;
                try { 恢复编辑状态(); } catch { }
            }
        }
    }
}