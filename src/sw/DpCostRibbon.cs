using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using SolidWorks.Interop.sldworks;

namespace DpCostSw
{
    // SolidWorks CommandManager 功能区：零件/装配体/工程图各一个「HTSW工具箱」选项卡。
    // 按功能类型分成多个 CommandTabBox：成本核算（成本计算、注塑成本、材料与参数）、配置辅助（配置改名）、装配辅助（零件自动排序）、其他（检查更新、关于）。
    public class DpCostRibbon
    {
        const int i组ID = 2001;
        const string s页名 = DpBrand.产品名;
        const string s图标缓存标识 = "htsw-toolbox-icons5-20261230a";

        readonly ISldWorks o应用;
        readonly int iCookie;
        ICommandManager o命令;
        ICommandGroup o组;

        public DpCostRibbon(ISldWorks o应用, int iCookie)
        {
            this.o应用 = o应用;
            this.iCookie = iCookie;
        }

        public bool 创建()
        {
            try
            {
                o命令 = o应用.GetCommandManager(iCookie);
                if (o命令 == null)
                {
                    DpCostLog.写("GetCommandManager 返回空。");
                    return false;
                }
                try { o命令.RemoveCommandGroup2(i组ID, true); }
                catch { }

                int i错误 = 0;
                o组 = o命令.CreateCommandGroup2(i组ID, DpBrand.产品名,
                    "车制/注塑成本计算与装配辅助工具箱",
                    DpBrand.产品名 + "：车制成本计算、注塑成本计算、电镀与行情、装配体零件自动排序", -1, true, ref i错误);
                if (o组 == null)
                {
                    DpCostLog.写("CreateCommandGroup2 失败，错误码 " + i错误);
                    return false;
                }

                o组.HasMenu = true;
                // 必须注册工具栏：否则「自定义 → 工具栏」列表里不会出现 HTSW工具箱。
                // 但不要调用 SetToolbarVisibility 强制显示：否则用户关掉后每次启动又会被拉出来（且 HasToolbar=false 时调用会崩）。
                // 工具栏默认/上次显示状态交给 SolidWorks 自己记住，用户可在自定义里按需勾选。
                o组.HasToolbar = true;
                bool b多图标 = false;
                try
                {
                    // 顺序必须与下面 AddCommandItem2 的 ImageIndex 一致：成本计算、注塑成本、材料与参数、零件自动排序、配置改名、检查更新、关于。
                    o组.SmallIconList = 图标列表路径(16);
                    o组.LargeIconList = 图标列表路径(24);
                    b多图标 = true;
                }
                catch (Exception ex)
                {
                    DpCostLog.写("设置功能区图标失败，回退单图：" + ex.Message);
                    try
                    {
                        o组.SmallIconList = 单图标路径(16);
                        o组.LargeIconList = 单图标路径(24);
                    }
                    catch (Exception ex2) { DpCostLog.写("回退单图标失败：" + ex2.Message); }
                }

                // 多尺寸图标：MainIconList 与 IconList 必须同尺寸、同顺序，否则 SW2020 在 Activate() 时可能崩。
                try
                {
                    o组.IconList = new string[]
                    {
                        图标列表路径(64), 图标列表路径(96), 图标列表路径(128)
                    };
                    o组.MainIconList = new string[]
                    {
                        主图标路径(64), 主图标路径(96), 主图标路径(128)
                    };
                    DpCostLog.写("已设置多尺寸 IconList/MainIconList。");
                }
                catch (Exception ex)
                {
                    DpCostLog.写("设置多尺寸 IconList/MainIconList 失败，保留 16/24：" + ex.Message);
                }

                int i图计算 = 0;
                int i图注塑 = b多图标 ? 1 : 0;
                int i图参数 = b多图标 ? 2 : 0;
                int i图排序 = b多图标 ? 3 : 0;
                int i图改名 = b多图标 ? 4 : 0;
                int i图更新 = b多图标 ? 5 : 0;
                int i图关于 = b多图标 ? 6 : 0;
                int i图属性 = b多图标 ? 7 : 0;
                int i图表格 = b多图标 ? 8 : 0;

                // 命令号固定：50001 成本计算 / 50002 材料与参数 / 50003 关于 / 50004 零件自动排序 / 50005 注塑成本 / 50006 配置改名 / 50007 检查更新 / 50008 图号分离 / 50009 表格工具 / 50010 表格面板。
                int i返回计算 = o组.AddCommandItem2("车制成本计算", 0,
                    "计算当前图纸（车制零件）的成本价格", "车制成本计算", i图计算, "CmdCost", "EnableDoc", 50001, 3);
                int i返回注塑 = o组.AddCommandItem2("注塑成本计算", 1,
                    "估算注塑件单件净成本：材料、成型机台、后处理、电镀与模具摊销", "注塑成本计算", i图注塑, "CmdInjection", "EnableAlways", 50005, 3);
                int i返回参数 = o组.AddCommandItem2("材料与参数", 2,
                    "维护材料库、镀种行情库、默认工艺、电镀默认与工序模板", "材料与参数", i图参数, "CmdParams", "EnableAlways", 50002, 3);
                int i返回排序 = o组.AddCommandItem2("零件自动排序", 3,
                    "按名称自然排序当前装配体的顶级零部件", "零件自动排序", i图排序, "CmdSort", "EnableSort", 50004, 3);
                int i返回改名 = o组.AddCommandItem2("配置改名", 4,
                    "列出当前零件/装配体的全部配置，支持查找替换、加前后缀和逐行改名（不自动保存）", "配置改名", i图改名, "CmdRenameConfig", "EnableRenameConfig", 50006, 3);
                int i返回更新 = o组.AddCommandItem2("检查更新", 5,
                    "从项目 GitHub 批次 Release 检查最新版本并下载安装包", "检查更新", i图更新, "CmdCheckUpdate", "EnableAlways", 50007, 3);
                int i返回关于 = o组.AddCommandItem2("关于", 6,
                    "版本、配置位置与日志位置", "关于", i图关于, "CmdAbout", "EnableAlways", 50003, 3);
                int i返回属性 = o组.AddCommandItem2("图号分离", 7,
                    "自动识别零件/装配体，为现有文档补齐或升级图号/名称跟随文件名的属性代码与方程式", "图号分离", i图属性, "CmdAttrSync", "EnableAttrSync", 50008, 3);
                int i返回表格 = o组.AddCommandItem2("表格工具", 8,
                    "批量编辑工程图普通表格，一键整理行高列宽并锁定（不自动保存）", "表格工具", i图表格, "CmdTableTools", "EnableTableTools", 50009, 3);
                int i返回面板 = o组.AddCommandItem2("表格面板", 9,
                    "基于SolidWorks原生表格的表格操作面板：批量插删行列、合并、粘贴、查找替换与一键整理格式（不自动保存）", "表格面板", i图表格, "CmdTablePanel", "EnableTablePanel", 50010, 3);

                bool b激活 = o组.Activate();
                int i计算 = o组.CommandID[i返回计算];
                int i注塑 = o组.CommandID[i返回注塑];
                int i参数 = o组.CommandID[i返回参数];
                int i排序 = o组.CommandID[i返回排序];
                int i改名 = o组.CommandID[i返回改名];
                int i更新 = o组.CommandID[i返回更新];
                int i关于 = o组.CommandID[i返回关于];
                int i属性 = o组.CommandID[i返回属性];
                int i表格 = o组.CommandID[i返回表格];
                int i面板 = o组.CommandID[i返回面板];
                DpCostLog.写("功能区按钮ID：车制成本计算=" + i计算 + "，注塑成本计算=" + i注塑 + "，材料与参数=" + i参数
                    + "，零件自动排序=" + i排序 + "，配置改名=" + i改名 + "，检查更新=" + i更新 + "，关于=" + i关于
                    + "，图号分离=" + i属性 + "，表格工具=" + i表格 + "，表格面板=" + i面板
                    + "（AddCommandItem2 返回 " + i返回计算 + "/" + i返回注塑 + "/" + i返回参数 + "/" + i返回排序
                    + "/" + i返回改名 + "/" + i返回更新 + "/" + i返回关于 + "/" + i返回属性 + "/" + i返回表格
                    + "/" + i返回面板 + "）");

                // 注意：这里绝不调用 SetToolbarVisibility：SW2020 下用错状态容易导致每次强制弹出或启动崩溃。
                // 工具栏仅通过 HasToolbar=true 注册，显示状态由 SolidWorks 保存和用户在「自定义 → 工具栏」勾选。

                int[] i类型 = new int[] { 1, 2, 3 };
                int i成功页 = 0;
                foreach (int i in i类型)
                {
                    try
                    {
                        // 清理旧版「成本计算 / 车制件成本计算 / HT工具箱」自定义页，避免升级后残留。
                        foreach (string s旧页 in new string[] { s页名, "成本计算", DpBrand.旧产品名, DpBrand.最早产品名 })
                        {
                            try
                            {
                                CommandTab o旧 = o命令.GetCommandTab(i, s旧页) as CommandTab;
                                if (o旧 != null) o命令.RemoveCommandTab(o旧);
                            }
                            catch { }
                        }

                        ICommandTab o页 = o命令.AddCommandTab(i, s页名);
                        if (o页 == null)
                        {
                            DpCostLog.写("AddCommandTab 返回空（类型 " + i + "）");
                            continue;
                        }
                        o页.Visible = true;
                        try { o页.Active = true; }
                        catch (Exception ex) { DpCostLog.写("激活功能区页失败（类型 " + i + "）：" + ex.Message); }

                        // 不同功能类型分盒放置：成本核算 / 配置辅助 / 装配辅助 / 其他。
                        bool b加成功 = true;
                        b加成功 &= 加命令盒(o页, new int[] { i计算, i注塑, i参数 }, i);
                        b加成功 &= 加命令盒(o页, new int[] { i改名, i属性 }, i);
                        b加成功 &= 加命令盒(o页, new int[] { i排序 }, i);
                        if (i == (int)SolidWorks.Interop.swconst.swDocumentTypes_e.swDocDRAWING)
                            b加成功 &= 加命令盒(o页, new int[] { i表格, i面板 }, i);
                        b加成功 &= 加命令盒(o页, new int[] { i更新, i关于 }, i);
                        if (b加成功) i成功页++;
                        try { o页.Active = true; }
                        catch (Exception ex) { DpCostLog.写("再次激活功能区页失败（类型 " + i + "）：" + ex.Message); }
                    }
                    catch (Exception ex)
                    {
                        DpCostLog.写("创建功能区页失败（类型 " + i + "）：" + ex.Message);
                    }
                }
                DpCostLog.写("功能区页创建完成：成功 " + i成功页 + "/3，激活=" + b激活);
                return i成功页 > 0;
            }
            catch (Exception ex)
            {
                DpCostLog.写("创建功能区异常：" + ex);
                移除();
                return false;
            }
        }

