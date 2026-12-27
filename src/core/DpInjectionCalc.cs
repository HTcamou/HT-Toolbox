using System;
using System.Collections.Generic;
using System.Globalization;

namespace DpCostSw
{
    // 注塑用塑料材料：单价为元/kg 库价；行情品种对应生意社橡塑基准价商品名（如 PP(拉丝)、ABS、PC）。
    public class DpInjectionMaterial
    {
        public string s名称 = "";
        public double n单价 = 0;      // 元/kg
        public double n密度 = 0;      // g/cm³
        public string s行情品种 = ""; // 生意社基准价商品名，留空只用库价
        public List<string> a别名 = new List<string>();
    }

    // 注塑机台吨位与小时费率（元/小时）。
    public class DpInjectionMachine
    {
        public double n吨位 = 0;      // T
        public double n小时费率 = 0;  // 元/小时
    }

    // 后处理工序：i计价 0=按件（元/只），1=按工时（元/小时 × 单件工时分钟）。
    public class DpInjectionPostOp
    {
        public string s名称 = "";
        public int i计价 = 0;
        public double n单价 = 0;     // 元/只 或 元/小时
        public double n工时分钟 = 0;  // 单件工时（分钟/只）

        public double 单件金额()
        {
            double n价 = double.IsNaN(n单价) || double.IsInfinity(n单价) ? 0 : Math.Max(0, n单价);
            if (i计价 == 1)
            {
                double n时 = double.IsNaN(n工时分钟) || double.IsInfinity(n工时分钟) ? 0 : Math.Max(0, n工时分钟);
                return n价 / 60.0 * n时;
            }
            return n价;
        }
    }

    // 注塑默认工艺（材料与参数窗保存，作为新图纸首次打开时的默认值）。
    public class DpInjectionDefaults
    {
        public double n总量 = 10000;
        public int i模穴数 = 1;
        public double n型腔压力MPa = 35;
        public double n安全系数 = 1.15;
        public double n冷却系数 = 2.0;   // s/mm²
        public double n辅助时间s = 12;   // 开合模/顶出/保压基础时间
        public double n损耗率 = 15;      // %（水口/流道/料头损耗）
        public double n回用率 = 0;       // %（损耗中可回用比例）
        public double n回收系数 = 0.5;   // 回用料按材料单价折算比例
        public double n良率 = 97;        // %
        public double n模具费 = 0;       // 元
        public double n模具分摊数量 = 10000;
    }

    public class DpInjectionInput
    {
        // 材料
        public string s材料名称 = "";
        public double n材料单价 = 0;     // 元/kg
        public double n材料密度 = 0;     // g/cm³

        // 几何（来自 SolidWorks 或手工）
        public double n体积cm3 = 0;
        public double n表面积dm2 = 0;
        public double n包围盒Xmm = 0;
        public double n包围盒Ymm = 0;
        public double n包围盒Zmm = 0;
        public double n净重 = 0;         // g；0 时按 体积 × 密度 计算

        // 成型参数
        public double n总量 = 10000;
        public int i投影方向 = -1;       // -1 自动（最短边方向），0=X，1=Y，2=Z
        public double n投影填充系数 = 0.75;
        public bool b投影面积手动 = false;
        public double n投影面积cm2 = 0;
        public bool b壁厚手动 = false;
        public double n壁厚mm = 0;
        public double n型腔压力MPa = 35;
        public double n安全系数 = 1.15;
        public int i模穴数 = 1;
        public double n冷却系数 = 2.0;
        public double n辅助时间s = 12;
        public bool b周期手动 = false;
        public double n周期s = 0;
        public double n损耗率 = 15;
        public double n回用率 = 0;
        public double n回收系数 = 0.5;
        public double n良率 = 97;
        public int i机台自动 = 1;         // 1=按推荐吨位自动取费率；0=使用下方指定吨位/费率
        public double n机台吨位 = 0;
        public double n机台小时费率 = 0;
        public List<DpInjectionMachine> a机台表 = null;

        // 后处理
        public List<DpInjectionPostOp> a后处理 = new List<DpInjectionPostOp>();

        // 模具
        public double n模具费 = 0;
        public double n模具分摊数量 = 0;

