using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml;
using unvell.ReoGrid;
using unvell.ReoGrid.Events;

namespace DpCostSw
{
    // 工程图表格操作面板（原生表格版）：不复制预览网格，SolidWorks 原生表格就是唯一排版视图。
    // 面板只负责定位、批量结构操作、查找替换、粘贴、行列尺寸与一键整理格式，所有操作直接调用现有写回逻辑。
    public sealed class DpNativeTableWindow : IDisposable
    {
        static Brush 冻结刷(byte r, byte g, byte b)
        {
            SolidColorBrush o刷 = new SolidColorBrush(Color.FromRgb(r, g, b));
            o刷.Freeze();
            return o刷;
        }
        static readonly Brush 刷普通 = 冻结刷(0x7C, 0x8D, 0xA3);
        static readonly Brush 刷成功 = 冻结刷(0x2A, 0x8A, 0x4B);
        static readonly Brush 刷错误 = 冻结刷(0xC9, 0x3E, 0x3E);

        static DpNativeTableWindow o当前实例;

        readonly Dp表格宿主 o宿主;
        readonly Grid 根, EditorHost;
        readonly TextBlock DocTitleText, TableInfoText, RangeHintText, GridHintText, FooterStatusText, FormatSummaryText;
        readonly ComboBox TableCombo;
        readonly Button RefreshButton, CloseButton, MinButton, WinCloseButton;
        readonly Button InsertRowAboveButton, InsertRowBelowButton, DeleteRowButton,
            InsertColLeftButton, InsertColRightButton, DeleteColButton,
            MergeCellsButton, UnmergeCellsButton, PasteButton, ReplaceButton,
            SetRowHeightButton, SetColWidthButton, FitColButton, FitRowButton, FormatButton;
        readonly TextBox StartRowBox, StartColBox, RowCountBox, ColCountBox,
            RowHeightBox, ColWidthBox, LastColWidthBox, FindBox, ReplaceBox;
        readonly CheckBox CaseCheckBox, LockRowCheck, LockColCheck, CenterHCheck, CenterVCheck;
        readonly Window 窗;
        readonly ReoGridControl 编辑表;

        Dp表格清单 o清单;
        Dp表格数据 o当前数据;
        int i当前索引 = -1;
        bool b初始化中 = true;
        bool b执行中 = false;
        bool b挂起选择事件 = false;
        bool b加载网格 = false;
        bool b写回网格 = false;

        public DpNativeTableWindow(Dp表格宿主 o宿主)
        {
            if (System.Threading.Thread.CurrentThread.GetApartmentState() != System.Threading.ApartmentState.STA)
                throw new InvalidOperationException("WPF 表格面板必须在 STA 线程打开。");
            if (o宿主 == null) throw new ArgumentNullException("o宿主");
            this.o宿主 = o宿主;

            根 = 加载界面();
            EditorHost = 查找<Grid>("EditorHost");
            DocTitleText = 查找<TextBlock>("DocTitleText");
            TableInfoText = 查找<TextBlock>("TableInfoText");
            RangeHintText = 查找<TextBlock>("RangeHintText");
            GridHintText = 查找<TextBlock>("GridHintText");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            FormatSummaryText = 查找<TextBlock>("FormatSummaryText");
            TableCombo = 查找<ComboBox>("TableCombo");
            RefreshButton = 查找<Button>("RefreshButton");
            CloseButton = 查找<Button>("CloseButton");
            MinButton = 查找<Button>("MinButton");
            WinCloseButton = 查找<Button>("WinCloseButton");
            InsertRowAboveButton = 查找<Button>("InsertRowAboveButton");
            InsertRowBelowButton = 查找<Button>("InsertRowBelowButton");
            DeleteRowButton = 查找<Button>("DeleteRowButton");
            InsertColLeftButton = 查找<Button>("InsertColLeftButton");
            InsertColRightButton = 查找<Button>("InsertColRightButton");
            DeleteColButton = 查找<Button>("DeleteColButton");
            MergeCellsButton = 查找<Button>("MergeCellsButton");
            UnmergeCellsButton = 查找<Button>("UnmergeCellsButton");
            PasteButton = 查找<Button>("PasteButton");
            ReplaceButton = 查找<Button>("ReplaceButton");
            SetRowHeightButton = 查找<Button>("SetRowHeightButton");
            SetColWidthButton = 查找<Button>("SetColWidthButton");
            FitColButton = 查找<Button>("FitColButton");
            FitRowButton = 查找<Button>("FitRowButton");
            FormatButton = 查找<Button>("FormatButton");
            StartRowBox = 查找<TextBox>("StartRowBox");
            StartColBox = 查找<TextBox>("StartColBox");
            RowCountBox = 查找<TextBox>("RowCountBox");
            ColCountBox = 查找<TextBox>("ColCountBox");
            RowHeightBox = 查找<TextBox>("RowHeightBox");
            ColWidthBox = 查找<TextBox>("ColWidthBox");
            LastColWidthBox = 查找<TextBox>("LastColWidthBox");
            FindBox = 查找<TextBox>("FindBox");
            ReplaceBox = 查找<TextBox>("ReplaceBox");
            CaseCheckBox = 查找<CheckBox>("CaseCheckBox");
            LockRowCheck = 查找<CheckBox>("LockRowCheck");
            LockColCheck = 查找<CheckBox>("LockColCheck");
            CenterHCheck = 查找<CheckBox>("CenterHCheck");
            CenterVCheck = 查找<CheckBox>("CenterVCheck");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("工程图表格面板");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(1320, Math.Max(1080, n工作宽 - 24));
            double n初高 = Math.Min(740, Math.Max(600, n工作高 - 60));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(1080, n初宽);
            窗.MinHeight = Math.Min(600, n初高);
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.CanResize;
            DpWpfWindowChrome.启用缩放(窗);
            窗.AllowsTransparency = false;
            窗.Background = Brushes.White;
            窗.WindowStartupLocation = WindowStartupLocation.Manual;
            窗.Left = Math.Max(SystemParameters.WorkArea.Left, SystemParameters.WorkArea.Right - n初宽 - 24);
            窗.Top = Math.Max(SystemParameters.WorkArea.Top, SystemParameters.WorkArea.Bottom - n初高 - 48);
            窗.ShowInTaskbar = false;
            窗.ShowActivated = true;
            Grid 画布 = new Grid();
            画布.Background = Brushes.White;
            画布.Children.Add(根);
            窗.Content = 画布;
            // 编辑区只做数据录入，排版/行高/合并显示以 SolidWorks 原生表格为准；编辑后用宿主播回原生表格。
            编辑表 = new ReoGridControl();
            编辑表.SheetTabVisible = false;
            编辑表.SheetTabNewButtonVisible = false;
            编辑表.ShowScrollEndSpacing = false;
            编辑表.Background = Brushes.White;
            编辑表.ActionPerformed += 编辑表_ActionPerformed;
            EditorHost.Children.Add(编辑表);
            DpWpfWindowChrome.启用圆角(窗);
            DpCostWindowIcon.应用(窗, 根, "table");
            IntPtr h宿主 = Process.GetCurrentProcess().MainWindowHandle;
            if (h宿主 != IntPtr.Zero)
            {
                new WindowInteropHelper(窗).Owner = h宿主;
            }

            FrameworkElement o标题栏 = 根.FindName("TitleBar") as FrameworkElement;
            if (o标题栏 != null) DpWpfWindowChrome.启用标题栏拖动(窗, o标题栏, null);
            MinButton.Click += delegate { 窗.WindowState = WindowState.Minimized; };
            WinCloseButton.Click += delegate { 窗.Close(); };
            CloseButton.Click += delegate { 窗.Close(); };
            RefreshButton.Click += delegate { 刷新清单(false); };
            TableCombo.SelectionChanged += delegate
            {
                if (b挂起选择事件 || b初始化中 || b执行中) return;
                int i = TableCombo.SelectedIndex;
                if (i >= 0 && i < l表数量()) 载入表格(i, true);
            };

            InsertRowAboveButton.Click += delegate { 插入行(false); };
            InsertRowBelowButton.Click += delegate { 插入行(true); };
            DeleteRowButton.Click += delegate { 删除行(); };
            InsertColLeftButton.Click += delegate { 插入列(false); };
            InsertColRightButton.Click += delegate { 插入列(true); };
            DeleteColButton.Click += delegate { 删除列(); };
            MergeCellsButton.Click += delegate { 合并单元格(); };
            UnmergeCellsButton.Click += delegate { 取消合并(); };
            PasteButton.Click += delegate { 粘贴多格(); };
            ReplaceButton.Click += delegate { 查找替换(); };
            SetRowHeightButton.Click += delegate { 设置选区行高(); };
            SetColWidthButton.Click += delegate { 设置选区列宽(); };
            FitColButton.Click += delegate { 按内容适应列宽(); };
            FitRowButton.Click += delegate { 按内容适应行高(); };
            FormatButton.Click += delegate { 一键整理格式(); };

            TextChangedEventHandler 范围变化 = delegate { if (!b初始化中) 更新范围提示(); };
            StartRowBox.TextChanged += 范围变化;
            StartColBox.TextChanged += 范围变化;
            RowCountBox.TextChanged += 范围变化;
            ColCountBox.TextChanged += 范围变化;

            窗.Loaded += delegate
            {
                try { 刷新清单(true); }
                catch (Exception ex) { 设页脚("读取工程图表格异常：" + ex.Message, true); }
                finally { b初始化中 = false; }
            };
            窗.Closed += delegate
            {
                if (object.ReferenceEquals(o当前实例, this)) o当前实例 = null;
            };
            更新按钮状态();
        }

