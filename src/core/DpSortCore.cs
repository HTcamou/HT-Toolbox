using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DpCostSw
{
    // 零件自动排序参数：与《零件自动排序（优化版）》宏顶部四个 Const 对应。
    public class DpSortOptions
    {
        public bool b自然排序 = true;
        public bool b忽略大小写 = true;
        public bool b倒序排列 = false;
        public bool b显示结果提示 = true;
    }

    public class DpSortMove
    {
        public int i源原下标;
        public int i锚点原下标;
    }

    public class DpSortResult
    {
        public bool b已执行;
        public bool b校验通过;
        public string s错误 = "";
        public string s结果文本 = "";
        public int i件数;
        public int i移动次数;
        public int i失败次数;
        public int i重排轮次;
        public double n排序秒;
        public double n重排秒;
    }

    // 零件自动排序纯逻辑（不依赖 SolidWorks COM），便于自测。
    // 口径沿用 2026-11-21 优化版宏：名称中的连续数字补零到 8 位做自然排序；
    // 只处理顶级零部件；第一轮只移动真正错位的零件，校验不通过再做兜底一轮。
    public static class DpSortCore
    {
        const int i排序键数字位宽 = 8;

        public static string 自然排序键(string s文本)
        {
            if (s文本 == null) s文本 = "";
            StringBuilder sb结果 = new StringBuilder();
            int i长度 = s文本.Length;
            int i = 0;
            while (i < i长度)
            {
                char c = s文本[i];
                if (c >= '0' && c <= '9')
                {
                    int i起 = i;
                    while (i < i长度)
                    {
                        c = s文本[i];
                        if (c < '0' || c > '9') break;
                        i++;
                    }
                    string s数字 = s文本.Substring(i起, i - i起);
                    if (s数字.Length < i排序键数字位宽)
                        sb结果.Append('0', i排序键数字位宽 - s数字.Length);
                    sb结果.Append(s数字);
                }
                else
                {
                    sb结果.Append(c);
                    i++;
                }
            }
            return sb结果.ToString();
        }

        // 返回目标顺序（元素为原下标）。倒序在升序完成后整体反转，与宏一致。
        public static List<int> 计算目标顺序(IList<string> a当前名称, DpSortOptions o)
        {
            if (o == null) o = new DpSortOptions();
            int n = a当前名称 == null ? 0 : a当前名称.Count;
            List<int> l结果 = new List<int>(n);
            if (n == 0) return l结果;

            string[] a键 = new string[n];
            for (int i = 0; i < n; i++)
            {
                string s名 = a当前名称[i] ?? "";
                a键[i] = o.b自然排序 ? 自然排序键(s名) : s名;
                l结果.Add(i);
            }

            StringComparison e比较 = o.b忽略大小写 ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            l结果.Sort(delegate(int a, int b)
            {
                int i比 = string.Compare(a键[a], a键[b], e比较);
                if (i比 != 0) return i比;
                return a.CompareTo(b);
            });

            if (o.b倒序排列) l结果.Reverse();
            return l结果;
        }

        // 第一轮重排计划：按开工时的快照顺序，只移动真正错位的件。
        public static List<DpSortMove> 生成第一轮移动计划(IList<int> a目标, out int i失败次数)
        {
            i失败次数 = 0;
            List<DpSortMove> l计划 = new List<DpSortMove>();
            if (a目标 == null) return l计划;
            int n = a目标.Count;
            List<int> l当前 = new List<int>(n);
            for (int i = 0; i < n; i++) l当前.Add(i);

            for (int i = 0; i < n; i++)
            {
                if (l当前[i] == a目标[i]) continue;
                int j = -1;
                for (int k = i + 1; k < n; k++)
                {
                    if (l当前[k] == a目标[i]) { j = k; break; }
                }
                if (j < 0)
                {
                    i失败次数++;
                    continue;
                }
                DpSortMove 移 = new DpSortMove();
                移.i源原下标 = l当前[j];
                移.i锚点原下标 = l当前[i];
                l计划.Add(移);

                int i暂存 = l当前[j];
                for (int k = j; k > i; k--) l当前[k] = l当前[k - 1];
                l当前[i] = i暂存;
            }
            return l计划;
        }

        // 兜底轮计划：按当前真实名称列表逐个挪到目标名称；用于自测与逻辑核对。
        public static List<DpSortMove> 生成兜底移动计划(IList<string> a当前名称, IList<string> a目标名称, out int i失败次数)
        {
            i失败次数 = 0;
            List<DpSortMove> l计划 = new List<DpSortMove>();
            if (a当前名称 == null || a目标名称 == null || a当前名称.Count != a目标名称.Count) return l计划;
            int n = a目标名称.Count;
            List<string> l当前 = new List<string>(a当前名称);
            for (int i = 0; i < n; i++)
            {
                if (string.Equals(l当前[i] ?? "", a目标名称[i] ?? "", StringComparison.Ordinal)) continue;
                int j = -1;
                for (int k = i + 1; k < n; k++)
                {
                    if (string.Equals(l当前[k] ?? "", a目标名称[i] ?? "", StringComparison.Ordinal)) { j = k; break; }
                }
                if (j < 0)
                {
                    i失败次数++;
                    continue;
                }
                DpSortMove 移 = new DpSortMove();
                移.i源原下标 = j;
                移.i锚点原下标 = i;
                l计划.Add(移);

                string s暂存 = l当前[j];
                for (int k = j; k > i; k--) l当前[k] = l当前[k - 1];
                l当前[i] = s暂存;
            }
            return l计划;
        }

        public static bool 顺序已达标(IList<string> a当前名称, IList<string> a目标名称)
        {
            if (a当前名称 == null || a目标名称 == null) return false;
            if (a当前名称.Count != a目标名称.Count) return false;
            for (int i = 0; i < a目标名称.Count; i++)
            {
                if (!string.Equals(a当前名称[i] ?? "", a目标名称[i] ?? "", StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        public static string 构建结果文本(DpSortResult r)
        {
            if (r == null) return "";
            StringBuilder sb = new StringBuilder();
            sb.Append("零件自动排序完成\r\n\r\n");
            sb.Append("顶级零部件：").Append(r.i件数.ToString(CultureInfo.InvariantCulture)).Append(" 件\r\n");
            sb.Append("实际移动：").Append(r.i移动次数.ToString(CultureInfo.InvariantCulture)).Append(" 次（已就位的不动）\r\n");
            sb.Append("耗时：排序 ").Append(r.n排序秒.ToString("0.00", CultureInfo.InvariantCulture))
                .Append(" 秒 ／ 重排 ").Append(r.n重排秒.ToString("0.00", CultureInfo.InvariantCulture)).Append(" 秒\r\n");
            if (r.i失败次数 > 0)
                sb.Append("重排失败：").Append(r.i失败次数.ToString(CultureInfo.InvariantCulture)).Append(" 次（可能位于文件夹内或位置受限）\r\n");
            if (r.i重排轮次 > 1) sb.Append("已自动重排一轮\r\n");
            if (r.b校验通过)
                sb.Append("顺序校验：通过");
            else
                sb.Append("顺序校验：未通过，请检查是否有零件位于文件夹内或被锁定");
            return sb.ToString();
        }
    }
}