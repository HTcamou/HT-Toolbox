using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DpCostSw
{
    public class DpCostMaterial
    {
        public string s名称 = "";
        public double n单价 = 0;       // 元/kg（库价，行情缺失时兜底）
        public double n密度 = 0;       // g/cm³
        public string s行情品种 = "";  // 对应长江有色移动行情接口的品种名，如“T2紫铜棒”；可写“品种@市场”
        public List<string> a别名 = new List<string>();
    }

    public class DpCostProcess
    {
        public string s名称 = "";
        public double n单价 = 0;       // 元/只
    }

    // 镀种行情/工艺模板：金属行情品种 + 镀层密度/厚度 + 加工费/损耗，用于按面积计价时算 元/dm²。
    public class DpCostPlating
    {
        public string s名称 = "";        // 镀金、镀银、镀镍...
        public string s行情品种 = "";    // 长江有色品种名，可写“品种@市场”，如 99黄金@上海地区
        public double n密度 = 0;         // g/cm³（镀层金属密度）
        public double n默认厚度 = 0;     // μm
        public double n加工费 = 0;       // 元/dm²（参考加工费，可改）
        public double n损耗系数 = 1.0;   // 乘在金属材料成本上，1=理论用量
    }

    public class DpCostDefaults
    {
        public double n总量 = 10000;
        public double n料棒长度 = 2500;
        public double n料尾长度 = 250;
        public double n损耗率 = 10;     // 百分数
        public double n废料系数 = 0.6;
        public double n速度 = 4;        // 件/分
        public double n工时价 = 10;     // 元/小时
        public double n每天时长 = 10;   // 小时
        public double n刀宽 = 1.5;      // 单件长度余量 mm（切断刀宽）
        public bool b电镀启用 = false;
        public string s电镀名称 = "镀镍";
        public int i电镀计价 = 0;        // 0=按重量 元/kg（用净重），1=按面积 元/dm²，2=按件 元/只
        public double n电镀单价 = 0;
        public double n电镀最低消费 = 0; // 元/批
        public double n电镀挂具费 = 0;   // 元/批（挂具/开缸/运费等）
    }

    public class DpCostInput
    {
        public string s材料名称 = "";
        public double n材料单价 = 0;    // 元/kg
        public double n材料密度 = 0;    // g/cm³
        public double n直径 = 0;        // 料棒直径 mm
        public double n零件长度 = 0;    // 图纸零件长度 mm
        public double n刀宽 = 0;        // 单件长度余量（刀宽）mm
        public double n净重 = 0;        // g
        public double n总量 = 0;        // 只
        public double n料棒长度 = 0;    // mm
        public double n料尾长度 = 0;    // mm
        public double n损耗率 = 0;      // 百分数 0-100
        public double n废料系数 = 0;
        public double n速度 = 0;        // 件/分
        public double n工时价 = 0;      // 元/小时
        public double n每天时长 = 0;    // 小时
        public List<DpCostProcess> a工序 = new List<DpCostProcess>();
        public bool b电镀启用 = false;
        public string s电镀名称 = "";
        public int i电镀计价 = 0;        // 0=按重量 元/kg，1=按面积 元/dm²，2=按件 元/只
        public double n电镀单价 = 0;
        public double n电镀面积 = 0;     // dm²（按面积计价时使用）
        public double n电镀厚度 = 0;     // μm（按面积时的镀层厚度，界面校验/展示用）
        public double n电镀加工费 = 0;   // 元/dm²
        public double n电镀损耗 = 1;     // 损耗系数
        public double n电镀最低消费 = 0; // 元/批
        public double n电镀挂具费 = 0;   // 元/批
    }

    public class DpCostResult
    {
        public double n下料长度;
        public double n截面积;
        public double n段重量;
        public double n棒重量;
        public double n棒单价;
        public double n单根产量;
        public double n单件材料;
        public double n所需根数;
        public double n整根采购根数;   // 所需根数向上取整（整根采购参考，不改变主口径）
        public double n整根单件材料;   // 按整根采购根数摊薄到总量的单件材料参考成本
        public double n棒总成本;
        public double n废料单价;
        public double n废料占比;
        public double n废料重量;
        public double n单件废料;
        public double n单件加工;
        public double n加工小时;
        public double n加工天数;
        public double n日产量;
        public double n工序合计;
        public double n电镀裸费;   // 元/只：按重量/面积/按件算出的基础电镀费（未摊最低消费/挂具费）
        public double n电镀批量;   // 元/批：max(裸费×总量, 最低消费) + 挂具/开缸费
        public double n单件电镀;   // 元/只：摊薄后的单件电镀成本
        public double n单价;
        public double n总价;
    }

    // 车制件成本计算核心。
    // 口径沿用《车制件成本计算》模板：唯一差异是按用户要求圆周率用 Math.PI（不再固定 3.14），
    // 并新增“刀宽”单件长度余量：下料长度 = 零件长度 + 刀宽，参与段重量和单根产量。
    public static class DpCostCalc
    {
        public static DpCostResult 计算(DpCostInput o)
        {
            if (o == null) o = new DpCostInput();
            DpCostResult r = new DpCostResult();

            double n总量 = Math.Max(0, o.n总量);
            // 棒料只有整数 / 0.5 / 0.1 档规格，最细也要向上规整到 0.1 mm，不能直接拿图纸小数当棒料直径。
            double n直径 = Math.Max(0, o.n直径);
            if (n直径 > 0) n直径 = 规整棒料直径(n直径, 3);
            double n零件长度 = Math.Max(0, o.n零件长度);
            double n刀宽 = Math.Max(0, o.n刀宽);
            double n净重 = Math.Max(0, o.n净重);
            double n材料单价 = Math.Max(0, o.n材料单价);
            double n密度 = Math.Max(0, o.n材料密度);
            double n料棒长度 = Math.Max(0, o.n料棒长度);
            double n料尾长度 = Math.Max(0, o.n料尾长度);
            double n损耗 = Math.Min(100, Math.Max(0, o.n损耗率)) / 100.0;
            double n废料系数 = Math.Max(0, o.n废料系数);
            double n速度 = Math.Max(0, o.n速度);
            double n工时价 = Math.Max(0, o.n工时价);
            double n每天时长 = Math.Max(0, o.n每天时长);

            // 下料长度：图纸零件长度 + 每件刀宽余量
            double n下料长度 = n零件长度 + n刀宽;
            double n截面积 = Math.PI * Math.Pow(n直径 / 2.0, 2);
            double n段重量 = n截面积 * n下料长度 / 1000.0 * n密度;   // 零件料棒段重量 g
            double n棒重量 = n截面积 * n料棒长度 / 1000.0 * n密度;   // 单根料棒重量 g
            double n棒单价 = n棒重量 / 1000.0 * n材料单价;           // 单根料棒单价 元
            double n单根产量 = n下料长度 > 0 ? Math.Max(0, (n料棒长度 - n料尾长度) / n下料长度) : 0;
            double n单件材料 = n单根产量 > 0 ? n棒单价 / n单根产量 : 0;
            double n所需根数 = n单根产量 > 0 ? n总量 / n单根产量 : 0;
            double n整根采购根数 = n所需根数 > 0 ? Math.Ceiling(n所需根数 - 1e-9) : 0;
            double n整根单件材料 = (n总量 > 0 && n整根采购根数 > 0)
                ? n棒单价 * n整根采购根数 / n总量 : n单件材料;
            double n棒总成本 = n棒单价 * n所需根数;

            // 废料回收
            double n废料单价 = n材料单价 * n废料系数;
            double n废料占比 = n段重量 > 0 ? 1 - n净重 / n段重量 : 0;
            double n废料重量 = Math.Max(0, (n段重量 - n净重) * (1 - n损耗));
            double n单件废料 = n废料重量 / 1000.0 * n废料单价;

            // 车削加工
            double n单件加工 = n速度 > 0 ? n工时价 / 60.0 / n速度 : 0;
            double n加工小时 = n速度 > 0 ? n总量 / n速度 / 60.0 : 0;
            double n加工天数 = (n速度 > 0 && n每天时长 > 0) ? n总量 / n速度 / 60.0 / n每天时长 : 0;
            double n日产量 = n速度 * 60.0 * n每天时长;

            // 二道工序
            double n工序合计 = 0;
            if (o.a工序 != null)
            {
                for (int i = 0; i < o.a工序.Count; i++)
                {
                    DpCostProcess p = o.a工序[i];
                    if (p == null) continue;
                    double n价 = p.n单价;
                    if (!double.IsNaN(n价) && !double.IsInfinity(n价)) n工序合计 += Math.Max(0, n价);
                }
            }

            // 电镀：按重量（净重）/ 按面积（dm²）/ 按件，再叠加每批最低消费与挂具/开缸费并摊到单只
            double n电镀裸费 = 0;
            double n电镀批量 = 0;
            double n单件电镀 = 0;
            if (o.b电镀启用)
            {
                double n电镀单价 = Math.Max(0, o.n电镀单价);
                if (o.i电镀计价 == 1)
                    n电镀裸费 = Math.Max(0, o.n电镀面积) * n电镀单价;
                else if (o.i电镀计价 == 2)
                    n电镀裸费 = n电镀单价;
                else
                    n电镀裸费 = n净重 / 1000.0 * n电镀单价;
                double n最低消费 = Math.Max(0, o.n电镀最低消费);
                double n挂具费 = Math.Max(0, o.n电镀挂具费);
                if (n总量 > 0)
                {
                    n电镀批量 = Math.Max(n电镀裸费 * n总量, n最低消费) + n挂具费;
                    n单件电镀 = n电镀批量 / n总量;
                }
                else
                {
                    n电镀批量 = 0;
                    n单件电镀 = n电镀裸费;
                }
            }

            double n单只 = n单件材料 + n单件加工 - n单件废料 + n工序合计 + n单件电镀;
            double n总价 = n总量 * n单只;

            r.n下料长度 = n下料长度;
            r.n截面积 = n截面积;
            r.n段重量 = n段重量;
            r.n棒重量 = n棒重量;
            r.n棒单价 = n棒单价;
            r.n单根产量 = n单根产量;
            r.n单件材料 = n单件材料;
            r.n所需根数 = n所需根数;
            r.n整根采购根数 = n整根采购根数;
            r.n整根单件材料 = n整根单件材料;
            r.n棒总成本 = n棒总成本;
            r.n废料单价 = n废料单价;
            r.n废料占比 = n废料占比;
            r.n废料重量 = n废料重量;
            r.n单件废料 = n单件废料;
            r.n单件加工 = n单件加工;
            r.n加工小时 = n加工小时;
            r.n加工天数 = n加工天数;
            r.n日产量 = n日产量;
            r.n工序合计 = n工序合计;
            r.n电镀裸费 = n电镀裸费;
            r.n电镀批量 = n电镀批量;
            r.n单件电镀 = n单件电镀;
            r.n单价 = n单只;
            r.n总价 = n总价;
            return r;
        }

        // 棒料直径规格：1=整数（最常见）、2=整 0.5、3=整 0.1（需定制）。全部向上取整，避免买小。
        public static double 规整棒料直径(double n原始直径, int i档位)
        {
            if (double.IsNaN(n原始直径) || double.IsInfinity(n原始直径) || n原始直径 <= 0) return 0;
            double n步长 = i档位 == 2 ? 0.5 : (i档位 == 3 ? 0.1 : 1.0);
            double n份 = Math.Ceiling(n原始直径 / n步长 - 1e-9);
            if (n份 < 1) n份 = 1;
            return Math.Round(n份 * n步长, 3);
        }

        // 判定一个已规整直径属于哪档：1=整料、2=0.5档、3=0.1定制（非 0.1 倍数也按定制提示）。
        public static int 棒料档位(double n直径)
        {
            if (double.IsNaN(n直径) || double.IsInfinity(n直径) || n直径 <= 0) return 0;
            double n十 = n直径 * 10.0;
            if (Math.Abs(n十 - Math.Round(n十)) > 1e-6) return 3;
            if (Math.Abs(n直径 - Math.Round(n直径)) <= 1e-6) return 1;
            double n二 = n直径 * 2.0;
            if (Math.Abs(n二 - Math.Round(n二)) <= 1e-6) return 2;
            return 3;
        }

        public static string 棒料档位名(int i档位)
        {
            if (i档位 == 1) return "整料";
            if (i档位 == 2) return "0.5档";
            if (i档位 == 3) return "定制";
            return "—";
        }

        public static string 棒料圆整名(int i档位)
        {
            if (i档位 == 2) return "0.5档";
            if (i档位 == 3) return "0.1档";
            return "整数";
        }

        public static string 电镀方式名(int i计价)
        {
            if (i计价 == 1) return "按面积";
            if (i计价 == 2) return "按件";
            return "按重量";
        }

        public static string 电镀单位名(int i计价)
        {
            if (i计价 == 1) return "元/dm²";
            if (i计价 == 2) return "元/只";
            return "元/kg";
        }

        // 镀层金属材料成本（元/dm²）：厚度(μm) × 密度(g/cm³) × 0.01 = 每 dm² 金属克数；
        // 再 × 金属价(元/kg)/1000 × 损耗系数。例：金 0.1μm × 19.32 × 789元/g = 15.24348 元/dm²。
        public static double 镀层材料成本(double n金属元每公斤, double n密度, double n厚度um, double n损耗系数)
        {
            double n价 = Math.Max(0, n金属元每公斤);
            double n密 = Math.Max(0, n密度);
            double n厚 = Math.Max(0, n厚度um);
            double n损 = Math.Max(0, n损耗系数);
            return n厚 * n密 * 0.01 * (n价 / 1000.0) * n损;
        }

        // 按镀种行情算出的按面积单价（元/dm²）= 金属成本 + 加工费，保留 3 位小数。
        public static double 按行情电镀单价(double n金属元每公斤, double n密度, double n厚度um, double n加工费, double n损耗系数)
        {
            double n = 镀层材料成本(n金属元每公斤, n密度, n厚度um, n损耗系数) + Math.Max(0, n加工费);
            return Math.Round(n, 3);
        }

        // 常用镀层厚度预设（μm）；镀金按薄金到厚金分档，其他镀种给常规中厚镀层档位。
        public static List<string> 镀种厚度预设(string s镀种)
        {
            string s = 归一(s镀种);
            string[] a;
            if (s.Contains("金"))
                a = new string[] { "0.025", "0.05", "0.075", "0.1", "0.15", "0.2", "0.3", "0.5", "0.8", "1", "1.5", "2", "3" };
            else if (s.Contains("银"))
                a = new string[] { "0.5", "1", "2", "3", "5", "8", "10", "15", "20", "30" };
            else if (s.Contains("铬"))
                a = new string[] { "0.1", "0.2", "0.3", "0.5", "1", "2", "5", "10", "20", "30" };
            else
                a = new string[] { "1", "2", "3", "5", "8", "10", "12", "15", "20", "25", "30" };
            return new List<string>(a);
        }

        static string 镀种匹配键(string s)
        {
            string t = 归一(s);
            if (t.StartsWith("电镀")) t = t.Substring(2);
            if (t.StartsWith("镀")) t = t.Substring(1);
            return t;
        }

        public static DpCostPlating 找镀种(IList<DpCostPlating> a镀种, string s名称)
        {
            if (a镀种 == null || a镀种.Count == 0 || string.IsNullOrWhiteSpace(s名称)) return null;
            string s归一 = 归一(s名称);
            string s键 = 镀种匹配键(s名称);
            for (int i = 0; i < a镀种.Count; i++)
            {
                DpCostPlating p = a镀种[i];
                if (p == null) continue;
                if (归一(p.s名称) == s归一) return p;
                if (s键.Length > 0 && 镀种匹配键(p.s名称) == s键) return p;
            }
            return null;
        }

        public static List<DpCostPlating> 默认镀种库()
        {
            List<DpCostPlating> l = new List<DpCostPlating>();
            l.Add(建镀种("镀金", "99黄金@上海地区", 19.32, 0.1, 3.00, 1.0));
            l.Add(建镀种("镀银", "1#白银@上海地区", 10.5, 2.0, 2.00, 1.0));
            l.Add(建镀种("镀镍", "1#镍@上海地区", 8.9, 2.0, 2.00, 1.0));
            l.Add(建镀种("镀锡", "1#锡@上海地区", 7.28, 3.0, 2.00, 1.0));
            l.Add(建镀种("镀锌", "0#锌@上海地区", 7.14, 5.0, 1.50, 1.0));
            l.Add(建镀种("镀铬", "1#铬@上海地区", 7.19, 0.5, 3.00, 1.0));
            l.Add(建镀种("镀铜", "1#铜@上海地区", 8.96, 2.0, 2.00, 1.0));
            return l;
        }

        static DpCostPlating 建镀种(string s名称, string s行情品种, double n密度, double n默认厚度, double n加工费, double n损耗系数)
        {
            DpCostPlating p = new DpCostPlating();
            p.s名称 = s名称;
            p.s行情品种 = s行情品种;
            p.n密度 = n密度;
            p.n默认厚度 = n默认厚度;
            p.n加工费 = n加工费;
            p.n损耗系数 = n损耗系数;
            return p;
        }

        public static List<DpCostMaterial> 默认材料库()
        {
            List<DpCostMaterial> l = new List<DpCostMaterial>();
            l.Add(建材料("HPb59-1", 73.5, 8.9, "H59黄铜棒", new string[] { "HPb59-1", "C37700", "C3604", "C36000", "59-1" }));
            l.Add(建材料("H62", 74, 8.5, "H62黄铜棒", new string[] { "H62", "C28000" }));
            l.Add(建材料("锡磷青铜", 120, 8.8, "磷铜带", new string[] { "锡磷青铜", "磷青铜", "QSn6.5-0.1", "C5191", "C5210" }));
            l.Add(建材料("紫铜", 115, 8.9, "T2紫铜棒", new string[] { "紫铜", "纯铜", "C11000", "T2", "TU1" }));
            return l;
        }

        static DpCostMaterial 建材料(string s名, double n价, double n密度, string s行情品种, string[] a别名)
        {
            DpCostMaterial m = new DpCostMaterial();
            m.s名称 = s名;
            m.n单价 = n价;
            m.n密度 = n密度;
            m.s行情品种 = s行情品种 ?? "";
            m.a别名 = new List<string>(a别名);
            return m;
        }

        // 旧版配置没有“行情品种”字段时，按材料名称/别名推断默认对应的行情品种。
        public static string 默认行情品种(string s名称, List<string> a别名)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(归一(s名称));
            if (a别名 != null)
                for (int i = 0; i < a别名.Count; i++) sb.Append('|').Append(归一(a别名[i]));
            string s = sb.ToString();
            if (s.Contains("hpb59") || s.Contains("h59") || s.Contains("c3604") || s.Contains("c36000")
                || s.Contains("c37700") || s.Contains("591"))
                return "H59黄铜棒";
            if (s.Contains("h62") || s.Contains("c28000")) return "H62黄铜棒";
            if (s.Contains("锡磷青铜") || s.Contains("磷青铜") || s.Contains("磷铜")
                || s.Contains("qsn") || s.Contains("c5191") || s.Contains("c5210"))
                return "磷铜带";
            if (s.Contains("紫铜") || s.Contains("纯铜") || s.Contains("红铜")
                || s.Contains("c11000") || s.Contains("tu1") || s.Contains("t2"))
                return "T2紫铜棒";
            return "";
        }

        public static DpCostDefaults 默认工艺()
        {
            return new DpCostDefaults();
        }

        public static List<DpCostProcess> 默认工序模板()
        {
            List<DpCostProcess> l = new List<DpCostProcess>();
            l.Add(建工序("掉头打孔", 0.03));
            l.Add(建工序("铣扁", 0));
            l.Add(建工序("铣焊线槽", 0));
            l.Add(建工序("侧孔", 0.03));
            return l;
        }

        static DpCostProcess 建工序(string s名, double n价)
        {
            DpCostProcess p = new DpCostProcess();
            p.s名称 = s名;
            p.n单价 = n价;
            return p;
        }

        // 模板默认输入（紫铜 Ø2×9.2、净重 0.048g、刀宽 1.5mm）。
        public static DpCostInput 默认输入()
        {
            DpCostInput o = new DpCostInput();
            o.s材料名称 = "紫铜";
            o.n材料单价 = 115;
            o.n材料密度 = 8.9;
            o.n直径 = 2;
            o.n零件长度 = 9.2;
            o.n刀宽 = 1.5;
            o.n净重 = 0.048;
            o.n总量 = 10000;
            o.n料棒长度 = 2500;
            o.n料尾长度 = 250;
            o.n损耗率 = 10;
            o.n废料系数 = 0.6;
            o.n速度 = 4;
            o.n工时价 = 10;
            o.n每天时长 = 10;
            o.a工序 = 默认工序模板();
            return o;
        }

        // 数字格式化：千分位 + 固定小数位；非有限数返回“—”。
        public static string 数(double n值, int i位)
        {
            if (double.IsNaN(n值) || double.IsInfinity(n值)) return "—";
            if (Math.Abs(n值) < 1e-12) n值 = 0;
            return n值.ToString("N" + i位, CultureInfo.InvariantCulture);
        }

        // 通用精度文本：保留最多 i最多小数位并去掉末尾 0；用于输入回填、CSV 导出和净重等不能截断的数值。
        public static string 精度文本(double n值, int i最多)
        {
            if (double.IsNaN(n值) || double.IsInfinity(n值)) return "";
            if (Math.Abs(n值) < 1e-12) n值 = 0;
            if (i最多 < 0) i最多 = 0;
            string s格式 = i最多 == 0 ? "0" : "0." + new string('#', i最多);
            return n值.ToString(s格式, CultureInfo.InvariantCulture);
        }

        // 输入框回填用：去掉无意义的末尾 0（最多 3 位小数）。
        public static string 输入文本(double n值)
        {
            return 精度文本(n值, 3);
        }

        // 净重/重量专用：最多 4 位小数，避免小零件自动净重被 3 位格式四舍五入掉。
        public static string 重量文本(double n值)
        {
            return 精度文本(n值, 4);
        }

        // 电镀面积（dm²）专用：小零件面积常为 0.00xxxx dm²，保留最多 8 位小数并去掉末尾 0，避免被截断。
        public static string 面积文本(double n值)
        {
            return 精度文本(n值, 8);
        }

        // 宽松取数：空串/非法返回 0。
        public static double 取数(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            double n;
            if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return n;
            return 0;
        }

        public static bool 试取数(string s, out double n)
        {
            n = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            double n值;
            if (!double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out n值)) return false;
            if (double.IsNaN(n值) || double.IsInfinity(n值)) return false;
            n = n值;
            return true;
        }

        // 材质名归一：小写、去空白和分隔符，便于 C11000(紫铜) 这类写法匹配。
        public static string 归一(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) continue;
                if (c == '-' || c == '_' || c == '/' || c == '(' || c == ')' || c == '（' || c == '）'
                    || c == '，' || c == ',' || c == '·' || c == '[' || c == ']' || c == '【' || c == '】') continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        public static DpCostMaterial 匹配材料(IList<DpCostMaterial> a材料, string s材质名)
        {
            if (a材料 == null || a材料.Count == 0 || string.IsNullOrWhiteSpace(s材质名)) return null;
            string s归一 = 归一(s材质名);
            if (s归一.Length == 0) return null;

            for (int i = 0; i < a材料.Count; i++)
            {
                DpCostMaterial m = a材料[i];
                if (m == null) continue;
                if (归一(m.s名称) == s归一) return m;
                if (m.a别名 != null)
                    for (int j = 0; j < m.a别名.Count; j++)
                        if (归一(m.a别名[j]) == s归一) return m;
            }
            for (int i = 0; i < a材料.Count; i++)
            {
                DpCostMaterial m = a材料[i];
                if (m == null) continue;
                string s名 = 归一(m.s名称);
                if (s名.Length > 0 && s归一.Contains(s名)) return m;
                if (m.a别名 != null)
                {
                    for (int j = 0; j < m.a别名.Count; j++)
                    {
                        string s别 = 归一(m.a别名[j]);
                        if (s别.Length >= 2 && s归一.Contains(s别)) return m;
                    }
                }
            }
            return null;
        }

        public static DpCostMaterial 找材料(IList<DpCostMaterial> a材料, string s名称)
        {
            if (a材料 == null || string.IsNullOrEmpty(s名称)) return null;
            string s归一 = 归一(s名称);
            for (int i = 0; i < a材料.Count; i++)
            {
                DpCostMaterial m = a材料[i];
                if (m != null && 归一(m.s名称) == s归一) return m;
            }
            return null;
        }

        static readonly Regex o图号正则 = new Regex(@"DP\d+(?:\.\d+)+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // 从文件名/路径/标题提取 DP 图号（如 DP7.740.1025）；没有则返回去扩展名的文件名。
        public static string 取图号(string s路径或标题)
        {
            if (string.IsNullOrWhiteSpace(s路径或标题)) return "";
            string s文本 = s路径或标题.Trim();
            try
            {
                string s名 = Path.GetFileName(s文本);
                if (!string.IsNullOrEmpty(s名)) s文本 = s名;
            }
            catch { }
            Match m = o图号正则.Match(s文本);
            if (m.Success) return m.Value.ToUpperInvariant();
            try { return Path.GetFileNameWithoutExtension(s文本); }
            catch { return s文本; }
        }

        public static string Csv转义(string s)
        {
            if (s == null) return "";
            if (s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}