        public static void 打开或激活(Dp表格宿主 宿主)
        {
            if (o当前实例 != null && o当前实例.窗 != null && o当前实例.窗.IsVisible)
            {
                try { o当前实例.刷新清单(false); o当前实例.窗.Activate(); } catch { }
                return;
            }
            o当前实例 = new DpNativeTableWindow(宿主);
            o当前实例.窗.Show();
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
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfNativeTableWindow.xaml"))
            {
                if (s == null) throw new InvalidOperationException("缺少嵌入资源 WpfNativeTableWindow.xaml。");
                using (XmlReader r = XmlReader.Create(s)) return (Grid)XamlReader.Load(r);
            }
        }

        T 查找<T>(string s名称) where T : class
        {
            object o = 根.FindName(s名称);
            T t = o as T;
            if (t == null) throw new InvalidOperationException("表格面板缺少控件：" + s名称);
            return t;
        }

        int l表数量()
        {
            return o清单 != null && o清单.l表 != null ? o清单.l表.Count : 0;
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

        void 刷新宿主视图()
        {
            try
            {
                MethodInfo mi = o宿主.GetType().GetMethod("刷新视图", BindingFlags.Instance | BindingFlags.Public);
                if (mi != null && mi.GetParameters().Length == 0) mi.Invoke(o宿主, null);
            }
            catch { }
        }

        void 刷新清单(bool 重置选择)
        {
            if (b执行中) return;
            try
            {
                o清单 = o宿主.读取清单();
                if (o清单 == null || !o清单.b成功)
                {
                    o当前数据 = null;
                    i当前索引 = -1;
                    b挂起选择事件 = true;
                    try { TableCombo.Items.Clear(); } finally { b挂起选择事件 = false; }
                    TableInfoText.Text = "读取表格清单失败。";
                    设页脚(o清单 == null ? "读取表格清单失败。" : (o清单.s错误 ?? "读取表格清单失败。"), true);
                    更新按钮状态();
                    return;
                }
                int i旧 = TableCombo.SelectedIndex;
                b挂起选择事件 = true;
                try
                {
                    TableCombo.Items.Clear();
                    for (int i = 0; i < o清单.l表.Count; i++)
                    {
                        Dp表格信息 info = o清单.l表[i];
                        string s = (i + 1) + ". " + info.s类型名 + " · " + info.i行数 + " 行 × " + info.i列数 + " 列 · "
                            + (info.b可批量编辑 ? "可编辑" : "只读");
                        if (!string.IsNullOrEmpty(info.s标题)) s += " · " + info.s标题;
                        TableCombo.Items.Add(s);
                    }
                }
                finally { b挂起选择事件 = false; }
                DocTitleText.Text = string.IsNullOrEmpty(o清单.s文档名) ? "当前工程图" : o清单.s文档名;
                if (l表数量() == 0)
                {
                    o当前数据 = null;
                    i当前索引 = -1;
                    TableInfoText.Text = "当前工程图没有可操作表格。";
                    设页脚("当前工程图没有找到表格。", true);
                    更新按钮状态();
                    更新范围提示();
                    return;
                }
                int i选 = i旧 >= 0 && i旧 < l表数量() ? i旧 : 0;
                b挂起选择事件 = true;
                try { TableCombo.SelectedIndex = i选; } finally { b挂起选择事件 = false; }
                载入表格(i选, 重置选择);
                设页脚("已读取 " + l表数量() + " 个表格；原生表格面板不改排版，只写回数据与格式（不自动保存）。", false);
            }
            catch (Exception ex)
            {
                设页脚("刷新表格清单失败：" + ex.Message, true);
            }
        }

        void 载入表格(int i索引, bool 重置选择)
        {
            if (i索引 < 0 || i索引 >= l表数量()) return;
            try
            {
                Dp表格读取结果 r = o宿主.读取表格(i索引);
                if (r == null || !r.b成功 || r.数据 == null)
                {
                    o当前数据 = null;
                    TableInfoText.Text = "读取表格内容失败。";
                    设页脚(r == null ? "读取表格内容失败。" : (r.s错误 ?? "读取表格内容失败。"), true);
                    更新按钮状态();
                    return;
                }
                i当前索引 = i索引;
                o当前数据 = r.数据;
                if (重置选择)
                {
                    StartRowBox.Text = "1";
                    StartColBox.Text = "1";
                    RowCountBox.Text = "1";
                    ColCountBox.Text = "1";
                }
                else 约束范围输入();
                载入网格();
                更新表格信息();
                更新范围提示();
                更新按钮状态();
            }
            catch (Exception ex)
            {
                设页脚("载入表格失败：" + ex.Message, true);
            }
        }

        void 重新读取当前表()
        {
            if (i当前索引 < 0) return;
            try
            {
                Dp表格读取结果 r = o宿主.读取表格(i当前索引);
                if (r != null && r.b成功 && r.数据 != null)
                {
                    o当前数据 = r.数据;
                    约束范围输入();
                    载入网格();
                    更新表格信息();
                    更新范围提示();
                }
            }
            catch { }
        }

        static ReoGridHorAlign 转水平枚举(int i)
        {
            return i == 1 ? ReoGridHorAlign.Center : (i == 2 ? ReoGridHorAlign.Right : ReoGridHorAlign.Left);
        }

        static ReoGridVerAlign 转垂直枚举(int i)
        {
            return i == 0 ? ReoGridVerAlign.Top : (i == 2 ? ReoGridVerAlign.Bottom : ReoGridVerAlign.Middle);
        }

        void 载入网格()
        {
            if (编辑表 == null) return;
            b加载网格 = true;
            try
            {
                编辑表.Reset();
                Worksheet ws = 编辑表.CurrentWorksheet;
                if (ws == null) return;
                ws.DisableSettings(WorksheetSettings.Edit_AutoFormatCell);
                ws.DisableSettings(WorksheetSettings.Edit_FriendlyPercentInput);
                ws.DisableSettings(WorksheetSettings.Behavior_DoubleClickToFitColumnWidth);
                ws.DisableSettings(WorksheetSettings.Behavior_DoubleClickToFitRowHeight);
                ws.DisableSettings(WorksheetSettings.Edit_AutoExpandRowHeight);
                ws.DisableSettings(WorksheetSettings.Edit_AutoExpandColumnWidth);
                ws.EnableSettings(WorksheetSettings.Edit_DragSelectionToFillSerial);
                ws.DisableSettings(WorksheetSettings.View_ShowPageBreaks);
                if (o当前数据 == null)
                {
                    ws.SetRows(1);
                    ws.SetCols(1);
                    GridHintText.Text = "未加载表格";
                    return;
                }
                int i行 = Math.Max(1, o当前数据.行数);
                int i列 = Math.Max(1, o当前数据.列数);
                ws.SetRows(i行);
                ws.SetCols(i列);
                for (int c = 0; c < i列; c++)
                {
                    double n宽 = c < o当前数据.l列宽mm.Count && o当前数据.l列宽mm[c] > 0 ? o当前数据.l列宽mm[c] : 20.0;
                    int px = (int)Math.Round(n宽 * 96.0 / 25.4);
                    if (px < 54) px = 54;
                    if (px > 170) px = 170;
                    try { ws.SetColumnsWidth(c, 1, (ushort)px); } catch { }
                }
                for (int r = 0; r < i行; r++)
                {
                    double n高 = r < o当前数据.l行高mm.Count && o当前数据.l行高mm[r] > 0 ? o当前数据.l行高mm[r] : 6.0;
                    int px = (int)Math.Round(n高 * 96.0 / 25.4);
                    if (px < 26) px = 26;
                    if (px > 48) px = 48;
                    try { ws.SetRowsHeight(r, 1, (ushort)px); } catch { }
                }
                WorksheetRangeStyle 基础 = new WorksheetRangeStyle();
                基础.Flag = PlainStyleFlag.FontName | PlainStyleFlag.FontSize | PlainStyleFlag.TextColor;
                基础.FontName = "Microsoft YaHei UI";
                基础.FontSize = 10.5f;
                基础.TextColor = new unvell.ReoGrid.Graphics.SolidColor("#000000");
                ws.SetRangeStyles(0, 0, i行, i列, 基础);

                int i可编数 = 0;
                int i首行 = -1, i首列 = -1;
                for (int r = 0; r < i行; r++)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        string s文本 = o当前数据.文本(r, c) ?? "";
                        try { ws.SetCellData(r, c, s文本); }
                        catch { try { ws.SetCellData(r, c, "'" + s文本); } catch { } }
                        bool b可编 = o当前数据.可编辑(r, c);
                        try
                        {
                            Cell 格 = ws.GetCell(r, c);
                            if (格 != null) 格.IsReadOnly = !b可编;
                        }
                        catch { }
                        if (b可编)
                        {
                            i可编数++;
                            if (i首行 < 0) { i首行 = r; i首列 = c; }
                        }
                        try
                        {
                            WorksheetRangeStyle 格样式 = new WorksheetRangeStyle();
                            格样式.Flag = PlainStyleFlag.AlignAll | PlainStyleFlag.TextWrap;
                            格样式.HAlign = 转水平枚举(o当前数据.取水平对齐(r, c));
                            格样式.VAlign = 转垂直枚举(o当前数据.取垂直对齐(r, c));
                            格样式.TextWrapMode = TextWrapMode.WordBreak;
                            ws.SetRangeStyles(r, c, 1, 1, 格样式);
                        }
                        catch { }
                    }
                }
                GridHintText.Text = "可编辑格 " + i可编数 + " 个 · 双击/直接输入 · Ctrl+V 粘贴 · 修改立即写回（不自动保存）";
                if (i首行 >= 0)
                {
                    try
                    {
                        ws.SelectRange(i首行, i首列, 1, 1);
                        ws.FocusPos = new CellPosition(i首行, i首列);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                try { 设页脚("载入编辑区失败：" + ex.Message, true); } catch { }
            }
            finally { b加载网格 = false; }
        }

        List<Dp表格单元格修改> 收集网格修改()
        {
            List<Dp表格单元格修改> l = new List<Dp表格单元格修改>();
            if (o当前数据 == null || 编辑表 == null) return l;
            Worksheet ws = 编辑表.CurrentWorksheet;
            if (ws == null) return l;
            int i行 = Math.Min(ws.RowCount, o当前数据.行数);
            int i列 = Math.Min(ws.ColumnCount, o当前数据.列数);
            for (int r = 0; r < i行; r++)
            {
                for (int c = 0; c < i列; c++)
                {
                    if (!o当前数据.可编辑(r, c)) continue;
                    string s新 = "";
                    try
                    {
                        object o = ws.GetCellData(r, c);
                        s新 = o == null ? "" : Convert.ToString(o, CultureInfo.CurrentCulture);
                    }
                    catch { s新 = ""; }
                    string s旧 = o当前数据.文本(r, c) ?? "";
                    if (s新 == s旧) continue;
                    Dp表格单元格修改 改 = new Dp表格单元格修改();
                    改.i行 = r;
                    改.i列 = c;
                    改.s新文本 = s新;
                    l.Add(改);
                }
            }
            return l;
        }

        void 编辑表_ActionPerformed(object sender, WorkbookActionEventArgs e)
        {
            if (b加载网格 || b写回网格 || b执行中 || o当前数据 == null) return;
            List<Dp表格单元格修改> l修改 = 收集网格修改();
            if (l修改.Count == 0) return;
            int i索引 = i当前索引;
            b写回网格 = true;
            try
            {
                Dp表格写回结果 r = o宿主.写回修改(i索引, l修改);
                if (r == null || !r.b成功)
                {
                    设页脚(r == null ? "写回编辑内容失败。" : (r.s错误 ?? "写回编辑内容失败。"), true);
                    载入网格();
                    return;
                }
                for (int i = 0; i < l修改.Count; i++)
                {
                    Dp表格单元格修改 改 = l修改[i];
                    if (o当前数据.可编辑(改.i行, 改.i列)) o当前数据.设文本(改.i行, 改.i列, 改.s新文本);
                }
                刷新宿主视图();
                更新表格信息();
                更新范围提示();
                设页脚("已写回 " + l修改.Count + " 个单元格修改（不自动保存）", false, true);
            }
            catch (Exception ex)
            {
                设页脚("写回编辑内容失败：" + ex.Message, true);
                载入网格();
            }
            finally { b写回网格 = false; }
        }

        void 更新表格信息()
        {
            if (o当前数据 == null) return;
            Dp表格信息 info = o当前数据.信息;
            string s可 = info != null && info.b可批量编辑 ? "可批量编辑" : "自动表只读";
            string s格 = info != null && info.b可整理格式 ? " · 可整理格式" : "";
            TableInfoText.Text = "表格 " + (i当前索引 + 1) + " · " + (info == null ? "" : info.s类型名) + " · "
                + o当前数据.行数 + " 行 × " + o当前数据.列数 + " 列 · " + s可 + s格;
            FormatSummaryText.Text = "当前行高：" + 尺寸列表(o当前数据.l行高mm) + " mm\n当前列宽：" + 尺寸列表(o当前数据.l列宽mm) + " mm";
        }

        static string 尺寸列表(List<double> l)
        {
            if (l == null || l.Count == 0) return "-";
            List<string> s = new List<string>();
            int i取 = Math.Min(l.Count, 12);
            for (int i = 0; i < i取; i++) s.Add(l[i].ToString("0.##", CultureInfo.InvariantCulture));
            string r = string.Join(" / ", s.ToArray());
            if (l.Count > i取) r += " …";
            return r;
        }

        void 约束范围输入()
        {
            if (o当前数据 == null) return;
            int n;
            if (int.TryParse((StartRowBox.Text ?? "").Trim(), out n) && n > o当前数据.行数) StartRowBox.Text = o当前数据.行数.ToString();
            if (int.TryParse((StartColBox.Text ?? "").Trim(), out n) && n > o当前数据.列数) StartColBox.Text = o当前数据.列数.ToString();
        }

        void 更新范围提示()
        {
            if (o当前数据 == null)
            {
                RangeHintText.Text = "尚未加载表格。";
                return;
            }
            int sr, sc, rn, cn;
            string s错误;
            if (!取范围(false, true, out sr, out sc, out rn, out cn, out s错误))
            {
                RangeHintText.Text = s错误 ?? "范围输入无效。";
                return;
            }
            string s = "当前选区：第 " + (sr + 1) + " 行、第 " + (sc + 1) + " 列起，共 " + rn + " 行 × " + cn + " 列"
                + "（表格 " + o当前数据.行数 + " 行 × " + o当前数据.列数 + " 列）";
            if (sr + rn > o当前数据.行数 || sc + cn > o当前数据.列数) s += "；已按表格边界截取";
            RangeHintText.Text = s;
        }

        void 更新按钮状态()
        {
            bool b有 = o当前数据 != null && !b执行中;
            bool b编 = b有 && o当前数据.信息 != null && o当前数据.信息.b可批量编辑;
            bool b格式 = b有 && o当前数据.信息 != null && (o当前数据.信息.b可整理格式 || o当前数据.信息.b可批量编辑);
            InsertRowAboveButton.IsEnabled = b编;
            InsertRowBelowButton.IsEnabled = b编;
            DeleteRowButton.IsEnabled = b编;
            InsertColLeftButton.IsEnabled = b编;
            InsertColRightButton.IsEnabled = b编;
            DeleteColButton.IsEnabled = b编;
            MergeCellsButton.IsEnabled = b编;
            UnmergeCellsButton.IsEnabled = b编;
            PasteButton.IsEnabled = b编;
            ReplaceButton.IsEnabled = b编;
            SetRowHeightButton.IsEnabled = b格式;
            SetColWidthButton.IsEnabled = b格式;
            FitColButton.IsEnabled = b格式;
            FitRowButton.IsEnabled = b格式;
            FormatButton.IsEnabled = b格式;
            RefreshButton.IsEnabled = !b执行中;
            TableCombo.IsEnabled = !b执行中 && b表数量可切换();
        }

        bool b表数量可切换()
        {
            return o清单 != null && o清单.l表 != null && o清单.l表.Count > 1;
        }

        bool 解析整数框(TextBox box, string 标签, int i最小, int i最大, out int i值, out string s错误)
        {
            i值 = 0;
            s错误 = "";
            string s = (box.Text ?? "").Trim();
            if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.CurrentCulture, out i值))
            {
                s错误 = 标签 + "必须是整数。";
                return false;
            }
            if (i值 < i最小 || i值 > i最大)
            {
                s错误 = 标签 + "需在 " + i最小 + "～" + i最大 + " 之间。";
                return false;
            }
            return true;
        }

