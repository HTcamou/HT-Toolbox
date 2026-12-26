using System;
using System.Collections.Generic;
using System.Text;

namespace DpCostSw
{
    // 配置改名快照：由宿主读出，core / WPF 不直接碰 SolidWorks。
    public class Dp配置快照
    {
        public bool b成功;
        public string s错误 = "";
        public string s文档名 = "";
        public string s活动配置 = "";
        public List<string> l配置名 = new List<string>();
    }

    // 一行配置改名：s原名称是当前文档里的真实名称，s新名称是界面上的目标名称。
    public class Dp配置改名项
    {
        public string s原名称 = "";
        public string s新名称 = "";
        public bool b当前配置;
        public string s状态 = "";
        public bool b有错误;
        public bool b已改;
    }

    public class Dp配置校验结果
    {
        public bool b可执行;
        public int i待改数;
        public int i错误数;
        public List<string> l错误 = new List<string>();
    }

    public class Dp配置改名步骤
    {
        public int i配置序号;
        public string s从 = "";
        public string s到 = "";
        public bool b临时;
    }

    public class Dp配置改名结果
    {
        public bool b成功;
        public int i已改数;
        public string s错误 = "";
        public string s活动配置 = "";
        public List<string> l最终配置名 = new List<string>();
    }

    // 窗口只通过这个接口读取和执行改名，便于无 SolidWorks 的冒烟测试。
    public interface Dp配置改名宿主
    {
        Dp配置快照 读取配置();
        Dp配置改名结果 执行改名(Dp配置快照 快照, IList<Dp配置改名项> l项);
    }

    // 配置改名的纯逻辑：批量规则、校验、改名步骤规划（含互换名/循环引用处理）。
    public static class DpConfigRenameCore
    {
        public const string s状态_未修改 = "未修改";
        public const string s状态_待改名 = "待改名";
        public const string s状态_已改名 = "已改名（未保存）";
        public const string s状态_名称为空 = "名称为空";
        public const string s状态_非法字符 = "非法字符";
        public const string s状态_名称重复 = "名称重复";

        public static List<Dp配置改名项> 从快照(Dp配置快照 快照)
        {
            List<Dp配置改名项> l = new List<Dp配置改名项>();
            if (快照 == null || 快照.l配置名 == null) return l;
            string s活动 = 快照.s活动配置 ?? "";
            for (int i = 0; i < 快照.l配置名.Count; i++)
            {
                string s名 = 快照.l配置名[i] ?? "";
                Dp配置改名项 项 = new Dp配置改名项();
                项.s原名称 = s名;
                项.s新名称 = s名;
                项.b当前配置 = s名.Length > 0 && string.Equals(s名, s活动, StringComparison.Ordinal);
                l.Add(项);
            }
            return l;
        }

        public static bool 名称合法(string s名, out string s原因, out string s状态)
        {
            s原因 = "";
            s状态 = "";
            if (string.IsNullOrWhiteSpace(s名))
            {
                s原因 = "新名称不能为空。";
                s状态 = s状态_名称为空;
                return false;
            }
            if (s名.IndexOf('/') >= 0 || s名.IndexOf('@') >= 0)
            {
                s原因 = "配置名不能包含 / 或 @。";
                s状态 = s状态_非法字符;
                return false;
            }
            for (int i = 0; i < s名.Length; i++)
            {
                if (s名[i] < ' ')
                {
                    s原因 = "配置名不能包含换行或控制字符。";
                    s状态 = s状态_非法字符;
                    return false;
                }
            }
            return true;
        }

        public static string 替换文本(string s文本, string s查找, string s替换, bool b区分大小写)
        {
            if (string.IsNullOrEmpty(s文本)) return s文本 ?? "";
            if (string.IsNullOrEmpty(s查找)) return s文本;
            string s新 = s替换 ?? "";
            StringComparison 比较 = b区分大小写 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            StringBuilder sb = new StringBuilder();
            int i位置 = 0;
            while (i位置 < s文本.Length)
            {
                int i命中 = s文本.IndexOf(s查找, i位置, 比较);
                if (i命中 < 0)
                {
                    sb.Append(s文本, i位置, s文本.Length - i位置);
                    break;
                }
                sb.Append(s文本, i位置, i命中 - i位置);
                sb.Append(s新);
                i位置 = i命中 + s查找.Length;
            }
            return sb.ToString();
        }

