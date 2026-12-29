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
    // 工程图表格批量编辑窗口：列出当前工程图里的表格，普通表格可在 Excel 式网格中批量编辑并写回，
    // 普通表格/材料明细表支持一键整理行高列宽、锁定行列并统一对齐；不自动保存图纸。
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

        readonly Dp表格宿主 o宿主;
        readonly Window 窗;
        readonly Grid 根;
        readonly TextBlock DocTitleText, TableInfoText, GridHintText, FooterStatusText, FormatSummaryText;
        readonly ComboBox TableCombo;
        readonly Button RefreshButton, ReplaceButton, PasteButton, RevertButton, FormatButton, ApplyButton, CloseButton,
            MinButton, WinCloseButton;
        readonly Button InsertRowAboveButton, InsertRowBelowButton, InsertColLeftButton, InsertColRightButton,
            MergeCellsButton, UnmergeCellsButton;
        readonly TextBox FindBox, ReplaceBox, RowHeightBox, ColWidthBox, LastColWidthBox;
        readonly CheckBox CaseCheckBox, LockRowCheck, LockColCheck, CenterHCheck, CenterVCheck;
        readonly DataGrid TableGrid;

        readonly List<Dp表格信息> l表 = new List<Dp表格信息>();
        Dp表格清单 o清单 = new Dp表格清单();
        Dp表格数据 o原始数据;
        Dp表格数据 o工作数据;
        DataTable o表;
        bool b初始化中 = true;
        bool b执行中 = false;

        public DpWpfTableWindow(Dp表格宿主 o宿主)
        {
            if (System.Threading.Thread.CurrentThread.GetApartmentState() != System.Threading.ApartmentState.STA)
                throw new InvalidOperationException("WPF 工程图表格窗必须在 STA 线程打开。");
            if (o宿主 == null) throw new ArgumentNullException("o宿主");
            this.o宿主 = o宿主;

            根 = 加载界面();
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
            RefreshButton.Click += delegate { 刷新清单(true); };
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
            TableGrid.BeginningEdit += delegate(object o发送者, DataGridBeginningEditEventArgs e)
            {
                if (b执行中 || o工作数据 == null || !表可编辑(o工作数据.信息))
                {
                    e.Cancel = true;
                    return;
                }
                int r = e.Row == null ? -1 : e.Row.GetIndex();
                int c = e.Column == null ? -1 : TableGrid.Columns.IndexOf(e.Column);
                if (r < 0 || c < 0 || !o工作数据.可编辑(r, c)) e.Cancel = true;
            };
            TableGrid.CellEditEnding += delegate
            {
                窗.Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (b执行中 || b初始化中) return;
                        if (TableGrid.CommitEdit(DataGridEditingUnit.Cell, true)) TableGrid.CommitEdit(DataGridEditingUnit.Row, true);
                        同步网格到工作数据();
                        更新网格提示();
                    }
                    catch { }
                }), DispatcherPriority.Background);
            };
            TableGrid.PreviewKeyDown += delegate(object o发送者, KeyEventArgs e)
            {
                if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    e.Handled = true;
                    粘贴剪贴板();
                }
            };
            TableGrid.LoadingRow += delegate(object o发送者, DataGridRowEventArgs e)
            {
                try { e.Row.Header = (e.Row.GetIndex() + 1).ToString(); } catch { }
            };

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
                o工作数据 = null;
                o表 = null;
                TableGrid.ItemsSource = null;
                TableGrid.Columns.Clear();
                if (o清单 == null) o清单 = new Dp表格清单();
                string s文档 = string.IsNullOrEmpty(o清单.s文档名) ? "工程图表格" : o清单.s文档名;
                DocTitleText.Text = s文档;
                DocTitleText.ToolTip = s文档;
                if (!o清单.b成功)
                {
                    TableInfoText.Text = "";
                    GridHintText.Text = "";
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
                    禁用全部操作();
                    SetFormatInputsEnabled(false);
                    设页脚("当前工程图里没有找到表格。", true);
                    return;
                }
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
            if (i当前 >= 0 && i当前 < l表.Count) 载入表格(i当前, true);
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
            绑定网格();
            if (提示) 设页脚("已重新读取当前表格，未应用的修改已撤销。", false);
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
                TableGrid.ItemsSource = null;
                TableGrid.Columns.Clear();
                禁用全部操作();
                SetFormatInputsEnabled(false);
                设页脚(s, true);
                return;
            }
            o原始数据 = 读.数据;
            o工作数据 = DpTableCore.克隆(o原始数据);
            绑定网格();
            if (显示状态)
                设页脚("已读取「" + 信息.s名称 + "」；" + (表可编辑(信息)
                    ? "可编辑单元格，修改后点击「应用到表格」。"
                    : "自动生成表格只读，仅支持「一键整理格式」。"), false);
        }

        void 绑定网格()
        {
            if (o工作数据 == null)
            {
                TableGrid.ItemsSource = null;
                TableGrid.Columns.Clear();
                return;
            }
            int i行 = o工作数据.行数;
            int i列 = o工作数据.列数;
            o表 = new DataTable();
            for (int c = 0; c < i列; c++) o表.Columns.Add("C" + c, typeof(string));
            for (int r = 0; r < i行; r++)
            {
                DataRow 行 = o表.NewRow();
                for (int c = 0; c < i列; c++) 行["C" + c] = o工作数据.文本(r, c);
                o表.Rows.Add(行);
            }
            TableGrid.Columns.Clear();
            for (int c = 0; c < i列; c++)
            {
                DataGridTextColumn 列 = new DataGridTextColumn();
                列.Header = "列 " + (c + 1);
                列.Width = new DataGridLength(120);
                列.MinWidth = 54;
                Binding 绑 = new Binding("[" + "C" + c + "]");
                绑.Mode = BindingMode.TwoWay;
                绑.UpdateSourceTrigger = UpdateSourceTrigger.LostFocus;
                列.Binding = 绑;
                TableGrid.Columns.Add(列);
            }
            TableGrid.IsReadOnly = !表可编辑(o工作数据.信息);
            TableGrid.ItemsSource = o表.DefaultView;
            bool b编 = 表可编辑(o工作数据.信息);
            FindBox.IsEnabled = b编;
            ReplaceBox.IsEnabled = b编;
            CaseCheckBox.IsEnabled = b编;
            ReplaceButton.IsEnabled = b编;
            PasteButton.IsEnabled = b编;
            RevertButton.IsEnabled = true;
            ApplyButton.IsEnabled = b编;
            设置结构按钮可用(b编);
            SetFormatInputsEnabled(表可整理格式(o工作数据.信息));
            更新网格提示();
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
            设置结构按钮可用(false);
            TableCombo.IsEnabled = l表.Count > 0;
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
                int n = DpTableCore.统计差异(o原始数据, o工作数据);
                s += n > 0 ? " · 已修改 " + n + " 格（未写回）" : " · 未修改";
            }
            GridHintText.Text = s;
            GridHintText.ToolTip = s;
        }

        bool 提交网格编辑()
        {
            try
            {
                if (TableGrid != null && o表 != null)
                {
                    TableGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    TableGrid.CommitEdit(DataGridEditingUnit.Row, true);
                }
                return true;
            }
            catch { return false; }
        }

        void 同步网格到工作数据()
        {
            if (o工作数据 == null || o表 == null) return;
            for (int r = 0; r < o工作数据.行数 && r < o表.Rows.Count; r++)
            {
                for (int c = 0; c < o工作数据.列数; c++)
                {
                    object o值 = o表.Rows[r]["C" + c];
                    o工作数据.设文本(r, c, o值 == null ? "" : o值.ToString());
                }
            }
        }

        void 同步工作数据到网格()
        {
            if (o工作数据 == null || o表 == null) return;
            for (int r = 0; r < o工作数据.行数 && r < o表.Rows.Count; r++)
                for (int c = 0; c < o工作数据.列数; c++)
                    o表.Rows[r]["C" + c] = o工作数据.文本(r, c);
            更新网格提示();
        }

        void 执行查找替换()
        {
            if (b执行中 || o工作数据 == null || !表可编辑(o工作数据.信息)) return;
            提交网格编辑();
            同步网格到工作数据();
            string s查找 = FindBox.Text ?? "";
            if (s查找.Length == 0)
            {
                设页脚("请输入要查找的文字。", true);
                try { FindBox.Focus(); } catch { }
                return;
            }
            int n = DpTableCore.应用查找替换(o工作数据, s查找, ReplaceBox.Text ?? "", CaseCheckBox.IsChecked == true);
            同步工作数据到网格();
            if (n > 0) 设页脚("已替换 " + n + " 个单元格，核对后点击「应用到表格」。", false, true);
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
            提交网格编辑();
            同步网格到工作数据();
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
            if (!表可整理格式(o工作数据.信息))
            {
                设页脚("当前表格类型不支持一键整理格式（仅普通表格与材料明细表）。", true);
                return;
            }
            string s错误;
            Dp表格格式选项 选项 = 读取格式选项(out s错误);
            FormatSummaryText.Text = 选项 == null ? (s错误 ?? "") : DpTableCore.格式摘要(选项);
            if (选项 == null)
            {
                设页脚(string.IsNullOrEmpty(s错误) ? "格式参数无效。" : s错误, true);
                return;
            }
            int i表索引 = o工作数据.信息.i索引;
            b执行中 = true;
            SetFormatInputsEnabled(false);
            设置结构按钮可用(false);
            ApplyButton.IsEnabled = false;
            RefreshButton.IsEnabled = false;
            设页脚("正在整理格式，请稍候…", false);
            try
            {
                提交网格编辑();
                同步网格到工作数据();
                Dp表格写回结果 结 = o宿主.整理格式(i表索引, 选项);
                if (结 == null)
                {
                    设页脚("整理格式失败：宿主没有返回结果。", true);
                    return;
                }
                if (结.b成功)
                {
                    重新载入当前表(false);
                    FormatSummaryText.Text = 结.s摘要;
                    设页脚(结.s摘要, false, true);
                }
                else
                {
                    设页脚(string.IsNullOrEmpty(结.s错误) ? "整理格式失败。" : 结.s错误, true);
                }
            }
            catch (Exception ex)
            {
                设页脚("整理格式异常：" + ex.Message, true);
            }
            finally
            {
                b执行中 = false;
                RefreshButton.IsEnabled = true;
                if (o工作数据 != null) SetFormatInputsEnabled(表可整理格式(o工作数据.信息));
                if (o工作数据 != null)
                {
                    bool b编2 = 表可编辑(o工作数据.信息);
                    ApplyButton.IsEnabled = b编2;
                    设置结构按钮可用(b编2);
                }
            }
        }

        void 应用修改()
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息))
            {
                设页脚("当前表格为只读（自动生成），不能批量写回。", true);
                return;
            }
            提交网格编辑();
            同步网格到工作数据();
            List<Dp表格单元格修改> l改 = DpTableCore.收集修改(o原始数据, o工作数据);
            if (l改.Count == 0)
            {
                设页脚("没有需要写回的修改。", false);
                return;
            }
            int i表索引 = o工作数据.信息.i索引;
            b执行中 = true;
            ApplyButton.IsEnabled = false;
            FormatButton.IsEnabled = false;
            RefreshButton.IsEnabled = false;
            ReplaceButton.IsEnabled = false;
            PasteButton.IsEnabled = false;
            设置结构按钮可用(false);
            设页脚("正在写回表格，请稍候…", false);
            try
            {
                Dp表格写回结果 结 = o宿主.写回修改(i表索引, l改);
                if (结 == null)
                {
                    设页脚("写回失败：宿主没有返回结果。", true);
                    return;
                }
                if (结.b成功)
                {
                    for (int r = 0; r < o原始数据.行数; r++)
                        for (int c = 0; c < o原始数据.列数; c++)
                            o原始数据.设文本(r, c, o工作数据.文本(r, c));
                    更新网格提示();
                    设页脚(string.IsNullOrEmpty(结.s摘要) ? "已写回 " + l改.Count + " 个单元格（不自动保存）。" : 结.s摘要, false, true);
                }
                else
                {
                    设页脚(string.IsNullOrEmpty(结.s错误) ? "写回表格失败。" : 结.s错误, true);
                }
            }
            catch (Exception ex)
            {
                设页脚("写回表格异常：" + ex.Message, true);
            }
            finally
            {
                b执行中 = false;
                RefreshButton.IsEnabled = true;
                if (o工作数据 != null)
                {
                    bool b编 = 表可编辑(o工作数据.信息);
                    FindBox.IsEnabled = b编;
                    ReplaceBox.IsEnabled = b编;
                    CaseCheckBox.IsEnabled = b编;
                    ReplaceButton.IsEnabled = b编;
                    PasteButton.IsEnabled = b编;
                    ApplyButton.IsEnabled = b编;
                    SetFormatInputsEnabled(表可整理格式(o工作数据.信息));
                    设置结构按钮可用(b编);
                }
            }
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

        bool 准备结构操作()
        {
            提交网格编辑();
            同步网格到工作数据();
            if (o原始数据 == null || o工作数据 == null) return false;
            List<Dp表格单元格修改> l改 = DpTableCore.收集修改(o原始数据, o工作数据);
            if (l改.Count == 0) return true;
            Dp表格写回结果 结 = o宿主.写回修改(o工作数据.信息.i索引, l改);
            if (结 == null || !结.b成功)
            {
                设页脚(结 == null ? "结构操作前写回未保存修改失败。" : 结.s错误, true);
                return false;
            }
            for (int r = 0; r < o原始数据.行数; r++)
                for (int c = 0; c < o原始数据.列数; c++)
                    o原始数据.设文本(r, c, o工作数据.文本(r, c));
            更新网格提示();
            return true;
        }

        void 执行结构操作(Dp表格写回结果 结)
        {
            if (结 == null)
            {
                设页脚("结构操作失败：宿主没有返回结果。", true);
                return;
            }
            if (结.b成功)
            {
                b执行中 = false;
                刷新清单(false);
                设页脚(string.IsNullOrEmpty(结.s摘要) ? "结构操作完成。" : 结.s摘要, false, true);
            }
            else
            {
                设页脚(string.IsNullOrEmpty(结.s错误) ? "结构操作失败。" : 结.s错误, true);
            }
        }

        void 恢复编辑按钮状态()
        {
            b执行中 = false;
            RefreshButton.IsEnabled = true;
            if (o工作数据 == null) return;
            bool b编 = 表可编辑(o工作数据.信息);
            FindBox.IsEnabled = b编; ReplaceBox.IsEnabled = b编; CaseCheckBox.IsEnabled = b编;
            ReplaceButton.IsEnabled = b编; PasteButton.IsEnabled = b编; ApplyButton.IsEnabled = b编;
            设置结构按钮可用(b编);
            SetFormatInputsEnabled(表可整理格式(o工作数据.信息));
        }

        void 开始结构操作UI()
        {
            b执行中 = true;
            设置结构按钮可用(false); ApplyButton.IsEnabled = false; FormatButton.IsEnabled = false; RefreshButton.IsEnabled = false;
            ReplaceButton.IsEnabled = false; PasteButton.IsEnabled = false;
        }

        void 插入行(bool b之后)
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能插入行。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中一行或一个单元格，再插入行。", true); return; }
            int i表索引 = o工作数据.信息.i索引;
            int i参考行 = b之后 ? r2 : r1;
            开始结构操作UI();
            设页脚("正在插入行，请稍候…", false);
            try
            {
                if (!准备结构操作()) return;
                Dp表格写回结果 结 = o宿主.插入行(i表索引, i参考行, b之后);
                执行结构操作(结);
            }
            catch (Exception ex) { 设页脚("插入行异常：" + ex.Message, true); }
            finally { 恢复编辑按钮状态(); }
        }

        void 插入列(bool b之后)
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能插入列。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中一列或一个单元格，再插入列。", true); return; }
            int i表索引 = o工作数据.信息.i索引;
            int i参考列 = b之后 ? c2 : c1;
            开始结构操作UI();
            设页脚("正在插入列，请稍候…", false);
            try
            {
                if (!准备结构操作()) return;
                Dp表格写回结果 结 = o宿主.插入列(i表索引, i参考列, b之后);
                执行结构操作(结);
            }
            catch (Exception ex) { 设页脚("插入列异常：" + ex.Message, true); }
            finally { 恢复编辑按钮状态(); }
        }

        void 合并选中单元格()
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能合并单元格。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中要合并的单元格区域，再点击合并。", true); return; }
            string s错误;
            if (!DpTableCore.校验合并区域(r1, r2, c1, c2, out s错误)) { 设页脚(s错误, true); return; }
            int i表索引 = o工作数据.信息.i索引;
            开始结构操作UI();
            设页脚("正在合并单元格，请稍候…", false);
            try
            {
                if (!准备结构操作()) return;
                Dp表格写回结果 结 = o宿主.合并单元格(i表索引, r1, r2, c1, c2);
                执行结构操作(结);
            }
            catch (Exception ex) { 设页脚("合并单元格异常：" + ex.Message, true); }
            finally { 恢复编辑按钮状态(); }
        }

        void 取消合并单元格()
        {
            if (b执行中 || o工作数据 == null) return;
            if (!表可编辑(o工作数据.信息)) { 设页脚("当前表格为只读（自动生成），不能取消合并。", true); return; }
            int r1, c1, r2, c2;
            if (!取选择范围(out r1, out c1, out r2, out c2)) { 设页脚("请先在表格中选中已合并的单元格，再点击取消合并。", true); return; }
            int i表索引 = o工作数据.信息.i索引;
            开始结构操作UI();
            设页脚("正在取消合并，请稍候…", false);
            try
            {
                if (!准备结构操作()) return;
                Dp表格写回结果 结 = o宿主.拆分单元格(i表索引, r1, c1);
                执行结构操作(结);
            }
            catch (Exception ex) { 设页脚("取消合并异常：" + ex.Message, true); }
            finally { 恢复编辑按钮状态(); }
        }
    }
}