        static bool 加命令盒(ICommandTab o页, int[] l命令, int i文档类型)
        {
            try
            {
                ICommandTabBox o盒 = o页.AddCommandTabBox();
                if (o盒 == null)
                {
                    DpCostLog.写("AddCommandTabBox 返回空（类型 " + i文档类型 + "）");
                    return false;
                }
                int[] l样式 = new int[l命令.Length];
                for (int k = 0; k < l样式.Length; k++) l样式[k] = 2; // swCommandTabButton_TextBelow
                if (!o盒.AddCommands(l命令, l样式))
                {
                    DpCostLog.写("AddCommands 返回失败（类型 " + i文档类型 + "）");
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                DpCostLog.写("创建命令盒异常（类型 " + i文档类型 + "）：" + ex.Message);
                return false;
            }
        }

        static readonly string[] s图标名 = { "cost", "injection", "params", "sort", "rename", "update", "about", "split", "table" };

        // 把 7 枚同尺寸 PNG 横向拼成 SolidWorks 要求的图标条带。
        static string 图标列表路径(int i尺寸)
        {
            string s目录 = Path.Combine(Path.GetTempPath(), DpBrand.产品名);
            Directory.CreateDirectory(s目录);
            string s版本 = typeof(DpCostRibbon).Assembly.GetName().Version.ToString();
            string s路径 = Path.Combine(s目录, "命令图标列表" + i尺寸 + "_" + s版本 + "_" + s图标缓存标识 + ".png");
            if (File.Exists(s路径)) return s路径;

            string s临时 = s路径 + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (Bitmap o条 = new Bitmap(i尺寸 * s图标名.Length, i尺寸, PixelFormat.Format32bppArgb))
                using (Graphics o画 = Graphics.FromImage(o条))
                {
                    o画.Clear(Color.Transparent);
                    o画.CompositingMode = CompositingMode.SourceOver;
                    o画.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    o画.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    for (int i = 0; i < s图标名.Length; i++)
                    {
                        string s资源名 = "DpCostSw.icons." + i尺寸 + "." + s图标名[i] + ".png";
                        using (Stream o流 = typeof(DpCostRibbon).Assembly.GetManifestResourceStream(s资源名))
                        {
                            if (o流 == null) throw new InvalidOperationException("缺少图标资源：" + s资源名);
                            using (Image o图 = Image.FromStream(o流))
                                o画.DrawImage(o图, new Rectangle(i * i尺寸, 0, i尺寸, i尺寸));
                        }
                    }
                    o条.Save(s临时, ImageFormat.Png);
                }
                if (File.Exists(s路径)) File.Delete(s路径);
                File.Move(s临时, s路径);
            }
            finally
            {
                if (File.Exists(s临时)) File.Delete(s临时);
            }
            return s路径;
        }