        // 电镀（可选，复用镀种库/行情）
        public bool b电镀启用 = false;
        public string s电镀名称 = "";
        public int i电镀计价 = 0;        // 0=按重量 元/kg，1=按面积 元/dm²，2=按件 元/只
        public double n电镀单价 = 0;
        public double n电镀面积 = 0;      // dm²
        public double n电镀厚度 = 0;      // μm
        public double n电镀加工费 = 0;    // 元/dm²
        public double n电镀损耗 = 1;      // 损耗系数
        public double n电镀最低消费 = 0;  // 元/批
        public double n电镀挂具费 = 0;    // 元/批
    }

    public class DpInjectionResult
    {
        public double n投影方向实际;      // 0=X，1=Y，2=Z
        public double n估算投影面积cm2;
        public double n投影面积cm2;      // 最终采用
        public double n估算壁厚mm;
        public double n壁厚mm;            // 最终采用
        public double n估算周期s;
        public double n周期s;             // 最终采用
        public double n净重g;
        public double n锁模力T;
        public double n推荐吨位;
        public double n选用吨位;
        public double n采用小时费率;

        public double n材料损耗重量g;
        public double n材料毛费;
        public double n材料回收抵扣;
        public double n单件材料;
        public double n单件成型;
        public double n单件后处理;
        public double n电镀裸费;
        public double n电镀批量;
        public double n单件电镀;
        public double n小计;
        public double n良率损失;
        public double n单件净成本;
        public double n单件模具摊销;
        public double n含模具单件;
        public double n总价;
        public double n含模具总价;
    }

    // 注塑件成本计算核心。默认只算单件净成本（不含模具），模具费单列并另算含模具摊销单件。
    public static class DpInjectionCalc
    {
        public static List<DpInjectionMaterial> 默认塑料材料库()
        {
            List<DpInjectionMaterial> l = new List<DpInjectionMaterial>();
            l.Add(建材料("PP", 10.62, 0.91, "PP(拉丝)", new string[] { "PP", "聚丙烯", "Polypropylene", "Homopolymer" }));
            l.Add(建材料("ABS", 12.15, 1.05, "ABS", new string[] { "ABS", "丙烯腈丁二烯苯乙烯" }));
            l.Add(建材料("PC", 13.47, 1.20, "PC", new string[] { "PC", "聚碳酸酯", "Polycarbonate" }));
            l.Add(建材料("PA66", 17.93, 1.14, "PA66", new string[] { "PA66", "尼龙66", "Nylon66", "聚酰胺66" }));
            l.Add(建材料("PA6", 13.50, 1.13, "PA6", new string[] { "PA6", "尼龙6", "Nylon6", "聚酰胺6" }));
            l.Add(建材料("POM", 13.00, 1.41, "", new string[] { "POM", "赛钢", "聚甲醛", "Delrin", "Acetal" }));
            l.Add(建材料("PBT", 8.83, 1.31, "", new string[] { "PBT", "聚对苯二甲酸丁二醇酯" }));
            l.Add(建材料("PMMA", 14.50, 1.18, "PMMA", new string[] { "PMMA", "亚克力", "有机玻璃", "Acrylic" }));
            l.Add(建材料("PS", 10.97, 1.05, "PS", new string[] { "PS", "聚苯乙烯", "Polystyrene" }));
            l.Add(建材料("PPS", 28.50, 1.35, "PPS", new string[] { "PPS", "聚苯硫醚", "Polyphenylene Sulfide", "PolyphenyleneSulfide", "Ryton", "Fortron" }));
            return l;
        }

        static DpInjectionMaterial 建材料(string s名, double n价, double n密度, string s行情品种, string[] a别名)
        {
            DpInjectionMaterial m = new DpInjectionMaterial();
            m.s名称 = s名;
            m.n单价 = n价;
            m.n密度 = n密度;
            m.s行情品种 = s行情品种 ?? "";
            m.a别名 = new List<string>(a别名);
            return m;
        }

        public static string 默认塑料行情品种(string s名称, List<string> a别名)
        {
            string s = DpCostCalc.归一(s名称);
            if (s == "pp" || s.Contains("聚丙烯")) return "PP(拉丝)";
            if (s == "abs") return "ABS";
            if (s == "pc" || s.Contains("聚碳酸酯")) return "PC";
            if (s == "pa66" || s.Contains("尼龙66")) return "PA66";
            if (s == "pa6" || s.Contains("尼龙6")) return "PA6";
            if (s == "pmma" || s.Contains("亚克力")) return "PMMA";
            if (s == "ps" || s.Contains("聚苯乙烯")) return "PS";
            if (s == "pps" || s.Contains("聚苯硫醚")) return "PPS";
            return "";
        }