        // 查找替换直接作用于当前“新配置名”，方便先做规则再逐行微调。
        public static int 应用查找替换(IList<Dp配置改名项> l项, string s查找, string s替换, bool b区分大小写)
        {
            if (l项 == null || string.IsNullOrEmpty(s查找)) return 0;
            int i变更行 = 0;
            for (int i = 0; i < l项.Count; i++)
            {
                Dp配置改名项 项 = l项[i];
                if (项 == null) continue;
                string s前 = 项.s新名称 ?? "";
                string s后 = 替换文本(s前, s查找, s替换, b区分大小写);
                if (!string.Equals(s前, s后, StringComparison.Ordinal))
                {
                    项.s新名称 = s后;
                    i变更行++;
                }
            }
            return i变更行;
        }

        public static int 应用前缀(IList<Dp配置改名项> l项, string s前缀)
        {
            if (l项 == null || string.IsNullOrEmpty(s前缀)) return 0;
            int i变更行 = 0;
            for (int i = 0; i < l项.Count; i++)
            {
                Dp配置改名项 项 = l项[i];
                if (项 == null) continue;
                项.s新名称 = s前缀 + (项.s新名称 ?? "");
                i变更行++;
            }
            return i变更行;
        }

        public static int 应用后缀(IList<Dp配置改名项> l项, string s后缀)
        {
            if (l项 == null || string.IsNullOrEmpty(s后缀)) return 0;
            int i变更行 = 0;
            for (int i = 0; i < l项.Count; i++)
            {
                Dp配置改名项 项 = l项[i];
                if (项 == null) continue;
                项.s新名称 = (项.s新名称 ?? "") + s后缀;
                i变更行++;
            }
            return i变更行;
        }

        // 重置只把“新名称”恢复为当前“原名称”，不撤销已经应用到 SolidWorks 的改名。
        public static void 恢复原名(IList<Dp配置改名项> l项)
        {
            if (l项 == null) return;
            for (int i = 0; i < l项.Count; i++)
            {
                Dp配置改名项 项 = l项[i];
                if (项 != null) 项.s新名称 = 项.s原名称 ?? "";
            }
        }

        // 统一校验并把每行状态写回 l项；名称查重按 SolidWorks 规则忽略大小写。
        public static Dp配置校验结果 校验(IList<Dp配置改名项> l项)
        {
            Dp配置校验结果 r = new Dp配置校验结果();
            if (l项 == null) return r;
            int n = l项.Count;
            Dictionary<string, int> 已出现 = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            bool[] 有错 = new bool[n];
            string[] 状态 = new string[n];
            for (int i = 0; i < n; i++)
            {
                Dp配置改名项 项 = l项[i];
                if (项 == null) continue;
                string s新 = 项.s新名称 ?? "";
                string s原因, s基础状态;
                if (!名称合法(s新, out s原因, out s基础状态))
                {
                    有错[i] = true;
                    状态[i] = s基础状态;
                    r.i错误数++;
                    r.l错误.Add("第 " + (i + 1) + " 行：" + s原因);
                    continue;
                }
                int i首次;
                if (已出现.TryGetValue(s新, out i首次))
                {
                    有错[i] = true;
                    有错[i首次] = true;
                    状态[i] = s状态_名称重复;
                    状态[i首次] = s状态_名称重复;
                    r.i错误数++;
                    r.l错误.Add("配置名重复：「" + s新 + "」（第 " + (i首次 + 1) + " 行与第 " + (i + 1) + " 行）。");
                    continue;
                }
                已出现[s新] = i;
            }
            int i待改 = 0;
            for (int i = 0; i < n; i++)
            {
                Dp配置改名项 项 = l项[i];
                if (项 == null) continue;
                if (有错[i])
                {
                    项.b有错误 = true;
                    项.s状态 = 状态[i] ?? s状态_非法字符;
                    continue;
                }
                项.b有错误 = false;
                bool b变化 = !string.Equals(项.s原名称 ?? "", 项.s新名称 ?? "", StringComparison.Ordinal);
                if (b变化)
                {
                    项.s状态 = s状态_待改名;
                    i待改++;
                }
                else
                {
                    项.s状态 = 项.b已改 ? s状态_已改名 : s状态_未修改;
                }
            }
            r.i待改数 = i待改;
            r.b可执行 = r.i错误数 == 0 && i待改 > 0;
            return r;
        }

