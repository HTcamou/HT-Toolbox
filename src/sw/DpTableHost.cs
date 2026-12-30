using System;
using System.Collections;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DpCostSw
{
    // 当前工程图表格操作宿主：枚举图纸中的表格、读取单元格快照、写回修改、一键整理行高列宽并锁定。
    // 仅普通表格开放批量文本编辑；材料明细表自动生成，只读但可按模板/参数一键整理格式。
    public class DpTableHost : Dp表格宿主
    {
        readonly ISldWorks o应用;
        readonly List<ITableAnnotation> l表 = new List<ITableAnnotation>();
        string s文档名 = "";

        public DpTableHost(ISldWorks o应用)
        {
            this.o应用 = o应用;
        }

        // 原生表格面板直接操作后让 SolidWorks 刷新当前工程图视图（不保存文档）。
        public void 刷新视图()
        {
            try
            {
                IModelDoc2 o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2;
                if (o文档 != null) o文档.ForceRebuild3(false);
            }
            catch { }
        }

        public Dp表格清单 读取清单()
        {
            Dp表格清单 r = new Dp表格清单();
            l表.Clear();
            s文档名 = "";
            try
            {
                IModelDoc2 o文档 = 取当前工程图(out r.s错误);
                if (o文档 == null) return r;
                try { r.s文档名 = o文档.GetTitle() ?? ""; } catch { }
                s文档名 = r.s文档名;
                IDrawingDoc o图 = o文档 as IDrawingDoc;
                if (o图 == null)
                {
                    r.s错误 = "当前文档不是工程图，表格工具只支持工程图。";
                    return r;
                }

                object oViews = null;
                try { oViews = o图.GetViews(); }
                catch (Exception ex) { r.s错误 = "读取工程图视图失败：" + ex.Message; return r; }

                foreach (object oV in 枚举对象(oViews))
                {
                    IView o视图 = oV as IView;
                    if (o视图 == null) continue;
                    object oTables = null;
                    try { oTables = o视图.GetTableAnnotations(); }
                    catch { oTables = null; }
                    int i前 = l表.Count;
                    foreach (object oT in 枚举对象(oTables))
                    {
                        ITableAnnotation o表 = oT as ITableAnnotation;
                        if (o表 != null) 加表(o表);
                    }
                    if (l表.Count == i前)
                    {
                        try
                        {
                            ITableAnnotation o单 = o视图.GetFirstTableAnnotation() as ITableAnnotation;
                            if (o单 != null) 加表(o单);
                        }
                        catch { }
                    }
                }

                for (int i = 0; i < l表.Count; i++)
                    r.l表.Add(生成信息(i, l表[i]));
                r.b成功 = true;
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false;
                r.s错误 = "读取工程图表格失败：" + ex.Message;
                DpCostLog.写("读取工程图表格失败：" + ex);
                return r;
            }
        }

        public Dp表格读取结果 读取表格(int i索引)
        {
            Dp表格读取结果 r = new Dp表格读取结果();
            if (i索引 < 0 || i索引 >= l表.Count)
            {
                r.s错误 = "找不到指定的表格，请点击「刷新列表」重新读取。";
                return r;
            }
            try
            {
                ITableAnnotation o表 = l表[i索引];
                Dp表格数据 数据 = new Dp表格数据();
                数据.信息 = 生成信息(i索引, o表);
                int i行 = 0, i列 = 0;
                try { i行 = o表.RowCount; } catch { }
                try { i列 = o表.ColumnCount; } catch { }

                int i表水 = 0, i表垂 = 1;
                try
                {
                    int v = o表.TextHorizontalJustification;
                    if (v == (int)swTextJustification_e.swTextJustificationCenter) i表水 = 1;
                    else if (v == (int)swTextJustification_e.swTextJustificationRight) i表水 = 2;
                }
                catch { }
                try
                {
                    int v = o表.TextVerticalJustification;
                    if (v == (int)swVerticalJustification_e.swVerticalJustificationTop) i表垂 = 0;
                    else if (v == (int)swVerticalJustification_e.swVerticalJustificationBottom) i表垂 = 2;
                }
                catch { }
                for (int c = 0; c < i列; c++)
                {
                    double n宽 = 0; bool b锁 = false;
                    try { n宽 = o表.GetColumnWidth(c) * 1000.0; } catch { }
                    try { b锁 = o表.GetLockColumnWidth(c); } catch { }
                    数据.l列宽mm.Add(n宽);
                    数据.l锁定列宽.Add(b锁);
                }
                ITextFormat o表格式 = null;
                try { o表格式 = o表.GetTextFormat() as ITextFormat; } catch { }
                Dp表格字体 o表级字体 = 解析表格字体(o表格式);
                for (int rr = 0; rr < i行; rr++)
                {
                    double n高 = 0; bool b锁 = false;
                    try { n高 = o表.GetRowHeight(rr) * 1000.0; } catch { }
                    try { b锁 = o表.GetLockRowHeight(rr); } catch { }
                    数据.l行高mm.Add(n高);
                    数据.l锁定行高.Add(b锁);

                    List<string> l行 = new List<string>();
                    List<bool> l编 = new List<bool>();
                    List<int> l水 = new List<int>();
                    List<int> l垂 = new List<int>();
                    List<Dp表格字体> l字体 = new List<Dp表格字体>();
                    for (int c = 0; c < i列; c++)
                    {
                        string s文本 = "";
                        bool b可编 = false;
                        try { s文本 = o表.get_Text(rr, c) ?? ""; } catch { }
                        try { b可编 = o表.IsCellTextEditable(rr, c); } catch { }
                        l行.Add(s文本);
                        l编.Add(b可编);
                        int i水 = i表水, i垂 = i表垂;
                        try
                        {
                            int v = (int)o表.get_CellTextHorizontalJustification(rr, c);
                            if (v == (int)swTextJustification_e.swTextJustificationCenter) i水 = 1;
                            else if (v == (int)swTextJustification_e.swTextJustificationRight) i水 = 2;
                            else if (v == (int)swTextJustification_e.swTextJustificationLeft) i水 = 0;
                        }
                        catch { }
                        try
                        {
                            int v = (int)o表.get_CellTextVerticalJustification(rr, c);
                            if (v == (int)swVerticalJustification_e.swVerticalJustificationTop) i垂 = 0;
                            else if (v == (int)swVerticalJustification_e.swVerticalJustificationBottom) i垂 = 2;
                            else if (v == (int)swVerticalJustification_e.swVerticalJustificationMiddle) i垂 = 1;
                        }
                        catch { }
                        l水.Add(i水);
                        l垂.Add(i垂);
                        ITextFormat o格格式 = null;
                        try { o格格式 = o表.GetCellTextFormat(rr, c) as ITextFormat; } catch { }
                        Dp表格字体 字体 = 解析表格字体(o格格式);
                        if (字体 == null || string.IsNullOrWhiteSpace(字体.s字体名) || 字体.n字号pt <= 0.1)
                        {
                            if (字体 == null) 字体 = o表级字体 == null ? null : o表级字体.克隆();
                            else if (o表级字体 != null)
                            {
                                if (string.IsNullOrWhiteSpace(字体.s字体名)) 字体.s字体名 = o表级字体.s字体名;
                                if (字体.n字号pt <= 0.1) 字体.n字号pt = o表级字体.n字号pt;
                            }
                        }
                        l字体.Add(字体);
                    }
                    数据.l文本.Add(l行);
                    数据.l可编辑.Add(l编);
                    数据.l水平对齐.Add(l水);
                    数据.l垂直对齐.Add(l垂);
                    数据.l字体.Add(l字体);
                }
                数据.l合并 = 读取合并区域(o表, i行, i列);
                try
                {
                    Dp表格字体 o首字体 = 数据.取字体(0, 0);
                    DpCostLog.写("读取表格字体：" + (o首字体 == null ? "未读到" :
                        o首字体.s字体名 + " " + o首字体.n字号pt.ToString("0.##") + "pt" +
                        (o首字体.b粗体 ? " 粗体" : "") + (o首字体.b斜体 ? " 斜体" : "")) +
                        "；合并区域 " + (数据.l合并 == null ? 0 : 数据.l合并.Count) + " 处");
                }
                catch { }
                r.b成功 = true;
                r.数据 = 数据;
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false;
                r.s错误 = "读取表格数据失败：" + ex.Message;
                DpCostLog.写("读取表格数据失败：" + ex);
                return r;
            }
        }

        public Dp表格写回结果 写回修改(int i索引, IList<Dp表格单元格修改> l修改)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            if (i索引 < 0 || i索引 >= l表.Count)
            {
                r.s错误 = "找不到指定的表格，请点击「刷新列表」重新读取。";
                return r;
            }
            if (l修改 == null || l修改.Count == 0)
            {
                r.b成功 = true;
                r.i修改数 = 0;
                r.s摘要 = "没有需要写回的修改。";
                return r;
            }
            ITableAnnotation o表 = l表[i索引];
            List<Dp表格单元格修改> l已写 = new List<Dp表格单元格修改>();
            List<string> l旧值 = new List<string>();
            try
            {
                int i行 = 0, i列 = 0;
                try { i行 = o表.RowCount; } catch { }
                try { i列 = o表.ColumnCount; } catch { }
                for (int i = 0; i < l修改.Count; i++)
                {
                    Dp表格单元格修改 改 = l修改[i];
                    if (改 == null) continue;
                    if (改.i行 < 0 || 改.i行 >= i行 || 改.i列 < 0 || 改.i列 >= i列)
                    {
                        throw new Exception("单元格越界（第 " + (改.i行 + 1) + " 行第 " + (改.i列 + 1) + " 列）。");
                    }
                    bool b可编 = false;
                    try { b可编 = o表.IsCellTextEditable(改.i行, 改.i列); } catch { }
                    if (!b可编) throw new Exception("第 " + (改.i行 + 1) + " 行第 " + (改.i列 + 1) + " 列不可编辑。");
                    string s旧 = "";
                    try { s旧 = o表.get_Text(改.i行, 改.i列) ?? ""; } catch { }
                    string s新 = 改.s新文本 ?? "";
                    if (string.Equals(s旧, s新, StringComparison.Ordinal)) continue;
                    try { o表.set_Text(改.i行, 改.i列, s新); }
                    catch (Exception ex) { throw new Exception("写入第 " + (改.i行 + 1) + " 行第 " + (改.i列 + 1) + " 列失败：" + ex.Message); }
                    string s回读 = "";
                    try { s回读 = o表.get_Text(改.i行, 改.i列) ?? ""; } catch { }
                    if (!string.Equals(s回读, s新, StringComparison.Ordinal))
                        throw new Exception("写入第 " + (改.i行 + 1) + " 行第 " + (改.i列 + 1) + " 列后回读不一致。");
                    l已写.Add(改);
                    l旧值.Add(s旧);
                }
                r.b成功 = true;
                r.i修改数 = l已写.Count;
                r.s摘要 = "已写回 " + l已写.Count + " 个单元格（不自动保存，请在 SolidWorks 中手动保存图纸）。";
                DpCostLog.写("表格写回：" + s文档名 + "，表格 " + (i索引 + 1) + "，修改 " + l已写.Count + " 个单元格（不自动保存）。");
                return r;
            }
            catch (Exception ex)
            {
                bool b回滚 = true;
                for (int i = l已写.Count - 1; i >= 0; i--)
                {
                    try { o表.set_Text(l已写[i].i行, l已写[i].i列, l旧值[i] ?? ""); }
                    catch { b回滚 = false; }
                }
                r.b成功 = false;
                r.i修改数 = 0;
                r.s错误 = ex.Message + (b回滚 ? "（已回滚本次写入）" : "（回滚未全部完成，请检查表格）");
                DpCostLog.写("表格写回失败：" + r.s错误);
                return r;
            }
        }

        // 结构操作/合并完成后一次性按本地工作数据写回文本；跳过不可编辑和合并覆盖的单元格。
        public Dp表格写回结果 写回整表文本(int i索引, Dp表格数据 目标)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            if (目标 == null) { r.s错误 = "没有目标表格数据。"; return r; }
            List<Dp表格单元格修改> l已写 = new List<Dp表格单元格修改>();
            List<string> l旧值 = new List<string>();
            try
            {
                int i行 = o表.RowCount; int i列 = o表.ColumnCount;
                if (i行 != 目标.行数 || i列 != 目标.列数)
                    throw new Exception("表格行列数与本地工作数据不一致（SW " + i行 + "×" + i列 + "，本地 " + 目标.行数 + "×" + 目标.列数 + "）。");
                for (int rr = 0; rr < i行; rr++)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        if (!目标.可编辑(rr, c)) continue;
                        bool b可编 = false;
                        try { b可编 = o表.IsCellTextEditable(rr, c); } catch { }
                        if (!b可编) continue;
                        string s旧 = "";
                        try { s旧 = o表.get_Text(rr, c) ?? ""; } catch { }
                        string s新 = 目标.文本(rr, c) ?? "";
                        if (string.Equals(s旧, s新, StringComparison.Ordinal)) continue;
                        try { o表.set_Text(rr, c, s新); }
                        catch (Exception ex) { throw new Exception("写入第 " + (rr + 1) + " 行第 " + (c + 1) + " 列失败：" + ex.Message); }
                        Dp表格单元格修改 改 = new Dp表格单元格修改();
                        改.i行 = rr; 改.i列 = c; 改.s新文本 = s新;
                        l已写.Add(改); l旧值.Add(s旧);
                    }
                }
                for (int rr = 0; rr < i行; rr++)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        if (!目标.可编辑(rr, c)) continue;
                        try { o表.set_CellTextHorizontalJustification(rr, c, 水平枚举(目标.取水平对齐(rr, c))); } catch { }
                        try { o表.set_CellTextVerticalJustification(rr, c, 垂直枚举(目标.取垂直对齐(rr, c))); } catch { }
                    }
                }
                r.b成功 = true; r.i修改数 = l已写.Count;
                r.s摘要 = "写回文本 " + l已写.Count + " 格";
                return r;
            }
            catch (Exception ex)
            {
                for (int i = l已写.Count - 1; i >= 0; i--)
                {
                    try { o表.set_Text(l已写[i].i行, l已写[i].i列, l旧值[i] ?? ""); } catch { }
                }
                r.b成功 = false; r.i修改数 = 0;
                r.s错误 = "写回整表文本失败：" + ex.Message;
                DpCostLog.写("写回整表文本失败：" + r.s错误);
                return r;
            }
        }
        // 字体格式写回：逐个可编辑普通表格单元格设置字体名/字号/粗斜下划删除线，失败时回滚。
        // 表头等只读文本单元格也允许改字体，因此这里不按 IsCellTextEditable 过滤，只跳过合并覆盖格。
        public Dp表格写回结果 写回字体格式(int i索引, Dp表格数据 目标)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            if (目标 == null) { r.s错误 = "没有目标表格数据。"; return r; }
            List<int> l已写行 = new List<int>();
            List<int> l已写列 = new List<int>();
            List<Dp表格字体> l旧字体 = new List<Dp表格字体>();
            Dp表格字体 表级 = new Dp表格字体();
            try
            {
                int i行 = o表.RowCount; int i列 = o表.ColumnCount;
                if (i行 != 目标.行数 || i列 != 目标.列数)
                    throw new Exception("表格行列数与本地工作数据不一致（SW " + i行 + "×" + i列 + "，本地 " + 目标.行数 + "×" + 目标.列数 + "）。");
                ITextFormat o表级格式 = null;
                try { o表级格式 = o表.GetTextFormat() as ITextFormat; } catch { }
                表级 = 解析表格字体(o表级格式) ?? new Dp表格字体();
                for (int rr = 0; rr < i行; rr++)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        if (目标.l合并 != null)
                        {
                            Dp表格合并区域 区 = DpTableCore.取合并区域(目标, rr, c);
                            if (区 != null && (rr != 区.i起始行 || c != 区.i起始列)) continue;
                        }
                        Dp表格字体 目标字 = Dp表格字体.规范化(目标.取字体(rr, c));
                        Dp表格字体 当前字 = 取有效单元格字体(o表, 表级, rr, c);
                        if (当前字 != null && Dp表格字体.相同(当前字, 目标字)) continue;
                        写单元格字体(o表, 表级, rr, c, 目标字);
                        l已写行.Add(rr); l已写列.Add(c);
                        l旧字体.Add(当前字 ?? new Dp表格字体());
                    }
                }
                r.b成功 = true;
                r.i修改数 = l已写行.Count;
                r.s摘要 = "写回字体 " + l已写行.Count + " 格";
                if (l已写行.Count > 0)
                    DpCostLog.写("字体写回：表格 " + (i索引 + 1) + "，修改 " + l已写行.Count + " 个单元格字体（不自动保存）。");
                return r;
            }
            catch (Exception ex)
            {
                bool b回滚 = true;
                for (int i = l已写行.Count - 1; i >= 0; i--)
                {
                    try { 写单元格字体(o表, 表级, l已写行[i], l已写列[i], l旧字体[i]); }
                    catch { b回滚 = false; }
                }
                r.b成功 = false; r.i修改数 = 0;
                r.s错误 = "写回字体格式失败：" + ex.Message + (b回滚 ? "（已回滚本次字体修改）" : "（回滚未全部完成，请检查表格）");
                DpCostLog.写("写回字体格式失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 整理格式(int i索引, Dp表格格式选项 选项)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s校验;
            if (!DpTableCore.校验格式选项(选项, out s校验))
            {
                r.s错误 = s校验;
                return r;
            }
            if (i索引 < 0 || i索引 >= l表.Count)
            {
                r.s错误 = "找不到指定的表格，请点击「刷新列表」重新读取。";
                return r;
            }
            ITableAnnotation o表 = l表[i索引];
            IModelDoc2 o文档 = null;
            try { o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; } catch { }
            int i行 = 0, i列 = 0;
            try { i行 = o表.RowCount; } catch { }
            try { i列 = o表.ColumnCount; } catch { }
            int i动作 = 0;
            try
            {
                if (选项.b设置列宽 || 选项.b设置末列宽)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        bool b设 = false;
                        double n宽 = 0;
                        if (选项.b设置列宽) { b设 = true; n宽 = 选项.n列宽mm; }
                        if (c == i列 - 1 && 选项.b设置末列宽) { b设 = true; n宽 = 选项.n末列宽mm; }
                        if (!b设) continue;
                        try { o表.SetColumnWidth(c, n宽 / 1000.0, (int)swTableRowColSizeChangeBehavior_e.swTableRowColChange_TableSizeCanChange); }
                        catch (Exception ex) { throw new Exception("设置第 " + (c + 1) + " 列列宽失败：" + ex.Message); }
                        double n读宽 = 0;
                        try { n读宽 = o表.GetColumnWidth(c) * 1000.0; } catch { }
                        if (Math.Abs(n读宽 - n宽) > 0.05) throw new Exception("设置第 " + (c + 1) + " 列列宽未生效（当前 " + n读宽.ToString("0.###") + " mm）。");
                        i动作++;
                    }
                }
                if (选项.b设置行高)
                {
                    try { if (o文档 != null) o文档.ForceRebuild3(false); } catch { }
                    bool[] l已计行高 = new bool[i行];
                    for (int i轮 = 0; i轮 < 2; i轮++)
                    {
                        for (int rr = 0; rr < i行; rr++)
                        {
                            double n目标 = 选项.n行高mm;
                            double n当前 = 0;
                            try { n当前 = o表.GetRowHeight(rr) * 1000.0; } catch { }
                            if (Math.Abs(n当前 - n目标) <= 0.05) continue;
                            bool b原锁 = false;
                            try { b原锁 = o表.GetLockRowHeight(rr); } catch { }
                            if (b原锁) { try { o表.SetLockRowHeight(rr, false); } catch { } }
                            try
                            {
                                o表.SetRowHeight(rr, n目标 / 1000.0, (int)swTableRowColSizeChangeBehavior_e.swTableRowColChange_TableSizeCanChange);
                                double n读高 = 0;
                                try { n读高 = o表.GetRowHeight(rr) * 1000.0; } catch { }
                                if (Math.Abs(n读高 - n目标) <= 0.05)
                                {
                                    if (!l已计行高[rr]) { i动作++; l已计行高[rr] = true; }
                                }
                                else if (n读高 > n目标 + 0.05)
                                {
                                    if (!l已计行高[rr]) { i动作++; l已计行高[rr] = true; }
                                    if (i轮 == 0)
                                    {
                                        DpCostLog.写("整理格式第 " + (rr + 1) + " 行行高首轮重排暂返回较大值：目标 "
                                            + n目标.ToString("0.###") + " mm，实际 " + n读高.ToString("0.###")
                                            + " mm；重建后用原目标重试。");
                                    }
                                    else
                                    {
                                        DpCostLog.写("整理格式第 " + (rr + 1) + " 行行高受内容最小高度限制：目标 "
                                            + n目标.ToString("0.###") + " mm，实际 " + n读高.ToString("0.###") + " mm。");
                                    }
                                }
                                else if (i轮 == 0)
                                {
                                    if (!l已计行高[rr]) { i动作++; l已计行高[rr] = true; }
                                    DpCostLog.写("整理格式第 " + (rr + 1) + " 行行高首轮重排返回不同值：目标 "
                                        + n目标.ToString("0.###") + " mm，实际 " + n读高.ToString("0.###")
                                        + " mm；重建后用原目标重试。");
                                }
                                else
                                    throw new Exception("设置第 " + (rr + 1) + " 行行高未生效（当前 " + n读高.ToString("0.###") + " mm）。");
                            }
                            catch (Exception ex)
                            {
                                if (ex.Message.StartsWith("设置第 ")) throw;
                                throw new Exception("设置第 " + (rr + 1) + " 行行高失败：" + ex.Message);
                            }
                            finally
                            {
                                if (b原锁) { try { o表.SetLockRowHeight(rr, true); } catch { } }
                            }
                        }
                        if (i轮 == 0) try { if (o文档 != null) o文档.ForceRebuild3(false); } catch { }
                    }
                }
                if (选项.b锁定列宽)
                {
                    for (int c = 0; c < i列; c++)
                    {
                        bool b成 = o表.SetLockColumnWidth(c, true);
                        if (!b成) throw new Exception("锁定第 " + (c + 1) + " 列列宽失败。");
                        i动作++;
                    }
                    if (i列 > 0)
                    {
                        bool b末锁 = false;
                        try { b末锁 = o表.GetLockColumnWidth(i列 - 1); } catch { }
                        if (!b末锁) throw new Exception("最后一列列宽锁定未生效。");
                    }
                }
                if (选项.b锁定行高)
                {
                    for (int rr = 0; rr < i行; rr++)
                    {
                        bool b成 = o表.SetLockRowHeight(rr, true);
                        if (!b成) throw new Exception("锁定第 " + (rr + 1) + " 行行高失败。");
                        i动作++;
                    }
                }
                if (选项.b水平居中)
                {
                    try { o表.TextHorizontalJustification = (int)swTextJustification_e.swTextJustificationCenter; i动作++; }
                    catch
                    {
                        for (int rr = 0; rr < i行; rr++)
                            for (int c = 0; c < i列; c++) o表.set_CellTextHorizontalJustification(rr, c, (int)swTextJustification_e.swTextJustificationCenter);
                        i动作++;
                    }
                }
                if (选项.b垂直居中)
                {
                    try { o表.TextVerticalJustification = (int)swVerticalJustification_e.swVerticalJustificationMiddle; i动作++; }
                    catch
                    {
                        for (int rr = 0; rr < i行; rr++)
                            for (int c = 0; c < i列; c++) o表.set_CellTextVerticalJustification(rr, c, (int)swVerticalJustification_e.swVerticalJustificationMiddle);
                        i动作++;
                    }
                }
                try { if (o文档 != null) o文档.ForceRebuild3(false); } catch { }
                r.b成功 = true;
                r.i修改数 = i动作;
                r.s摘要 = "已整理格式：" + DpTableCore.格式摘要(选项);
                DpCostLog.写("表格整理格式：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false;
                r.s错误 = "整理格式失败：" + ex.Message;
                DpCostLog.写("表格整理格式失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 设置行列尺寸(int i索引, Dp表格尺寸调整 调整)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            if (i索引 < 0 || i索引 >= l表.Count)
            {
                r.s错误 = "找不到指定的表格，请点击「刷新列表」重新读取。";
                return r;
            }
            if (调整 == null || !调整.有修改)
            {
                r.b成功 = true;
                r.i修改数 = 0;
                r.s摘要 = "没有行列尺寸变化";
                return r;
            }
            ITableAnnotation o表 = l表[i索引];
            IModelDoc2 o文档 = null;
            try { o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; } catch { }
            int i行 = 0, i列 = 0;
            try { i行 = o表.RowCount; } catch { }
            try { i列 = o表.ColumnCount; } catch { }
            // 先完成全部校验，避免校验失败时只改了一半。
            for (int rr = 0; rr < i行; rr++)
            {
                bool b改 = 调整.l改行高 != null && rr < 调整.l改行高.Count && 调整.l改行高[rr];
                if (!b改) continue;
                if (调整.l行高mm == null || rr >= 调整.l行高mm.Count)
                {
                    r.s错误 = "第 " + (rr + 1) + " 行缺少目标行高。";
                    return r;
                }
                double n = 调整.l行高mm[rr];
                if (double.IsNaN(n) || double.IsInfinity(n) || n < 0.1 || n > 500.0)
                {
                    r.s错误 = "第 " + (rr + 1) + " 行行高需在 0.1～500 mm 之间。";
                    return r;
                }
            }
            for (int c = 0; c < i列; c++)
            {
                bool b改 = 调整.l改列宽 != null && c < 调整.l改列宽.Count && 调整.l改列宽[c];
                if (!b改) continue;
                if (调整.l列宽mm == null || c >= 调整.l列宽mm.Count)
                {
                    r.s错误 = "第 " + (c + 1) + " 列缺少目标列宽。";
                    return r;
                }
                double n = 调整.l列宽mm[c];
                if (double.IsNaN(n) || double.IsInfinity(n) || n < 0.1 || n > 2000.0)
                {
                    r.s错误 = "第 " + (c + 1) + " 列列宽需在 0.1～2000 mm 之间。";
                    return r;
                }
            }
            int i动作 = 0;
            // SolidWorks 在列宽变化时会按单元格内容自动重算未锁定行高，导致「预览行高没变、应用后整表变高」。
            // 先记录应用前各行实际行高：未勾选改行高的行以原行高为准，改列宽后再统一校准/恢复，保证与预览一致。
            double[] l原行高 = new double[i行];
            double[] l最终行高 = new double[i行];
            for (int rr = 0; rr < i行; rr++)
            {
                try { l原行高[rr] = o表.GetRowHeight(rr) * 1000.0; } catch { l原行高[rr] = 0; }
                bool b改高 = 调整.l改行高 != null && rr < 调整.l改行高.Count && 调整.l改行高[rr];
                l最终行高[rr] = b改高 ? 调整.l行高mm[rr] : l原行高[rr];
            }
            try
            {
                for (int c = 0; c < i列; c++)
                {
                    bool b改 = 调整.l改列宽 != null && c < 调整.l改列宽.Count && 调整.l改列宽[c];
                    if (!b改) continue;
                    double n目标 = 调整.l列宽mm[c];
                    double n当前 = 0;
                    try { n当前 = o表.GetColumnWidth(c) * 1000.0; } catch { }
                    if (Math.Abs(n当前 - n目标) <= 0.05) continue;
                    bool b原锁 = false;
                    try { b原锁 = o表.GetLockColumnWidth(c); } catch { }
                    if (b原锁) { try { o表.SetLockColumnWidth(c, false); } catch { } }
                    string s失败 = "";
                    try
                    {
                        o表.SetColumnWidth(c, n目标 / 1000.0, (int)swTableRowColSizeChangeBehavior_e.swTableRowColChange_TableSizeCanChange);
                        double n读宽 = 0;
                        try { n读宽 = o表.GetColumnWidth(c) * 1000.0; } catch { }
                        if (Math.Abs(n读宽 - n目标) > 0.05)
                            s失败 = "设置第 " + (c + 1) + " 列列宽未生效（当前 " + n读宽.ToString("0.###") + " mm）。";
                        else i动作++;
                    }
                    catch (Exception ex)
                    {
                        s失败 = "设置第 " + (c + 1) + " 列列宽失败：" + ex.Message;
                    }
                    if (b原锁)
                    {
                        bool b恢复 = false;
                        try { b恢复 = o表.SetLockColumnWidth(c, true); } catch { }
                        if (!b恢复 && s失败.Length == 0)
                            s失败 = "第 " + (c + 1) + " 列列宽已调整，但恢复列宽锁定失败。";
                    }
                    if (s失败.Length > 0) throw new Exception(s失败);
                }
                // 列宽调整后再校准全部行高：显式改行高的行写入目标值，其余行恢复到应用前列宽变化前的原行高。
                // 第一轮若 SW 在重排过程中返回更大行高，不立即接受实际值；ForceRebuild 后再用原始目标重试一轮，
                // 否则会把「首轮暂时撑高」当成最终目标，表现为第一次应用变高、第二次应用才正常。
                bool[] l已计动作 = new bool[i行];
                for (int i轮 = 0; i轮 < 2; i轮++)
                {
                    for (int rr = 0; rr < i行; rr++)
                    {
                        double n目标 = l最终行高[rr];
                        if (n目标 < 0.1 || n目标 > 500.0) continue;
                        double n当前 = 0;
                        try { n当前 = o表.GetRowHeight(rr) * 1000.0; } catch { }
                        if (Math.Abs(n当前 - n目标) <= 0.05) continue;
                        bool b原锁 = false;
                        try { b原锁 = o表.GetLockRowHeight(rr); } catch { }
                        if (b原锁) { try { o表.SetLockRowHeight(rr, false); } catch { } }
                        string s失败 = "";
                        try
                        {
                            o表.SetRowHeight(rr, n目标 / 1000.0, (int)swTableRowColSizeChangeBehavior_e.swTableRowColChange_TableSizeCanChange);
                            double n读高 = 0;
                            try { n读高 = o表.GetRowHeight(rr) * 1000.0; } catch { }
                            if (Math.Abs(n读高 - n目标) <= 0.05)
                            {
                                if (!l已计动作[rr]) { i动作++; l已计动作[rr] = true; }
                            }
                            else if (n读高 > n目标 + 0.05)
                            {
                                if (!l已计动作[rr]) { i动作++; l已计动作[rr] = true; }
                                if (i轮 == 0)
                                {
                                    DpCostLog.写("表格第 " + (rr + 1) + " 行行高首轮重排暂返回较大值：目标 "
                                        + n目标.ToString("0.###") + " mm，实际 " + n读高.ToString("0.###")
                                        + " mm；重建后用原目标重试。");
                                }
                                else
                                {
                                    // 第二轮仍被 SW 按内容最小高度拒绝时，才接受实际行高；应用后回读校准会按实际值刷新预览。
                                    l最终行高[rr] = n读高;
                                    DpCostLog.写("表格第 " + (rr + 1) + " 行行高受内容最小高度限制：目标 "
                                        + n目标.ToString("0.###") + " mm，实际 " + n读高.ToString("0.###") + " mm。");
                                }
                            }
                            else if (i轮 == 0)
                            {
                                if (!l已计动作[rr]) { i动作++; l已计动作[rr] = true; }
                                DpCostLog.写("表格第 " + (rr + 1) + " 行行高首轮重排返回不同值：目标 "
                                    + n目标.ToString("0.###") + " mm，实际 " + n读高.ToString("0.###")
                                    + " mm；重建后用原目标重试。");
                            }
                            else
                                s失败 = "设置第 " + (rr + 1) + " 行行高未生效（当前 " + n读高.ToString("0.###") + " mm）。";
                        }
                        catch (Exception ex)
                        {
                            s失败 = "设置第 " + (rr + 1) + " 行行高失败：" + ex.Message;
                        }
                        if (b原锁)
                        {
                            bool b恢复 = false;
                            try { b恢复 = o表.SetLockRowHeight(rr, true); } catch { }
                            if (!b恢复 && s失败.Length == 0)
                                s失败 = "第 " + (rr + 1) + " 行行高已调整，但恢复行高锁定失败。";
                        }
                        if (s失败.Length > 0) throw new Exception(s失败);
                    }
                    if (i轮 == 0) try { if (o文档 != null) o文档.ForceRebuild3(false); } catch { }
                }
                r.b成功 = true;
                r.i修改数 = i动作;
                r.s摘要 = "已调整行列尺寸：" + 调整.摘要();
                DpCostLog.写("表格调整行列尺寸：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false;
                r.s错误 = "调整行列尺寸失败：" + ex.Message;
                DpCostLog.写("表格调整行列尺寸失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 插入行(int i索引, int i参考行, bool b之后)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            try
            {
                int i行 = o表.RowCount;
                if (i行 <= 0) { r.s错误 = "当前表格没有行，无法插入行。"; return r; }
                int i参考 = Math.Max(0, Math.Min(i参考行, i行));
                int i位置;
                int i下标;
                if (b之后)
                {
                    if (i参考 >= i行 - 1) { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_Last; i下标 = 0; }
                    else { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_After; i下标 = i参考; }
                }
                else
                {
                    if (i参考 >= i行) { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_Last; i下标 = 0; }
                    else if (i参考 <= 0) { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_First; i下标 = 0; }
                    else { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_Before; i下标 = i参考; }
                }
                bool b成 = o表.InsertRow(i位置, i下标);
                if (!b成) { r.s错误 = "SolidWorks 拒绝插入行。"; return r; }
                int i新行 = o表.RowCount;
                if (i新行 != i行 + 1) { r.s错误 = "插入行后行数未按预期增加（" + i行 + " → " + i新行 + "）。"; return r; }
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已插入 1 行（第 " + (i参考 + 1) + " 行" + (b之后 ? "下方" : "上方") + "）；不自动保存。";
                DpCostLog.写("表格插入行：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false; r.s错误 = "插入行失败：" + ex.Message;
                DpCostLog.写("表格插入行失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 插入列(int i索引, int i参考列, bool b之后)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            try
            {
                int i列 = o表.ColumnCount;
                if (i列 <= 0) { r.s错误 = "当前表格没有列，无法插入列。"; return r; }
                int i参考 = Math.Max(0, Math.Min(i参考列, i列));
                int i位置;
                int i下标;
                if (b之后)
                {
                    if (i参考 >= i列 - 1) { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_Last; i下标 = 0; }
                    else { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_After; i下标 = i参考; }
                }
                else
                {
                    if (i参考 >= i列) { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_Last; i下标 = 0; }
                    else if (i参考 <= 0) { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_First; i下标 = 0; }
                    else { i位置 = (int)swTableItemInsertPosition_e.swTableItemInsertPosition_Before; i下标 = i参考; }
                }
                bool b成 = o表.InsertColumn2(i位置, i下标, "新列", (int)swInsertTableColumnWidthStyle_e.swInsertColumn_DefaultWidth);
                if (!b成) { r.s错误 = "SolidWorks 拒绝插入列。"; return r; }
                int i新列 = o表.ColumnCount;
                if (i新列 != i列 + 1) { r.s错误 = "插入列后列数未按预期增加（" + i列 + " → " + i新列 + "）。"; return r; }
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已插入 1 列（第 " + (i参考 + 1) + " 列" + (b之后 ? "右侧" : "左侧") + "）；不自动保存。";
                DpCostLog.写("表格插入列：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false; r.s错误 = "插入列失败：" + ex.Message;
                DpCostLog.写("表格插入列失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 删除行(int i索引, int i行)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            try
            {
                int i行数 = o表.RowCount;
                if (i行数 <= 1) { r.s错误 = "表格至少需要保留一行，不能全部删除。"; return r; }
                if (i行 < 0 || i行 >= i行数) { r.s错误 = "删除的行号超出表格范围。"; return r; }
                bool b成 = o表.DeleteRow2(i行, true);
                if (!b成) { r.s错误 = "SolidWorks 拒绝删除该行（可能被模板锁定）。"; return r; }
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已删除第 " + (i行 + 1) + " 行；不自动保存。";
                DpCostLog.写("表格删除行：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false; r.s错误 = "删除行失败：" + ex.Message;
                DpCostLog.写("表格删除行失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 删除列(int i索引, int i列)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            try
            {
                int i列数 = o表.ColumnCount;
                if (i列数 <= 1) { r.s错误 = "表格至少需要保留一列，不能全部删除。"; return r; }
                if (i列 < 0 || i列 >= i列数) { r.s错误 = "删除的列号超出表格范围。"; return r; }
                bool b成 = o表.DeleteColumn2(i列, true);
                if (!b成) { r.s错误 = "SolidWorks 拒绝删除该列（可能被模板锁定）。"; return r; }
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已删除第 " + (i列 + 1) + " 列；不自动保存。";
                DpCostLog.写("表格删除列：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false; r.s错误 = "删除列失败：" + ex.Message;
                DpCostLog.写("表格删除列失败：" + r.s错误);
                return r;
            }
        }
        public Dp表格写回结果 合并单元格(int i索引, int i起始行, int i结束行, int i起始列, int i结束列)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            if (!DpTableCore.校验合并区域(i起始行, i结束行, i起始列, i结束列, out s错误)) { r.s错误 = s错误; return r; }
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            try
            {
                if (i起始行 > i结束行) { int t = i起始行; i起始行 = i结束行; i结束行 = t; }
                if (i起始列 > i结束列) { int t = i起始列; i起始列 = i结束列; i结束列 = t; }
                int i行 = o表.RowCount; int i列 = o表.ColumnCount;
                if (i结束行 >= i行 || i结束列 >= i列) { r.s错误 = "合并区域超出表格行列范围。"; return r; }
                int i原水平 = -1, i原垂直 = -1;
                try { i原水平 = o表.get_CellTextHorizontalJustification(i起始行, i起始列); } catch { }
                try { i原垂直 = o表.get_CellTextVerticalJustification(i起始行, i起始列); } catch { }
                bool b成 = o表.MergeCells(i起始行, i起始列, i结束行, i结束列);
                if (!b成) { r.s错误 = "SolidWorks 拒绝合并所选区域（区域可能包含已合并单元格或表头限制）。"; return r; }
                if (i原水平 >= 0) { try { o表.set_CellTextHorizontalJustification(i起始行, i起始列, i原水平); } catch { } }
                if (i原垂直 >= 0) { try { o表.set_CellTextVerticalJustification(i起始行, i起始列, i原垂直); } catch { } }
                int i合并行 = -1, i合并列 = -1;
                try { o表.IsCellMerged(i起始行, i起始列, ref i合并行, ref i合并列); } catch { }
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已合并单元格（第 " + (i起始行 + 1) + "～" + (i结束行 + 1) + " 行，第 " + (i起始列 + 1) + "～" + (i结束列 + 1) + " 列）；不自动保存。";
                DpCostLog.写("表格合并单元格：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false; r.s错误 = "合并单元格失败：" + ex.Message;
                DpCostLog.写("表格合并单元格失败：" + r.s错误);
                return r;
            }
        }

        public Dp表格写回结果 拆分单元格(int i索引, int i行, int i列)
        {
            Dp表格写回结果 r = new Dp表格写回结果();
            string s错误;
            ITableAnnotation o表 = 取可编辑表(i索引, out s错误);
            if (o表 == null) { r.s错误 = s错误; return r; }
            try
            {
                int i行数 = o表.RowCount; int i列数 = o表.ColumnCount;
                if (i行 < 0 || i行 >= i行数 || i列 < 0 || i列 >= i列数) { r.s错误 = "取消合并的单元格超出表格范围。"; return r; }
                int i合行 = -1, i合列 = -1;
                bool b已合并 = false;
                try { b已合并 = o表.IsCellMerged(i行, i列, ref i合行, ref i合列); } catch { }
                if (!b已合并)
                {
                    r.b成功 = true; r.i修改数 = 0; r.s摘要 = "当前单元格未合并（无需取消）";
                    return r;
                }
                bool b成 = o表.UnmergeCells(i行, i列);
                if (!b成) { r.s错误 = "所选单元格未合并，或 SolidWorks 拒绝取消合并。"; return r; }
                r.b成功 = true; r.i修改数 = 1;
                r.s摘要 = "已取消合并（第 " + (i行 + 1) + " 行第 " + (i列 + 1) + " 列）；不自动保存。";
                DpCostLog.写("表格拆分单元格：" + s文档名 + "，表格 " + (i索引 + 1) + "，" + r.s摘要);
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false; r.s错误 = "取消合并失败：" + ex.Message;
                DpCostLog.写("表格取消合并失败：" + r.s错误);
                return r;
            }
        }

        static int 水平枚举(int i对齐)
        {
            if (i对齐 == 1) return (int)swTextJustification_e.swTextJustificationCenter;
            if (i对齐 == 2) return (int)swTextJustification_e.swTextJustificationRight;
            return (int)swTextJustification_e.swTextJustificationLeft;
        }

        static int 垂直枚举(int i对齐)
        {
            if (i对齐 == 0) return (int)swVerticalJustification_e.swVerticalJustificationTop;
            if (i对齐 == 2) return (int)swVerticalJustification_e.swVerticalJustificationBottom;
            return (int)swVerticalJustification_e.swVerticalJustificationMiddle;
        }

        static List<Dp表格合并区域> 读取合并区域(ITableAnnotation o表, int i行, int i列)
        {
            List<Dp表格合并区域> l区 = new List<Dp表格合并区域>();
            if (o表 == null || i行 <= 0 || i列 <= 0) return l区;
            int n = i行 * i列;
            int[] parent = new int[n];
            bool[] b合并 = new bool[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            for (int r = 0; r < i行; r++)
            {
                for (int c = 0; c < i列; c++)
                {
                    int wr = -1, wc = -1;
                    bool b = false;
                    try { b = o表.IsCellMerged(r, c, ref wr, ref wc); } catch { }
                    if (!b) continue;
                    int idx = r * i列 + c;
                    b合并[idx] = true;
                    if (wr >= 0 && wr < i行 && wc >= 0 && wc < i列)
                    {
                        int idx2 = wr * i列 + wc;
                        // IsCellMerged 的 WithRow/WithColumn 是同一合并区域里的另一个单元格；
                        // 该单元格本身可能返回 false（例如 1×N/N×1 合并的左上锚点），也要纳入同一组。
                        b合并[idx2] = true;
                        int a = 查根(parent, idx), bb = 查根(parent, idx2);
                        if (a != bb) parent[bb] = a;
                    }
                }
            }
            Dictionary<int, int[]> d区 = new Dictionary<int, int[]>();
            for (int r = 0; r < i行; r++)
            {
                for (int c = 0; c < i列; c++)
                {
                    int idx = r * i列 + c;
                    if (!b合并[idx]) continue;
                    int root = 查根(parent, idx);
                    int[] b;
                    if (!d区.TryGetValue(root, out b))
                    {
                        b = new int[] { r, r, c, c };
                        d区[root] = b;
                    }
                    else
                    {
                        if (r < b[0]) b[0] = r;
                        if (r > b[1]) b[1] = r;
                        if (c < b[2]) b[2] = c;
                        if (c > b[3]) b[3] = c;
                    }
                }
            }
            foreach (KeyValuePair<int, int[]> kv in d区)
            {
                int[] b = kv.Value;
                if (b[0] == b[1] && b[2] == b[3]) continue;
                Dp表格合并区域 区 = new Dp表格合并区域();
                区.i起始行 = b[0]; 区.i结束行 = b[1]; 区.i起始列 = b[2]; 区.i结束列 = b[3];
                l区.Add(区);
            }
            l区.Sort(delegate(Dp表格合并区域 a, Dp表格合并区域 b)
            {
                if (a.i起始行 != b.i起始行) return a.i起始行.CompareTo(b.i起始行);
                return a.i起始列.CompareTo(b.i起始列);
            });
            return l区;
        }

        static int 查根(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }
        ITableAnnotation 取可编辑表(int i索引, out string s错误)
        {
            s错误 = "";
            if (i索引 < 0 || i索引 >= l表.Count)
            {
                s错误 = "找不到指定的表格，请点击「刷新列表」重新读取。";
                return null;
            }
            ITableAnnotation o表 = l表[i索引];
            int i类型 = -1;
            try { i类型 = o表.Type; } catch { }
            if (!DpTableCore.可批量编辑(i类型))
            {
                s错误 = "当前表格为自动生成表格（" + DpTableCore.类型名(i类型) + "），只读，仅支持一键整理格式。";
                return null;
            }
            return o表;
        }

        IModelDoc2 取当前工程图(out string s错误)
        {
            s错误 = "";
            IModelDoc2 o文档 = null;
            try { o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; }
            catch { o文档 = null; }
            if (o文档 == null)
            {
                s错误 = "当前没有打开任何文档，请先打开工程图。";
                return null;
            }
            int i类型 = 0;
            try { i类型 = o文档.GetType(); } catch { }
            if (i类型 != (int)swDocumentTypes_e.swDocDRAWING)
            {
                s错误 = "当前文档不是工程图，表格工具只支持工程图。";
                return null;
            }
            return o文档;
        }

        void 加表(ITableAnnotation o表)
        {
            if (o表 == null) return;
            string s名 = 取标注名(o表);
            if (s名.Length > 0)
            {
                for (int i = 0; i < l表.Count; i++)
                    if (string.Equals(取标注名(l表[i]), s名, StringComparison.Ordinal)) return;
            }
            else
            {
                for (int i = 0; i < l表.Count; i++)
                    if (l表[i] == o表) return;
            }
            l表.Add(o表);
        }

        static string 取标注名(ITableAnnotation o表)
        {
            try
            {
                Annotation o注 = o表.GetAnnotation() as Annotation;
                if (o注 != null) return o注.GetName() ?? "";
            }
            catch { }
            return "";
        }

        static Dp表格字体 解析表格字体(ITextFormat o格式)
        {
            if (o格式 == null) return null;
            Dp表格字体 o字体 = new Dp表格字体();
            o字体.n字号pt = 0; // 0 表示本次未读到字号，交给上层回退到表格默认字体
            bool b读到 = false;
            try
            {
                string s名 = o格式.TypeFaceName;
                if (!string.IsNullOrWhiteSpace(s名)) { o字体.s字体名 = s名.Trim(); b读到 = true; }
            }
            catch { }
            double nPt = 0;
            // SolidWorks 的 CharHeightInPts 才是表格实际使用的字体磅值（例：图纸字体 12pt 时
            // CharHeight 记的是 3.5mm，直接按 3.5mm 换算成 9.92pt 会让表格预览字号偏小）。
            try { int iPts = o格式.CharHeightInPts; if (iPts > 0) nPt = iPts; } catch { }
            if (nPt <= 0)
            {
                try
                {
                    double n米 = o格式.CharHeight;
                    if (n米 > 0) nPt = n米 * 1000.0 / 25.4 * 72.0;
                }
                catch { }
            }
            if (nPt > 0.1 && nPt < 500.0) { o字体.n字号pt = nPt; b读到 = true; }
            try { o字体.b粗体 = o格式.Bold; b读到 = true; } catch { }
            try { o字体.b斜体 = o格式.Italic; b读到 = true; } catch { }
            try { o字体.b下划线 = o格式.Underline; b读到 = true; } catch { }
            try { o字体.b删除线 = o格式.Strikeout; b读到 = true; } catch { }
            return b读到 ? o字体 : null;
        }

        static Dp表格字体 取有效单元格字体(ITableAnnotation o表, Dp表格字体 表级, int r, int c)
        {
            ITextFormat o格式 = null;
            try { o格式 = o表.GetCellTextFormat(r, c) as ITextFormat; } catch { }
            Dp表格字体 字 = 解析表格字体(o格式);
            Dp表格字体 续 = 表级 ?? new Dp表格字体();
            if (字 == null) return Dp表格字体.规范化(续);
            字 = 字.克隆();
            if (string.IsNullOrWhiteSpace(字.s字体名)) 字.s字体名 = 续.s字体名 ?? "";
            if (字.n字号pt <= 0.1) 字.n字号pt = 续.n字号pt;
            return Dp表格字体.规范化(字);
        }

        static void 写单元格字体(ITableAnnotation o表, Dp表格字体 表级, int r, int c, Dp表格字体 目标字)
        {
            Dp表格字体 字 = Dp表格字体.规范化(目标字);
            TextFormat o格式 = null;
            try { o格式 = o表.GetCellTextFormat(r, c); } catch { }
            if (o格式 == null)
            {
                try { o格式 = o表.GetTextFormat(); } catch { }
            }
            if (o格式 == null) throw new Exception("无法获取第 " + (r + 1) + " 行第 " + (c + 1) + " 列的文本格式对象。");
            try { o格式.TypeFaceName = 字.s字体名; }
            catch (Exception ex) { throw new Exception("设置第 " + (r + 1) + " 行第 " + (c + 1) + " 列字体名失败：" + ex.Message); }
            int iPts = (int)Math.Round(字.n字号pt);
            try { o格式.CharHeightInPts = iPts; }
            catch
            {
                try { o格式.CharHeight = iPts * 25.4 / 72.0 / 1000.0; }
                catch (Exception ex) { throw new Exception("设置第 " + (r + 1) + " 行第 " + (c + 1) + " 列字号失败：" + ex.Message); }
            }
            try
            {
                o格式.Bold = 字.b粗体;
                o格式.Italic = 字.b斜体;
                o格式.Underline = 字.b下划线;
                o格式.Strikeout = 字.b删除线;
            }
            catch (Exception ex) { throw new Exception("设置第 " + (r + 1) + " 行第 " + (c + 1) + " 列字形失败：" + ex.Message); }
            bool b成 = false;
            try { b成 = o表.SetCellTextFormat(r, c, false, o格式); }
            catch (Exception ex) { throw new Exception("写入第 " + (r + 1) + " 行第 " + (c + 1) + " 列字体格式失败：" + ex.Message); }
            if (!b成) throw new Exception("SolidWorks 拒绝设置第 " + (r + 1) + " 行第 " + (c + 1) + " 列的字体格式。");
            Dp表格字体 回 = 取有效单元格字体(o表, 表级, r, c);
            if (回 != null)
            {
                if (Math.Abs(回.n字号pt - iPts) > 0.51)
                    throw new Exception("第 " + (r + 1) + " 行第 " + (c + 1) + " 列字号回读不一致（目标 " + iPts + " pt，实际 " + 回.n字号pt.ToString("0.##") + " pt）。");
                if (回.b粗体 != 字.b粗体 || 回.b斜体 != 字.b斜体 || 回.b下划线 != 字.b下划线 || 回.b删除线 != 字.b删除线)
                    throw new Exception("第 " + (r + 1) + " 行第 " + (c + 1) + " 列字形回读不一致。");
                if (!string.Equals(回.s字体名, 字.s字体名, StringComparison.OrdinalIgnoreCase))
                    DpCostLog.写("字体回读与目标不同（可能被 SolidWorks 替换）：第 " + (r + 1) + " 行第 " + (c + 1) + " 列，目标「" + 字.s字体名 + "」，实际「" + 回.s字体名 + "」。");
            }
        }

        static Dp表格信息 生成信息(int i索引, ITableAnnotation o表)
        {
            Dp表格信息 信息 = new Dp表格信息();
            信息.i索引 = i索引;
            try { 信息.i类型 = o表.Type; } catch { 信息.i类型 = -1; }
            try { 信息.i行数 = o表.RowCount; } catch { }
            try { 信息.i列数 = o表.ColumnCount; } catch { }
            try { 信息.i表头行数 = o表.GetHeaderCount(); } catch { }
            try { 信息.s标题 = o表.Title ?? ""; } catch { }
            信息.s类型名 = DpTableCore.类型名(信息.i类型);
            信息.b可批量编辑 = DpTableCore.可批量编辑(信息.i类型);
            信息.b可整理格式 = DpTableCore.可整理格式(信息.i类型);
            信息.s名称 = "表格 " + (i索引 + 1) + " · " + 信息.s类型名 + " · " + 信息.i行数 + "行×" + 信息.i列数 + "列";
            if (信息.b可批量编辑) 信息.s说明 = "可批量编辑，可一键整理格式";
            else if (信息.b可整理格式) 信息.s说明 = "只读（自动生成），可一键整理格式";
            else 信息.s说明 = "只读，不支持整理格式";
            return 信息;
        }

        // GetViews() 返回按图纸分组的二维数组（每张图纸下标 0 是图纸视图），GetTableAnnotations 返回对象数组；
        // 统一递归展开，避免只按 string[]/Array 处理导致找不到表格。
        static IEnumerable 枚举对象(object o)
        {
            if (o == null) yield break;
            if (o is string) yield break;
            if (o is IView || o is ITableAnnotation)
            {
                yield return o;
                yield break;
            }
            IEnumerable e = o as IEnumerable;
            if (e != null)
            {
                foreach (object 项 in e)
                {
                    foreach (object 子 in 枚举对象(项)) yield return 子;
                }
                yield break;
            }
            yield return o;
        }
    }
}