        public static List<DpInjectionMachine> 默认机台表()
        {
            List<DpInjectionMachine> l = new List<DpInjectionMachine>();
            double[] a吨 = new double[] { 80, 100, 120, 160, 200, 250, 320, 400, 500, 650 };
            double[] a费 = new double[] { 45, 52, 60, 72, 85, 105, 130, 160, 200, 260 };
            for (int i = 0; i < a吨.Length; i++)
                l.Add(new DpInjectionMachine { n吨位 = a吨[i], n小时费率 = a费[i] });
            return l;
        }

        public static List<DpInjectionPostOp> 默认后处理模板()
        {
            List<DpInjectionPostOp> l = new List<DpInjectionPostOp>();
            l.Add(建后处理("去水口/修边", 0, 0.05, 0));
            l.Add(建后处理("喷涂", 0, 0, 0));
            l.Add(建后处理("丝印", 0, 0, 0));
            l.Add(建后处理("组装", 0, 0, 0));
            return l;
        }

        static DpInjectionPostOp 建后处理(string s名, int i计价, double n单价, double n工时)
        {
            DpInjectionPostOp p = new DpInjectionPostOp();
            p.s名称 = s名;
            p.i计价 = i计价;
            p.n单价 = n单价;
            p.n工时分钟 = n工时;
            return p;
        }

        public static DpInjectionDefaults 默认注塑参数()
        {
            return new DpInjectionDefaults();
        }

        public static DpInjectionMaterial 匹配材料(IList<DpInjectionMaterial> a材料, string s材质名)
        {
            if (a材料 == null || a材料.Count == 0 || string.IsNullOrWhiteSpace(s材质名)) return null;
            string s归一 = DpCostCalc.归一(s材质名);
            if (s归一.Length == 0) return null;
            for (int i = 0; i < a材料.Count; i++)
            {
                DpInjectionMaterial m = a材料[i];
                if (m == null) continue;
                if (DpCostCalc.归一(m.s名称) == s归一) return m;
                if (m.a别名 != null)
                    for (int j = 0; j < m.a别名.Count; j++)
                        if (DpCostCalc.归一(m.a别名[j]) == s归一) return m;
            }
            // 包含匹配取最长命中：避免 PPS、PPS-GF40 之类的材质名先被较短的 PP 别名截走。
            DpInjectionMaterial o最佳 = null;
            int i最佳长度 = 0;
            for (int i = 0; i < a材料.Count; i++)
            {
                DpInjectionMaterial m = a材料[i];
                if (m == null) continue;
                string s名 = DpCostCalc.归一(m.s名称);
                if (s名.Length >= 2 && s名.Length > i最佳长度 && s归一.Contains(s名))
                {
                    o最佳 = m;
                    i最佳长度 = s名.Length;
                }
                if (m.a别名 != null)
                {
                    for (int j = 0; j < m.a别名.Count; j++)
                    {
                        string s别 = DpCostCalc.归一(m.a别名[j]);
                        if (s别.Length >= 2 && s别.Length > i最佳长度 && s归一.Contains(s别))
                        {
                            o最佳 = m;
                            i最佳长度 = s别.Length;
                        }
                    }
                }
            }
            return o最佳;
        }

        public static DpInjectionMaterial 找材料(IList<DpInjectionMaterial> a材料, string s名称)
        {
            if (a材料 == null || string.IsNullOrEmpty(s名称)) return null;
            string s归一 = DpCostCalc.归一(s名称);
            for (int i = 0; i < a材料.Count; i++)
            {
                DpInjectionMaterial m = a材料[i];
                if (m != null && DpCostCalc.归一(m.s名称) == s归一) return m;
            }
            return null;
        }

        // 根据包围盒与投影方向估算投影面积（cm²）：取垂直投影轴的两边面积 × 填充系数。
        public static double 估算投影面积cm2(double x, double y, double z, int i方向, double n填充系数)
        {
            x = Math.Max(0, x); y = Math.Max(0, y); z = Math.Max(0, z);
            if (x <= 0 || y <= 0 || z <= 0) return 0;
            int i实际 = 解析投影方向(x, y, z, i方向);
            double n面积mm2;
            if (i实际 == 0) n面积mm2 = y * z;
            else if (i实际 == 1) n面积mm2 = x * z;
            else n面积mm2 = x * y;
            double n系数 = n填充系数 > 0 ? Math.Min(1, n填充系数) : 0.75;
            return n面积mm2 / 100.0 * n系数;
        }