        bool 取起点(bool b需要普通表, out int sr, out int sc, out string s错误)
        {
            sr = sc = 0;
            s错误 = "";
            if (o当前数据 == null)
            {
                s错误 = "请先刷新并选择表格。";
                return false;
            }
            if (b需要普通表 && !o当前数据.信息.b可批量编辑)
            {
                s错误 = "当前表格为自动表（只读），仅支持整理格式和调整行列尺寸。";
                return false;
            }
            int r1, c1;
            if (!解析整数框(StartRowBox, "起始行", 1, 100000, out r1, out s错误)) return false;
            if (!解析整数框(StartColBox, "起始列", 1, 100000, out c1, out s错误)) return false;
            if (r1 > o当前数据.行数 || c1 > o当前数据.列数)
            {
                s错误 = "起始行列超出当前表格范围（表格 " + o当前数据.行数 + " 行 × " + o当前数据.列数 + " 列）。";
                return false;
            }
            sr = r1 - 1;
            sc = c1 - 1;
            return true;
        }

        bool 取范围(bool b需要普通表, bool b起点即可, out int sr, out int sc, out int rn, out int cn, out string s错误)
        {
            rn = cn = 1;
            if (!取起点(b需要普通表, out sr, out sc, out s错误)) return false;
            if (b起点即可) return true;
            if (!解析整数框(RowCountBox, "行数", 1, 100000, out rn, out s错误)) return false;
            if (!解析整数框(ColCountBox, "列数", 1, 100000, out cn, out s错误)) return false;
            if (sr + rn > o当前数据.行数) rn = o当前数据.行数 - sr;
            if (sc + cn > o当前数据.列数) cn = o当前数据.列数 - sc;
            if (rn < 1 || cn < 1)
            {
                s错误 = "选区超出当前表格范围。";
                return false;
            }
            return true;
        }

