using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        internal const int 自动列宽余量px = 6;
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
        readonly ComboBox FontNameCombo, FontSizeCombo;
        readonly ToggleButton BoldToggle, ItalicToggle, UnderlineToggle, StrikeToggle;
        bool b同步字体栏 = false;
        string s已同步字体名 = "", s已同步字号 = "";
        readonly ReoGridControl ReoGrid;
        readonly ContextMenu 右键菜单, 列头菜单, 行头菜单;
        Worksheet o已挂载WS;
        int i右键行 = -1, i右键列 = -1;
        bool b表头拖选中 = false, b表头拖选列 = true;
        int i表头拖选锚点 = -1;
        int i分隔线快照列 = -1, i分隔线快照行 = -1;
        List<int> l分隔线快照选列, l分隔线快照选行;
        // ReoGrid 的 SelectionRange 只能表示一个连续矩形；Ctrl 点列头多选不连续列（如第 1、3、5 列）时，
        // 用主选区保留其中一列，其余附加列记录在这里并用 ReoGrid HighlightRanges 高亮相依列。
        readonly SortedSet<int> l附加选中列 = new SortedSet<int>();
        readonly SortedSet<int> l附加选中行 = new SortedSet<int>();
        readonly List<HighlightRange> l附加选中高亮 = new List<HighlightRange>();
        bool b正在设置表头选区 = false;
        bool b自适应计算中 = false;
        bool b正在列宽行高联动 = false;
        DispatcherTimer o列宽联动计时器;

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
            FontNameCombo = 查找<ComboBox>("FontNameCombo");
            FontSizeCombo = 查找<ComboBox>("FontSizeCombo");
            BoldToggle = 查找<ToggleButton>("BoldToggle");
            ItalicToggle = 查找<ToggleButton>("ItalicToggle");
            UnderlineToggle = 查找<ToggleButton>("UnderlineToggle");
            StrikeToggle = 查找<ToggleButton>("StrikeToggle");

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
            // ReoGrid 的 WPF 控件会按区域选择 CellsContextMenu / RowHeaderContextMenu / ColumnHeaderContextMenu。
            右键菜单 = 创建右键菜单();
            列头菜单 = 创建表头右键菜单(true);
            行头菜单 = 创建表头右键菜单(false);
            ReoGrid.CellsContextMenu = 右键菜单;
            ReoGrid.ColumnHeaderContextMenu = 列头菜单;
            ReoGrid.RowHeaderContextMenu = 行头菜单;
            ReoGrid.PreviewMouseRightButtonDown += ReoGrid_PreviewMouseRightButtonDown;
            ReoGrid.PreviewMouseLeftButtonDown += ReoGrid_PreviewMouseLeftButtonDown;
            ReoGrid.PreviewMouseMove += ReoGrid_PreviewMouseMove;
            ReoGrid.PreviewMouseLeftButtonUp += ReoGrid_PreviewMouseLeftButtonUp;
            // Esc 在表格内只取消当前单元格编辑，不能交给 ReoGrid 做默认处理（实测会清掉单元格内容）。
            窗.PreviewKeyDown += 窗口_PreviewKeyDown;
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
                刷新菜单图标按钮(右键菜单, b编);
            };
            DpWpfWindowChrome.启用圆角(窗);
            DpCostWindowIcon.应用(窗, 根, "table");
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
            初始化字体栏();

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
                try { if (o列宽联动计时器 != null) o列宽联动计时器.Stop(); } catch { }
            };

        }

        void 窗口_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (处理Esc按键()) e.Handled = true;
                return;
            }
            bool bCtrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            bool b无修饰 = (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Shift)) == 0;
            if (!bCtrl || !b无修饰) return;
            Worksheet ws = 当前WS();
            if (ws == null || !ReoGrid.IsKeyboardFocusWithin || ws.IsEditing) return;
            if (e.Key == Key.C) { 复制选区(); e.Handled = true; }
            else if (e.Key == Key.X) { 剪切选区(); e.Handled = true; }
            else if (e.Key == Key.V) { 粘贴剪贴板(); e.Handled = true; }
            else if (e.Key == Key.B) { 切换字体样式(PlainStyleFlag.FontStyleBold, "加粗"); e.Handled = true; }
            else if (e.Key == Key.I) { 切换字体样式(PlainStyleFlag.FontStyleItalic, "斜体"); e.Handled = true; }
            else if (e.Key == Key.U) { 切换字体样式(PlainStyleFlag.FontStyleUnderline, "下划线"); e.Handled = true; }
        }

        bool 处理Esc按键()
        {
            Worksheet ws = 当前WS();
            bool b在表格 = ReoGrid.IsKeyboardFocusWithin || (ws != null && ws.IsEditing);
            if (!b在表格) return false;
            // WPS 习惯：Esc 只取消当前单元格编辑并还原原值，不删除选区内容；非编辑态按 Esc 也不改动表格。
            if (ws != null && ws.IsEditing)
            {
                try { ws.EndEdit(EndEditReason.Cancel); } catch { }
            }
            return true;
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

        void 初始化字体栏()
        {
            b同步字体栏 = true;
            try
            {
                SortedSet<string> o字体集 = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string s预置 in new string[] { "宋体", "仿宋", "黑体", "楷体", "微软雅黑", "等线", "Arial", "Times New Roman", "Calibri", "Consolas" })
                    o字体集.Add(s预置);
                try
                {
                    foreach (FontFamily ff in Fonts.SystemFontFamilies)
                    {
                        try
                        {
                            if (!string.IsNullOrWhiteSpace(ff.Source)) o字体集.Add(ff.Source.Trim());
                            foreach (string s本地 in ff.FamilyNames.Values)
                                if (!string.IsNullOrWhiteSpace(s本地)) o字体集.Add(s本地.Trim());
                        }
                        catch { }
                    }
                }
                catch { }
                FontNameCombo.ItemsSource = new List<string>(o字体集);
                FontNameCombo.Text = "宋体";
                FontSizeCombo.ItemsSource = new List<string>(new string[] { "6", "7", "7.5", "8", "9", "10", "10.5", "11", "12", "14", "16", "18", "20", "22", "24", "28", "32", "36", "48", "72" });
                FontSizeCombo.Text = "10.5";
            }
            finally { b同步字体栏 = false; }
            FontNameCombo.SelectionChanged += delegate(object o发送者, SelectionChangedEventArgs e)
            {
                if (b同步字体栏) return;
                提交字体名();
            };
            FontNameCombo.LostFocus += delegate { if (!b同步字体栏) 提交字体名(); };
            FontNameCombo.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                提交字体名();
                try { ReoGrid.Focus(); } catch { }
            };
            FontSizeCombo.SelectionChanged += delegate(object o发送者, SelectionChangedEventArgs e)
            {
                if (b同步字体栏) return;
                提交字号();
            };
            FontSizeCombo.LostFocus += delegate { if (!b同步字体栏) 提交字号(); };
            FontSizeCombo.KeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                提交字号();
                try { ReoGrid.Focus(); } catch { }
            };
            BoldToggle.Click += delegate { 切换字体样式(PlainStyleFlag.FontStyleBold, "加粗"); };
            ItalicToggle.Click += delegate { 切换字体样式(PlainStyleFlag.FontStyleItalic, "斜体"); };
            UnderlineToggle.Click += delegate { 切换字体样式(PlainStyleFlag.FontStyleUnderline, "下划线"); };
            StrikeToggle.Click += delegate { 切换字体样式(PlainStyleFlag.FontStyleStrikethrough, "删除线"); };
        }

        void SetFontControlsEnabled(bool b启用)
        {
            foreach (Control o控 in new Control[] { FontNameCombo, FontSizeCombo, BoldToggle, ItalicToggle, UnderlineToggle, StrikeToggle })
                if (o控 != null) o控.IsEnabled = b启用;
        }

        static Dp表格字体 取样式字体(WorksheetRangeStyle 样式)
        {
            Dp表格字体 字体 = new Dp表格字体();
            if (样式 != null)
            {
                if (!string.IsNullOrWhiteSpace(样式.FontName)) 字体.s字体名 = 样式.FontName.Trim();
                if (样式.FontSize > 0.1f && 样式.FontSize < 500f) 字体.n字号pt = 样式.FontSize;
                字体.b粗体 = 样式.Bold;
                字体.b斜体 = 样式.Italic;
                字体.b下划线 = 样式.Underline;
                字体.b删除线 = 样式.Strikethrough;
            }
            return Dp表格字体.规范化(字体);
        }

        Dp表格字体 取工作表单格字体(Worksheet ws, int r, int c)
        {
            WorksheetRangeStyle 样式 = null;
            try { 样式 = ws.GetCellStyles(r, c); } catch { }
            return 取样式字体(样式);
        }

        void 同步字体栏状态()
        {
            if (b同步字体栏 || FontNameCombo == null || FontSizeCombo == null || BoldToggle == null) return;
            Worksheet ws = 当前WS();
            if (ws == null || o原始数据 == null) return;
            RangePosition 选 = ws.SelectionRange;
            CellPosition 焦点 = ws.FocusPos;
            int r = 选.IsEmpty ? 焦点.Row : 选.Row;
            int c = 选.IsEmpty ? 焦点.Col : 选.Col;
            if (r < 0 || c < 0 || r >= ws.RowCount || c >= ws.ColumnCount)
            {
                r = Math.Max(0, Math.Min(ws.RowCount - 1, 焦点.Row));
                c = Math.Max(0, Math.Min(ws.ColumnCount - 1, 焦点.Col));
            }
            if (r < 0 || c < 0 || r >= ws.RowCount || c >= ws.ColumnCount) return;
            Dp表格字体 字体 = 取工作表单格字体(ws, r, c);
            string s字号 = 尺寸文本(字体.n字号pt);
            b同步字体栏 = true;
            try
            {
                FontNameCombo.Text = 字体.s字体名;
                FontSizeCombo.Text = s字号;
                BoldToggle.IsChecked = 字体.b粗体;
                ItalicToggle.IsChecked = 字体.b斜体;
                UnderlineToggle.IsChecked = 字体.b下划线;
                StrikeToggle.IsChecked = 字体.b删除线;
                s已同步字体名 = 字体.s字体名;
                s已同步字号 = s字号;
            }
            finally { b同步字体栏 = false; }
        }

        void 提交字体名()
        {
            if (b同步字体栏 || b执行中 || b加载中 || b初始化中) return;
            string s名 = (FontNameCombo.Text ?? "").Trim();
            if (s名.Length == 0 || s名 == s已同步字体名) { 同步字体栏状态(); return; }
            if (s名.Length > 100)
            {
                设页脚("字体名称过长，请重新输入。", true);
                同步字体栏状态();
                return;
            }
            设置字体名(s名);
        }

        void 提交字号()
        {
            if (b同步字体栏 || b执行中 || b加载中 || b初始化中) return;
            string s文 = (FontSizeCombo.Text ?? "").Trim();
            if (s文.Length == 0 || s文 == s已同步字号) { 同步字体栏状态(); return; }
            设置字号(s文);
        }

        bool 检查字体可编辑()
        {
            if (b执行中 || b加载中 || b初始化中 || o原始数据 == null) return false;
            if (!b表可编辑)
            {
                设页脚("当前表格为只读（自动生成），不能修改字体格式。", true);
                return false;
            }
            return true;
        }

        List<RangePosition> 取字体作用区域(Worksheet ws)
        {
            List<RangePosition> l = new List<RangePosition>();
            if (ws == null) return l;
            HashSet<string> o已加 = new HashSet<string>();
            Action<int, int, int, int> 加 = delegate(int r, int c, int rows, int cols)
            {
                if (r < 0 || c < 0 || rows <= 0 || cols <= 0) return;
                int i末行 = Math.Min(ws.RowCount, r + rows), i末列 = Math.Min(ws.ColumnCount, c + cols);
                if (i末行 <= r || i末列 <= c) return;
                string s键 = r + "," + c + "," + (i末行 - r) + "," + (i末列 - c);
                if (!o已加.Add(s键)) return;
                l.Add(new RangePosition(r, c, i末行 - r, i末列 - c));
            };
            RangePosition 选 = ws.SelectionRange;
            if (!选.IsEmpty) 加(选.Row, 选.Col, 选.Rows, 选.Cols);
            foreach (int c in l附加选中列) if (c >= 0 && c < ws.ColumnCount) 加(0, c, ws.RowCount, 1);
            foreach (int r in l附加选中行) if (r >= 0 && r < ws.RowCount) 加(r, 0, 1, ws.ColumnCount);
            return l;
        }

        void 应用字体样式(WorksheetRangeStyle 样式, string s操作说明)
        {
            if (!检查字体可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null || 样式 == null) return;
            List<RangePosition> l区 = 取字体作用区域(ws);
            if (l区.Count == 0)
            {
                设页脚("请先选中要修改字体的单元格或行列。", true);
                return;
            }
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            try
            {
                if (l区.Count == 1) ReoGrid.DoAction(ws, new SetRangeStyleAction(l区[0], 样式));
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l区.Count; i++) 组.Actions.Add(new SetRangeStyleAction(l区[i], 样式));
                    ReoGrid.DoAction(ws, 组);
                }
                刷新网格显示(ws);
                同步字体栏状态();
                设页脚(s操作说明 + "（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("设置字体格式失败：" + ex.Message, true); }
        }

        void 设置字体名(string s名)
        {
            if (!检查字体可编辑()) return;
            s名 = (s名 ?? "").Trim();
            if (s名.Length == 0 || s名.Length > 100) { 同步字体栏状态(); return; }
            WorksheetRangeStyle 样式 = new WorksheetRangeStyle();
            样式.Flag = PlainStyleFlag.FontName;
            样式.FontName = s名;
            应用字体样式(样式, "字体已设为「" + s名 + "」");
        }

        void 设置字号(string s文)
        {
            if (!检查字体可编辑()) return;
            double n;
            if (!double.TryParse((s文 ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) n = 0;
            if (n < 1.0 || n > 500.0 || Math.Abs(n - Math.Round(n)) > 0.01)
            {
                设页脚("字号请输入 1～500 的整数磅值（SolidWorks 表格按整数磅保存）。", true);
                同步字体栏状态();
                return;
            }
            int iPts = (int)Math.Round(n);
            WorksheetRangeStyle 样式 = new WorksheetRangeStyle();
            样式.Flag = PlainStyleFlag.FontSize;
            样式.FontSize = iPts;
            应用字体样式(样式, "字号已设为 " + iPts + " pt");
        }

        void 切换字体样式(PlainStyleFlag 标志, string s名称)
        {
            if (!检查字体可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            RangePosition 选 = ws.SelectionRange;
            int r = 选.IsEmpty ? ws.FocusPos.Row : 选.Row;
            int c = 选.IsEmpty ? ws.FocusPos.Col : 选.Col;
            if (r < 0 || c < 0 || r >= ws.RowCount || c >= ws.ColumnCount) return;
            Dp表格字体 当前 = 取工作表单格字体(ws, r, c);
            bool b原 = false;
            WorksheetRangeStyle 样式 = new WorksheetRangeStyle();
            样式.Flag = 标志;
            if (标志 == PlainStyleFlag.FontStyleBold) { b原 = 当前.b粗体; 样式.Bold = !b原; }
            else if (标志 == PlainStyleFlag.FontStyleItalic) { b原 = 当前.b斜体; 样式.Italic = !b原; }
            else if (标志 == PlainStyleFlag.FontStyleUnderline) { b原 = 当前.b下划线; 样式.Underline = !b原; }
            else if (标志 == PlainStyleFlag.FontStyleStrikethrough) { b原 = 当前.b删除线; 样式.Strikethrough = !b原; }
            else return;
            应用字体样式(样式, "已" + (!b原 ? "设置" : "取消") + s名称);
        }

        internal void 测试设置字体名(string s名) { b同步字体栏 = false; 设置字体名(s名); }
        internal void 测试设置字号(string s文) { b同步字体栏 = false; 设置字号(s文); }
        internal void 测试切换字体样式(PlainStyleFlag 标志, string s名称) { b同步字体栏 = false; 切换字体样式(标志, s名称); }
        internal string 测试字体栏字体名 { get { return FontNameCombo.Text; } }
        internal string 测试字体栏字号 { get { return FontSizeCombo.Text; } }
        internal bool? 测试字体栏粗体 { get { return BoldToggle.IsChecked; } }
        internal bool? 测试字体栏斜体 { get { return ItalicToggle.IsChecked; } }
        internal bool? 测试字体栏下划线 { get { return UnderlineToggle.IsChecked; } }
        internal bool? 测试字体栏删除线 { get { return StrikeToggle.IsChecked; } }
        internal bool 测试字体控件可用 { get { return FontNameCombo.IsEnabled && FontSizeCombo.IsEnabled && BoldToggle.IsEnabled; } }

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
            重置附加表头状态();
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

        // 应用写回完成后，以 SolidWorks 实际读回的行列尺寸/文本/合并重新装入预览，避免预览停留在应用前目标值。
        bool 回读校准当前表(int i索引)
        {
            try
            {
                Dp表格读取结果 读 = o宿主.读取表格(i索引);
                if (读 == null || !读.b成功 || 读.数据 == null) return false;
                int i列表 = TableCombo.SelectedIndex;
                if (i列表 >= 0 && i列表 < l表.Count)
                {
                    l表[i列表].i行数 = 读.数据.行数;
                    l表[i列表].i列数 = 读.数据.列数;
                }
                装入数据(读.数据);
                return true;
            }
            catch { return false; }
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
            同步字体栏状态();
        }

        // 按 96 DPI 将毫米换算为 WPF/ReoGrid 逻辑像素（1 mm = 96/25.4 DIP），
        // 列宽与行高使用同一比例，保证预览中的宽高比例与 SolidWorks 原表一致。
        const double 毫米到像素 = 96.0 / 25.4;
        // 磅到 DIP 换算仅在自定义文字测量时使用；ReoGrid 的 FontSize 直接传 SolidWorks 的字体磅值。
        const double 磅到像素 = 96.0 / 72.0;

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
            重置附加表头状态();
            try
            {
                try { if (o列宽联动计时器 != null) o列宽联动计时器.Stop(); } catch { }
                ReoGrid.Reset();
                if (ReoGrid.CellsContextMenu == null) ReoGrid.CellsContextMenu = 右键菜单;
                if (ReoGrid.ColumnHeaderContextMenu == null) ReoGrid.ColumnHeaderContextMenu = 列头菜单;
                if (ReoGrid.RowHeaderContextMenu == null) ReoGrid.RowHeaderContextMenu = 行头菜单;
                Worksheet ws = ReoGrid.CurrentWorksheet;
                if (ws == null) throw new InvalidOperationException("ReoGrid 工作表未初始化。");
                if (!ReferenceEquals(ws, o已挂载WS))
                {
                    挂载工作表事件(ws);
                    o已挂载WS = ws;
                }
                ws.DisableSettings(WorksheetSettings.Edit_AutoFormatCell);
                ws.DisableSettings(WorksheetSettings.Edit_FriendlyPercentInput);
                ws.DisableSettings(WorksheetSettings.Behavior_DoubleClickToFitColumnWidth);
                ws.DisableSettings(WorksheetSettings.Behavior_DoubleClickToFitRowHeight);
                // 关闭 ReoGrid 自带的自动撑高/撑宽：它按 ReoGrid 自己的留白和字号标准算，且会在加载样式/改列宽时突然撑高，
                // 行高改由下面的 SW 口径逻辑显式控制，保持预览与 SW 内置表格一致。
                ws.DisableSettings(WorksheetSettings.Edit_AutoExpandRowHeight);
                ws.DisableSettings(WorksheetSettings.Edit_AutoExpandColumnWidth);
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
                ushort[] l初始列宽px = new ushort[i列];
                ushort[] l初始行高px = new ushort[i行];
                for (int c = 0; c < i列; c++)
                {
                    double n宽 = 取有效尺寸(o原始数据.l列宽mm, c, n默认宽);
                    l初始列宽px[c] = 毫米转像素宽(n宽);
                    ws.SetColumnsWidth(c, 1, l初始列宽px[c]);
                }
                for (int r = 0; r < i行; r++)
                {
                    double n高 = 取有效尺寸(o原始数据.l行高mm, r, n默认高);
                    l初始行高px[r] = 毫米转像素高(n高);
                    ws.SetRowsHeight(r, 1, l初始行高px[r]);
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
                        PlainStyleFlag 样式标志 = PlainStyleFlag.AlignAll | PlainStyleFlag.TextWrap;
                        格样式.HAlign = 转水平枚举(o原始数据.取水平对齐(r, c));
                        格样式.VAlign = 转垂直枚举(o原始数据.取垂直对齐(r, c));
                        格样式.TextWrapMode = TextWrapMode.WordBreak;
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
                // 设置字体/换行样式时 ReoGrid 可能自动撑高行；加载完成后按 SW 原表行高列宽还原，保证初始预览不走样。
                for (int c = 0; c < i列; c++)
                    try { ws.SetColumnsWidth(c, 1, l初始列宽px[c]); } catch { }
                for (int r = 0; r < i行; r++)
                    try { ws.SetRowsHeight(r, 1, l初始行高px[r]); } catch { }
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
            SetFontControlsEnabled(false);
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
            SetFontControlsEnabled(b编);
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
            try { 同步字体栏状态(); } catch { }
            try { if (!b自适应计算中 && 动作含列宽变化(e.Action)) 安排列宽变化后增高行高(); } catch { }
        }

        void OnUndid(object sender, WorkbookActionEventArgs e)
        {
            if (b加载中 || b初始化中) return;
            b刚撤销 = true; b刚重做 = false;
            调度计数更新();
            try { 更新状态提示(); } catch { }
            try { 同步字体栏状态(); } catch { }
            延迟刷新网格显示(当前WS());
            try { if (!b自适应计算中 && 动作含列宽变化(e.Action)) 安排列宽变化后增高行高(); } catch { }
        }

        void OnRedid(object sender, WorkbookActionEventArgs e)
        {
            if (b加载中 || b初始化中) return;
            b刚重做 = true; b刚撤销 = false;
            调度计数更新();
            try { 更新状态提示(); } catch { }
            try { 同步字体栏状态(); } catch { }
            延迟刷新网格显示(当前WS());
            try { if (!b自适应计算中 && 动作含列宽变化(e.Action)) 安排列宽变化后增高行高(); } catch { }
        }

        static bool 动作含列宽变化(object a)
        {
            if (a == null) return false;
            if (a is SetColumnsWidthAction) return true;
            WorksheetActionGroup 组 = a as WorksheetActionGroup;
            if (组 != null && 组.Actions != null)
            {
                for (int i = 0; i < 组.Actions.Count; i++)
                    if (动作含列宽变化(组.Actions[i])) return true;
            }
            WorksheetReusableActionGroup 复用组 = a as WorksheetReusableActionGroup;
            if (复用组 != null && 复用组.Actions != null)
            {
                for (int i = 0; i < 复用组.Actions.Count; i++)
                    if (动作含列宽变化(复用组.Actions[i])) return true;
            }
            return false;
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
            ws.SelectionRangeChanged += delegate(object s, RangeEventArgs e)
            {
                if (b加载中 || b初始化中) return;
                if (!b正在设置表头选区 && (l附加选中列.Count > 0 || l附加选中行.Count > 0))
                {
                    清除附加表头选中();
                    try { 更新状态提示(); } catch { }
                }
                try { 同步字体栏状态(); } catch { }
            };
            ws.RowsInserted += delegate(object s, RowsInsertedEventArgs e) { 记录结构变化(false, false, e.Row, e.Count); };
            ws.RowsDeleted += delegate(object s, RowsDeletedEventArgs e) { 记录结构变化(false, true, e.Row, e.Count); };
            ws.ColumnsInserted += delegate(object s, ColumnsInsertedEventArgs e) { 记录结构变化(true, false, e.Index, e.Count); };
            ws.ColumnsDeleted += delegate(object s, ColumnsDeletedEventArgs e) { 记录结构变化(true, true, e.Index, e.Count); };
            ws.RowsHeightChanged += delegate(object s, RowsHeightChangedEventArgs e)
            {
                if (b加载中 || b初始化中 || b自适应计算中) return;
                try { 更新状态提示(); } catch { }
            };
            ws.ColumnsWidthChanged += delegate(object s, ColumnsWidthChangedEventArgs e)
            {
                if (b加载中 || b初始化中 || b自适应计算中) return;
                try { 更新状态提示(); } catch { }
                try { 安排列宽变化后增高行高(); } catch { }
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

        ContextMenu 新建Wps菜单(bool b表头)
        {
            ContextMenu m = new ContextMenu();
            Style st = 根.Resources["WpsContextMenuStyle"] as Style;
            if (st != null) m.Style = st;
            if (b表头) m.Opened += delegate { 刷新表头菜单状态(m); };
            return m;
        }

        Geometry 取图标几何(string s键)
        {
            if (string.IsNullOrEmpty(s键)) return null;
            return 根.Resources[s键] as Geometry;
        }

        System.Windows.Shapes.Path 创建菜单图标(string s键, double n尺寸)
        {
            Geometry g = 取图标几何(s键);
            if (g == null) return null;
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
            p.Data = g;
            p.Width = n尺寸;
            p.Height = n尺寸;
            p.Stretch = Stretch.Uniform;
            p.Stroke = new SolidColorBrush(Color.FromRgb(0x52, 0x6B, 0x88));
            p.StrokeThickness = 1.5;
            p.StrokeStartLineCap = PenLineCap.Round;
            p.StrokeEndLineCap = PenLineCap.Round;
            p.StrokeLineJoin = PenLineJoin.Round;
            p.VerticalAlignment = VerticalAlignment.Center;
            return p;
        }

        Separator 创建菜单分隔()
        {
            Separator s = new Separator();
            Style st = 根.Resources["WpsMenuSeparatorStyle"] as Style;
            if (st != null) s.Style = st;
            return s;
        }

        FrameworkElement 创建菜单内容(string s图标键, string s标题, string s快捷, FrameworkElement 右侧, double n宽)
        {
            Grid g = new Grid();
            g.Width = n宽;
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (!string.IsNullOrEmpty(s图标键))
            {
                System.Windows.Shapes.Path p = 创建菜单图标(s图标键, 16);
                if (p != null) { Grid.SetColumn(p, 0); g.Children.Add(p); }
            }
            TextBlock t = new TextBlock();
            t.Text = s标题;
            t.FontSize = 12;
            t.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            if (右侧 != null)
            {
                右侧.VerticalAlignment = VerticalAlignment.Center;
                右侧.Margin = new Thickness(10, 0, 0, 0);
                Grid.SetColumn(右侧, 2);
                g.Children.Add(右侧);
            }
            else if (!string.IsNullOrEmpty(s快捷))
            {
                TextBlock k = new TextBlock();
                k.Text = s快捷;
                k.FontSize = 11;
                k.Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x99, 0xAA));
                k.VerticalAlignment = VerticalAlignment.Center;
                k.Margin = new Thickness(14, 0, 0, 0);
                Grid.SetColumn(k, 2);
                g.Children.Add(k);
            }
            return g;
        }

        MenuItem 创建菜单项(ContextMenu m, string s标题, string s标, Action 动作, string s图标键, string s快捷)
        {
            MenuItem 项 = new MenuItem();
            Style st = 根.Resources["WpsMenuItemStyle"] as Style;
            if (st != null) 项.Style = st;
            项.Header = 创建菜单内容(s图标键, s标题, s快捷, null, 248);
            项.Tag = s标;
            项.Click += delegate
            {
                if (m != null) m.IsOpen = false;
                try { 动作(); }
                catch (Exception ex) { 设页脚("操作失败：" + ex.Message, true); }
            };
            return 项;
        }

        Button 创建菜单图标按钮(ContextMenu m, string s图标键, string s提示, string s标, Action 动作)
        {
            Button b = new Button();
            Style st = 根.Resources["WpsMenuIconButtonStyle"] as Style;
            if (st != null) b.Style = st;
            b.Content = 创建菜单图标(s图标键, 19);
            b.ToolTip = s提示;
            b.Tag = s标;
            b.Click += delegate(object s, RoutedEventArgs e)
            {
                if (m != null) m.IsOpen = false;
                try { 动作(); }
                catch (Exception ex) { 设页脚("操作失败：" + ex.Message, true); }
            };
            return b;
        }

        MenuItem 创建菜单图标行(ContextMenu m)
        {
            MenuItem 行 = new MenuItem();
            Style st = 根.Resources["WpsMenuIconRowItemStyle"] as Style;
            if (st != null) 行.Style = st;
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.Margin = new Thickness(6, 3, 6, 4);
            sp.Children.Add(创建菜单图标按钮(m, "IcCopy", "复制", "复制", delegate { 复制选区(); }));
            sp.Children.Add(创建菜单图标按钮(m, "IcCut", "剪切", "编辑", delegate { 剪切选区(); }));
            sp.Children.Add(创建菜单图标按钮(m, "IcPaste", "粘贴", "编辑", delegate { 粘贴剪贴板(); }));
            行.Header = sp;
            行.Tag = "图标行";
            return 行;
        }

        MenuItem 创建数量插入项(ContextMenu m, bool b列, bool b之后)
        {
            MenuItem 项 = new MenuItem();
            Style st = 根.Resources["WpsMenuItemStyle"] as Style;
            if (st != null) 项.Style = st;
            项.Tag = "编辑";
            Grid g = new Grid();
            g.Width = 248;
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            System.Windows.Shapes.Path icon = 创建菜单图标(b列 ? "IcColInsert" : "IcRowInsert", 16);
            if (icon != null) { Grid.SetColumn(icon, 0); g.Children.Add(icon); }
            TextBlock title = new TextBlock();
            title.FontSize = 12;
            title.VerticalAlignment = VerticalAlignment.Center;
            if (b列) title.Text = (b之后 ? "在右侧插入列 (R)" : "在左侧插入列 (I)");
            else title.Text = (b之后 ? "在下方插入行 (R)" : "在上方插入行 (I)");
            Grid.SetColumn(title, 1);
            g.Children.Add(title);

            Border box = new Border();
            box.Width = 64;
            box.Height = 23;
            box.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD5, 0xDF, 0xEC));
            box.BorderThickness = new Thickness(1);
            box.CornerRadius = new CornerRadius(4);
            box.Background = Brushes.White;
            box.Margin = new Thickness(6, 0, 0, 0);
            Grid inner = new Grid();
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(17) });
            TextBox tb = new TextBox();
            tb.Text = "1";
            tb.BorderThickness = new Thickness(0);
            tb.Background = Brushes.Transparent;
            tb.HorizontalContentAlignment = HorizontalAlignment.Center;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.FontSize = 11.5;
            tb.Foreground = new SolidColorBrush(Color.FromRgb(0x3D, 0x54, 0x70));
            tb.Padding = new Thickness(0);
            Grid.SetColumn(tb, 0);
            inner.Children.Add(tb);
            StackPanel spin = new StackPanel();
            spin.VerticalAlignment = VerticalAlignment.Center;
            TextBlock up = new TextBlock();
            up.Text = "▴";
            up.FontSize = 8;
            up.Foreground = new SolidColorBrush(Color.FromRgb(0x89, 0x98, 0xAA));
            up.HorizontalAlignment = HorizontalAlignment.Center;
            up.Cursor = Cursors.Hand;
            up.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; 调整插入数量(tb, 1); };
            TextBlock down = new TextBlock();
            down.Text = "▾";
            down.FontSize = 8;
            down.Foreground = new SolidColorBrush(Color.FromRgb(0x89, 0x98, 0xAA));
            down.HorizontalAlignment = HorizontalAlignment.Center;
            down.Cursor = Cursors.Hand;
            down.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; 调整插入数量(tb, -1); };
            spin.Children.Add(up);
            spin.Children.Add(down);
            Grid.SetColumn(spin, 1);
            inner.Children.Add(spin);
            box.Child = inner;
            Grid.SetColumn(box, 2);
            g.Children.Add(box);

            Border ok = new Border();
            ok.Width = 20;
            ok.Height = 20;
            ok.CornerRadius = new CornerRadius(4);
            ok.Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xF5, 0xFF));
            ok.Cursor = Cursors.Hand;
            ok.Margin = new Thickness(6, 0, 0, 0);
            ok.ToolTip = "插入";
            TextBlock okText = new TextBlock();
            okText.Text = "✓";
            okText.FontSize = 13;
            okText.FontWeight = FontWeights.SemiBold;
            okText.Foreground = new SolidColorBrush(Color.FromRgb(0x26, 0x6F, 0xD3));
            okText.HorizontalAlignment = HorizontalAlignment.Center;
            okText.VerticalAlignment = VerticalAlignment.Center;
            ok.Child = okText;
            ok.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                int i数量 = 解析插入数量(tb.Text);
                if (m != null) m.IsOpen = false;
                if (b列) 插入列数量(b之后, i数量);
                else 插入行数量(b之后, i数量);
            };
            Grid.SetColumn(ok, 3);
            g.Children.Add(ok);

            项.Header = g;
            return 项;
        }

        static int 解析插入数量(string s)
        {
            int n = 1;
            int.TryParse((s ?? "").Trim(), out n);
            if (n < 1) n = 1;
            if (n > 50) n = 50;
            return n;
        }

        static void 调整插入数量(TextBox tb, int i增量)
        {
            int n = 解析插入数量(tb == null ? "" : tb.Text) + i增量;
            if (n < 1) n = 1;
            if (n > 50) n = 50;
            if (tb != null) tb.Text = n.ToString();
        }

        void 刷新菜单图标按钮(ContextMenu m, bool b编)
        {
            if (m == null) return;
            foreach (object o in m.Items)
            {
                MenuItem mi = o as MenuItem;
                if (mi == null || !string.Equals(mi.Tag as string, "图标行", StringComparison.Ordinal)) continue;
                StackPanel sp = mi.Header as StackPanel;
                if (sp == null) continue;
                foreach (object c in sp.Children)
                {
                    Button b = c as Button;
                    if (b == null) continue;
                    string tag = b.Tag as string;
                    if (tag == "复制") b.IsEnabled = o原始数据 != null && !b执行中;
                    else b.IsEnabled = b编;
                }
            }
        }

        void 刷新表头菜单状态(ContextMenu m)
        {
            if (m == null) return;
            bool b编 = o原始数据 != null && !b执行中 && b表可编辑;
            bool b尺寸 = o原始数据 != null && !b执行中 && (b表可编辑 || 表可整理格式(o原始数据.信息));
            foreach (object o in m.Items)
            {
                MenuItem 项 = o as MenuItem;
                if (项 == null) continue;
                string tag = 项.Tag as string;
                if (tag == "编辑" || tag == "清除") 项.IsEnabled = b编;
                else if (tag == "尺寸" || tag == "格式") 项.IsEnabled = b尺寸;
            }
            刷新菜单图标按钮(m, b编);
        }

        ContextMenu 创建右键菜单()
        {
            ContextMenu m = 新建Wps菜单(false);
            m.Items.Add(创建菜单图标行(m));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "剪切 (Ctrl+X)", "编辑", delegate { 剪切选区(); }, "IcCut", null));
            m.Items.Add(创建菜单项(m, "复制 (Ctrl+C)", "复制", delegate { 复制选区(); }, "IcCopy", null));
            m.Items.Add(创建菜单项(m, "粘贴 (Ctrl+V)", "粘贴", delegate { 粘贴剪贴板(); }, "IcPaste", null));
            m.Items.Add(创建菜单项(m, "清除内容 (Delete)", "编辑", delegate { 清除选区内容(); }, "IcClear", null));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "上方插入行", "编辑", delegate { 插入行(false); }, "IcRowInsert", null));
            m.Items.Add(创建菜单项(m, "下方插入行", "编辑", delegate { 插入行(true); }, "IcRowInsert", null));
            m.Items.Add(创建菜单项(m, "左侧插入列", "编辑", delegate { 插入列(false); }, "IcColInsert", null));
            m.Items.Add(创建菜单项(m, "右侧插入列", "编辑", delegate { 插入列(true); }, "IcColInsert", null));
            m.Items.Add(创建菜单项(m, "删除选中行", "编辑", delegate { 删除选中行(); }, "IcDelete", null));
            m.Items.Add(创建菜单项(m, "删除选中列", "编辑", delegate { 删除选中列(); }, "IcDelete", null));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "合并单元格", "编辑", delegate { 合并选中单元格(); }, "IcMerge", null));
            m.Items.Add(创建菜单项(m, "取消合并", "编辑", delegate { 取消合并单元格(); }, "IcUnmerge", null));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "向下填充 (Ctrl+D)", "编辑", delegate { 向下填充(); }, "IcFillDown", null));
            m.Items.Add(创建菜单项(m, "向右填充 (Ctrl+R)", "编辑", delegate { 向右填充(); }, "IcFillRight", null));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "撤销 (Ctrl+Z)", "撤销", delegate { 执行撤销(); }, "IcUndo", null));
            m.Items.Add(创建菜单项(m, "重做 (Ctrl+Y)", "重做", delegate { 执行重做(); }, "IcRedo", null));
            m.Items.Add(创建菜单项(m, "还原初始", "编辑", delegate { 重新载入当前表(true); }, "IcRevert", null));
            return m;
        }

        ContextMenu 创建表头右键菜单(bool b列)
        {
            ContextMenu m = 新建Wps菜单(true);
            m.Items.Add(创建菜单图标行(m));
            m.Items.Add(创建菜单分隔());
            MenuItem 删除项 = 创建菜单项(m, b列 ? "删除列 (D)" : "删除行 (D)", "编辑",
                delegate { if (b列) 删除选中列(); else 删除选中行(); }, "IcDelete", null);
            m.Items.Add(删除项);
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建数量插入项(m, b列, false));
            m.Items.Add(创建数量插入项(m, b列, true));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, b列 ? "列宽(W)..." : "行高(H)...", "尺寸",
                delegate { 询问并设置选中尺寸(b列); }, b列 ? "IcWidth" : "IcHeight", null));
            m.Items.Add(创建菜单项(m, b列 ? "最适合的列宽" : "最适合的行高", "尺寸",
                delegate { 自动适应选中表头(b列); }, "IcFit", null));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "清除内容 (N)", "清除", delegate { 清除选区内容(); }, "IcClear", null));
            m.Items.Add(创建菜单分隔());
            m.Items.Add(创建菜单项(m, "设置单元格格式(F)...", "格式",
                delegate { 聚焦格式面板(b列); }, "IcFormat", "Ctrl+1"));
            m.Tag = b列 ? "列头" : "行头";
            return m;
        }

        // ===== WPS 风格表头命中、右键选区与双击自适应 =====

        static double 取反射数值(object o, string s属性)
        {
            if (o == null) return 0;
            try
            {
                PropertyInfo p = o.GetType().GetProperty(s属性, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (p == null) return 0;
                object v = p.GetValue(o, null);
                return v == null ? 0 : Convert.ToDouble(v);
            }
            catch { return 0; }
        }

        static object 取主视口对象(Worksheet ws)
        {
            if (ws == null) return null;
            try
            {
                FieldInfo fv = typeof(Worksheet).GetField("viewportController", BindingFlags.NonPublic | BindingFlags.Instance);
                object vc = fv == null ? null : fv.GetValue(ws);
                if (vc == null) return null;
                FieldInfo fm = vc.GetType().GetField("mainViewport", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                return fm == null ? null : fm.GetValue(vc);
            }
            catch { return null; }
        }

        bool 取主视口信息(Worksheet ws, out double n左, out double n上, out double n右, out double n下, out double n比例, out double n滚X, out double n滚Y)
        {
            n左 = n上 = n右 = n下 = 0;
            n比例 = 1; n滚X = n滚Y = 0;
            if (ws == null) return false;
            try { if (ws.ScaleFactor > 0.01) n比例 = ws.ScaleFactor; } catch { }
            n滚X = 0; n滚Y = 0;
            try
            {
                object mp = 取主视口对象(ws);
                if (mp != null)
                {
                    PropertyInfo pb = mp.GetType().GetProperty("Bounds", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    object b = pb == null ? null : pb.GetValue(mp, null);
                    if (b != null)
                    {
                        n左 = 取反射数值(b, "Left");
                        n上 = 取反射数值(b, "Top");
                        n右 = 取反射数值(b, "Right");
                        n下 = 取反射数值(b, "Bottom");
                    }
                    double sx = 取反射数值(mp, "ScrollViewLeft");
                    double sy = 取反射数值(mp, "ScrollViewTop");
                    if (Math.Abs(sx) < 0.001) sx = 取反射数值(mp, "ScrollX");
                    if (Math.Abs(sy) < 0.001) sy = 取反射数值(mp, "ScrollY");
                    n滚X = sx; n滚Y = sy;
                }
            }
            catch { }
            if (n右 <= n左 || n下 <= n上)
            {
                n左 = Math.Max(1, ws.RowHeaderWidth) * n比例;
                n上 = 18 * n比例;
                n右 = n左 + 100; n下 = n上 + 100;
            }
            return true;
        }

        // b需分隔线=true 用于双击（必须落在列/行头分隔线附近）；false 用于右键（定位点击的整列/整行）。
        bool 命中表头项目(Worksheet ws, Point pt, bool b需分隔线, out bool b列头, out bool b行头, out int i索引)
        {
            b列头 = false; b行头 = false; i索引 = -1;
            if (ws == null) return false;
            double n左, n上, n右, n下, n比例, n滚X, n滚Y;
            if (!取主视口信息(ws, out n左, out n上, out n右, out n下, out n比例, out n滚X, out n滚Y)) return false;
            if (n比例 <= 0.01) n比例 = 1;
            double n列边界容差 = 6.0 / n比例;
            double n行边界容差 = 6.0 / n比例;
            if (pt.Y >= 0 && pt.Y <= n上 + 1 && pt.X >= n左 - 2)
            {
                double n基X = (pt.X - n左) / n比例 + n滚X;
                double n累计 = 0;
                int i列 = ws.ColumnCount;
                for (int c = 0; c < i列; c++)
                {
                    double w = 0;
                    try { w = ws.GetColumnWidth(c); } catch { }
                    double n右沿 = n累计 + w;
                    if (b需分隔线)
                    {
                        if (Math.Abs(n基X - n右沿) <= n列边界容差) { b列头 = true; i索引 = c; return true; }
                    }
                    else if (n基X >= n累计 - 0.5 && n基X < n右沿 + 0.5)
                    {
                        b列头 = true; i索引 = c; return true;
                    }
                    n累计 = n右沿;
                }
                if (!b需分隔线 && i列 > 0 && n基X >= n累计 - 0.5)
                {
                    b列头 = true; i索引 = i列 - 1; return true;
                }
                return false;
            }
            if (pt.X >= 0 && pt.X <= n左 + 1 && pt.Y >= n上 - 2)
            {
                double n基Y = (pt.Y - n上) / n比例 + n滚Y;
                double n累计 = 0;
                int i行 = ws.RowCount;
                for (int r = 0; r < i行; r++)
                {
                    double h = 0;
                    try { h = ws.GetRowHeight(r); } catch { }
                    double n下沿 = n累计 + h;
                    if (b需分隔线)
                    {
                        if (Math.Abs(n基Y - n下沿) <= n行边界容差) { b行头 = true; i索引 = r; return true; }
                    }
                    else if (n基Y >= n累计 - 0.5 && n基Y < n下沿 + 0.5)
                    {
                        b行头 = true; i索引 = r; return true;
                    }
                    n累计 = n下沿;
                }
                if (!b需分隔线 && i行 > 0 && n基Y >= n累计 - 0.5)
                {
                    b行头 = true; i索引 = i行 - 1; return true;
                }
            }
            return false;
        }

        void 清除附加选中高亮()
        {
            Worksheet ws = 当前WS();
            if (ws != null)
            {
                for (int i = 0; i < l附加选中高亮.Count; i++)
                    try { ws.HighlightRanges.Remove(l附加选中高亮[i]); } catch { }
            }
            l附加选中高亮.Clear();
        }

        void 重置附加表头状态()
        {
            l附加选中列.Clear();
            l附加选中行.Clear();
            l附加选中高亮.Clear();
            i分隔线快照列 = -1; i分隔线快照行 = -1;
            l分隔线快照选列 = null; l分隔线快照选行 = null;
        }

        void 清除附加表头选中()
        {
            if (l附加选中列.Count == 0 && l附加选中行.Count == 0 && l附加选中高亮.Count == 0) return;
            清除附加选中高亮();
            l附加选中列.Clear();
            l附加选中行.Clear();
        }

        void 更新附加选中高亮()
        {
            清除附加选中高亮();
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try
            {
                unvell.ReoGrid.Graphics.SolidColor 色 = unvell.ReoGrid.Graphics.SolidColor.FromArgb(70, 38, 111, 211);
                foreach (int c in l附加选中列)
                {
                    if (c < 0 || c >= ws.ColumnCount) continue;
                    try
                    {
                        HighlightRange hr = ws.AddHighlightRange(new RangePosition(0, c, ws.RowCount, 1));
                        if (hr == null) continue;
                        try { hr.HighlightColor = 色; } catch { }
                        l附加选中高亮.Add(hr);
                    }
                    catch { }
                }
                foreach (int r in l附加选中行)
                {
                    if (r < 0 || r >= ws.RowCount) continue;
                    try
                    {
                        HighlightRange hr = ws.AddHighlightRange(new RangePosition(r, 0, 1, ws.ColumnCount));
                        if (hr == null) continue;
                        try { hr.HighlightColor = 色; } catch { }
                        l附加选中高亮.Add(hr);
                    }
                    catch { }
                }
                try { ws.RequestInvalidate(); } catch { }
                try { ReoGrid.InvalidateVisual(); } catch { }
            }
            catch { }
        }

        List<int> 取多选列集合()
        {
            SortedSet<int> set = new SortedSet<int>();
            Worksheet ws = 当前WS();
            if (ws == null) return new List<int>();
            RangePosition 选 = ws.SelectionRange;
            bool b全列 = !选.IsEmpty && 选.Row <= 0 && 选.Row + 选.Rows >= ws.RowCount && 选.Cols > 0;
            if (b全列)
            {
                for (int c = 选.Col; c <= 选.EndCol && c < ws.ColumnCount; c++)
                    if (c >= 0) set.Add(c);
                foreach (int c in l附加选中列)
                    if (c >= 0 && c < ws.ColumnCount) set.Add(c);
            }
            return new List<int>(set);
        }

        List<int> 取多选行集合()
        {
            SortedSet<int> set = new SortedSet<int>();
            Worksheet ws = 当前WS();
            if (ws == null) return new List<int>();
            RangePosition 选 = ws.SelectionRange;
            bool b全行 = !选.IsEmpty && 选.Col <= 0 && 选.Col + 选.Cols >= ws.ColumnCount && 选.Rows > 0;
            if (b全行)
            {
                for (int r = 选.Row; r <= 选.EndRow && r < ws.RowCount; r++)
                    if (r >= 0) set.Add(r);
                foreach (int r in l附加选中行)
                    if (r >= 0 && r < ws.RowCount) set.Add(r);
            }
            return new List<int>(set);
        }

        void 切换表头列多选(int i列)
        {
            Worksheet ws = 当前WS();
            if (ws == null || i列 < 0 || i列 >= ws.ColumnCount) return;
            SortedSet<int> set = new SortedSet<int>(取多选列集合());
            if (set.Count == 0) set.Add(i列);
            else if (set.Contains(i列))
            {
                set.Remove(i列);
                if (set.Count == 0) set.Add(i列);
            }
            else set.Add(i列);
            int i主 = set.Contains(i列) ? i列 : set.Min;
            l附加选中列.Clear();
            l附加选中行.Clear();
            foreach (int c in set) if (c != i主) l附加选中列.Add(c);
            b正在设置表头选区 = true;
            try
            {
                ws.SelectRange(0, i主, ws.RowCount, 1);
                ws.FocusPos = new CellPosition(0, i主);
                ReoGrid.Focus();
            }
            catch { }
            finally { b正在设置表头选区 = false; }
            更新附加选中高亮();
            try { 更新状态提示(); } catch { }
            设页脚("已选 " + set.Count + " 列（Ctrl+单击列头可增减，操作将作用于全部选中列）。", false);
        }

        void 切换表头行多选(int i行)
        {
            Worksheet ws = 当前WS();
            if (ws == null || i行 < 0 || i行 >= ws.RowCount) return;
            SortedSet<int> set = new SortedSet<int>(取多选行集合());
            if (set.Count == 0) set.Add(i行);
            else if (set.Contains(i行))
            {
                set.Remove(i行);
                if (set.Count == 0) set.Add(i行);
            }
            else set.Add(i行);
            int i主 = set.Contains(i行) ? i行 : set.Min;
            l附加选中列.Clear();
            l附加选中行.Clear();
            foreach (int r in set) if (r != i主) l附加选中行.Add(r);
            b正在设置表头选区 = true;
            try
            {
                ws.SelectRange(i主, 0, 1, ws.ColumnCount);
                ws.FocusPos = new CellPosition(i主, 0);
                ReoGrid.Focus();
            }
            catch { }
            finally { b正在设置表头选区 = false; }
            更新附加选中高亮();
            try { 更新状态提示(); } catch { }
            设页脚("已选 " + set.Count + " 行（Ctrl+单击行头可增减，操作将作用于全部选中行）。", false);
        }

        void ReoGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (b执行中 || b初始化中 || b加载中 || o原始数据 == null) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            Point pt = e.GetPosition(ReoGrid);
            bool b列头, b行头; int i索引;
            if (!命中表头项目(ws, pt, false, out b列头, out b行头, out i索引) || i索引 < 0) return;
            if (b列头)
            {
                List<int> l已选 = 取多选列集合();
                if (!l已选.Contains(i索引))
                {
                    清除附加表头选中();
                    b正在设置表头选区 = true;
                    try
                    {
                        ws.SelectRange(0, i索引, ws.RowCount, 1);
                        ws.FocusPos = new CellPosition(0, i索引);
                    }
                    catch { }
                    finally { b正在设置表头选区 = false; }
                }
                i右键列 = i索引;
            }
            else if (b行头)
            {
                List<int> l已选 = 取多选行集合();
                if (!l已选.Contains(i索引))
                {
                    清除附加表头选中();
                    b正在设置表头选区 = true;
                    try
                    {
                        ws.SelectRange(i索引, 0, 1, ws.ColumnCount);
                        ws.FocusPos = new CellPosition(i索引, 0);
                    }
                    catch { }
                    finally { b正在设置表头选区 = false; }
                }
                i右键行 = i索引;
            }
        }

        void 选中表头列(int i列, bool b保留多选)
        {
            Worksheet ws = 当前WS();
            if (ws == null || i列 < 0 || i列 >= ws.ColumnCount) return;
            if (!b保留多选) 清除附加表头选中();
            List<int> l已选 = 取多选列集合();
            bool b已选 = b保留多选 && l已选.Contains(i列);
            if (!b已选)
            {
                b正在设置表头选区 = true;
                try
                {
                    ws.SelectRange(0, i列, ws.RowCount, 1);
                    ws.FocusPos = new CellPosition(0, i列);
                }
                catch { }
                finally { b正在设置表头选区 = false; }
            }
            i右键列 = i列;
            更新附加选中高亮();
        }

        void 选中表头行(int i行, bool b保留多选)
        {
            Worksheet ws = 当前WS();
            if (ws == null || i行 < 0 || i行 >= ws.RowCount) return;
            if (!b保留多选) 清除附加表头选中();
            List<int> l已选 = 取多选行集合();
            bool b已选 = b保留多选 && l已选.Contains(i行);
            if (!b已选)
            {
                b正在设置表头选区 = true;
                try
                {
                    ws.SelectRange(i行, 0, 1, ws.ColumnCount);
                    ws.FocusPos = new CellPosition(i行, 0);
                }
                catch { }
                finally { b正在设置表头选区 = false; }
            }
            i右键行 = i行;
            更新附加选中高亮();
        }

        List<int> 取表头选中列()
        {
            List<int> l = 取多选列集合();
            Worksheet ws = 当前WS();
            if (ws == null) return l;
            if (l.Count == 0 && i右键列 >= 0 && i右键列 < ws.ColumnCount) l.Add(i右键列);
            if (l.Count == 0 && ws.FocusPos.Col >= 0 && ws.FocusPos.Col < ws.ColumnCount) l.Add(ws.FocusPos.Col);
            return l;
        }

        List<int> 取表头选中行()
        {
            List<int> l = 取多选行集合();
            Worksheet ws = 当前WS();
            if (ws == null) return l;
            if (l.Count == 0 && i右键行 >= 0 && i右键行 < ws.RowCount) l.Add(i右键行);
            if (l.Count == 0 && ws.FocusPos.Row >= 0 && ws.FocusPos.Row < ws.RowCount) l.Add(ws.FocusPos.Row);
            return l;
        }

        List<int> 取整列选区列()
        {
            return 取多选列集合();
        }

        List<int> 取整行选区行()
        {
            return 取多选行集合();
        }

        void ReoGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (b执行中 || b初始化中 || b加载中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息)) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            Point pt = e.GetPosition(ReoGrid);
            bool b列头, b行头; int i索引;
            if (e.ClickCount == 2)
            {
                if (!命中表头项目(ws, pt, true, out b列头, out b行头, out i索引) || i索引 < 0) return;
                if (b列头)
                {
                    List<int> l选区 = (i索引 == i分隔线快照列 && l分隔线快照选列 != null && l分隔线快照选列.Contains(i索引))
                        ? new List<int>(l分隔线快照选列) : 取整列选区列();
                    i分隔线快照列 = -1; l分隔线快照选列 = null;
                    if (l选区.Contains(i索引)) 自动适应列宽(l选区);
                    else { List<int> l一列 = new List<int>(); l一列.Add(i索引); 自动适应列宽(l一列); }
                    e.Handled = true;
                }
                else if (b行头)
                {
                    List<int> l选区 = (i索引 == i分隔线快照行 && l分隔线快照选行 != null && l分隔线快照选行.Contains(i索引))
                        ? new List<int>(l分隔线快照选行) : 取整行选区行();
                    i分隔线快照行 = -1; l分隔线快照选行 = null;
                    if (l选区.Contains(i索引)) 自动适应行高(l选区);
                    else { List<int> l一行 = new List<int>(); l一行.Add(i索引); 自动适应行高(l一行); }
                    e.Handled = true;
                }
                return;
            }
            if (e.ClickCount != 1) return;
            // 分隔线上单击/拖拽让 ReoGrid 自己处理列宽行高调整；表头空白处才做整列/整行多选。
            if (命中表头项目(ws, pt, true, out b列头, out b行头, out i索引))
            {
                if (b列头)
                {
                    List<int> l快照 = 取整列选区列();
                    if (l快照.Count > 0 && l快照.Contains(i索引)) { i分隔线快照列 = i索引; l分隔线快照选列 = l快照; }
                }
                else if (b行头)
                {
                    List<int> l快照 = 取整行选区行();
                    if (l快照.Count > 0 && l快照.Contains(i索引)) { i分隔线快照行 = i索引; l分隔线快照选行 = l快照; }
                }
                return;
            }
            if (!命中表头项目(ws, pt, false, out b列头, out b行头, out i索引) || i索引 < 0) return;
            bool bCtrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            if (b列头)
            {
                if (bCtrl) { 切换表头列多选(i索引); e.Handled = true; return; }
                int i起 = i索引;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                {
                    RangePosition 选 = ws.SelectionRange;
                    if (!选.IsEmpty && 选.Row <= 0 && 选.Row + 选.Rows >= ws.RowCount) i起 = 选.Col;
                }
                b表头拖选中 = true; b表头拖选列 = true; i表头拖选锚点 = i起;
                选择表头列范围(i起, i索引);
                e.Handled = true;
            }
            else if (b行头)
            {
                if (bCtrl) { 切换表头行多选(i索引); e.Handled = true; return; }
                int i起 = i索引;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                {
                    RangePosition 选 = ws.SelectionRange;
                    if (!选.IsEmpty && 选.Col <= 0 && 选.Col + 选.Cols >= ws.ColumnCount) i起 = 选.Row;
                }
                b表头拖选中 = true; b表头拖选列 = false; i表头拖选锚点 = i起;
                选择表头行范围(i起, i索引);
                e.Handled = true;
            }
        }

        void ReoGrid_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!b表头拖选中) return;
            if (Mouse.LeftButton != MouseButtonState.Pressed) { b表头拖选中 = false; return; }
            if (b执行中 || b初始化中 || b加载中 || o原始数据 == null) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            bool b列头, b行头; int i索引;
            if (!命中表头项目(ws, e.GetPosition(ReoGrid), false, out b列头, out b行头, out i索引) || i索引 < 0) return;
            if (b表头拖选列 && b列头) { 选择表头列范围(i表头拖选锚点, i索引); e.Handled = true; }
            else if (!b表头拖选列 && b行头) { 选择表头行范围(i表头拖选锚点, i索引); e.Handled = true; }
        }

        void ReoGrid_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            b表头拖选中 = false;
        }

        void 选择表头列范围(int i锚点, int i当前)
        {
            Worksheet ws = 当前WS();
            if (ws == null) return;
            int i起 = Math.Max(0, Math.Min(i锚点, i当前));
            int i止 = Math.Min(ws.ColumnCount - 1, Math.Max(i锚点, i当前));
            if (i止 < i起) return;
            清除附加表头选中();
            b正在设置表头选区 = true;
            try
            {
                ws.SelectColumns(i起, i止 - i起 + 1);
                ws.FocusPos = new CellPosition(0, i当前);
                ReoGrid.Focus();
            }
            catch { }
            finally { b正在设置表头选区 = false; }
        }

        void 选择表头行范围(int i锚点, int i当前)
        {
            Worksheet ws = 当前WS();
            if (ws == null) return;
            int i起 = Math.Max(0, Math.Min(i锚点, i当前));
            int i止 = Math.Min(ws.RowCount - 1, Math.Max(i锚点, i当前));
            if (i止 < i起) return;
            清除附加表头选中();
            b正在设置表头选区 = true;
            try
            {
                ws.SelectRows(i起, i止 - i起 + 1);
                ws.FocusPos = new CellPosition(i当前, 0);
                ReoGrid.Focus();
            }
            catch { }
            finally { b正在设置表头选区 = false; }
        }

        void 自动适应选中表头(bool b列)
        {
            if (b列) 自动适应列宽(取表头选中列());
            else 自动适应行高(取表头选中行());
        }

        // 按 SolidWorks 内置表格的排版口径估算单元格文字高度：
        // 字体磅值来自 CharHeightInPts，ReoGrid 也按磅渲染；换行宽度扣除约 6px 单元格左右留白，
        // 实测 SW 9.92pt→12pt/3.5mm 表格：首行底高约 14.3px，之后每多一行增加约 17px（≈4.5mm）。
        int 估算单元格文字高度px(Worksheet ws, int r, int c, int i列起, int i列止, Dictionary<string, double> o字宽缓存)
        {
            if (ws == null) return 0;
            string s = "";
            try
            {
                object o = ws.GetCellData(r, c);
                s = o == null ? "" : Convert.ToString(o, CultureInfo.CurrentCulture);
            }
            catch { }
            if (string.IsNullOrEmpty(s)) return 0;
            WorksheetRangeStyle st = null;
            try { st = ws.GetCellStyles(r, c); } catch { }
            double nPt = st != null && st.FontSize > 0.1f && st.FontSize < 500f ? st.FontSize : 10.5;
            double nDip = nPt * 磅到像素;
            string s字体 = st != null && !string.IsNullOrWhiteSpace(st.FontName) ? st.FontName.Trim() : "Microsoft YaHei UI";
            FontStyle fs = st != null && st.Italic ? FontStyles.Italic : FontStyles.Normal;
            FontWeight fw = st != null && st.Bold ? FontWeights.Bold : FontWeights.Normal;
            Typeface tf = new Typeface(new FontFamily(s字体), fs, fw, FontStretches.Normal);
            double n宽 = 0;
            for (int c2 = i列起; c2 <= i列止; c2++)
                try { n宽 += ws.GetColumnWidth(c2); } catch { }
            n宽 -= 5.0; // 与 SW 表格实测的单元格左右留白一致
            if (n宽 < 4.0) n宽 = 4.0;
            string s样式键 = s字体 + "|" + (st != null && st.Bold ? "B" : "N") + (st != null && st.Italic ? "I" : "R")
                + "|" + nDip.ToString("0.###", CultureInfo.InvariantCulture);
            int i总行 = 0;
            string[] l段 = s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i段 = 0; i段 < l段.Length; i段++)
            {
                string s段 = l段[i段];
                if (string.IsNullOrEmpty(s段)) { i总行++; continue; }
                int n段行 = 1;
                double n累计 = 0;
                for (int k = 0; k < s段.Length; k++)
                {
                    char ch = s段[k];
                    string s键 = s样式键 + "|" + ch;
                    double cw = 0;
                    if (!o字宽缓存.TryGetValue(s键, out cw))
                    {
                        try
                        {
                            FormattedText 字 = new FormattedText(ch.ToString(), CultureInfo.CurrentCulture,
                                FlowDirection.LeftToRight, tf, nDip, Brushes.Black, 1.0);
                            cw = 字.WidthIncludingTrailingWhitespace;
                        }
                        catch { cw = (ch > 0x2E80 ? 1.0 : 0.55) * nDip; }
                        o字宽缓存[s键] = cw;
                    }
                    if (n累计 > 0.1 && n累计 + cw > n宽 + 0.2)
                    {
                        n段行++;
                        n累计 = cw;
                    }
                    else n累计 += cw;
                }
                i总行 += n段行;
            }
            if (i总行 < 1) i总行 = 1;
            double n首行 = Math.Max(8.0, nPt * 1.192);
            double n行步 = Math.Max(10.0, nPt * 1.417);
            return (int)Math.Ceiling(n首行 + (i总行 - 1) * n行步);
        }

        // 手动双击行边界/「最适合的行高」：该行按内容适配（可增大也可减小）；遇到跨多行合并返回 -1 不调整。
        int 计算单行适合高度px(Worksheet ws, int r, Dictionary<string, double> o字宽缓存)
        {
            if (ws == null) return 0;
            int i列 = ws.ColumnCount;
            int i最高 = 0;
            for (int c = 0; c < i列; c++)
            {
                RangePosition 区 = RangePosition.Empty;
                bool b合并 = false;
                try
                {
                    区 = ws.GetRangeIfMergedCell(new CellPosition(r, c));
                    b合并 = 区.Rows > 0 || 区.Cols > 0;
                    if (b合并 && 区.Rows > 1 && r >= 区.Row && r < 区.Row + 区.Rows) return -1;
                }
                catch { }
                if (b合并 && (r != 区.Row || c != 区.Col)) continue;
                int i列起 = b合并 ? 区.Col : c;
                int i列止 = b合并 ? Math.Min(i列 - 1, 区.Col + 区.Cols - 1) : c;
                int i需 = 估算单元格文字高度px(ws, r, c, i列起, i列止, o字宽缓存);
                if (i需 > i最高) i最高 = i需;
            }
            return i最高;
        }

        // 在当前列宽下按 SW 口径逐行估算换行后的行高；只收集需要「增高」的行，不压缩原行高。
        void 收集增高行高(Worksheet ws, List<int> l行, List<ushort> l高)
        {
            if (ws == null) return;
            bool b原计算 = b自适应计算中;
            b自适应计算中 = true;
            try
            {
                int i行 = ws.RowCount, i列 = ws.ColumnCount;
                if (i行 <= 0) return;
                int[] l原高 = new int[i行];
                int[] l目标高 = new int[i行];
                for (int r = 0; r < i行; r++)
                {
                    try { l原高[r] = ws.GetRowHeight(r); } catch { l原高[r] = 0; }
                    l目标高[r] = l原高[r];
                }
                Dictionary<string, double> o字宽缓存 = new Dictionary<string, double>();
                List<RangePosition> l跨行合并 = new List<RangePosition>();
                for (int r = 0; r < i行; r++)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        RangePosition 区 = RangePosition.Empty;
                        bool b合并 = false;
                        try
                        {
                            区 = ws.GetRangeIfMergedCell(new CellPosition(r, c));
                            b合并 = 区.Rows > 0 || 区.Cols > 0;
                        }
                        catch { }
                        if (b合并 && (r != 区.Row || c != 区.Col)) continue;
                        if (b合并 && 区.Rows > 1)
                        {
                            l跨行合并.Add(区);
                            continue;
                        }
                        int i列起 = b合并 ? 区.Col : c;
                        int i列止 = b合并 ? Math.Min(i列 - 1, 区.Col + 区.Cols - 1) : c;
                        int i需 = 估算单元格文字高度px(ws, r, c, i列起, i列止, o字宽缓存);
                        if (i需 > l目标高[r]) l目标高[r] = i需;
                    }
                }
                // 跨多行合并单元格：按合并后的总宽估算所需总高，不足部分补到该合并区域最后一行。
                for (int i = 0; i < l跨行合并.Count; i++)
                {
                    RangePosition 区 = l跨行合并[i];
                    int i列起 = 区.Col;
                    int i列止 = Math.Min(i列 - 1, 区.Col + 区.Cols - 1);
                    int i需 = 估算单元格文字高度px(ws, 区.Row, 区.Col, i列起, i列止, o字宽缓存);
                    if (i需 <= 0) continue;
                    int i末行 = Math.Min(i行 - 1, 区.Row + 区.Rows - 1);
                    int i现有 = 0;
                    for (int rr = 区.Row; rr <= i末行; rr++) i现有 += l目标高[rr];
                    if (i需 > i现有)
                    {
                        l目标高[i末行] += (i需 - i现有);
                        if (l目标高[i末行] > 600) l目标高[i末行] = 600;
                    }
                }
                for (int r = 0; r < i行; r++)
                {
                    if (l目标高[r] > l原高[r])
                    {
                        l行.Add(r);
                        l高.Add((ushort)Math.Min(600, l目标高[r]));
                    }
                }
            }
            finally { b自适应计算中 = b原计算; }
        }

        int 增高行高适合当前列宽(bool b更新页脚)
        {
            if (b执行中 || b加载中 || b初始化中 || b自适应计算中 || b正在列宽行高联动 || o原始数据 == null) return 0;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息)) return 0;
            Worksheet ws = 当前WS();
            if (ws == null) return 0;
            b正在列宽行高联动 = true;
            try
            {
                List<int> l行 = new List<int>();
                List<ushort> l高 = new List<ushort>();
                收集增高行高(ws, l行, l高);
                if (l行.Count == 0) return 0;
                if (l行.Count == 1)
                    ReoGrid.DoAction(ws, new SetRowsHeightAction(l行[0], 1, l高[0]));
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l行.Count; i++)
                        组.Actions.Add(new SetRowsHeightAction(l行[i], 1, l高[i]));
                    ReoGrid.DoAction(ws, 组);
                }
                int i结果 = l行.Count;
                try { 更新状态提示(); } catch { }
                if (b更新页脚)
                    设页脚("列宽变化后已按换行内容自动增高 " + i结果 + " 行行高（未应用，点击「应用到表格」后写回）。", false);
                return i结果;
            }
            catch (Exception ex)
            {
                if (b更新页脚) 设页脚("列宽变化后自动增高行高失败：" + ex.Message, true);
                return 0;
            }
            finally { b正在列宽行高联动 = false; }
        }

        void 安排列宽变化后增高行高()
        {
            if (b执行中 || b加载中 || b初始化中 || b自适应计算中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息)) return;
            if (o列宽联动计时器 == null)
            {
                o列宽联动计时器 = new DispatcherTimer();
                o列宽联动计时器.Interval = TimeSpan.FromMilliseconds(140);
                o列宽联动计时器.Tick += delegate(object s, EventArgs e)
                {
                    try
                    {
                        // 仍在拖拽列分隔线时先不介入，松开后再按最终列宽统一增高换行行高。
                        if (Mouse.LeftButton == MouseButtonState.Pressed)
                        {
                            o列宽联动计时器.Stop();
                            o列宽联动计时器.Start();
                            return;
                        }
                    }
                    catch { }
                    o列宽联动计时器.Stop();
                    增高行高适合当前列宽(true);
                };
            }
            o列宽联动计时器.Stop();
            o列宽联动计时器.Start();
        }

        void 自动适应列宽(IList<int> l列)
        {
            if (b执行中 || b加载中 || b初始化中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息))
            {
                设页脚("当前表格为只读，不能调整列宽。", true);
                return;
            }
            Worksheet ws = 当前WS();
            if (ws == null || l列 == null || l列.Count == 0) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            List<int> l实际 = new List<int>();
            for (int i = 0; i < l列.Count; i++)
            {
                int c = l列[i];
                if (c >= 0 && c < ws.ColumnCount && !l实际.Contains(c)) l实际.Add(c);
            }
            if (l实际.Count == 0) return;
            List<int> l改动列 = new List<int>();
            List<ushort> l目标宽 = new List<ushort>();
            List<ushort> l原宽 = new List<ushort>();
            List<int> l增高行 = new List<int>();
            List<ushort> l增高行高 = new List<ushort>();
            b自适应计算中 = true;
            try
            {
                for (int i = 0; i < l实际.Count; i++)
                {
                    int c = l实际[i];
                    ushort n原 = ws.GetColumnWidth(c);
                    bool b成 = false;
                    try { b成 = ws.AutoFitColumnWidth(c, false); } catch { }
                    ushort n新 = ws.GetColumnWidth(c);
                    try { ws.SetColumnsWidth(c, 1, n原); } catch { }
                    // ReoGrid 自动列宽未给单元格左右留白留余量，直接写回会把紧贴文字的表头挤到换行；
                    // 且不同显示比例下 AutoFit 会四舍五入差 1px（1.25 倍时图号列 70→69px）。
                    // 写回后 SolidWorks 的换行阈值约 19.1mm，只补 3px 会落在 19.05mm 刚好换行并把行高撑回两行；
                    // 补 6px 留足余量，窄列“芯数”等表头也能像 SW 一样单行显示，行高压缩写回不再被 SW 顶回。
                    int n目标宽 = Math.Min(2000, (int)n新 + 自动列宽余量px);
                    if (b成 && n目标宽 > 0 && n目标宽 != n原)
                    {
                        l改动列.Add(c);
                        l目标宽.Add((ushort)n目标宽);
                        l原宽.Add(n原);
                    }
                }
                if (l改动列.Count > 0)
                {
                    // 临时套用新列宽，在当前列宽下拟合换行后的行高，再还原列宽一次性提交动作组。
                    try
                    {
                        for (int i = 0; i < l改动列.Count; i++)
                            try { ws.SetColumnsWidth(l改动列[i], 1, l目标宽[i]); } catch { }
                        收集增高行高(ws, l增高行, l增高行高);
                    }
                    finally
                    {
                        for (int i = 0; i < l改动列.Count; i++)
                            try { ws.SetColumnsWidth(l改动列[i], 1, l原宽[i]); } catch { }
                    }
                }
            }
            finally { b自适应计算中 = false; }
            if (l改动列.Count == 0)
            {
                更新状态提示();
                设页脚("所选列宽已适合内容，无需调整。", false);
                return;
            }
            try
            {
                WorksheetActionGroup 组 = new WorksheetActionGroup();
                for (int i = 0; i < l改动列.Count; i++)
                    组.Actions.Add(new SetColumnsWidthAction(l改动列[i], 1, l目标宽[i]));
                for (int i = 0; i < l增高行.Count; i++)
                    组.Actions.Add(new SetRowsHeightAction(l增高行[i], 1, l增高行高[i]));
                ReoGrid.DoAction(ws, 组);
                更新状态提示();
                string s增高 = l增高行.Count > 0 ? "，并按换行内容增高 " + l增高行.Count + " 行行高" : "";
                设页脚("已自动适应 " + l改动列.Count + " 列列宽" + s增高 + "（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("自动适应列宽失败：" + ex.Message, true); }
        }

        void 自动适应行高(IList<int> l行)
        {
            if (b执行中 || b加载中 || b初始化中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息))
            {
                设页脚("当前表格为只读，不能调整行高。", true);
                return;
            }
            Worksheet ws = 当前WS();
            if (ws == null || l行 == null || l行.Count == 0) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            List<int> l实际 = new List<int>();
            for (int i = 0; i < l行.Count; i++)
            {
                int r = l行[i];
                if (r >= 0 && r < ws.RowCount && !l实际.Contains(r)) l实际.Add(r);
            }
            if (l实际.Count == 0) return;
            List<int> l改动行 = new List<int>();
            List<ushort> l目标高 = new List<ushort>();
            Dictionary<string, double> o字宽缓存 = new Dictionary<string, double>();
            for (int i = 0; i < l实际.Count; i++)
            {
                int r = l实际[i];
                int i当前 = 0;
                try { i当前 = ws.GetRowHeight(r); } catch { }
                int i适合 = 计算单行适合高度px(ws, r, o字宽缓存);
                if (i适合 <= 0) continue; // 空行或跨多行合并单元格，保持当前行高
                if (i适合 < 10) i适合 = 10;
                if (i适合 > 600) i适合 = 600;
                if (Math.Abs(i适合 - i当前) < 1) continue;
                l改动行.Add(r);
                l目标高.Add((ushort)i适合);
            }
            if (l改动行.Count == 0)
            {
                更新状态提示();
                设页脚("所选行内容已适合当前行高，无需调整。", false);
                return;
            }
            try
            {
                if (l改动行.Count == 1)
                    ReoGrid.DoAction(ws, new SetRowsHeightAction(l改动行[0], 1, l目标高[0]));
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l改动行.Count; i++)
                        组.Actions.Add(new SetRowsHeightAction(l改动行[i], 1, l目标高[i]));
                    ReoGrid.DoAction(ws, 组);
                }
                更新状态提示();
                设页脚("已自动适应行高：调整 " + l改动行.Count + " 行（按内容适配；未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("自动适应行高失败：" + ex.Message, true); }
        }

        void 询问并设置选中尺寸(bool b列)
        {
            if (b执行中 || b加载中 || b初始化中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息))
            {
                设页脚("当前表格为只读，不能调整行列尺寸。", true);
                return;
            }
            Worksheet ws = 当前WS();
            if (ws == null) return;
            List<int> l选中 = b列 ? 取表头选中列() : 取表头选中行();
            if (l选中.Count == 0)
            {
                设页脚(b列 ? "请先选中要设置列宽的列。" : "请先选中要设置行高的行。", true);
                return;
            }
            double n当前 = b列 ? (ws.GetColumnWidth(l选中[0]) / 毫米到像素) : (ws.GetRowHeight(l选中[0]) / 毫米到像素);
            double n结果 = n当前;
            double n最小 = 0.1, n最大 = b列 ? 2000 : 500;
            string s标题 = b列 ? "列宽" : "行高";
            if (!询问尺寸值(s标题, b列 ? "列宽 (mm)：" : "行高 (mm)：", n当前, n最小, n最大, out n结果)) return;
            if (b列) 设置列宽mm(l选中, n结果);
            else 设置行高mm(l选中, n结果);
        }

        void 设置列宽mm(IList<int> l列, double n毫米)
        {
            if (b执行中 || b加载中 || b初始化中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息)) { 设页脚("当前表格为只读，不能调整列宽。", true); return; }
            Worksheet ws = 当前WS();
            if (ws == null || l列 == null || l列.Count == 0) return;
            List<int> l实际 = new List<int>();
            for (int i = 0; i < l列.Count; i++)
                if (l列[i] >= 0 && l列[i] < ws.ColumnCount && !l实际.Contains(l列[i])) l实际.Add(l列[i]);
            if (l实际.Count == 0) return;
            try
            {
                ushort px = 毫米转像素宽(n毫米);
                if (l实际.Count == 1) ReoGrid.DoAction(ws, new SetColumnsWidthAction(l实际[0], 1, px));
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l实际.Count; i++) 组.Actions.Add(new SetColumnsWidthAction(l实际[i], 1, px));
                    ReoGrid.DoAction(ws, 组);
                }
                更新状态提示();
                int i增高行 = 增高行高适合当前列宽(false);
                string s增高 = i增高行 > 0 ? "，并按换行内容增高 " + i增高行 + " 行行高" : "";
                设页脚("已将 " + l实际.Count + " 列列宽设为 " + 尺寸文本(n毫米) + " mm" + s增高 + "（未应用，点击「应用到表格」后写回）。", false);
            }
            catch (Exception ex) { 设页脚("设置列宽失败：" + ex.Message, true); }
        }

        void 设置行高mm(IList<int> l行, double n毫米)
        {
            if (b执行中 || b加载中 || b初始化中 || o原始数据 == null) return;
            if (!b表可编辑 && !表可整理格式(o原始数据.信息)) { 设页脚("当前表格为只读，不能调整行高。", true); return; }
            Worksheet ws = 当前WS();
            if (ws == null || l行 == null || l行.Count == 0) return;
            List<int> l实际 = new List<int>();
            for (int i = 0; i < l行.Count; i++)
                if (l行[i] >= 0 && l行[i] < ws.RowCount && !l实际.Contains(l行[i])) l实际.Add(l行[i]);
            if (l实际.Count == 0) return;
            try
            {
                ushort px = 毫米转像素高(n毫米);
                if (l实际.Count == 1) ReoGrid.DoAction(ws, new SetRowsHeightAction(l实际[0], 1, px));
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l实际.Count; i++) 组.Actions.Add(new SetRowsHeightAction(l实际[i], 1, px));
                    ReoGrid.DoAction(ws, 组);
                }
                更新状态提示();
                设页脚("已将 " + l实际.Count + " 行行高设为 " + 尺寸文本(n毫米) + " mm（未应用，点击「应用到表格」后写回）。", false);
            }
            catch (Exception ex) { 设页脚("设置行高失败：" + ex.Message, true); }
        }

        bool 询问尺寸值(string s标题, string s标签, double n初值, double n最小, double n最大, out double n结果)
        {
            n结果 = 0;
            double n局部结果 = 0;
            Window dlg = new Window();
            dlg.Title = s标题;
            dlg.Width = 300;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.ResizeMode = ResizeMode.NoResize;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Owner = 窗;
            dlg.ShowInTaskbar = false;
            dlg.Background = Brushes.White;
            dlg.FontFamily = new FontFamily("Microsoft YaHei UI");
            dlg.FontSize = 12;
            Grid root = new Grid();
            root.Margin = new Thickness(16, 14, 16, 14);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock lab = new TextBlock();
            lab.Text = s标签;
            lab.Foreground = new SolidColorBrush(Color.FromRgb(0x5B, 0x6F, 0x87));
            lab.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetRow(lab, 0);
            root.Children.Add(lab);
            TextBox box = new TextBox();
            box.Text = 尺寸文本(n初值);
            box.Height = 28;
            box.FontSize = 12.5;
            box.Padding = new Thickness(7, 0, 7, 0);
            box.VerticalContentAlignment = VerticalAlignment.Center;
            box.BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD9, 0xE8));
            box.BorderThickness = new Thickness(1);
            Grid.SetRow(box, 1);
            root.Children.Add(box);
            TextBlock err = new TextBlock();
            err.Foreground = 刷错误;
            err.FontSize = 10.5;
            err.Margin = new Thickness(0, 5, 0, 0);
            err.Text = "";
            Grid.SetRow(err, 2);
            root.Children.Add(err);
            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 12, 0, 0);
            Button 取消 = new Button();
            取消.Content = "取消";
            取消.Width = 74;
            取消.Height = 28;
            取消.Margin = new Thickness(0, 0, 8, 0);
            Style st次 = 根.Resources["SecondaryButton"] as Style;
            if (st次 != null) 取消.Style = st次;
            Button 确定 = new Button();
            确定.Content = "确定";
            确定.Width = 74;
            确定.Height = 28;
            Style st主 = 根.Resources["PrimaryButton"] as Style;
            if (st主 != null) 确定.Style = st主;
            bool b确定 = false;
            Action 提交 = delegate
            {
                string s = (box.Text ?? "").Trim().Replace(',', '.');
                double v = 0;
                if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                    || double.IsNaN(v) || double.IsInfinity(v) || v < n最小 || v > n最大)
                {
                    err.Text = "请输入 " + 尺寸文本(n最小) + "～" + 尺寸文本(n最大) + " 之间的数值。";
                    box.Focus();
                    box.SelectAll();
                    return;
                }
                n局部结果 = v;
                b确定 = true;
                dlg.Close();
            };
            确定.Click += delegate { 提交(); };
            取消.Click += delegate { dlg.Close(); };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; 提交(); }
                else if (e.Key == Key.Escape) { e.Handled = true; dlg.Close(); }
            };
            buttons.Children.Add(取消);
            buttons.Children.Add(确定);
            Grid.SetRow(buttons, 3);
            root.Children.Add(buttons);
            dlg.Content = root;
            dlg.Loaded += delegate { box.Focus(); box.SelectAll(); };
            dlg.ShowDialog();
            n结果 = n局部结果;
            return b确定;
        }

        void 聚焦格式面板(bool b列)
        {
            if (o原始数据 == null || !表可整理格式(o原始数据.信息))
            {
                设页脚("当前表格类型不支持设置格式（仅普通表格与材料明细表）。", true);
                return;
            }
            if (b列)
            {
                ColWidthBox.Focus();
                ColWidthBox.SelectAll();
                设页脚("在右侧「一键整理格式」中填写列宽后点击「一键整理格式」，再点「应用到表格」写回。", false);
            }
            else
            {
                RowHeightBox.Focus();
                RowHeightBox.SelectAll();
                设页脚("在右侧「一键整理格式」中填写行高后点击「一键整理格式」，再点「应用到表格」写回。", false);
            }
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
                List<BaseWorksheetAction> l动作 = new List<BaseWorksheetAction>();
                int i跳过只读 = 0;
                for (int r = 选.Row; r <= 选.EndRow && r < ws.RowCount; r++)
                {
                    for (int c = 选.Col; c <= 选.EndCol && c < ws.ColumnCount; c++)
                    {
                        if (取只读(ws, r, c)) { i跳过只读++; continue; }
                        try
                        {
                            RangePosition 合 = ws.GetRangeIfMergedCell(new CellPosition(r, c));
                            if ((合.Rows > 1 || 合.Cols > 1) && (r != 合.Row || c != 合.Col)) continue;
                        }
                        catch { }
                        object v = null;
                        try { v = ws.GetCellData(r, c); } catch { }
                        string sv = v as string;
                        if (v == null || (sv != null && sv.Length == 0)) continue;
                        l动作.Add(new SetCellDataAction(r, c, ""));
                    }
                }
                if (l动作.Count == 0)
                {
                    设页脚(i跳过只读 > 0 ? "选中区域只有只读单元格或空单元格，没有可清除的内容。" : "选中区域都是空单元格，没有可清除的内容。", i跳过只读 > 0);
                    return;
                }
                if (l动作.Count == 1) ReoGrid.DoAction(ws, l动作[0]);
                else
                {
                    WorksheetActionGroup 组 = new WorksheetActionGroup();
                    for (int i = 0; i < l动作.Count; i++) 组.Actions.Add(l动作[i]);
                    ReoGrid.DoAction(ws, 组);
                }
                更新状态提示();
                设页脚("已清除选中区域内容" + (i跳过只读 > 0 ? "（已跳过只读表头）" : "") + "（未应用，点击「应用到表格」后写回）。", false, true);
            }
            catch (Exception ex) { 设页脚("清除内容失败：" + ex.Message, true); }
        }

        void 记录结构变化(bool b列, bool b删除, int i索引, int i数量)
        {
            if (b加载中 || b初始化中) return;
            if (i数量 <= 0) return;
            清除附加表头选中();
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
        internal ContextMenu 测试列头菜单 { get { return 列头菜单; } }
        internal ContextMenu 测试行头菜单 { get { return 行头菜单; } }
        internal void 测试选中表头列(int i列, bool b保留多选) { 选中表头列(i列, b保留多选); }
        internal void 测试选中表头行(int i行, bool b保留多选) { 选中表头行(i行, b保留多选); }
        internal void 测试选择表头列范围(int i锚点, int i当前) { 选择表头列范围(i锚点, i当前); }
        internal void 测试选择表头行范围(int i锚点, int i当前) { 选择表头行范围(i锚点, i当前); }
        internal void 测试切换表头列多选(int i列) { 切换表头列多选(i列); }
        internal void 测试切换表头行多选(int i行) { 切换表头行多选(i行); }
        internal void 测试删除选中列() { 删除选中列(); }
        internal int 测试附加高亮数() { Worksheet ws = 当前WS(); return ws == null ? 0 : ws.HighlightRanges.Count; }
        internal string 测试选区剪贴板文本() { return 取选区剪贴板文本(); }
        internal void 测试复制选区() { 复制选区(); }
        internal string 测试剪贴板最近错误() { return s剪贴板最近错误; }
        internal string 测试系统剪贴板文本() { return 读系统剪贴板(); }
        internal void 测试粘贴剪贴板() { 粘贴剪贴板(); }
        internal int 测试粘贴文本(string s文本, out int i跳) { return 粘贴文本到当前表(s文本, out i跳); }
        internal void 测试刷新网格显示() { 刷新网格显示(当前WS()); }
        internal List<int> 测试取表头选中列() { return 取表头选中列(); }
        internal List<int> 测试取表头选中行() { return 取表头选中行(); }
        internal void 测试自动适应列(int[] l列)
        {
            List<int> l = new List<int>();
            if (l列 != null) for (int i = 0; i < l列.Length; i++) l.Add(l列[i]);
            自动适应列宽(l);
        }
        internal void 测试自动适应行(int[] l行)
        {
            List<int> l = new List<int>();
            if (l行 != null) for (int i = 0; i < l行.Length; i++) l.Add(l行[i]);
            自动适应行高(l);
        }
        internal void 测试自动适应选中表头(bool b列) { 自动适应选中表头(b列); }
        internal bool 测试按Esc() { return 处理Esc按键(); }
        internal void 测试设置列宽mm(int[] l列, double n毫米)
        {
            List<int> l = new List<int>();
            if (l列 != null) for (int i = 0; i < l列.Length; i++) l.Add(l列[i]);
            设置列宽mm(l, n毫米);
        }
        internal void 测试设置行高mm(int[] l行, double n毫米)
        {
            List<int> l = new List<int>();
            if (l行 != null) for (int i = 0; i < l行.Length; i++) l.Add(l行[i]);
            设置行高mm(l, n毫米);
        }
        internal void 测试插入行数量(bool b之后, int i数量) { 插入行数量(b之后, i数量); }
        internal void 测试清除选区内容() { 清除选区内容(); }
        internal void 测试插入列数量(bool b之后, int i数量) { 插入列数量(b之后, i数量); }
        internal static int 测试解析插入数量(string s) { return 解析插入数量(s); }
        internal bool 测试命中表头点(double x, double y, bool b需分隔线, out bool b列头, out bool b行头, out int i索引)
        {
            return 命中表头项目(当前WS(), new Point(x, y), b需分隔线, out b列头, out b行头, out i索引);
        }
        internal void 测试取视口参数(out double n左, out double n上, out double n比例, out double n滚X, out double n滚Y)
        {
            double n右, n下;
            取主视口信息(当前WS(), out n左, out n上, out n右, out n下, out n比例, out n滚X, out n滚Y);
        }
        internal void 测试打开表头菜单(bool b列)
        {
            ContextMenu m = b列 ? 列头菜单 : 行头菜单;
            if (m == null) return;
            m.PlacementTarget = ReoGrid;
            m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            m.IsOpen = true;
        }
        internal void 测试关闭表头菜单(bool b列)
        {
            ContextMenu m = b列 ? 列头菜单 : 行头菜单;
            if (m != null) m.IsOpen = false;
        }

        static string 收集菜单文本(object o)
        {
            if (o == null) return "";
            string s = o as string;
            if (s != null) return s;
            TextBlock t = o as TextBlock;
            if (t != null) return t.Text ?? "";
            Border b = o as Border;
            if (b != null) return 收集菜单文本(b.Child);
            ContentControl cc = o as ContentControl;
            if (cc != null) return 收集菜单文本(cc.Content);
            Panel p = o as Panel;
            if (p != null)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < p.Children.Count; i++) sb.Append(收集菜单文本(p.Children[i])).Append(" ");
                return sb.ToString();
            }
            return "";
        }

        internal string 测试表头菜单全文(bool b列)
        {
            ContextMenu m = b列 ? 列头菜单 : 行头菜单;
            if (m == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (object o in m.Items)
            {
                MenuItem mi = o as MenuItem;
                if (mi != null) sb.Append(收集菜单文本(mi.Header)).Append("|");
            }
            return sb.ToString();
        }

        internal string 测试表头菜单项状态(bool b列, string s包含)
        {
            ContextMenu m = b列 ? 列头菜单 : 行头菜单;
            if (m == null) return "";
            刷新表头菜单状态(m);
            foreach (object o in m.Items)
            {
                MenuItem mi = o as MenuItem;
                if (mi == null) continue;
                if (string.Equals(mi.Tag as string, "图标行", StringComparison.Ordinal)) continue;
                string s = 收集菜单文本(mi.Header);
                if (s != null && s.Contains(s包含)) return mi.IsEnabled ? "可用" : "禁用";
            }
            return "";
        }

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
                List<Dp表格字体> l字 = new List<Dp表格字体>();
                for (int c = 0; c < i列; c++)
                {
                    l文.Add(取单元文本(ws, r, c));
                    bool b可编 = false;
                    b可编 = !取只读(ws, r, c);
                    l编.Add(b可编);
                    int iH = 0, iV = 1;
                    WorksheetRangeStyle st = null;
                    try
                    {
                        st = ws.GetCellStyles(r, c);
                        iH = 转水平代码(st.HAlign);
                        iV = 转垂直代码(st.VAlign);
                    }
                    catch { }
                    l水.Add(iH); l垂.Add(iV);
                    l字.Add(取样式字体(st));
                }
                数据.l文本.Add(l文);
                数据.l可编辑.Add(l编);
                数据.l水平对齐.Add(l水);
                数据.l垂直对齐.Add(l垂);
                数据.l字体.Add(l字);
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

        int 统计字体变化(Worksheet ws)
        {
            if (ws == null || o原始数据 == null) return 0;
            if (ws.RowCount != o原始数据.行数 || ws.ColumnCount != o原始数据.列数) return 0;
            int n = 0;
            for (int r = 0; r < o原始数据.行数; r++)
            {
                for (int c = 0; c < o原始数据.列数; c++)
                {
                    Dp表格合并区域 区 = DpTableCore.取合并区域(o原始数据, r, c);
                    if (区 != null && (r != 区.i起始行 || c != 区.i起始列)) continue;
                    if (!Dp表格字体.相同(取工作表单格字体(ws, r, c), o原始数据.取字体(r, c))) n++;
                }
            }
            return n;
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
            if (统计字体变化(ws) > 0) return true;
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
                int n字体 = 统计字体变化(ws);
                if (n字体 > 0) l.Add("字体 " + n字体 + " 格");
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

        static string 转义剪贴板文本(string s)
        {
            if (s == null) return "";
            if (s.IndexOf('\t') < 0 && s.IndexOf('\r') < 0 && s.IndexOf('\n') < 0 && s.IndexOf('"') < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        string 取选区剪贴板文本()
        {
            Worksheet ws = 当前WS();
            if (ws == null) return "";
            RangePosition 选 = ws.SelectionRange;
            if (选.IsEmpty) return "";
            StringBuilder sb = new StringBuilder();
            for (int r = 选.Row; r <= 选.EndRow && r < ws.RowCount; r++)
            {
                if (r > 选.Row) sb.Append("\r\n");
                for (int c = 选.Col; c <= 选.EndCol && c < ws.ColumnCount; c++)
                {
                    if (c > 选.Col) sb.Append('\t');
                    sb.Append(转义剪贴板文本(取单元文本(ws, r, c)));
                }
            }
            return sb.ToString();
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool OpenClipboard(IntPtr hWndNewOwner);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool CloseClipboard();
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr GetClipboardData(uint uFormat);
        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GlobalFree(IntPtr hMem);

        static string s剪贴板最近错误 = "";
        static bool 写系统剪贴板Win32(string s文本)
        {
            string s = s文本 ?? "";
            for (int i = 0; i < 15; i++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    IntPtr h全局 = IntPtr.Zero;
                    bool b成功 = false;
                    try
                    {
                        if (EmptyClipboard())
                        {
                            byte[] a字节 = Encoding.Unicode.GetBytes(s);
                            int n字节 = a字节.Length + 2;
                            h全局 = GlobalAlloc(0x0002, (UIntPtr)(uint)n字节);
                            if (h全局 != IntPtr.Zero)
                            {
                                IntPtr p目标 = GlobalLock(h全局);
                                if (p目标 != IntPtr.Zero)
                                {
                                    try
                                    {
                                        if (a字节.Length > 0) Marshal.Copy(a字节, 0, p目标, a字节.Length);
                                        Marshal.WriteInt16(p目标, a字节.Length, 0);
                                    }
                                    finally { GlobalUnlock(h全局); }
                                    if (SetClipboardData(13, h全局) != IntPtr.Zero)
                                    {
                                        b成功 = true;
                                        h全局 = IntPtr.Zero;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex) { s剪贴板最近错误 = ex.GetType().Name + ":" + ex.Message; }
                    finally
                    {
                        CloseClipboard();
                        if (h全局 != IntPtr.Zero) GlobalFree(h全局);
                    }
                    if (b成功) { s剪贴板最近错误 = ""; return true; }
                }
                try { System.Threading.Thread.Sleep(25); } catch { }
            }
            return false;
        }

        static string 读系统剪贴板Win32()
        {
            for (int i = 0; i < 15; i++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    try
                    {
                        IntPtr h = GetClipboardData(13);
                        if (h == IntPtr.Zero) return "";
                        IntPtr p = GlobalLock(h);
                        if (p == IntPtr.Zero) return "";
                        try { return Marshal.PtrToStringUni(p) ?? ""; }
                        finally { GlobalUnlock(h); }
                    }
                    catch { return ""; }
                    finally { CloseClipboard(); }
                }
                try { System.Threading.Thread.Sleep(25); } catch { }
            }
            return "";
        }

        static bool 写系统剪贴板(string s文本)
        {
            s剪贴板最近错误 = "";
            if (写系统剪贴板Win32(s文本)) return true;
            for (int i = 0; i < 4; i++)
            {
                try { Clipboard.SetText(s文本 ?? ""); return true; }
                catch (Exception ex)
                {
                    if (string.IsNullOrEmpty(s剪贴板最近错误)) s剪贴板最近错误 = ex.GetType().Name + ":" + ex.Message;
                    try { System.Threading.Thread.Sleep(35); } catch { }
                }
            }
            return false;
        }

        static string 读系统剪贴板()
        {
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string s = Clipboard.GetText() ?? "";
                        if (s.Length > 0) return s;
                    }
                    break;
                }
                catch { try { System.Threading.Thread.Sleep(35); } catch { } }
            }
            string s32 = 读系统剪贴板Win32();
            if (s32.Length > 0) return s32;
            for (int i = 0; i < 4; i++)
            {
                try { return Clipboard.ContainsText() ? (Clipboard.GetText() ?? "") : ""; }
                catch { try { System.Threading.Thread.Sleep(35); } catch { } }
            }
            return "";
        }

        void 复制选区()
        {
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try
            {
                try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
                string s文本 = 取选区剪贴板文本();
                if (s文本.Length == 0)
                {
                    设页脚("请先选中要复制的单元格区域。", true);
                    return;
                }
                if (!写系统剪贴板(s文本))
                {
                    设页脚("写入系统剪贴板失败，请稍后重试。", true);
                    return;
                }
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
                try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
                string s文本 = 取选区剪贴板文本();
                if (s文本.Length == 0)
                {
                    设页脚("请先选中要剪切的单元格区域。", true);
                    return;
                }
                if (!写系统剪贴板(s文本))
                {
                    设页脚("写入系统剪贴板失败，未剪切。", true);
                    return;
                }
                清除选区内容();
                设页脚("已剪切选中区域并清空来源，在目标位置按 Ctrl+V 粘贴。", false, true);
            }
            catch (Exception ex) { 设页脚("剪切失败：" + ex.Message, true); }
        }

        int 粘贴文本到当前表(string s文本, out int i跳)
        {
            i跳 = 0;
            Worksheet ws = 当前WS();
            if (ws == null) return 0;
            List<List<string>> l矩阵 = DpTableCore.解析剪贴板表格(s文本);
            if (l矩阵 == null || l矩阵.Count == 0) return 0;
            RangePosition 选 = ws.SelectionRange;
            CellPosition 起 = 选.IsEmpty ? ws.FocusPos : new CellPosition(选.Row, 选.Col);
            int i起行 = Math.Max(0, 起.Row), i起列 = Math.Max(0, 起.Col);
            List<BaseWorksheetAction> l动作 = new List<BaseWorksheetAction>();
            int i填 = 0;
            for (int r = 0; r < l矩阵.Count; r++)
            {
                List<string> 行 = l矩阵[r];
                if (行 == null) continue;
                for (int c = 0; c < 行.Count; c++)
                {
                    int rr = i起行 + r, cc = i起列 + c;
                    if (rr < 0 || rr >= ws.RowCount || cc < 0 || cc >= ws.ColumnCount) { i跳++; continue; }
                    if (取只读(ws, rr, cc)) { i跳++; continue; }
                    try
                    {
                        RangePosition 合 = ws.GetRangeIfMergedCell(new CellPosition(rr, cc));
                        if ((合.Rows > 1 || 合.Cols > 1) && (rr != 合.Row || cc != 合.Col)) { i跳++; continue; }
                    }
                    catch { }
                    string s新 = 行[c] ?? "";
                    if (string.Equals(取单元文本(ws, rr, cc) ?? "", s新, StringComparison.Ordinal)) continue;
                    l动作.Add(new SetCellDataAction(rr, cc, s新));
                    i填++;
                }
            }
            if (l动作.Count == 0) return 0;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            if (l动作.Count == 1) ReoGrid.DoAction(ws, l动作[0]);
            else
            {
                WorksheetActionGroup 组 = new WorksheetActionGroup();
                for (int i = 0; i < l动作.Count; i++) 组.Actions.Add(l动作[i]);
                ReoGrid.DoAction(ws, 组);
            }
            try { 更新状态提示(); } catch { }
            return i填;
        }

        void 粘贴剪贴板()
        {
            if (!检查可编辑()) return;
            try
            {
                string s文本 = 读系统剪贴板();
                if (string.IsNullOrEmpty(s文本))
                {
                    设页脚("剪贴板没有文本，请先从 Excel/WPS 复制内容。", true);
                    return;
                }
                int i跳 = 0;
                int i填 = 粘贴文本到当前表(s文本, out i跳);
                if (i填 == 0)
                {
                    设页脚(i跳 > 0 ? "粘贴区域没有可编辑的空位或内容相同，未修改。" : "剪贴板内容与当前选区相同，未修改。", i跳 > 0);
                    return;
                }
                设页脚("已粘贴 " + i填 + " 个单元格" + (i跳 > 0 ? "（跳过只读/越界 " + i跳 + " 格）" : "")
                    + "；核对后点击「应用到表格」写回 SolidWorks。", false, true);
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

        // ReoGrid 在插入/删除行列、合并/取消合并后，单元格数据虽已更新，但视口/滚动区域与文字绘制缓存可能仍沿用旧布局，
// 表现为文字偏移、留在旧行旧列或漏绘，直到窗口缩放触发重新布局才恢复；这里在结构变化后同步+异步各刷新一次视口。
        static void 调用无参方法(object o对象, string s方法)
        {
            if (o对象 == null) return;
            try
            {
                MethodInfo o方法 = o对象.GetType().GetMethod(s方法, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (o方法 != null && o方法.GetParameters().Length == 0) o方法.Invoke(o对象, null);
            }
            catch { }
        }

        static void 调用带参方法(object o对象, string s方法, params object[] a参数)
        {
            if (o对象 == null) return;
            try
            {
                MethodInfo[] a方法 = o对象.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                int n参数 = a参数 == null ? 0 : a参数.Length;
                for (int i = 0; i < a方法.Length; i++)
                {
                    MethodInfo o方法 = a方法[i];
                    if (o方法.Name != s方法) continue;
                    ParameterInfo[] a形参 = o方法.GetParameters();
                    if (a形参.Length != n参数) continue;
                    bool b匹配 = true;
                    for (int k = 0; k < n参数; k++)
                    {
                        if (a参数[k] == null || a形参[k].ParameterType.IsInstanceOfType(a参数[k])) continue;
                        b匹配 = false; break;
                    }
                    if (!b匹配) continue;
                    try { o方法.Invoke(o对象, a参数); return; }
                    catch { }
                }
            }
            catch { }
        }

        void 刷新网格内部(Worksheet ws)
        {
            try { ReoGrid.UpdateLayout(); } catch { }
            调用无参方法(ws, "UpdateViewportControllBounds");
            调用无参方法(ws, "UpdateViewportController");
            // 插入/删除列后 ReoGrid 的 Cell 文本边界缓存仍记住旧列 X 坐标，必须逐格刷新 Bounds/TextBounds；
            // 否则文字要等到缩放触发整表重新布局才回到正确列位置。
            try
            {
                int i行 = ws.RowCount, i列 = ws.ColumnCount;
                if (i行 > 0 && i列 > 0 && i行 * i列 <= 8000)
                {
                    for (int r = 0; r < i行; r++)
                    {
                        for (int c = 0; c < i列; c++)
                        {
                            Cell 格 = null;
                            try { 格 = ws.GetCell(r, c); } catch { }
                            if (格 == null) continue;
                            调用带参方法(ws, "UpdateCellBounds", 格);
                            调用带参方法(ws, "UpdateCellTextBounds", 格);
                        }
                    }
                }
            }
            catch { }
            try { ws.RequestInvalidate(); } catch { }
            try { ReoGrid.InvalidateVisual(); } catch { }
        }

        void 刷新网格显示(Worksheet ws)
        {
            if (ws == null || ReoGrid == null) return;
            刷新网格内部(ws);
            try
            {
                if (窗 != null)
                {
                    窗.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        刷新网格内部(ws);
                    }), DispatcherPriority.Render);
                }
            }
            catch { }
        }

        void 延迟刷新网格显示(Worksheet ws)
        {
            if (ws == null || 窗 == null) return;
            try
            {
                窗.Dispatcher.BeginInvoke(new Action(delegate { 刷新网格显示(ws); }), DispatcherPriority.Background);
            }
            catch { }
        }

        void 插入行(bool b之后)
        {
            插入行数量(b之后, 1);
        }

        void 插入行数量(bool b之后, int i数量)
        {
            if (!检查可编辑()) return;
            if (i数量 < 1) i数量 = 1;
            if (i数量 > 50) i数量 = 50;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            int i位置 = b之后 ? 选.EndRow + 1 : 选.Row;
            if (选.IsEmpty) i位置 = ws.FocusPos.Row + (b之后 ? 1 : 0);
            i位置 = Math.Max(0, Math.Min(ws.RowCount, i位置));
            try
            {
                ReoGrid.DoAction(ws, new InsertRowsAction(i位置, i数量));
                // 新插入行保持可编辑，并对齐到相邻行样式
                int i对齐行 = i位置 > 0 ? Math.Min(i位置 - 1, ws.RowCount - 1) : Math.Min(i位置 + i数量, ws.RowCount - 1);
                for (int r = i位置; r < i位置 + i数量 && r < ws.RowCount; r++)
                {
                    for (int c = 0; c < ws.ColumnCount; c++)
                    {
                        try
                        {
                            Cell 新格 = 创建取格(ws, r, c); if (新格 != null) 新格.IsReadOnly = false;
                            if (i对齐行 >= 0 && i对齐行 != r)
                            {
                                WorksheetRangeStyle st = ws.GetCellStyles(i对齐行, c);
                                WorksheetRangeStyle 新 = new WorksheetRangeStyle();
                                新.Flag = PlainStyleFlag.AlignAll | PlainStyleFlag.FontAll;
                                新.HAlign = st.HAlign; 新.VAlign = st.VAlign;
                                新.FontName = st.FontName; 新.FontSize = st.FontSize;
                                新.Bold = st.Bold; 新.Italic = st.Italic;
                                新.Underline = st.Underline; 新.Strikethrough = st.Strikethrough;
                                ws.SetRangeStyles(r, c, 1, 1, 新);
                            }
                        }
                        catch { }
                    }
                }
                刷新网格显示(ws);
                更新状态提示();
                设页脚("已在本地插入 " + i数量 + " 行（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("插入行失败：" + ex.Message, true); }
        }

        void 插入列(bool b之后)
        {
            插入列数量(b之后, 1);
        }

        void 插入列数量(bool b之后, int i数量)
        {
            if (!检查可编辑()) return;
            if (i数量 < 1) i数量 = 1;
            if (i数量 > 50) i数量 = 50;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            RangePosition 选 = ws.SelectionRange;
            int i位置 = b之后 ? 选.EndCol + 1 : 选.Col;
            if (选.IsEmpty) i位置 = ws.FocusPos.Col + (b之后 ? 1 : 0);
            i位置 = Math.Max(0, Math.Min(ws.ColumnCount, i位置));
            try
            {
                ReoGrid.DoAction(ws, new InsertColumnsAction(i位置, i数量));
                int i对齐列 = i位置 > 0 ? Math.Min(i位置 - 1, ws.ColumnCount - 1) : Math.Min(i位置 + i数量, ws.ColumnCount - 1);
                for (int c = i位置; c < i位置 + i数量 && c < ws.ColumnCount; c++)
                {
                    for (int r = 0; r < ws.RowCount; r++)
                    {
                        try
                        {
                            Cell 新格 = 创建取格(ws, r, c); if (新格 != null) 新格.IsReadOnly = false;
                            if (i对齐列 >= 0 && i对齐列 != c)
                            {
                                WorksheetRangeStyle st = ws.GetCellStyles(r, i对齐列);
                                WorksheetRangeStyle 新 = new WorksheetRangeStyle();
                                新.Flag = PlainStyleFlag.AlignAll | PlainStyleFlag.FontAll;
                                新.HAlign = st.HAlign; 新.VAlign = st.VAlign;
                                新.FontName = st.FontName; 新.FontSize = st.FontSize;
                                新.Bold = st.Bold; 新.Italic = st.Italic;
                                新.Underline = st.Underline; 新.Strikethrough = st.Strikethrough;
                                ws.SetRangeStyles(r, c, 1, 1, 新);
                            }
                        }
                        catch { }
                    }
                }
                刷新网格显示(ws);
                更新状态提示();
                设页脚("已在本地插入 " + i数量 + " 列（未应用，点击「应用到表格」后一次性写回）。", false);
            }
            catch (Exception ex) { 设页脚("插入列失败：" + ex.Message, true); }
        }

        void 删除选中行()
        {
            if (!检查可编辑()) return;
            Worksheet ws = 当前WS();
            if (ws == null) return;
            try { ws.EndEdit(EndEditReason.NormalFinish); } catch { }
            if (l附加选中行.Count > 0)
            {
                List<int> l多选 = 取多选行集合();
                if (l多选.Count >= ws.RowCount)
                {
                    设页脚("表格至少需要保留 1 行，不能把全部行删除。", true);
                    return;
                }
                if (l多选.Count > 0)
                {
                    try
                    {
                        WorksheetActionGroup 组 = new WorksheetActionGroup();
                        for (int i = l多选.Count - 1; i >= 0; i--) 组.Actions.Add(new RemoveRowsAction(l多选[i], 1));
                        ReoGrid.DoAction(ws, 组);
                        刷新网格显示(ws);
                        更新状态提示();
                        设页脚("已在本地删除 " + l多选.Count + " 行（未应用，点击「应用到表格」后一次性写回）。", false);
                        return;
                    }
                    catch (Exception ex) { 设页脚("删除行失败：" + ex.Message, true); return; }
                }
            }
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
                刷新网格显示(ws);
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
            if (l附加选中列.Count > 0)
            {
                List<int> l多选 = 取多选列集合();
                if (l多选.Count >= ws.ColumnCount)
                {
                    设页脚("表格至少需要保留 1 列，不能把全部列删除。", true);
                    return;
                }
                if (l多选.Count > 0)
                {
                    try
                    {
                        WorksheetActionGroup 组 = new WorksheetActionGroup();
                        for (int i = l多选.Count - 1; i >= 0; i--) 组.Actions.Add(new RemoveColumnsAction(l多选[i], 1));
                        ReoGrid.DoAction(ws, 组);
                        刷新网格显示(ws);
                        更新状态提示();
                        设页脚("已在本地删除 " + l多选.Count + " 列（未应用，点击「应用到表格」后一次性写回）。", false);
                        return;
                    }
                    catch (Exception ex) { 设页脚("删除列失败：" + ex.Message, true); return; }
                }
            }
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
                刷新网格显示(ws);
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
                刷新网格显示(ws);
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
                刷新网格显示(ws);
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
            // 格式预览改了列宽/行高后，按 SW 口径同步检查并增高因换行需要变高的行，预览即最终结果。
            try
            {
                bool b原计算 = b自适应计算中;
                b自适应计算中 = true;
                try
                {
                    List<int> l增高行 = new List<int>();
                    List<ushort> l增高值 = new List<ushort>();
                    收集增高行高(ws, l增高行, l增高值);
                    for (int i = 0; i < l增高行.Count; i++)
                        try { ws.SetRowsHeight(l增高行[i], 1, l增高值[i]); } catch { }
                }
                finally { b自适应计算中 = b原计算; }
            }
            catch { }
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
                    Dp表格写回结果 字 = o宿主.写回字体格式(i索引, 最终);
                    if (字 == null || !字.b成功) throw new Exception(字 == null ? "写回字体宿主没有返回结果。" : 字.s错误);
                    if (字.i修改数 > 0) l摘要.Add("字体 " + 字.i修改数 + " 格");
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
                bool b已校准 = 回读校准当前表(i索引);
                if (!b已校准) { try { 刷新清单(false); } catch { } }
                设页脚(s摘要 + (b已校准 ? " 已回读 SolidWorks 实际行列尺寸和字体校准预览。" : ""), false, true);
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