        // -1=自动选最短包围盒边作为开模方向；否则校验 0/1/2。
        public static int 解析投影方向(double x, double y, double z, int i方向)
        {
            if (i方向 == 0 || i方向 == 1 || i方向 == 2) return i方向;
            if (x <= 0 || y <= 0 || z <= 0) return 2;
            if (x <= y && x <= z) return 0;
            if (y <= z) return 1;
            return 2;
        }

        public static string 投影方向名(int i方向)
        {
            if (i方向 == 0) return "X 向";
            if (i方向 == 1) return "Y 向";
            if (i方向 == 2) return "Z 向";
            return "自动（最短边）";
        }

        // 平均壁厚估算：薄壁件 t ≈ 2V / A；V cm³、A dm² → t mm = 0.2 × V / A。
        public static double 估算平均壁厚mm(double n体积cm3, double n表面积dm2, double n最小包围盒mm)
        {
            double v = Math.Max(0, n体积cm3);
            double a = Math.Max(0, n表面积dm2);
            if (v <= 0 || a <= 0) return 0;
            double t = 0.2 * v / a;
            if (n最小包围盒mm > 0 && t > n最小包围盒mm) t = n最小包围盒mm;
            return t;
        }

        public static double 估算周期s(double n壁厚mm, double n冷却系数, double n辅助时间s)
        {
            double t = Math.Max(0, n壁厚mm);
            double k = Math.Max(0, n冷却系数);
            double aux = Math.Max(0, n辅助时间s);
            return k * t * t + aux;
        }

        public static DpInjectionMachine 匹配机台(double n锁模力T, IList<DpInjectionMachine> a机台)
        {
            if (a机台 == null || a机台.Count == 0) return null;
            double n力 = Math.Max(0, n锁模力T);
            DpInjectionMachine o最小 = null;
            DpInjectionMachine o最大 = null;
            for (int i = 0; i < a机台.Count; i++)
            {
                DpInjectionMachine m = a机台[i];
                if (m == null || m.n吨位 <= 0) continue;
                if (o最小 == null || m.n吨位 < o最小.n吨位) o最小 = m;
                if (o最大 == null || m.n吨位 > o最大.n吨位) o最大 = m;
            }
            if (o最小 == null) return null;
            DpInjectionMachine o匹配 = null;
            for (int i = 0; i < a机台.Count; i++)
            {
                DpInjectionMachine m = a机台[i];
                if (m == null || m.n吨位 <= 0) continue;
                if (m.n吨位 + 1e-9 >= n力 && (o匹配 == null || m.n吨位 < o匹配.n吨位))
                    o匹配 = m;
            }
            return o匹配 ?? o最大;
        }

        public static double 查机台费率(IList<DpInjectionMachine> a机台, double n吨位)
        {
            if (a机台 == null || n吨位 <= 0) return 0;
            for (int i = 0; i < a机台.Count; i++)
            {
                DpInjectionMachine m = a机台[i];
                if (m != null && Math.Abs(m.n吨位 - n吨位) < 1e-6) return Math.Max(0, m.n小时费率);
            }
            return 0;
        }