        bool 执行写回(string s动作, Func<Dp表格写回结果> f执行)
        {
            if (b执行中) return false;
            if (o当前数据 == null)
            {
                设页脚("请先刷新并选择表格。", true);
                return false;
            }
            int i索引 = i当前索引;
            b执行中 = true;
            更新按钮状态();
            try
            {
                窗.Cursor = Cursors.Wait;
                Dp表格写回结果 r = f执行();
                if (r == null || !r.b成功)
                {
                    设页脚(r == null ? s动作 + "没有返回结果。" : (r.s错误 ?? s动作 + "失败。"), true);
                    return false;
                }
                刷新宿主视图();
                重新读取当前表();
                string s = string.IsNullOrEmpty(r.s摘要) ? s动作 + "完成。" : r.s摘要;
                设页脚(s + "（不自动保存）", false, true);
                return true;
            }
            catch (Exception ex)
            {
                设页脚(s动作 + "失败：" + ex.Message, true);
                return false;
            }
            finally
            {
                b执行中 = false;
                窗.Cursor = Cursors.Arrow;
                更新按钮状态();
            }
        }

        bool 确保普通表()
        {
            if (o当前数据 == null)
            {
                设页脚("请先刷新并选择表格。", true);
                return false;
            }
            if (o当前数据.信息 == null || !o当前数据.信息.b可批量编辑)
            {
                设页脚("当前表格为自动表（只读），仅支持整理格式和调整行列尺寸。", true);
                return false;
            }
            return true;
        }