        // 选项卡主图标：MainIconList 要的是单枚图标，不是横条；使用工具箱主标 toolbox。
        static string 主图标路径(int i尺寸)
        {
            using (Stream o流 = typeof(DpCostRibbon).Assembly.GetManifestResourceStream("DpCostSw.icons." + i尺寸 + ".toolbox.png"))
            {
                if (o流 == null) throw new InvalidOperationException("缺少主图标资源：toolbox " + i尺寸);
            }
            return 单图路径(i尺寸, "toolbox");
        }

        static string 单图路径(int i尺寸, string s名)
        {
            string s目录 = Path.Combine(Path.GetTempPath(), DpBrand.产品名);
            Directory.CreateDirectory(s目录);
            string s版本 = typeof(DpCostRibbon).Assembly.GetName().Version.ToString();
            string s路径 = Path.Combine(s目录, "命令主图标" + i尺寸 + "_" + s名 + "_" + s版本 + "_" + s图标缓存标识 + ".png");
            if (File.Exists(s路径)) return s路径;
            string s资源名 = "DpCostSw.icons." + i尺寸 + "." + s名 + ".png";
            using (Stream o流 = typeof(DpCostRibbon).Assembly.GetManifestResourceStream(s资源名))
            {
                if (o流 == null) throw new InvalidOperationException("缺少主图标资源：" + s资源名);
                using (Image o图 = Image.FromStream(o流))
                using (Bitmap o单 = new Bitmap(i尺寸, i尺寸, PixelFormat.Format32bppArgb))
                using (Graphics o画 = Graphics.FromImage(o单))
                {
                    o画.Clear(Color.Transparent);
                    o画.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    o画.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    o画.DrawImage(o图, new Rectangle(0, 0, i尺寸, i尺寸));
                    o单.Save(s路径, ImageFormat.Png);
                }
            }
            return s路径;
        }