        // 规划逐项改名步骤：目标名被其它待改名配置占用时，自动走临时名中转，支持互换名。
        public static List<Dp配置改名步骤> 规划改名步骤(IList<Dp配置改名项> l项, Func<string> f临时名)
        {
            List<Dp配置改名步骤> l步骤 = new List<Dp配置改名步骤>();
            if (l项 == null) return l步骤;
            int n = l项.Count;
            string[] l当前 = new string[n];
            string[] l目标 = new string[n];
            bool[] l待 = new bool[n];
            bool b有待 = false;
            for (int i = 0; i < n; i++)
            {
                Dp配置改名项 项 = l项[i];
                l当前[i] = 项 == null ? "" : (项.s原名称 ?? "");
                l目标[i] = 项 == null ? "" : (项.s新名称 ?? "");
                if (项 != null && !string.Equals(l当前[i], l目标[i], StringComparison.Ordinal))
                {
                    l待[i] = true;
                    b有待 = true;
                }
            }
            if (!b有待) return l步骤;

            while (true)
            {
                int i就绪 = -1;
                for (int i = 0; i < n; i++)
                {
                    if (!l待[i]) continue;
                    bool b被占 = false;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || !l待[j]) continue;
                        if (string.Equals(l当前[j], l目标[i], StringComparison.OrdinalIgnoreCase))
                        {
                            b被占 = true;
                            break;
                        }
                    }
                    if (!b被占)
                    {
                        i就绪 = i;
                        break;
                    }
                }
                if (i就绪 >= 0)
                {
                    Dp配置改名步骤 步 = new Dp配置改名步骤();
                    步.i配置序号 = i就绪;
                    步.s从 = l当前[i就绪];
                    步.s到 = l目标[i就绪];
                    步.b临时 = false;
                    l步骤.Add(步);
                    l当前[i就绪] = l目标[i就绪];
                    l待[i就绪] = false;
                    continue;
                }

                int i循环 = -1;
                for (int i = 0; i < n; i++)
                {
                    if (l待[i]) { i循环 = i; break; }
                }
                if (i循环 < 0) break;
                string s临时 = 生成临时名(l当前, l目标, f临时名);
                Dp配置改名步骤 临时步 = new Dp配置改名步骤();
                临时步.i配置序号 = i循环;
                临时步.s从 = l当前[i循环];
                临时步.s到 = s临时;
                临时步.b临时 = true;
                l步骤.Add(临时步);
                l当前[i循环] = s临时;
            }
            return l步骤;
        }

        static string 生成临时名(string[] l当前, string[] l目标, Func<string> f临时名)
        {
            for (int k = 0; k < 500; k++)
            {
                string s临时 = f临时名 == null ? null : f临时名();
                if (string.IsNullOrEmpty(s临时))
                    s临时 = "__HT改临时_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                string s原因, s状态;
                if (!名称合法(s临时, out s原因, out s状态)) continue;
                bool b冲突 = false;
                for (int i = 0; i < l当前.Length; i++)
                {
                    if (string.Equals(l当前[i], s临时, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(l目标[i], s临时, StringComparison.OrdinalIgnoreCase))
                    {
                        b冲突 = true;
                        break;
                    }
                }
                if (!b冲突) return s临时;
            }
            // 极端兜底：带时间戳与随机数，正常不会走到这里。
            return "__HT改临时_" + DateTime.Now.Ticks.ToString("x") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }
    }
}