        bool 确保可整理格式()
        {
            if (o当前数据 == null)
            {
                设页脚("请先刷新并选择表格。", true);
                return false;
            }
            if (o当前数据.信息 == null || (!o当前数据.信息.b可整理格式 && !o当前数据.信息.b可批量编辑))
            {
                设页脚("当前表格类型不支持整理格式和调整行列尺寸。", true);
                return false;
            }
            return true;
        }

        void 插入行(bool b之后)
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(true, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            if (rn > 50)
            {
                设页脚("一次最多插入 50 行，请把“行数”改为 1～50。", true);
                return;
            }
            int i索引 = i当前索引;
            int i参考 = b之后 ? sr + rn - 1 : sr;
            执行写回("插入行", delegate
            {
                Dp表格写回结果 r = null;
                for (int i = 0; i < rn; i++)
                {
                    r = o宿主.插入行(i索引, i参考, b之后);
                    if (r == null || !r.b成功) return r;
                }
                return new Dp表格写回结果
                {
                    b成功 = true, i修改数 = rn,
                    s摘要 = "已" + (b之后 ? "在下方" : "在上方") + "插入 " + rn + " 行（起始第 " + (sr + 1) + " 行）"
                };
            });
        }

        void 插入列(bool b之后)
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(true, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            if (cn > 50)
            {
                设页脚("一次最多插入 50 列，请把“列数”改为 1～50。", true);
                return;
            }
            int i索引 = i当前索引;
            int i参考 = b之后 ? sc + cn - 1 : sc;
            执行写回("插入列", delegate
            {
                Dp表格写回结果 r = null;
                for (int i = 0; i < cn; i++)
                {
                    r = o宿主.插入列(i索引, i参考, b之后);
                    if (r == null || !r.b成功) return r;
                }
                return new Dp表格写回结果
                {
                    b成功 = true, i修改数 = cn,
                    s摘要 = "已" + (b之后 ? "在右侧" : "在左侧") + "插入 " + cn + " 列（起始第 " + (sc + 1) + " 列）"
                };
            });
        }

