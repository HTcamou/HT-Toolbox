using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;

namespace DpCostSw
{
    // SolidWorks 右侧任务窗格：HTSW工具箱分组入口。
    // 功能按类别放在独立分组里（成本核算 / 装配辅助 / 其他），后续新增功能直接往对应分组加按钮。
    public class DpCostTaskPane : IDisposable
    {
        readonly ISldWorks o应用;
        readonly DpCostAddin o插件;
        UserControl o控件;
        ITaskpaneView o视图;
        System.Windows.Forms.Timer o显示计时器;
        readonly List<Image> o图标 = new List<Image>();
        ToolTip o提示组件;

        public DpCostTaskPane(ISldWorks o应用, DpCostAddin o插件)
        {
            this.o应用 = o应用;
            this.o插件 = o插件;
        }

        public bool 创建()
        {
            try
            {
                o提示组件 = new ToolTip();
                o控件 = new UserControl
                {
                    Width = 320,
                    Height = 600,
                    BackColor = Color.White,
                    Padding = new Padding(8)
                };

                FlowLayoutPanel 布局 = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    AutoScroll = true,
                    BackColor = Color.White,
                    Padding = new Padding(2, 2, 2, 6)
                };

                // 任务窗格宿主里 Label 的默认渲染会退化为无抗锯齿（大号粗体明显锯齿），
                // 标题改用自定义控件强制 TextRenderingHint.AntiAliasGridFit 绘制；不再显示副标题。
                DpCostTaskPaneTitle 标题 = new DpCostTaskPaneTitle
                {
                    Text = DpBrand.产品名,
                    Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(24, 42, 72),
                    Width = 282,
                    Height = 34,
                    Margin = new Padding(0, 0, 0, 6)
                };
                布局.Controls.Add(标题);

                // ---- 成本核算 ----
                Button 计算 = 建按钮("车制成本计算", "计算当前零件/工程图引用/装配体选中零件的成本（车制）", "cost");
                计算.Click += delegate { 调用(o插件.CmdCost); };
                Button 注塑 = 建按钮("注塑成本计算", "自动读取当前零件并估算注塑件单件净成本（含材料、机台、后处理与模具摊销）", "injection");
                注塑.Click += delegate { 调用(o插件.CmdInjection); };
                Button 参数 = 建按钮("材料与参数", "维护材料库、镀种行情库、默认工艺、电镀默认与工序模板", "params");
                参数.Click += delegate { 调用(o插件.CmdParams); };
                布局.Controls.Add(建分组("成本核算", new Button[] { 计算, 注塑, 参数 }));

                // ---- 配置辅助 ----
                Button 改名 = 建按钮("配置改名", "列出当前零件/装配体的全部配置，支持查找替换、加前后缀和逐行改名（不自动保存）", "rename");
                改名.Click += delegate { 调用(o插件.CmdRenameConfig); };
                Button 属性同步 = 建按钮("图号分离", "自动识别零件/装配体，为当前文档补齐或升级图号/名称跟随文件名的属性代码与方程式", "split");
                属性同步.Click += delegate { 调用(o插件.CmdAttrSync); };
                布局.Controls.Add(建分组("配置辅助", new Button[] { 改名, 属性同步 }));

                // ---- 装配辅助 ----
                Button 排序 = 建按钮("零件自动排序", "按名称自然排序当前装配体的顶级零部件", "sort");
                排序.Click += delegate { 调用(o插件.CmdSort); };
                布局.Controls.Add(建分组("装配辅助", new Button[] { 排序 }));

                // ---- 绘图辅助 ----
                Button 表格 = 建按钮("表格工具", "批量编辑工程图普通表格，一键整理行高列宽并锁定（不自动保存）", "table");
                表格.Click += delegate { 调用(o插件.CmdTableTools); };
                Button 表格面板 = 建按钮("表格面板", "保留SolidWorks原生表格，批量插删行列、合并、粘贴、查找替换与一键整理格式（不自动保存）", "table");
                表格面板.Click += delegate { 调用(o插件.CmdTablePanel); };
                布局.Controls.Add(建分组("绘图辅助", new Button[] { 表格, 表格面板 }));

                // ---- 其他 ----
                Button 更新 = 建按钮("检查更新", "从项目 GitHub 批次 Release 检查最新版本并下载安装包", "update");
                更新.Click += delegate { 调用(o插件.CmdCheckUpdate); };
                Button 关于 = 建按钮("关于", "版本、配置位置与日志位置", "about");
                关于.Click += delegate { 调用(o插件.CmdAbout); };
                布局.Controls.Add(建分组("其他", new Button[] { 更新, 关于 }));


                o控件.Controls.Add(布局);
                o控件.CreateControl();
                IntPtr h = o控件.Handle;
                if (h == IntPtr.Zero)
                {
                    DpCostLog.写("任务窗格控件句柄为空。");
                    return false;
                }

                o视图 = 创建任务窗格视图();
                if (o视图 == null)
                {
                    DpCostLog.写("CreateTaskpaneView2/3 返回空。");
                    return false;
                }
                if (!o视图.DisplayWindowFromHandlex64(h.ToInt64()))
                {
                    DpCostLog.写("任务窗格 DisplayWindowFromHandlex64 失败。");
                    return false;
                }
                o视图.ShowView();
                o显示计时器 = new System.Windows.Forms.Timer { Interval = 1500 };
                o显示计时器.Tick += delegate
                {
                    o显示计时器.Stop();
                    try { if (o视图 != null) o视图.ShowView(); } catch { }
                };
                o显示计时器.Start();
                DpCostLog.写("任务窗格已创建：ShowView 已调用，视图句柄=" + o视图.GetTaskpaneViewWnd());
                return true;
            }
            catch (Exception ex)
            {
                DpCostLog.写("创建任务窗格失败：" + ex);
                return false;
            }
        }