        // 单图回退：图标资源缺失时至少显示同一个「HT」字图标。
        static string 单图标路径(int i尺寸)
        {
            string s目录 = Path.Combine(Path.GetTempPath(), DpBrand.产品名);
            Directory.CreateDirectory(s目录);
            string s路径 = Path.Combine(s目录, "命令图标" + i尺寸 + "_" + s图标缓存标识 + ".bmp");
            if (File.Exists(s路径)) return s路径;
            using (Bitmap o图 = new Bitmap(i尺寸, i尺寸))
            using (Graphics o画 = Graphics.FromImage(o图))
            {
                o画.Clear(Color.FromArgb(38, 111, 211));
                using (SolidBrush o刷 = new SolidBrush(Color.White))
                using (Font o字体 = new Font("Microsoft YaHei UI", Math.Max(8, i尺寸 / 2.2f), FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    StringFormat o格式 = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center
                    };
                    o画.DrawString("HT", o字体, o刷, new RectangleF(0, 0, i尺寸, i尺寸), o格式);
                }
                o图.Save(s路径, ImageFormat.Bmp);
            }
            return s路径;
        }

        public void 移除()
        {
            try
            {
                if (o命令 != null && o组 != null)
                    o命令.RemoveCommandGroup2(i组ID, true);
            }
            catch (Exception ex)
            {
                DpCostLog.写("移除命令组失败：" + ex.Message);
            }
            finally
            {
                o组 = null;
                o命令 = null;
            }
        }
    }
}