        void 删除行()
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(true, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            if (rn >= o当前数据.行数)
            {
                设页脚("表格至少需要保留 1 行，不能删除全部行。", true);
                return;
            }
            int i索引 = i当前索引;
            执行写回("删除行", delegate
            {
                Dp表格写回结果 r = null;
                for (int i = 0; i < rn; i++)
                {
                    r = o宿主.删除行(i索引, sr);
                    if (r == null || !r.b成功) return r;
                }
                return new Dp表格写回结果
                {
                    b成功 = true, i修改数 = rn,
                    s摘要 = "已删除第 " + (sr + 1) + " 行起共 " + rn + " 行"
                };
            });
        }

        void 删除列()
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(true, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            if (cn >= o当前数据.列数)
            {
                设页脚("表格至少需要保留 1 列，不能删除全部列。", true);
                return;
            }
            int i索引 = i当前索引;
            执行写回("删除列", delegate
            {
                Dp表格写回结果 r = null;
                for (int i = 0; i < cn; i++)
                {
                    r = o宿主.删除列(i索引, sc);
                    if (r == null || !r.b成功) return r;
                }
                return new Dp表格写回结果
                {
                    b成功 = true, i修改数 = cn,
                    s摘要 = "已删除第 " + (sc + 1) + " 列起共 " + cn + " 列"
                };
            });
        }

        void 合并单元格()
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(true, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            if (rn <= 1 && cn <= 1)
            {
                设页脚("请把行数或列数设为至少 2，再执行合并。", true);
                return;
            }
            int i索引 = i当前索引;
            执行写回("合并单元格", delegate
            {
                return o宿主.合并单元格(i索引, sr, sr + rn - 1, sc, sc + cn - 1);
            });
        }

