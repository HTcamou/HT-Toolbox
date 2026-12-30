using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DpCostSw
{
    // 工程图表格信息（清单项）。
    public class Dp表格信息
    {
        public int i索引;
        public string s名称 = "";
        public string s标题 = "";
        public string s类型名 = "";
        public int i类型;
        public int i行数;
        public int i列数;
        public int i表头行数;
        public bool b可批量编辑;
        public bool b可整理格式;
        public string s说明 = "";
    }

    // 当前工程图表格清单。
    public class Dp表格清单
    {
        public bool b成功;
        public string s错误 = "";
        public string s文档名 = "";
        public List<Dp表格信息> l表 = new List<Dp表格信息>();
    }

    // 单元格字体（取自 SolidWorks 单元格文本格式，预览按相同字体/字号/字形显示）。
    public class Dp表格字体
    {
        public const string 默认字体名 = "Microsoft YaHei UI";
        public const double 默认字号pt = 10.5;
        public string s字体名 = "";
        public double n字号pt = 10.5;
        public bool b粗体;
        public bool b斜体;
        public bool b下划线;
        public bool b删除线;

        public Dp表格字体 克隆()
        {
            return new Dp表格字体
            {
                s字体名 = s字体名 ?? "",
                n字号pt = n字号pt,
                b粗体 = b粗体,
                b斜体 = b斜体,
                b下划线 = b下划线,
                b删除线 = b删除线
            };
        }

        public static Dp表格字体 规范化(Dp表格字体 源)
        {
            Dp表格字体 f = 源 == null ? new Dp表格字体() : 源.克隆();
            f.s字体名 = string.IsNullOrWhiteSpace(f.s字体名) ? 默认字体名 : f.s字体名.Trim();
            if (double.IsNaN(f.n字号pt) || double.IsInfinity(f.n字号pt) || f.n字号pt <= 0.1 || f.n字号pt >= 500.0)
                f.n字号pt = 默认字号pt;
            return f;
        }

        public static bool 相同(Dp表格字体 a, Dp表格字体 b)
        {
            Dp表格字体 x = 规范化(a), y = 规范化(b);
            return string.Equals(x.s字体名, y.s字体名, StringComparison.OrdinalIgnoreCase)
                && Math.Abs(x.n字号pt - y.n字号pt) < 0.01
                && x.b粗体 == y.b粗体 && x.b斜体 == y.b斜体
                && x.b下划线 == y.b下划线 && x.b删除线 == y.b删除线;
        }
    }

    // 单张表格的完整快照（单元格文本、可编辑标记、行高列宽与锁定状态）。
    public class Dp表格数据
    {
        public Dp表格信息 信息 = new Dp表格信息();
        public List<List<string>> l文本 = new List<List<string>>();
        public List<List<bool>> l可编辑 = new List<List<bool>>();
        public List<double> l行高mm = new List<double>();
        public List<double> l列宽mm = new List<double>();
        public List<bool> l锁定行高 = new List<bool>();
        public List<bool> l锁定列宽 = new List<bool>();
        public List<Dp表格合并区域> l合并 = new List<Dp表格合并区域>();
        // 单元格文本对齐（与 SolidWorks 预览/写回保持一致）：水平 0=左 1=居中 2=右；垂直 0=上 1=居中 2=下。
        public List<List<int>> l水平对齐 = new List<List<int>>();
        public List<List<int>> l垂直对齐 = new List<List<int>>();
        // 单元格字体（与 SolidWorks 原表一致）；为空时由预览层回退到默认字体。
        public List<List<Dp表格字体>> l字体 = new List<List<Dp表格字体>>();

        public int 行数
        {
            get { return l文本 == null ? 0 : l文本.Count; }
        }

        public int 列数
        {
            get
            {
                if (l文本 == null || l文本.Count == 0 || l文本[0] == null) return 0;
                return l文本[0].Count;
            }
        }

        public bool 基础可编辑(int r, int c)
        {
            if (l可编辑 == null || r < 0 || r >= l可编辑.Count) return false;
            List<bool> l行 = l可编辑[r];
            if (l行 == null || c < 0 || c >= l行.Count) return false;
            return l行[c];
        }

        // 可编辑 = 基础可编辑且不是合并区域中被覆盖的非左上角单元格。
        public bool 可编辑(int r, int c)
        {
            if (!基础可编辑(r, c)) return false;
            Dp表格合并区域 o区 = DpTableCore.取合并区域(this, r, c);
            if (o区 != null && (r != o区.i起始行 || c != o区.i起始列)) return false;
            return true;
        }

        public string 文本(int r, int c)
        {
            if (l文本 == null || r < 0 || r >= l文本.Count) return "";
            List<string> l行 = l文本[r];
            if (l行 == null || c < 0 || c >= l行.Count) return "";
            return l行[c] ?? "";
        }

        public void 设文本(int r, int c, string s)
        {
            if (l文本 == null || r < 0 || r >= l文本.Count) return;
            while (l文本[r].Count <= c) l文本[r].Add("");
            l文本[r][c] = s ?? "";
        }

        public int 取水平对齐(int r, int c)
        {
            if (l水平对齐 == null || r < 0 || r >= l水平对齐.Count) return 0;
            List<int> l行 = l水平对齐[r];
            if (l行 == null || c < 0 || c >= l行.Count) return 0;
            return l行[c];
        }

        public int 取垂直对齐(int r, int c)
        {
            if (l垂直对齐 == null || r < 0 || r >= l垂直对齐.Count) return 1;
            List<int> l行 = l垂直对齐[r];
            if (l行 == null || c < 0 || c >= l行.Count) return 1;
            return l行[c];
        }

        public Dp表格字体 取字体(int r, int c)
        {
            if (l字体 == null || r < 0 || r >= l字体.Count) return null;
            List<Dp表格字体> l行 = l字体[r];
            if (l行 == null || c < 0 || c >= l行.Count) return null;
            return l行[c];
        }

        public void 确保字体数组()
        {
            if (l字体 == null) l字体 = new List<List<Dp表格字体>>();
            int i列 = 列数;
            while (l字体.Count < 行数) l字体.Add(new List<Dp表格字体>());
            for (int r = 0; r < 行数; r++)
            {
                if (l字体[r] == null) l字体[r] = new List<Dp表格字体>();
                while (l字体[r].Count < i列) l字体[r].Add(null);
            }
        }

        public void 确保对齐数组()
        {
            if (l水平对齐 == null) l水平对齐 = new List<List<int>>();
            if (l垂直对齐 == null) l垂直对齐 = new List<List<int>>();
            int i列 = 列数;
            while (l水平对齐.Count < 行数) l水平对齐.Add(new List<int>());
            while (l垂直对齐.Count < 行数) l垂直对齐.Add(new List<int>());
            for (int r = 0; r < 行数; r++)
            {
                while (l水平对齐[r].Count < i列) l水平对齐[r].Add(0);
                while (l垂直对齐[r].Count < i列) l垂直对齐[r].Add(1);
            }
            确保字体数组();
        }
    }

    public class Dp表格读取结果
    {
        public bool b成功;
        public string s错误 = "";
        public Dp表格数据 数据;
    }

    public class Dp表格单元格修改
    {
        public int i行;
        public int i列;
        public string s新文本 = "";
    }

    public class Dp表格合并区域
    {
        public int i起始行;
        public int i结束行;
        public int i起始列;
        public int i结束列;

        public Dp表格合并区域 克隆()
        {
            Dp表格合并区域 o = new Dp表格合并区域();
            o.i起始行 = i起始行; o.i结束行 = i结束行; o.i起始列 = i起始列; o.i结束列 = i结束列;
            return o;
        }
    }

    public class Dp表格插入操作
    {
        public bool b列;
        public int i插入前索引;
        // false=插入，true=删除（删除后索引指向删除起始行/列）。
        public bool b删除;
    }

    public class Dp表格格式选项
    {
        public bool b设置行高;
        public double n行高mm;
        public bool b设置列宽;
        public double n列宽mm;
        public bool b设置末列宽;
        public double n末列宽mm;
        public bool b锁定行高 = true;
        public bool b锁定列宽 = true;
        public bool b水平居中 = true;
        public bool b垂直居中 = true;
    }

    // 预览中直接拖拽调整后的逐行行高 / 逐列列宽（与格式整理分开：只有被拖动或表格结构变化产生的行列才标记为 true）。
    public class Dp表格尺寸调整
    {
        public List<double> l行高mm = new List<double>();
        public List<double> l列宽mm = new List<double>();
        public List<bool> l改行高 = new List<bool>();
        public List<bool> l改列宽 = new List<bool>();

        public int 改行高数量
        {
            get
            {
                int n = 0;
                if (l改行高 != null)
                    for (int i = 0; i < l改行高.Count; i++) if (l改行高[i]) n++;
                return n;
            }
        }

        public int 改列宽数量
        {
            get
            {
                int n = 0;
                if (l改列宽 != null)
                    for (int i = 0; i < l改列宽.Count; i++) if (l改列宽[i]) n++;
                return n;
            }
        }

        public bool 有修改
        {
            get { return 改行高数量 > 0 || 改列宽数量 > 0; }
        }

        public string 摘要()
        {
            List<string> l = new List<string>();
            if (改行高数量 > 0) l.Add("行高 " + 改行高数量 + " 行");
            if (改列宽数量 > 0) l.Add("列宽 " + 改列宽数量 + " 列");
            return string.Join("、", l.ToArray());
        }

        public Dp表格尺寸调整 克隆()
        {
            Dp表格尺寸调整 o = new Dp表格尺寸调整();
            o.l行高mm = l行高mm == null ? new List<double>() : new List<double>(l行高mm);
            o.l列宽mm = l列宽mm == null ? new List<double>() : new List<double>(l列宽mm);
            o.l改行高 = l改行高 == null ? new List<bool>() : new List<bool>(l改行高);
            o.l改列宽 = l改列宽 == null ? new List<bool>() : new List<bool>(l改列宽);
            return o;
        }
    }

    public class Dp表格写回结果
    {
        public bool b成功;
        public string s错误 = "";
        public int i修改数;
        public string s摘要 = "";
    }

    // SolidWorks 宿主接口（纯逻辑/WPF 窗口与宿主层解耦，便于烟测替换）。
    public interface Dp表格宿主
    {
        Dp表格清单 读取清单();
        Dp表格读取结果 读取表格(int i索引);
        Dp表格写回结果 写回修改(int i索引, IList<Dp表格单元格修改> l修改);
        Dp表格写回结果 写回整表文本(int i索引, Dp表格数据 目标);
        Dp表格写回结果 写回字体格式(int i索引, Dp表格数据 目标);
        Dp表格写回结果 整理格式(int i索引, Dp表格格式选项 选项);
        Dp表格写回结果 设置行列尺寸(int i索引, Dp表格尺寸调整 调整);
        Dp表格写回结果 插入行(int i索引, int i参考行, bool b之后);
        Dp表格写回结果 插入列(int i索引, int i参考列, bool b之后);
        Dp表格写回结果 删除行(int i索引, int i行);
        Dp表格写回结果 删除列(int i索引, int i列);
        Dp表格写回结果 合并单元格(int i索引, int i起始行, int i结束行, int i起始列, int i结束列);
        Dp表格写回结果 拆分单元格(int i索引, int i行, int i列);
    }

    // 工程图表格纯逻辑：类型判定、快照复制、查找替换、剪贴板解析/粘贴、修改对比、格式选项校验与摘要。
    public static class DpTableCore
    {
        public const int 类型_普通 = 0;
        public const int 类型_孔表 = 1;
        public const int 类型_材料明细 = 2;
        public const int 类型_修订表 = 3;
        public const int 类型_焊件切割清单 = 4;
        public const int 类型_标题栏 = 5;
        public const int 类型_焊接表 = 6;
        public const int 类型_折弯系数表 = 7;
        public const int 类型_冲孔表 = 8;
        public const int 类型_一般公差表 = 9;

        public static string 类型名(int i类型)
        {
            switch (i类型)
            {
                case 类型_普通: return "普通表格";
                case 类型_孔表: return "孔表";
                case 类型_材料明细: return "材料明细表";
                case 类型_修订表: return "修订表";
                case 类型_焊件切割清单: return "焊件切割清单";
                case 类型_标题栏: return "标题栏";
                case 类型_焊接表: return "焊接表";
                case 类型_折弯系数表: return "折弯系数表";
                case 类型_冲孔表: return "冲孔表";
                case 类型_一般公差表: return "一般公差表";
                default: return "表格(" + i类型 + ")";
            }
        }

        // 材料明细表、标题栏等由 SolidWorks/模板自动维护，不开放批量文本编辑；普通表格可批量编辑。
        public static bool 可批量编辑(int i类型)
        {
            return i类型 == 类型_普通;
        }

        // 一键整理格式支持普通表格与材料明细表（含模板自动生成的表），其余表不放开避免误改标题栏/修订表。
        public static bool 可整理格式(int i类型)
        {
            return i类型 == 类型_普通 || i类型 == 类型_材料明细;
        }

        public static Dp表格数据 克隆(Dp表格数据 源)
        {
            Dp表格数据 新 = new Dp表格数据();
            if (源 == null) return 新;
            新.信息 = 源.信息;
            新.l文本 = new List<List<string>>();
            新.l可编辑 = new List<List<bool>>();
            for (int r = 0; r < 源.l文本.Count; r++)
            {
                List<string> 旧行 = 源.l文本[r] ?? new List<string>();
                List<string> 新行 = new List<string>();
                for (int c = 0; c < 旧行.Count; c++) 新行.Add(旧行[c] ?? "");
                新.l文本.Add(新行);
                List<bool> 旧编 = 源.l可编辑 != null && r < 源.l可编辑.Count && 源.l可编辑[r] != null
                    ? 源.l可编辑[r] : new List<bool>();
                List<bool> 新编 = new List<bool>();
                for (int c = 0; c < 旧行.Count; c++) 新编.Add(c < 旧编.Count && 旧编[c]);
                新.l可编辑.Add(新编);
            }
            新.l合并 = new List<Dp表格合并区域>();
            if (源.l合并 != null)
                for (int i = 0; i < 源.l合并.Count; i++) if (源.l合并[i] != null) 新.l合并.Add(源.l合并[i].克隆());
            新.l行高mm = 源.l行高mm == null ? new List<double>() : new List<double>(源.l行高mm);
            新.l列宽mm = 源.l列宽mm == null ? new List<double>() : new List<double>(源.l列宽mm);
            新.l锁定行高 = 源.l锁定行高 == null ? new List<bool>() : new List<bool>(源.l锁定行高);
            新.l锁定列宽 = 源.l锁定列宽 == null ? new List<bool>() : new List<bool>(源.l锁定列宽);
            新.l水平对齐 = new List<List<int>>();
            新.l垂直对齐 = new List<List<int>>();
            新.l字体 = new List<List<Dp表格字体>>();
            if (源.l水平对齐 != null)
                for (int r = 0; r < 源.l水平对齐.Count; r++)
                    新.l水平对齐.Add(源.l水平对齐[r] == null ? new List<int>() : new List<int>(源.l水平对齐[r]));
            if (源.l垂直对齐 != null)
                for (int r = 0; r < 源.l垂直对齐.Count; r++)
                    新.l垂直对齐.Add(源.l垂直对齐[r] == null ? new List<int>() : new List<int>(源.l垂直对齐[r]));
            if (源.l字体 != null)
                for (int r = 0; r < 源.l字体.Count; r++)
                {
                    List<Dp表格字体> 新行 = new List<Dp表格字体>();
                    if (源.l字体[r] != null)
                        for (int c = 0; c < 源.l字体[r].Count; c++)
                            新行.Add(源.l字体[r][c] == null ? null : 源.l字体[r][c].克隆());
                    新.l字体.Add(新行);
                }
            新.确保对齐数组();
            return 新;
        }

        // 删除行后平移/收缩合并区域（删除多行从 i起始行 开始连续 i数量 行）。
        public static void 删除行后调整合并(List<Dp表格合并区域> l, int i起始行, int i数量)
        {
            if (l == null || l.Count == 0 || i数量 <= 0) return;
            List<Dp表格合并区域> 新 = new List<Dp表格合并区域>();
            for (int i = 0; i < l.Count; i++)
            {
                Dp表格合并区域 区 = l[i];
                if (区 == null) continue;
                int n起 = -1, n止 = -1;
                for (int r = 区.i起始行; r <= 区.i结束行; r++)
                {
                    if (r >= i起始行 && r < i起始行 + i数量) continue;
                    int nr = r < i起始行 ? r : r - i数量;
                    if (n起 < 0) n起 = nr;
                    n止 = nr;
                }
                if (n起 < 0) continue;
                区.i起始行 = n起; 区.i结束行 = n止;
                if (区.i起始行 == 区.i结束行 && 区.i起始列 == 区.i结束列) continue;
                新.Add(区);
            }
            l.Clear(); l.AddRange(新);
        }

        // 删除列后平移/收缩合并区域。
        public static void 删除列后调整合并(List<Dp表格合并区域> l, int i起始列, int i数量)
        {
            if (l == null || l.Count == 0 || i数量 <= 0) return;
            List<Dp表格合并区域> 新 = new List<Dp表格合并区域>();
            for (int i = 0; i < l.Count; i++)
            {
                Dp表格合并区域 区 = l[i];
                if (区 == null) continue;
                int n起 = -1, n止 = -1;
                for (int c = 区.i起始列; c <= 区.i结束列; c++)
                {
                    if (c >= i起始列 && c < i起始列 + i数量) continue;
                    int nc = c < i起始列 ? c : c - i数量;
                    if (n起 < 0) n起 = nc;
                    n止 = nc;
                }
                if (n起 < 0) continue;
                区.i起始列 = n起; 区.i结束列 = n止;
                if (区.i起始行 == 区.i结束行 && 区.i起始列 == 区.i结束列) continue;
                新.Add(区);
            }
            l.Clear(); l.AddRange(新);
        }
        // 逐字面替换，不做正则；返回替换后的文本。
        public static string 替换文本(string s原, string s查找, string s替换, bool b区分大小写)
        {
            if (string.IsNullOrEmpty(s原) || string.IsNullOrEmpty(s查找)) return s原 ?? "";
            if (s替换 == null) s替换 = "";
            StringComparison 比较 = b区分大小写 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            StringBuilder sb = new StringBuilder();
            int pos = 0;
            while (pos <= s原.Length)
            {
                int idx = s原.IndexOf(s查找, pos, 比较);
                if (idx < 0)
                {
                    sb.Append(s原, pos, s原.Length - pos);
                    break;
                }
                sb.Append(s原, pos, idx - pos);
                sb.Append(s替换);
                pos = idx + s查找.Length;
            }
            return sb.ToString();
        }

        // 对可编辑单元格进行查找替换，返回内容发生变化的单元格数。
        public static int 应用查找替换(Dp表格数据 数据, string s查找, string s替换, bool b区分大小写)
        {
            if (数据 == null || string.IsNullOrEmpty(s查找)) return 0;
            int n = 0;
            for (int r = 0; r < 数据.行数; r++)
            {
                for (int c = 0; c < 数据.列数; c++)
                {
                    if (!数据.可编辑(r, c)) continue;
                    string s旧 = 数据.文本(r, c);
                    string s新 = 替换文本(s旧, s查找, s替换 ?? "", b区分大小写);
                    if (!string.Equals(s旧, s新, StringComparison.Ordinal))
                    {
                        数据.设文本(r, c, s新);
                        n++;
                    }
                }
            }
            return n;
        }

        // 解析 Excel/WPS 复制到剪贴板的表格文本（TSV，支持引号、制表符与换行，自动去掉末尾空行）。
        public static List<List<string>> 解析剪贴板表格(string s文本)
        {
            List<List<string>> l结果 = new List<List<string>>();
            if (string.IsNullOrEmpty(s文本)) return l结果;
            char ch分隔 = '\t';
            if (s文本.IndexOf('\t') < 0 && s文本.IndexOf(',') >= 0 && (s文本.IndexOf('\n') >= 0 || s文本.IndexOf('\r') >= 0))
                ch分隔 = ',';
            List<string> l行 = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool b引号 = false;
            int i = 0;
            while (i < s文本.Length)
            {
                char ch = s文本[i];
                if (b引号)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < s文本.Length && s文本[i + 1] == '"')
                        {
                            sb.Append('"');
                            i += 2;
                            continue;
                        }
                        b引号 = false;
                    }
                    else sb.Append(ch);
                    i++;
                    continue;
                }
                if (ch == '"' && sb.Length == 0)
                {
                    b引号 = true;
                    i++;
                    continue;
                }
                if (ch == ch分隔)
                {
                    l行.Add(sb.ToString());
                    sb.Length = 0;
                    i++;
                    continue;
                }
                if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < s文本.Length && s文本[i + 1] == '\n') i++;
                    l行.Add(sb.ToString());
                    sb.Length = 0;
                    l结果.Add(l行);
                    l行 = new List<string>();
                    i++;
                    continue;
                }
                sb.Append(ch);
                i++;
            }
            if (sb.Length > 0 || l行.Count > 0)
            {
                l行.Add(sb.ToString());
                l结果.Add(l行);
            }
            return l结果;
        }

        // 从起始单元格开始粘贴矩阵，跳过越界与不可编辑单元格；返回发生变化的单元格数。
        public static int 应用粘贴(Dp表格数据 数据, int i起始行, int i起始列, List<List<string>> l矩阵, out int i跳过数)
        {
            i跳过数 = 0;
            if (数据 == null || l矩阵 == null) return 0;
            int n = 0;
            for (int r = 0; r < l矩阵.Count; r++)
            {
                List<string> 行 = l矩阵[r];
                if (行 == null) continue;
                for (int c = 0; c < 行.Count; c++)
                {
                    int tr = i起始行 + r;
                    int tc = i起始列 + c;
                    if (tr < 0 || tr >= 数据.行数 || tc < 0 || tc >= 数据.列数 || !数据.可编辑(tr, tc))
                    {
                        i跳过数++;
                        continue;
                    }
                    string s新 = 行[c] ?? "";
                    if (!string.Equals(数据.文本(tr, tc), s新, StringComparison.Ordinal))
                    {
                        数据.设文本(tr, tc, s新);
                        n++;
                    }
                }
            }
            return n;
        }

        // 对比原始快照与当前工作快照，仅收集可编辑且文本变化的单元格。
        public static List<Dp表格单元格修改> 收集修改(Dp表格数据 原, Dp表格数据 新)
        {
            List<Dp表格单元格修改> l = new List<Dp表格单元格修改>();
            if (原 == null || 新 == null) return l;
            int i行 = Math.Min(原.行数, 新.行数);
            for (int r = 0; r < i行; r++)
            {
                int i列 = Math.Min(原.文本行长度(r), 新.文本行长度(r));
                for (int c = 0; c < i列; c++)
                {
                    if (!原.可编辑(r, c)) continue;
                    string s原 = 原.文本(r, c) ?? "";
                    string s新 = 新.文本(r, c) ?? "";
                    if (!string.Equals(s原, s新, StringComparison.Ordinal))
                    {
                        Dp表格单元格修改 改 = new Dp表格单元格修改();
                        改.i行 = r;
                        改.i列 = c;
                        改.s新文本 = s新;
                        l.Add(改);
                    }
                }
            }
            return l;
        }

        public static int 统计差异(Dp表格数据 原, Dp表格数据 新)
        {
            return 收集修改(原, 新).Count;
        }

        public static Dp表格合并区域 取合并区域(Dp表格数据 数据, int r, int c)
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

        public static bool 合并区域相同(Dp表格合并区域 a, Dp表格合并区域 b)
        {
            if (a == null || b == null) return a == b;
            return a.i起始行 == b.i起始行 && a.i结束行 == b.i结束行
                && a.i起始列 == b.i起始列 && a.i结束列 == b.i结束列;
        }

        public static bool 包含合并区域(List<Dp表格合并区域> l, Dp表格合并区域 区)
        {
            if (l == null || 区 == null) return false;
            for (int i = 0; i < l.Count; i++) if (合并区域相同(l[i], 区)) return true;
            return false;
        }

        // 本地插入行后同步更新合并区域坐标（与 SolidWorks 插入行的区域平移/扩张一致）。
        public static void 插入行后调整合并(List<Dp表格合并区域> l, int i插入前行索引)
        {
            if (l == null) return;
            for (int i = 0; i < l.Count; i++)
            {
                Dp表格合并区域 区 = l[i];
                if (区 == null) continue;
                if (i插入前行索引 <= 区.i起始行) { 区.i起始行++; 区.i结束行++; }
                else if (i插入前行索引 <= 区.i结束行) { 区.i结束行++; }
            }
        }

        public static void 插入列后调整合并(List<Dp表格合并区域> l, int i插入前列索引)
        {
            if (l == null) return;
            for (int i = 0; i < l.Count; i++)
            {
                Dp表格合并区域 区 = l[i];
                if (区 == null) continue;
                if (i插入前列索引 <= 区.i起始列) { 区.i起始列++; 区.i结束列++; }
                else if (i插入前列索引 <= 区.i结束列) { 区.i结束列++; }
            }
        }

        // 本地添加合并区域：校验重叠、只保留左上角文本、其余覆盖单元格清空。
        public static bool 本地合并区域(Dp表格数据 数据, int i起始行, int i结束行, int i起始列, int i结束列, out string s错误)
        {
            s错误 = "";
            if (数据 == null) { s错误 = "没有表格数据。"; return false; }
            if (!校验合并区域(i起始行, i结束行, i起始列, i结束列, out s错误)) return false;
            if (i起始行 > i结束行) { int t = i起始行; i起始行 = i结束行; i结束行 = t; }
            if (i起始列 > i结束列) { int t = i起始列; i起始列 = i结束列; i结束列 = t; }
            if (i结束行 >= 数据.行数 || i结束列 >= 数据.列数) { s错误 = "合并区域超出表格行列范围。"; return false; }
            if (数据.l合并 == null) 数据.l合并 = new List<Dp表格合并区域>();
            for (int i = 0; i < 数据.l合并.Count; i++)
            {
                Dp表格合并区域 旧 = 数据.l合并[i];
                if (旧 == null) continue;
                bool b行交 = !(i结束行 < 旧.i起始行 || i起始行 > 旧.i结束行);
                bool b列交 = !(i结束列 < 旧.i起始列 || i起始列 > 旧.i结束列);
                if (b行交 && b列交)
                {
                    s错误 = "选区与已合并单元格重叠，请先取消合并。";
                    return false;
                }
            }
            Dp表格合并区域 新 = new Dp表格合并区域();
            新.i起始行 = i起始行; 新.i结束行 = i结束行; 新.i起始列 = i起始列; 新.i结束列 = i结束列;
            数据.l合并.Add(新);
            for (int r = i起始行; r <= i结束行; r++)
                for (int c = i起始列; c <= i结束列; c++)
                    if (r != i起始行 || c != i起始列) 数据.设文本(r, c, "");
            return true;
        }

        // 本地取消合并区域，返回是否找到并移除。
        public static bool 本地取消合并(Dp表格数据 数据, int r, int c)
        {
            if (数据 == null || 数据.l合并 == null) return false;
            for (int i = 0; i < 数据.l合并.Count; i++)
            {
                Dp表格合并区域 区 = 数据.l合并[i];
                if (区 == null) continue;
                if (r >= 区.i起始行 && r <= 区.i结束行 && c >= 区.i起始列 && c <= 区.i结束列)
                {
                    数据.l合并.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }
        // 校验合并区域：必须为合法矩形且至少包含两个单元格。
        public static bool 校验合并区域(int i起始行, int i结束行, int i起始列, int i结束列, out string s错误)
        {
            s错误 = "";
            if (i起始行 < 0 || i结束行 < 0 || i起始列 < 0 || i结束列 < 0)
            {
                s错误 = "合并区域坐标无效。";
                return false;
            }
            if (i起始行 > i结束行) { int t = i起始行; i起始行 = i结束行; i结束行 = t; }
            if (i起始列 > i结束列) { int t = i起始列; i起始列 = i结束列; i结束列 = t; }
            if (i起始行 == i结束行 && i起始列 == i结束列)
            {
                s错误 = "请至少选择两个单元格再合并。";
                return false;
            }
            return true;
        }
        public static bool 校验格式选项(Dp表格格式选项 选项, out string s错误)
        {
            s错误 = "";
            if (选项 == null)
            {
                s错误 = "没有格式选项。";
                return false;
            }
            if (选项.b设置行高 && (double.IsNaN(选项.n行高mm) || double.IsInfinity(选项.n行高mm) || 选项.n行高mm < 0.1 || 选项.n行高mm > 500))
            {
                s错误 = "行高需在 0.1～500 mm 之间。";
                return false;
            }
            if (选项.b设置列宽 && (double.IsNaN(选项.n列宽mm) || double.IsInfinity(选项.n列宽mm) || 选项.n列宽mm < 0.1 || 选项.n列宽mm > 2000))
            {
                s错误 = "列宽需在 0.1～2000 mm 之间。";
                return false;
            }
            if (选项.b设置末列宽 && (double.IsNaN(选项.n末列宽mm) || double.IsInfinity(选项.n末列宽mm) || 选项.n末列宽mm < 0.1 || 选项.n末列宽mm > 2000))
            {
                s错误 = "末列宽需在 0.1～2000 mm 之间。";
                return false;
            }
            if (!选项.b设置行高 && !选项.b设置列宽 && !选项.b设置末列宽
                && !选项.b锁定行高 && !选项.b锁定列宽 && !选项.b水平居中 && !选项.b垂直居中)
            {
                s错误 = "请至少填写一项尺寸或勾选一项格式整理操作。";
                return false;
            }
            return true;
        }

        public static string 格式摘要(Dp表格格式选项 选项)
        {
            if (选项 == null) return "";
            List<string> l = new List<string>();
            if (选项.b设置行高) l.Add("行高 " + 数值(选项.n行高mm) + " mm");
            if (选项.b锁定行高) l.Add("锁定行高");
            if (选项.b设置列宽) l.Add("列宽 " + 数值(选项.n列宽mm) + " mm");
            if (选项.b设置末列宽) l.Add("末列宽 " + 数值(选项.n末列宽mm) + " mm");
            if (选项.b锁定列宽) l.Add("锁定列宽（含末列）");
            if (选项.b水平居中) l.Add("水平居中");
            if (选项.b垂直居中) l.Add("垂直居中");
            if (l.Count == 0) return "无格式操作";
            return string.Join("；", l.ToArray());
        }

        static string 数值(double n)
        {
            return n.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }

    internal static class Dp表格数据扩展
    {
        public static int 文本行长度(this Dp表格数据 数据, int r)
        {
            if (数据 == null || 数据.l文本 == null || r < 0 || r >= 数据.l文本.Count || 数据.l文本[r] == null) return 0;
            return 数据.l文本[r].Count;
        }
    }
}