        // 一个分组 = 标题 + 若干功能按钮；高度按按钮数量算，后续加按钮不用重排窗口。
        GroupBox 建分组(string s标题, Button[] a按钮)
        {
            int i按钮数 = a按钮 == null ? 0 : a按钮.Length;
            GroupBox o组 = new GroupBox
            {
                Text = s标题,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 95, 191),
                BackColor = Color.White,
                Width = 286,
                Height = 32 + i按钮数 * 58 + 6,
                Margin = new Padding(0, 0, 0, 10)
            };
            FlowLayoutPanel o内 = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false,
                BackColor = Color.White,
                Location = new Point(8, 22),
                Size = new Size(270, Math.Max(20, i按钮数 * 58)),
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            if (a按钮 != null)
            {
                for (int i = 0; i < a按钮.Length; i++)
                    if (a按钮[i] != null) o内.Controls.Add(a按钮[i]);
            }
            o组.Controls.Add(o内);
            return o组;
        }

        // SolidWorks 2020 任务窗格标签需要 20/32/40/64/96/128 六张 BMP（CreateTaskpaneView3）。
        ITaskpaneView 创建任务窗格视图()
        {
            string[] a图标 = 任务窗格图标列表();
            if (a图标 != null && a图标.Length == 6)
            {
                ITaskpaneView o视图3 = o应用.CreateTaskpaneView3(a图标, DpBrand.产品名);
                if (o视图3 != null)
                {
                    DpCostLog.写("CreateTaskpaneView3 创建成功：六尺寸 BMP 图标。");
                    return o视图3;
                }
                DpCostLog.写("CreateTaskpaneView3 返回空，回退 CreateTaskpaneView2。");
            }
            else
            {
                DpCostLog.写("任务窗格六尺寸 BMP 不完整，回退 CreateTaskpaneView2。");
            }
            return o应用.CreateTaskpaneView2(任务窗格图标路径(), DpBrand.产品名);
        }

        static string[] 任务窗格图标列表()
        {
            try
            {
                string s目录 = Path.GetDirectoryName(typeof(DpCostTaskPane).Assembly.Location);
                List<string> a路径 = new List<string>();
                int[] a尺寸 = new int[] { 20, 32, 40, 64, 96, 128 };
                for (int i = 0; i < a尺寸.Length; i++)
                {
                    string s路径 = Path.Combine(s目录, DpBrand.产品名 + "_" + a尺寸[i] + ".bmp");
                    if (!File.Exists(s路径)) return null;
                    a路径.Add(s路径);
                }
                return a路径.ToArray();
            }
            catch { return null; }
        }

        static string 任务窗格图标路径()
        {
            try
            {
                string s目录 = Path.GetDirectoryName(typeof(DpCostTaskPane).Assembly.Location);
                string s路径 = Path.Combine(s目录, DpBrand.产品名 + ".ico");
                return File.Exists(s路径) ? s路径 : "";
            }
            catch { return ""; }
        }

        Button 建按钮(string 文本, string 提示, string 图标名)
        {
            Button o按钮 = new Button
            {
                Text = 文本,
                Width = 264,
                Height = 52,
                Margin = new Padding(0, 0, 0, 6),
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                Padding = new Padding(10, 0, 0, 0),
                UseVisualStyleBackColor = true,
                ForeColor = Color.FromArgb(30, 30, 30),
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular),
                Cursor = Cursors.Hand
            };
            Image o图 = 读图标(图标名);
            if (o图 != null)
            {
                o按钮.Image = o图;
                o图标.Add(o图);
            }
            if (o提示组件 != null) o提示组件.SetToolTip(o按钮, 提示);
            return o按钮;
        }

        static Image 读图标(string 名)
        {
            try
            {
                string s资源名 = "DpCostSw.icons.40." + 名 + ".png";
                using (Stream o流 = typeof(DpCostTaskPane).Assembly.GetManifestResourceStream(s资源名))
                {
                    if (o流 == null) return null;
                    using (Image o图 = Image.FromStream(o流))
                        return new Bitmap(o图);
                }
            }
            catch (Exception ex)
            {
                DpCostLog.写("读取任务窗格图标失败：" + 名 + "，" + ex.Message);
                return null;
            }
        }

        static void 调用(Action 动作)
        {
            try { 动作(); }
            catch (Exception ex)
            {
                MessageBox.Show("操作失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void 移除()
        {
            try
            {
                if (o显示计时器 != null)
                {
                    try { o显示计时器.Stop(); o显示计时器.Dispose(); } catch { }
                    o显示计时器 = null;
                }
                if (o视图 != null)
                {
                    try { o视图.DeleteView(); } catch { }
                    o视图 = null;
                }
                if (o控件 != null)
                {
                    try { o控件.Dispose(); } catch { }
                    o控件 = null;
                }
                if (o提示组件 != null)
                {
                    try { o提示组件.Dispose(); } catch { }
                    o提示组件 = null;
                }
                for (int i = 0; i < o图标.Count; i++)
                {
                    try { o图标[i].Dispose(); } catch { }
                }
                o图标.Clear();
                DpCostLog.写("任务窗格已移除。");
            }
            catch (Exception ex)
            {
                DpCostLog.写("移除任务窗格失败：" + ex.Message);
            }
        }

        public void Dispose()
        {
            移除();
        }
    }

    // 强制开启抗锯齿的标题控件，避免 SolidWorks 任务窗格宿主里大号标题出现锯齿。
    sealed class DpCostTaskPaneTitle : Control
    {
        public DpCostTaskPaneTitle()
        {
            SetStyle(ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (SolidBrush o刷 = new SolidBrush(ForeColor))
            using (StringFormat o格式 = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                e.Graphics.DrawString(Text ?? "", Font, o刷, ClientRectangle, o格式);
            }
        }
    }
}