        public static DpInjectionResult 计算(DpInjectionInput o)
        {
            if (o == null) o = new DpInjectionInput();
            DpInjectionResult r = new DpInjectionResult();

            double n体积 = Math.Max(0, o.n体积cm3);
            double n表面积 = Math.Max(0, o.n表面积dm2);
            double nX = Math.Max(0, o.n包围盒Xmm);
            double nY = Math.Max(0, o.n包围盒Ymm);
            double nZ = Math.Max(0, o.n包围盒Zmm);
            double n密度 = Math.Max(0, o.n材料密度);
            double n材料价 = Math.Max(0, o.n材料单价);
            double n总量 = Math.Max(0, o.n总量);
            int i模穴 = Math.Max(1, o.i模穴数);

            double n净重 = o.n净重 > 0 ? Math.Max(0, o.n净重) : n体积 * n密度;
            r.n净重g = n净重;

            int i方向 = 解析投影方向(nX, nY, nZ, o.i投影方向);
            r.n投影方向实际 = i方向;
            r.n估算投影面积cm2 = 估算投影面积cm2(nX, nY, nZ, i方向, o.n投影填充系数);
            r.n投影面积cm2 = o.b投影面积手动 ? Math.Max(0, o.n投影面积cm2) : r.n估算投影面积cm2;

            double n最小盒 = 0;
            if (nX > 0 && nY > 0 && nZ > 0) n最小盒 = Math.Min(nX, Math.Min(nY, nZ));
            r.n估算壁厚mm = 估算平均壁厚mm(n体积, n表面积, n最小盒);
            r.n壁厚mm = o.b壁厚手动 ? Math.Max(0, o.n壁厚mm) : r.n估算壁厚mm;

            r.n估算周期s = 估算周期s(r.n壁厚mm, o.n冷却系数, o.n辅助时间s);
            r.n周期s = o.b周期手动 ? Math.Max(0, o.n周期s) : r.n估算周期s;

            double n压力 = Math.Max(0, o.n型腔压力MPa);
            double n安全 = Math.Max(0, o.n安全系数);
            r.n锁模力T = r.n投影面积cm2 * n压力 / 100.0 * i模穴 * n安全;

            DpInjectionMachine o匹配 = 匹配机台(r.n锁模力T, o.a机台表);
            r.n推荐吨位 = o匹配 != null ? o匹配.n吨位 : 0;
            double n选用吨位 = o.n机台吨位 > 0 ? o.n机台吨位 : r.n推荐吨位;
            r.n选用吨位 = n选用吨位;
            double n费率 = 0;
            if (o.i机台自动 == 1 || o.n机台小时费率 <= 0)
            {
                if (o匹配 != null) n费率 = Math.Max(0, o匹配.n小时费率);
                if (n费率 <= 0) n费率 = 查机台费率(o.a机台表, n选用吨位);
                if (n费率 <= 0) n费率 = Math.Max(0, o.n机台小时费率);
            }
            else
            {
                n费率 = Math.Max(0, o.n机台小时费率);
            }
            r.n采用小时费率 = n费率;

            double n损耗 = Math.Min(100, Math.Max(0, o.n损耗率)) / 100.0;
            double n回用 = Math.Min(100, Math.Max(0, o.n回用率)) / 100.0;
            double n回收系数 = Math.Max(0, o.n回收系数);
            r.n材料损耗重量g = n净重 * n损耗;
            r.n材料毛费 = n净重 / 1000.0 * n材料价 * (1 + n损耗);
            r.n材料回收抵扣 = n净重 / 1000.0 * n材料价 * n损耗 * n回用 * n回收系数;
            r.n单件材料 = Math.Max(0, r.n材料毛费 - r.n材料回收抵扣);

            r.n单件成型 = n费率 / 3600.0 * r.n周期s / i模穴;

            double n后处理 = 0;
            if (o.a后处理 != null)
            {
                for (int i = 0; i < o.a后处理.Count; i++)
                {
                    DpInjectionPostOp p = o.a后处理[i];
                    if (p == null) continue;
                    n后处理 += Math.Max(0, p.单件金额());
                }
            }
            r.n单件后处理 = n后处理;

            if (o.b电镀启用)
            {
                double n镀价 = Math.Max(0, o.n电镀单价);
                if (o.i电镀计价 == 1)
                    r.n电镀裸费 = Math.Max(0, o.n电镀面积) * n镀价;
                else if (o.i电镀计价 == 2)
                    r.n电镀裸费 = n镀价;
                else
                    r.n电镀裸费 = n净重 / 1000.0 * n镀价;
                double n最低 = Math.Max(0, o.n电镀最低消费);
                double n挂具 = Math.Max(0, o.n电镀挂具费);
                if (n总量 > 0)
                {
                    r.n电镀批量 = Math.Max(r.n电镀裸费 * n总量, n最低) + n挂具;
                    r.n单件电镀 = r.n电镀批量 / n总量;
                }
                else
                {
                    r.n电镀批量 = 0;
                    r.n单件电镀 = r.n电镀裸费;
                }
            }

            r.n小计 = r.n单件材料 + r.n单件成型 + r.n单件后处理 + r.n单件电镀;
            double n良率 = Math.Min(100, Math.Max(0.01, o.n良率));
            r.n良率损失 = r.n小计 * (100.0 / n良率 - 1.0);
            r.n单件净成本 = r.n小计 + r.n良率损失;

            double n分摊数量 = Math.Max(0, o.n模具分摊数量);
            r.n单件模具摊销 = (n分摊数量 > 0 && o.n模具费 > 0) ? o.n模具费 / n分摊数量 : 0;
            r.n含模具单件 = r.n单件净成本 + r.n单件模具摊销;
            r.n总价 = r.n单件净成本 * n总量;
            r.n含模具总价 = r.n含模具单件 * n总量;
            return r;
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
    }
}