        void 取消合并()
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc; string s错误;
            if (!取起点(true, out sr, out sc, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            int i索引 = i当前索引;
            执行写回("取消合并", delegate
            {
                return o宿主.拆分单元格(i索引, sr, sc);
            });
        }

        void 粘贴多格()
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc; string s错误;
            if (!取起点(true, out sr, out sc, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            string s文本 = "";
            try
            {
                if (Clipboard.ContainsText()) s文本 = Clipboard.GetText() ?? "";
            }
            catch (Exception ex)
            {
                设页脚("读取剪贴板失败：" + ex.Message, true);
                return;
            }
            if (string.IsNullOrEmpty(s文本))
            {
                设页脚("剪贴板没有文本。请先从 Excel/WPS 复制多格内容。", true);
                return;
            }
            粘贴文本(s文本);
        }

        internal void 粘贴文本(string s文本)
        {
            if (!确保普通表() || b执行中) return;
            int sr, sc; string s错误;
            if (!取起点(true, out sr, out sc, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            List<List<string>> l矩阵;
            try { l矩阵 = DpTableCore.解析剪贴板表格(s文本); }
            catch (Exception ex)
            {
                设页脚("解析剪贴板失败：" + ex.Message, true);
                return;
            }
            if (l矩阵 == null || l矩阵.Count == 0)
            {
                设页脚("剪贴板内容为空或无法解析为表格。", true);
                return;
            }
            Dp表格数据 原 = o当前数据;
            Dp表格数据 目标 = DpTableCore.克隆(原);
            int i跳过 = 0;
            int n = DpTableCore.应用粘贴(目标, sr, sc, l矩阵, out i跳过);
            if (n <= 0)
            {
                设页脚("粘贴区域与可编辑单元格没有交集，未修改。", true);
                return;
            }
            List<Dp表格单元格修改> l修改 = DpTableCore.收集修改(原, 目标);
            if (l修改.Count == 0)
            {
                设页脚("剪贴板内容与当前单元格相同，无需写回。", false);
                return;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("粘贴", delegate { return o宿主.写回修改(i索引, l修改); });
            if (b成)
                设页脚("已从第 " + (sr + 1) + " 行第 " + (sc + 1) + " 列粘贴 " + n + " 格"
                    + (i跳过 > 0 ? "，跳过 " + i跳过 + " 格（只读/越界）" : "") + "（不自动保存）", false, true);
        }

        void 查找替换()
        {
            if (!确保普通表() || b执行中) return;
            string s查找 = (FindBox.Text ?? "").Trim();
            if (s查找.Length == 0)
            {
                设页脚("请输入要查找的文字。", true);
                try { FindBox.Focus(); } catch { }
                return;
            }
            string s替换 = ReplaceBox.Text ?? "";
            bool b区分 = CaseCheckBox.IsChecked == true;
            Dp表格数据 原 = o当前数据;
            Dp表格数据 目标 = DpTableCore.克隆(原);
            int n = DpTableCore.应用查找替换(目标, s查找, s替换, b区分);
            if (n <= 0)
            {
                设页脚("没有匹配的可编辑单元格。", false);
                return;
            }
            List<Dp表格单元格修改> l修改 = DpTableCore.收集修改(原, 目标);
            if (l修改.Count == 0)
            {
                设页脚("没有需要写回的变化。", false);
                return;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("替换", delegate { return o宿主.写回修改(i索引, l修改); });
            if (b成) 设页脚("已替换 " + n + " 个单元格（不自动保存）", false, true);
        }

        bool 解析尺寸框(TextBox box, string s标签, out bool b设, out double n毫米, out string s错误)
        {
            b设 = false;
            n毫米 = 0;
            s错误 = "";
            string s = (box.Text ?? "").Trim();
            if (s.Length == 0) return true;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out n毫米)
                && !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n毫米))
            {
                s错误 = s标签 + "不是有效数字。";
                return false;
            }
            if (double.IsNaN(n毫米) || double.IsInfinity(n毫米) || n毫米 <= 0)
            {
                s错误 = s标签 + "必须大于 0。";
                return false;
            }
            b设 = true;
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
            if (!解析尺寸框(RowHeightBox, "行高", out o.b设置行高, out o.n行高mm, out s错误)) return null;
            if (!解析尺寸框(ColWidthBox, "列宽", out o.b设置列宽, out o.n列宽mm, out s错误)) return null;
            if (!解析尺寸框(LastColWidthBox, "末列宽", out o.b设置末列宽, out o.n末列宽mm, out s错误)) return null;
            if (!DpTableCore.校验格式选项(o, out s错误)) return null;
            return o;
        }

        void 一键整理格式()
        {
            if (!确保可整理格式() || b执行中) return;
            string s错误;
            Dp表格格式选项 选项 = 读取格式选项(out s错误);
            if (选项 == null)
            {
                FormatSummaryText.Text = s错误 ?? "";
                设页脚(string.IsNullOrEmpty(s错误) ? "格式参数无效。" : s错误, true);
                return;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("整理格式", delegate { return o宿主.整理格式(i索引, 选项); });
            if (b成) FormatSummaryText.Text = "最近整理：" + DpTableCore.格式摘要(选项);
        }

        void 设置选区行高()
        {
            if (!确保可整理格式() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(false, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            bool b设; double n毫米;
            if (!解析尺寸框(RowHeightBox, "行高", out b设, out n毫米, out s错误) || !b设)
            {
                设页脚(string.IsNullOrEmpty(s错误) ? "请先在“行高 (mm)”填写目标值。" : s错误, true);
                return;
            }
            if (n毫米 < 0.1 || n毫米 > 500)
            {
                设页脚("行高需在 0.1～500 mm 之间。", true);
                return;
            }
            Dp表格数据 数据 = o当前数据;
            Dp表格尺寸调整 调整 = 创建尺寸调整(数据);
            for (int r = sr; r < sr + rn && r < 数据.行数; r++)
            {
                调整.l行高mm[r] = n毫米;
                调整.l改行高[r] = true;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("设置选区行高", delegate { return o宿主.设置行列尺寸(i索引, 调整); });
            if (b成)
                设页脚("已设置选区行高：第 " + (sr + 1) + " 行起共 " + rn + " 行，行高 "
                    + n毫米.ToString("0.##", CultureInfo.InvariantCulture) + " mm（不自动保存）", false, true);
        }

        void 设置选区列宽()
        {
            if (!确保可整理格式() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(false, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            bool b设; double n毫米;
            if (!解析尺寸框(ColWidthBox, "列宽", out b设, out n毫米, out s错误) || !b设)
            {
                设页脚(string.IsNullOrEmpty(s错误) ? "请先在“列宽 (mm)”填写目标值。" : s错误, true);
                return;
            }
            if (n毫米 < 0.1 || n毫米 > 2000)
            {
                设页脚("列宽需在 0.1～2000 mm 之间。", true);
                return;
            }
            Dp表格数据 数据 = o当前数据;
            Dp表格尺寸调整 调整 = 创建尺寸调整(数据);
            for (int c = sc; c < sc + cn && c < 数据.列数; c++)
            {
                调整.l列宽mm[c] = n毫米;
                调整.l改列宽[c] = true;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("设置选区列宽", delegate { return o宿主.设置行列尺寸(i索引, 调整); });
            if (b成)
                设页脚("已设置选区列宽：第 " + (sc + 1) + " 列起共 " + cn + " 列，列宽 "
                    + n毫米.ToString("0.##", CultureInfo.InvariantCulture) + " mm（不自动保存）", false, true);
        }

        static Dp表格尺寸调整 创建尺寸调整(Dp表格数据 数据)
        {
            Dp表格尺寸调整 调 = new Dp表格尺寸调整();
            for (int r = 0; r < 数据.行数; r++)
            {
                double h = r < 数据.l行高mm.Count && 数据.l行高mm[r] > 0 ? 数据.l行高mm[r] : 6.0;
                调.l行高mm.Add(h);
                调.l改行高.Add(false);
            }
            for (int c = 0; c < 数据.列数; c++)
            {
                double w = c < 数据.l列宽mm.Count && 数据.l列宽mm[c] > 0 ? 数据.l列宽mm[c] : 20.0;
                调.l列宽mm.Add(w);
                调.l改列宽.Add(false);
            }
            return 调;
        }

        void 按内容适应列宽()
        {
            if (!确保可整理格式() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(false, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            Dp表格数据 数据 = o当前数据;
            Dp表格尺寸调整 调整 = 创建尺寸调整(数据);
            int i改 = 0;
            for (int c = sc; c < sc + cn && c < 数据.列数; c++)
            {
                double n宽 = 建议列宽mm(数据, c);
                if (n宽 > 0)
                {
                    调整.l列宽mm[c] = n宽;
                    调整.l改列宽[c] = true;
                    i改++;
                }
            }
            if (i改 == 0)
            {
                设页脚("所选列没有可测量的文字。", false);
                return;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("适应列宽", delegate { return o宿主.设置行列尺寸(i索引, 调整); });
            if (b成) 设页脚("适应列宽完成：已按内容调整 " + i改 + " 列（SolidWorks 会按换行重排行高；不自动保存）", false, true);
        }

        void 按内容适应行高()
        {
            if (!确保可整理格式() || b执行中) return;
            int sr, sc, rn, cn; string s错误;
            if (!取范围(false, false, out sr, out sc, out rn, out cn, out s错误))
            {
                设页脚(s错误, true);
                return;
            }
            Dp表格数据 数据 = o当前数据;
            Dp表格尺寸调整 调整 = 创建尺寸调整(数据);
            Dictionary<string, double> o字宽缓存 = new Dictionary<string, double>();
            int i改 = 0;
            for (int r = sr; r < sr + rn && r < 数据.行数; r++)
            {
                double n高 = 建议行高mm(数据, r, o字宽缓存);
                if (n高 > 0)
                {
                    调整.l行高mm[r] = n高;
                    调整.l改行高[r] = true;
                    i改++;
                }
            }
            if (i改 == 0)
            {
                设页脚("所选行没有可测量的文字（或跨多行合并单元格已跳过）。", false);
                return;
            }
            int i索引 = i当前索引;
            bool b成 = 执行写回("适应行高", delegate { return o宿主.设置行列尺寸(i索引, 调整); });
            if (b成) 设页脚("适应行高完成：已按内容调整 " + i改 + " 行（不自动保存）", false, true);
        }

        static Dp表格合并区域 取合并区域(Dp表格数据 数据, int r, int c)
        {
            if (数据 == null || 数据.l合并 == null) return null;
            for (int i = 0; i < 数据.l合并.Count; i++)
            {
                Dp表格合并区域 区 = 数据.l合并[i];
                if (区 == null) continue;
                if (r >= 区.i起始行 && r <= 区.i结束行 && c >= 区.i起始列 && c <= 区.i结束列) return 区;
            }
            return null;
        }

        static Dp表格字体 取单元格字体(Dp表格数据 数据, int r, int c)
        {
            try
            {
                Dp表格字体 f = 数据.取字体(r, c);
                return f ?? new Dp表格字体();
            }
            catch { return new Dp表格字体(); }
        }

        static double 建议列宽mm(Dp表格数据 数据, int c)
        {
            double n最大 = 0;
            for (int r = 0; r < 数据.行数; r++)
            {
                Dp表格合并区域 区 = 取合并区域(数据, r, c);
                if (区 != null && 区.i起始列 != c) continue;
                if (区 != null && 区.i结束列 > 区.i起始列) continue; // 横向合并单元格不参与单列宽度
                string s = 数据.文本(r, c);
                if (string.IsNullOrEmpty(s)) continue;
                Dp表格字体 f = 取单元格字体(数据, r, c);
                double w = 测量文本宽mm(s, f);
                if (w > n最大) n最大 = w;
            }
            if (n最大 <= 0) return 0;
            double n结果 = Math.Ceiling((n最大 + 2.2) * 10.0) / 10.0;
            if (n结果 < 3.0) n结果 = 3.0;
            if (n结果 > 2000.0) n结果 = 2000.0;
            return n结果;
        }

        static double 测量文本宽mm(string s, Dp表格字体 f)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            double nPt = f != null && f.n字号pt > 0.1 && f.n字号pt < 500 ? f.n字号pt : 10.5;
            string s字体 = f != null && !string.IsNullOrWhiteSpace(f.s字体名) ? f.s字体名.Trim() : "Microsoft YaHei UI";
            FontStyle fs = f != null && f.b斜体 ? FontStyles.Italic : FontStyles.Normal;
            FontWeight fw = f != null && f.b粗体 ? FontWeights.Bold : FontWeights.Normal;
            Typeface tf = new Typeface(new FontFamily(s字体), fs, fw, FontStretches.Normal);
            double n最大 = 0;
            string[] l段 = s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < l段.Length; i++)
            {
                try
                {
                    FormattedText ft = new FormattedText(l段[i], CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight, tf, nPt * 96.0 / 72.0, Brushes.Black, 1.0);
                    double w = ft.WidthIncludingTrailingWhitespace * 25.4 / 96.0;
                    if (w > n最大) n最大 = w;
                }
                catch
                {
                    double w = 0;
                    for (int k = 0; k < l段[i].Length; k++)
                        w += (l段[i][k] > 0x2E80 ? 1.0 : 0.55) * nPt * 96.0 / 72.0;
                    w = w * 25.4 / 96.0;
                    if (w > n最大) n最大 = w;
                }
            }
            return n最大;
        }

        static double 建议行高mm(Dp表格数据 数据, int r, Dictionary<string, double> o字宽缓存)
        {
            int i最高 = 0;
            for (int c = 0; c < 数据.列数; c++)
            {
                Dp表格合并区域 区 = 取合并区域(数据, r, c);
                if (区 != null)
                {
                    if (区.i结束行 > 区.i起始行) return 0; // 跨多行合并保持原行高
                    if (区.i起始行 != r) continue;
                }
                int i列起 = 区 != null ? 区.i起始列 : c;
                int i列止 = 区 != null ? Math.Min(数据.列数 - 1, 区.i结束列) : c;
                int i需 = 估算单元格文字高度px(数据, r, c, i列起, i列止, o字宽缓存);
                if (i需 > i最高) i最高 = i需;
            }
            if (i最高 <= 0) return 0;
            if (i最高 < 10) i最高 = 10;
            double n毫米 = Math.Ceiling(i最高 * 25.4 / 96.0 * 10.0) / 10.0;
            if (n毫米 < 3.6) n毫米 = 3.6;
            if (n毫米 > 500.0) n毫米 = 500.0;
            return n毫米;
        }

        static int 估算单元格文字高度px(Dp表格数据 数据, int r, int c, int i列起, int i列止, Dictionary<string, double> o字宽缓存)
        {
            string s = 数据.文本(r, c);
            if (string.IsNullOrEmpty(s)) return 0;
            Dp表格字体 f = 取单元格字体(数据, r, c);
            double nPt = f.n字号pt > 0.1 && f.n字号pt < 500 ? f.n字号pt : 10.5;
            double nDip = nPt * 96.0 / 72.0;
            string s字体 = string.IsNullOrWhiteSpace(f.s字体名) ? "Microsoft YaHei UI" : f.s字体名.Trim();
            FontStyle fs = f.b斜体 ? FontStyles.Italic : FontStyles.Normal;
            FontWeight fw = f.b粗体 ? FontWeights.Bold : FontWeights.Normal;
            Typeface tf = new Typeface(new FontFamily(s字体), fs, fw, FontStretches.Normal);
            double n宽 = 0;
            for (int c2 = i列起; c2 <= i列止 && c2 < 数据.列数; c2++)
            {
                double wmm = c2 < 数据.l列宽mm.Count && 数据.l列宽mm[c2] > 0 ? 数据.l列宽mm[c2] : 20.0;
                n宽 += wmm * 96.0 / 25.4;
            }
            n宽 -= 5.0;
            if (n宽 < 4.0) n宽 = 4.0;
            string s样式键 = s字体 + "|" + (f.b粗体 ? "B" : "N") + (f.b斜体 ? "I" : "R")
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

        // 测试入口
        internal ReoTablePanelTestApi 测试接口 { get { return new ReoTablePanelTestApi(this); } }
        internal Window 测试窗口 { get { return 窗; } }
        internal Grid 测试根 { get { return 根; } }
        internal Dp表格数据 测试当前数据 { get { return o当前数据; } }
        internal int 测试当前索引 { get { return i当前索引; } }
        internal ReoGridControl 测试编辑控件 { get { return 编辑表; } }
    }

    // 仅供烟测读取面板状态，避免测试代码直接依赖私有字段。
    internal sealed class ReoTablePanelTestApi
    {
        readonly DpNativeTableWindow o窗;
        internal ReoTablePanelTestApi(DpNativeTableWindow 窗) { o窗 = 窗; }
        internal Window Window { get { return o窗.测试窗口; } }
        internal Grid Root { get { return o窗.测试根; } }
        internal Dp表格数据 当前数据 { get { return o窗.测试当前数据; } }
        internal int 当前索引 { get { return o窗.测试当前索引; } }
        internal ReoGridControl 编辑控件 { get { return o窗.测试编辑控件; } }
        internal void 粘贴文本(string s文本) { o窗.粘贴文本(s文本); }
    }
}
