using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Media;

namespace DpCostSw
{
    // 无 SolidWorks 的纯核心自测：成本口径（π / 刀宽）、默认库、材质匹配、图号、
    // 大盘解析与缓存、参数存储与容灾。
    public static class TestApi
    {
        static int i通过 = 0;
        static int i失败 = 0;

        // 长江有色移动行情接口样例：含 4 个目标品种、均价为空取低高均值、元/公斤换算、停报跳过。
        const string s行情样例 = @"{
  ""success"": true,
  ""body"": {
    ""priceList"": [
      {""productSortName"":""磷铜带"",""marketName"":""佛山现货"",""avgPrice"":96450,""minPrice"":96350,""maxPrice"":96550,""unit"":""元/吨"",""remark"":""不含税"",""publishDateTime"":""2026-12-21 10:42:45""},
      {""productSortName"":""T2紫铜棒"",""marketName"":""上海地区"",""avgPrice"":100200,""minPrice"":100100,""maxPrice"":100300,""unit"":""元/吨"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""H62黄铜棒"",""marketName"":""上海地区"",""avgPrice"":75750,""minPrice"":75500,""maxPrice"":76000,""unit"":""元/吨"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""H59黄铜棒"",""marketName"":""上海地区"",""avgPrice"":71400,""unit"":""元/吨"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""H65黄铜棒"",""marketName"":"""",""avgPrice"":null,""minPrice"":60000,""maxPrice"":62000,""unit"":""元/吨"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""H70黄铜棒"",""marketName"":""广东有色"",""avgPrice"":70.5,""unit"":""元/公斤"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""99黄金"",""marketName"":""上海地区"",""avgPrice"":789,""unit"":""元/克"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""1#白银"",""marketName"":""上海地区"",""avgPrice"":10395,""unit"":""元/千克"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""1#镍"",""marketName"":""上海地区"",""avgPrice"":116600,""unit"":""元/吨"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""},
      {""productSortName"":""停报品种"",""marketName"":""上海地区"",""avgPrice"":0,""minPrice"":0,""maxPrice"":0,""unit"":""元/吨"",""remark"":""含税"",""publishDateTime"":""2026-12-21 10:40:19""}
    ]
  }
}";

        public static int Main(string[] args)
        {
            string s根 = Path.Combine(Path.GetTempPath(), "DpCostTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(s根);
            Environment.SetEnvironmentVariable("DPCOST_CONFIG_DIR", Path.Combine(s根, "配置"));
            Environment.SetEnvironmentVariable("DPCOST_LOG_DIR", Path.Combine(s根, "日志"));
            Environment.SetEnvironmentVariable("DPCOST_NO_NET", "1");
            try
            {
                测默认基线();
                测电镀();
                测镀种行情与厚度();
                测走势与面积文本();
                测圆周率();
                测棒料规格();
                测刀宽();
                测废料与边界();
                测默认库与匹配();
                测文本与取号();
                测大盘();
                测参数存储();
                测注塑成本();
                测配置改名();
                测属性同步();
                测检查更新();
                测更新窗冻结刷();
                测本轮修复();
                测表格工具();
                测排序与品牌();
            }
            catch (Exception ex)
            {
                i失败++;
                try { Console.WriteLine("未捕获异常类型：" + ex.GetType().FullName); } catch { }
                try { Console.WriteLine("消息：" + ex.Message); } catch { }
                try { if (ex.InnerException != null) Console.WriteLine("内部：" + ex.InnerException.GetType().FullName + " / " + ex.InnerException.Message); } catch { }
            }
            Console.WriteLine();
            Console.WriteLine("汇总：通过 " + i通过 + " 项，失败 " + i失败 + " 项");
            try { Directory.Delete(s根, true); } catch { }
            return i失败 == 0 ? 0 : 1;
        }

        static void 真(string s名, bool b)
        {
            if (b) { i通过++; }
            else { i失败++; Console.WriteLine("FAIL " + s名); }
        }

        static void 近似(string s名, double n实际, double n期望, double n容差)
        {
            bool b = !double.IsNaN(n实际) && !double.IsInfinity(n实际)
                && Math.Abs(n实际 - n期望) <= n容差;
            if (b) { i通过++; }
            else
            {
                i失败++;
                Console.WriteLine("FAIL " + s名 + "：实际 " + n实际.ToString("R") + "，期望 "
                    + n期望.ToString("R") + "（容差 " + n容差 + "）");
            }
        }

        static void 串(string s名, string s实际, string s期望)
        {
            if (s实际 == s期望) { i通过++; }
            else { i失败++; Console.WriteLine("FAIL " + s名 + "：实际 [" + s实际 + "]，期望 [" + s期望 + "]"); }
        }

        static DpCostProcess 新建工序(string s名, double n价)
        {
            DpCostProcess p = new DpCostProcess();
            p.s名称 = s名;
            p.n单价 = n价;
            return p;
        }

        static string 名(DpCostMaterial m)
        {
            return m == null ? "" : m.s名称;
        }

        static bool 全有限(DpCostResult r)
        {
            double[] a = new double[] { r.n下料长度, r.n截面积, r.n段重量, r.n棒重量, r.n棒单价, r.n单根产量,
                r.n单件材料, r.n所需根数, r.n棒总成本, r.n废料单价, r.n废料占比, r.n废料重量, r.n单件废料,
                r.n单件加工, r.n加工小时, r.n加工天数, r.n日产量, r.n工序合计,
                r.n电镀裸费, r.n电镀批量, r.n单件电镀, r.n单价, r.n总价 };
            for (int i = 0; i < a.Length; i++)
                if (double.IsNaN(a[i]) || double.IsInfinity(a[i])) return false;
            return true;
        }

        static void 测默认基线()
        {
            DpCostInput o = DpCostCalc.默认输入();
            DpCostResult r = DpCostCalc.计算(o);
            double n截面积 = Math.PI * Math.Pow(o.n直径 / 2.0, 2);
            double n下料 = o.n零件长度 + o.n刀宽;
            double n段重 = n截面积 * n下料 / 1000.0 * o.n材料密度;
            double n棒重 = n截面积 * o.n料棒长度 / 1000.0 * o.n材料密度;
            double n棒价 = n棒重 / 1000.0 * o.n材料单价;
            double n产量 = (o.n料棒长度 - o.n料尾长度) / n下料;
            double n单材 = n棒价 / n产量;
            double n废重 = Math.Max(0, (n段重 - o.n净重) * (1 - o.n损耗率 / 100.0));
            double n废价 = o.n材料单价 * o.n废料系数;
            double n单废 = n废重 / 1000.0 * n废价;
            double n加工 = o.n工时价 / 60.0 / o.n速度;
            double n工序 = 0.06;
            double n单只 = n单材 + n加工 - n单废 + n工序;

            近似("下料长度=零件长+刀宽", r.n下料长度, 10.7, 1e-12);
            近似("截面积用 π", r.n截面积, n截面积, 1e-12);
            近似("截面积≈3.14159265", r.n截面积, 3.141592653589793, 1e-10);
            近似("料棒段重量", r.n段重量, n段重, 1e-12);
            近似("单根料棒重量", r.n棒重量, n棒重, 1e-9);
            近似("单根料棒单价", r.n棒单价, n棒价, 1e-12);
            近似("单根产量", r.n单根产量, n产量, 1e-12);
            近似("单件材料", r.n单件材料, n单材, 1e-12);
            近似("所需根数=总量/单根产量", r.n所需根数, o.n总量 / n产量, 1e-9);
            近似("料棒总成本", r.n棒总成本, n棒价 * (o.n总量 / n产量), 1e-9);
            近似("废料单价", r.n废料单价, n废价, 1e-12);
            近似("废料占比", r.n废料占比, 1.0 - o.n净重 / n段重, 1e-12);
            近似("单件废料重量", r.n废料重量, n废重, 1e-12);
            近似("单件废料价值", r.n单件废料, n单废, 1e-12);
            近似("单件加工", r.n单件加工, n加工, 1e-12);
            近似("加工工时", r.n加工小时, 10000.0 / 4.0 / 60.0, 1e-9);
            近似("加工天数", r.n加工天数, 10000.0 / 4.0 / 60.0 / 10.0, 1e-9);
            近似("日产量", r.n日产量, 4 * 60 * 10, 1e-9);
            近似("二道工序合计", r.n工序合计, n工序, 1e-12);
            近似("单只净成本", r.n单价, n单只, 1e-12);
            近似("总价", r.n总价, n单只 * 10000.0, 1e-9);

            // 新口径验收基线：π + 刀宽 1.5
            近似("验收基线 单只≈0.124297", r.n单价, 0.124297, 2e-6);
            近似("验收基线 总价≈1242.965", r.n总价, 1242.965, 0.01);
            串("单只显示 4 位", DpCostCalc.数(r.n单价, 4), "0.1243");
            串("总价显示 2 位", DpCostCalc.数(r.n总价, 2), "1,242.97");
        }

        static void 测电镀()
        {
            DpCostDefaults g = DpCostCalc.默认工艺();
            真("默认电镀关闭且为镀镍按重量", !g.b电镀启用 && g.s电镀名称 == "镀镍" && g.i电镀计价 == 0
                && g.n电镀单价 == 0 && g.n电镀最低消费 == 0 && g.n电镀挂具费 == 0);
            串("电镀方式名", DpCostCalc.电镀方式名(0) + "|" + DpCostCalc.电镀方式名(1) + "|" + DpCostCalc.电镀方式名(2), "按重量|按面积|按件");
            串("电镀单位名", DpCostCalc.电镀单位名(0) + "|" + DpCostCalc.电镀单位名(1) + "|" + DpCostCalc.电镀单位名(2), "元/kg|元/dm²|元/只");

            DpCostInput o = DpCostCalc.默认输入();
            DpCostResult r关 = DpCostCalc.计算(o);
            真("电镀未启用成本为0", r关.n单件电镀 == 0 && r关.n电镀裸费 == 0 && r关.n电镀批量 == 0);

            DpCostInput o基 = DpCostCalc.默认输入();
            o基.n净重 = 10;
            o基.n总量 = 1000;
            DpCostResult r基 = DpCostCalc.计算(o基);

            DpCostInput o重 = DpCostCalc.默认输入();
            o重.n净重 = 10;
            o重.n总量 = 1000;
            o重.b电镀启用 = true;
            o重.s电镀名称 = "镀镍";
            o重.i电镀计价 = 0;
            o重.n电镀单价 = 20;
            DpCostResult r重 = DpCostCalc.计算(o重);
            近似("电镀按重量 裸费=10g×20元/kg=0.2", r重.n电镀裸费, 0.2, 1e-12);
            近似("电镀按重量 单件=0.2", r重.n单件电镀, 0.2, 1e-12);
            近似("电镀按重量 批量=200", r重.n电镀批量, 200, 1e-9);
            近似("电镀按重量 计入单只", r重.n单价 - r基.n单价, 0.2, 1e-12);
            近似("电镀按重量 计入总价", r重.n总价 - r基.n总价, 200, 1e-9);

            DpCostInput o面基 = DpCostCalc.默认输入();
            o面基.n总量 = 1000;
            DpCostResult r面基 = DpCostCalc.计算(o面基);
            DpCostInput o面 = DpCostCalc.默认输入();
            o面.n总量 = 1000;
            o面.b电镀启用 = true;
            o面.s电镀名称 = "镀锡";
            o面.i电镀计价 = 1;
            o面.n电镀面积 = 0.5;
            o面.n电镀单价 = 100;
            DpCostResult r面 = DpCostCalc.计算(o面);
            近似("电镀按面积 裸费=0.5dm²×100=50", r面.n电镀裸费, 50, 1e-12);
            近似("电镀按面积 单件=50", r面.n单件电镀, 50, 1e-12);
            近似("电镀按面积 批量=50000", r面.n电镀批量, 50000, 1e-9);
            近似("电镀按面积 计入单只", r面.n单价 - r面基.n单价, 50, 1e-9);

            DpCostInput o件 = DpCostCalc.默认输入();
            o件.n总量 = 1000;
            o件.b电镀启用 = true;
            o件.s电镀名称 = "镀银";
            o件.i电镀计价 = 2;
            o件.n电镀单价 = 0.15;
            DpCostResult r件 = DpCostCalc.计算(o件);
            近似("电镀按件 裸费=0.15", r件.n电镀裸费, 0.15, 1e-12);
            近似("电镀按件 单件=0.15", r件.n单件电镀, 0.15, 1e-12);
            近似("电镀按件 批量=150", r件.n电镀批量, 150, 1e-9);

            DpCostInput o低 = DpCostCalc.默认输入();
            o低.n总量 = 100;
            o低.b电镀启用 = true;
            o低.s电镀名称 = "镀镍";
            o低.i电镀计价 = 2;
            o低.n电镀单价 = 0.1;
            o低.n电镀最低消费 = 100;
            o低.n电镀挂具费 = 20;
            DpCostResult r低 = DpCostCalc.计算(o低);
            近似("最低消费 裸费合计10<100 取100+挂具20=120", r低.n电镀批量, 120, 1e-9);
            近似("最低消费 单件=120/100=1.2", r低.n单件电镀, 1.2, 1e-12);
            o低.n电镀单价 = 2;
            DpCostResult r超 = DpCostCalc.计算(o低);
            近似("裸费合计200>最低100 取200+挂具20=220", r超.n电镀批量, 220, 1e-9);
            近似("裸费超过最低 单件=2.2", r超.n单件电镀, 2.2, 1e-12);

            DpCostInput o零 = DpCostCalc.默认输入();
            o零.n总量 = 0;
            o零.b电镀启用 = true;
            o零.i电镀计价 = 2;
            o零.n电镀单价 = 2;
            o零.n电镀最低消费 = 100;
            o零.n电镀挂具费 = 20;
            DpCostResult r零 = DpCostCalc.计算(o零);
            近似("总量0 单件=裸费2", r零.n单件电镀, 2, 1e-12);
            真("总量0 批量费用0且总价0", r零.n电镀批量 == 0 && r零.n总价 == 0);

            DpCostInput o负 = DpCostCalc.默认输入();
            o负.b电镀启用 = true;
            o负.i电镀计价 = 1;
            o负.n电镀面积 = -1;
            o负.n电镀单价 = -5;
            o负.n电镀最低消费 = -10;
            o负.n电镀挂具费 = -10;
            DpCostResult r负 = DpCostCalc.计算(o负);
            真("电镀负值全部按0", r负.n单件电镀 == 0 && r负.n电镀批量 == 0 && 全有限(r负));
            o重.b电镀启用 = false;
            真("关闭电镀后不计入", DpCostCalc.计算(o重).n单件电镀 == 0);
        }

        static void 测镀种行情与厚度()
        {
            List<DpCostPlating> l = DpCostCalc.默认镀种库();
            真("默认镀种库 7 种", l.Count == 7);
            DpCostPlating 金 = DpCostCalc.找镀种(l, "镀金");
            真("默认含镀金", 金 != null);
            if (金 != null)
            {
                串("镀金行情品种", 金.s行情品种, "99黄金@上海地区");
                近似("镀金密度 19.32", 金.n密度, 19.32, 0);
                近似("镀金默认厚度 0.1", 金.n默认厚度, 0.1, 0);
                近似("镀金参考加工费 3", 金.n加工费, 3.0, 0);
                近似("镀金损耗系数 1", 金.n损耗系数, 1.0, 0);
            }
            真("镀金别名 金 可找到", DpCostCalc.找镀种(l, "金") == 金);
            真("镀金别名 电镀金 可找到", DpCostCalc.找镀种(l, "电镀金") == 金);
            真("默认含镀银/镀镍/镀锡/镀锌/镀铬/镀铜",
                DpCostCalc.找镀种(l, "镀银") != null && DpCostCalc.找镀种(l, "镀镍") != null
                && DpCostCalc.找镀种(l, "镀锡") != null && DpCostCalc.找镀种(l, "镀锌") != null
                && DpCostCalc.找镀种(l, "镀铬") != null && DpCostCalc.找镀种(l, "镀铜") != null);
            真("不成镀种回 null", DpCostCalc.找镀种(l, "不存在的镀种") == null);

            List<string> l金厚 = DpCostCalc.镀种厚度预设("镀金");
            真("镀金厚度预设 13 档", l金厚.Count == 13 && l金厚[0] == "0.025" && l金厚.Contains("0.05")
                && l金厚.Contains("0.075") && l金厚.Contains("0.1") && l金厚.Contains("0.2")
                && l金厚.Contains("0.5") && l金厚.Contains("1") && l金厚.Contains("2") && l金厚[12] == "3");
            List<string> l镍厚 = DpCostCalc.镀种厚度预设("镀镍");
            真("镀镍厚度预设非镀金档", l镍厚.Contains("2") && l镍厚.Contains("10") && l镍厚.Contains("30")
                && !l镍厚.Contains("0.025") && !l镍厚.Contains("0.1"));

            // 金 789 元/克 = 789000 元/kg；0.1μm × 19.32 g/cm³ × 0.01 × 789元/g = 15.24348 元/dm²
            近似("镀金0.1μm金属成本 15.24348", DpCostCalc.镀层材料成本(789000, 19.32, 0.1, 1.0), 15.24348, 1e-9);
            近似("镀金0.1μm+加工3 = 18.243", DpCostCalc.按行情电镀单价(789000, 19.32, 0.1, 3.0, 1.0), 18.243, 1e-9);
            近似("镀金0.05μm+加工3 = 10.622", DpCostCalc.按行情电镀单价(789000, 19.32, 0.05, 3.0, 1.0), 10.622, 1e-9);
            近似("镀金0.2μm+加工3 = 33.487", DpCostCalc.按行情电镀单价(789000, 19.32, 0.2, 3.0, 1.0), 33.487, 1e-9);
            近似("镀金1μm+加工3 = 155.435", DpCostCalc.按行情电镀单价(789000, 19.32, 1.0, 3.0, 1.0), 155.435, 1e-9);
            近似("镀金0.1μm 损耗1.2+加工3 = 21.292", DpCostCalc.按行情电镀单价(789000, 19.32, 0.1, 3.0, 1.2), 21.292, 1e-9);
            近似("镀镍2μm 116.6元/kg 金属成本≈0.020755",
                DpCostCalc.镀层材料成本(116.6, 8.9, 2.0, 1.0), 0.0207548, 1e-7);
            近似("镀层成本负值按0", DpCostCalc.镀层材料成本(-100, 19.32, -1, -1), 0, 0);
            近似("加工费负值按0", DpCostCalc.按行情电镀单价(789000, 19.32, 0.1, -3, 1.0), 15.243, 1e-9);
            真("镀层成本空值有限", !double.IsNaN(DpCostCalc.镀层材料成本(0, 0, 0, 0))
                && !double.IsInfinity(DpCostCalc.按行情电镀单价(0, 0, 0, 0, 0)));
        }

        static void 测走势与面积文本()
        {
            真("面积文本 小面积保留 8 位", DpCostCalc.面积文本(0.00624512) == "0.00624512");
            真("面积文本 去掉末尾 0", DpCostCalc.面积文本(0.01000000) == "0.01");
            真("面积文本 四舍五入到 8 位", DpCostCalc.面积文本(0.000012345) == "0.00001235");
            真("面积文本 0 显示 0", DpCostCalc.面积文本(0.0) == "0");

            string s日线 = "var%20_CU0=(["
                + "{\"d\":\"2026-12-15\",\"o\":\"89500\",\"h\":\"90200\",\"l\":\"89300\",\"c\":\"90000\"},"
                + "{\"d\":\"2026-12-16\",\"o\":\"90100\",\"h\":\"91000\",\"l\":\"89900\",\"c\":\"90800\"},"
                + "{\"d\":\"2026-12-17\",\"o\":\"90900\",\"h\":\"91200\",\"l\":\"90500\",\"c\":\"91000\"},"
                + "{\"d\":\"2026-12-18\",\"o\":\"91100\",\"h\":\"91800\",\"l\":\"90800\",\"c\":\"91500\"},"
                + "{\"d\":\"2026-12-21\",\"o\":\"91600\",\"h\":\"92500\",\"l\":\"91200\",\"c\":\"92100\"}]);";
            DpCostTrendSeries r = DpCostMarket.解析新浪日线(s日线, "CU0", "沪铜连续", "元/吨", 3);
            真("走势解析成功", r.b成功 && r.a点.Count == 3);
            真("走势取最近3日并按日期升序", r.a点.Count == 3 && r.a点[0].s日期 == "2026-12-17" && r.a点[2].s日期 == "2026-12-21");
            真("走势最新/最高/最低", Math.Abs(r.n最新 - 92100) < 1e-6 && Math.Abs(r.n最高 - 92100) < 1e-6 && Math.Abs(r.n最低 - 91000) < 1e-6);
            真("走势涨跌与涨幅", Math.Abs(r.n涨跌 - 600) < 1e-6 && Math.Abs(r.n涨跌幅 - 600.0 / 91500.0 * 100) < 1e-6);
            DpCostTrendSeries r坏 = DpCostMarket.解析新浪日线("<html>无数据</html>", "CU0", "沪铜连续", "元/吨", 30);
            真("走势坏响应返回错误", !r坏.b成功 && r坏.s错误.Length > 0);

            真("走势映射 紫铜→CU0", DpCostMarket.抓走势("T2紫铜棒@上海地区", 30, 500).s代码 == "CU0");
            真("走势映射 黄铜→CU0", DpCostMarket.抓走势("H62黄铜棒", 30, 500).s代码 == "CU0");
            真("走势映射 锡磷青铜→CU0 不误配沪锡", DpCostMarket.抓走势("锡磷青铜", 30, 500).s代码 == "CU0");
            DpCostTrendSeries r金 = DpCostMarket.抓走势("99黄金@上海地区", 30, 500);
            真("走势映射 黄金→AU0 元/克", r金.s代码 == "AU0" && r金.s单位 == "元/克");
            真("走势映射 白银→AG0", DpCostMarket.抓走势("1#白银@上海地区", 30, 500).s代码 == "AG0");
            真("走势映射 镍→NI0", DpCostMarket.抓走势("1#镍@上海地区", 30, 500).s代码 == "NI0");
            真("走势映射 锡→SN0", DpCostMarket.抓走势("1#锡@上海地区", 30, 500).s代码 == "SN0");
            真("走势映射 锌→ZN0", DpCostMarket.抓走势("0#锌@上海地区", 30, 500).s代码 == "ZN0");
            真("走势映射 铜→CU0", DpCostMarket.抓走势("1#铜@上海地区", 30, 500).s代码 == "CU0");
            DpCostTrendSeries r铬 = DpCostMarket.抓走势("1#铬@上海地区", 30, 500);
            真("走势映射 铬无期货", r铬.s代码 == "" && !r铬.b成功 && r铬.s错误.Contains("暂无"));

            DpCostTrendSeries r金样 = new DpCostTrendSeries();
            r金样.b成功 = true;
            r金样.s代码 = "AU0";
            r金样.s名称 = "沪金连续";
            r金样.s单位 = "元/克";
            r金样.s品种 = "黄金";
            r金样.s抓取时间 = "2026-12-21 10:00:00";
            r金样.a点.Add(new DpCostTrendPoint { s日期 = "2026-12-20", n收盘 = 780 });
            r金样.a点.Add(new DpCostTrendPoint { s日期 = "2026-12-21", n收盘 = 789 });
            DpCostMarketQuote q金期 = DpCostMarket.走势转镀种报价(r金样);
            真("走势转镀种报价 黄金元/克→元/吨", q金期 != null && Math.Abs(q金期.n元每吨 - 789000000) < 1e-3
                && q金期.s原始单位 == "元/克" && q金期.s来源 == "新浪财经"
                && q金期.s行情时间 == "2026-12-21" && q金期.s品种 == "沪金连续" && q金期.s价格显示 == "789.00 元/克");

            DpCostTrendSeries r银样 = new DpCostTrendSeries();
            r银样.b成功 = true;
            r银样.s代码 = "AG0";
            r银样.s名称 = "沪银连续";
            r银样.s单位 = "元/千克";
            r银样.a点.Add(new DpCostTrendPoint { s日期 = "2026-12-21", n收盘 = 10395 });
            DpCostMarketQuote q银期 = DpCostMarket.走势转镀种报价(r银样);
            真("走势转镀种报价 白银元/千克→元/吨", q银期 != null && Math.Abs(q银期.n元每吨 - 10395000) < 1e-3
                && q银期.s原始单位 == "元/千克");

            DpCostTrendSeries r镍样 = new DpCostTrendSeries();
            r镍样.b成功 = true;
            r镍样.s代码 = "NI0";
            r镍样.s名称 = "沪镍连续";
            r镍样.s单位 = "元/吨";
            r镍样.a点.Add(new DpCostTrendPoint { s日期 = "2026-12-21", n收盘 = 116600 });
            DpCostMarketQuote q镍期 = DpCostMarket.走势转镀种报价(r镍样);
            真("走势转镀种报价 镍元/吨不变", q镍期 != null && Math.Abs(q镍期.n元每吨 - 116600) < 1e-9
                && Math.Abs(q镍期.n元每公斤 - 116.6) < 1e-9);

            Dictionary<string, DpCostTrendSeries> d走势缓存 = new Dictionary<string, DpCostTrendSeries>(StringComparer.OrdinalIgnoreCase);
            d走势缓存["AU0"] = r金样;
            DpCostMarketQuote q缓存金 = DpCostMarket.从走势缓存(d走势缓存, "99黄金@上海地区");
            真("从走势缓存 99黄金命中AU0", q缓存金 != null && Math.Abs(q缓存金.n元每吨 - 789000000) < 1e-3
                && q缓存金.s来源 == "新浪财经");
            真("从走势缓存 1#铬无对应合约返回空", DpCostMarket.从走势缓存(d走势缓存, "1#铬@上海地区") == null);

            DpCostTrendSeries r回退 = DpCostMarket.抓走势或缓存("99黄金@上海地区", 30, 500, d走势缓存);
            真("走势抓取失败回退本地缓存", r回退.b成功 && r回退.b来自缓存 && r回退.a点.Count == 2
                && r回退.s代码 == "AU0" && r回退.s抓取时间 == "2026-12-21 10:00:00"
                && r回退.s错误.Contains("已禁用联网"));
            DpCostTrendSeries r无缓存 = DpCostMarket.抓走势或缓存("1#白银@上海地区", 30, 500, d走势缓存);
            真("走势抓取失败且无缓存仍返回错误", !r无缓存.b成功 && r无缓存.s错误.Length > 0);

            DpCostTrendFetchBatch b镀走势 = DpCostMarket.抓镀种走势(DpCostCalc.默认镀种库(), 30, 500);
            真("默认镀种映射6个期货合约（铬除外）", b镀走势.n请求 == 6 && b镀走势.n成功 == 0
                && b镀走势.s错误.Contains("已禁用联网"));
        }

        static void 测圆周率()
        {
            DpCostInput o = DpCostCalc.默认输入();
            o.n刀宽 = 0;
            o.n直径 = 10;
            o.n零件长度 = 10;
            DpCostResult r = DpCostCalc.计算(o);
            近似("Ø10 截面积=π·25", r.n截面积, Math.PI * 25.0, 1e-12);
            真("截面积不是 3.14×25", Math.Abs(r.n截面积 - 78.5) > 0.03);
            近似("刀宽0 下料长度=零件长度", r.n下料长度, 10.0, 1e-12);
        }

        static void 测棒料规格()
        {
            近似("棒料 1.27 整数档→2", DpCostCalc.规整棒料直径(1.27, 1), 2.0, 0);
            近似("棒料 1.27 0.5档→1.5", DpCostCalc.规整棒料直径(1.27, 2), 1.5, 0);
            近似("棒料 1.27 0.1档→1.3", DpCostCalc.规整棒料直径(1.27, 3), 1.3, 0);
            近似("棒料 2 整数档→2", DpCostCalc.规整棒料直径(2.0, 1), 2.0, 0);
            近似("棒料 2.01 整数档→3", DpCostCalc.规整棒料直径(2.01, 1), 3.0, 0);
            近似("棒料 2.5 0.5档→2.5", DpCostCalc.规整棒料直径(2.5, 2), 2.5, 0);
            近似("棒料 2.51 0.5档→3", DpCostCalc.规整棒料直径(2.51, 2), 3.0, 0);
            近似("棒料 2.3 0.1档→2.3", DpCostCalc.规整棒料直径(2.3, 3), 2.3, 0);
            近似("棒料 2.31 0.1档→2.4", DpCostCalc.规整棒料直径(2.31, 3), 2.4, 0);
            近似("棒料 0.01 整数档→1", DpCostCalc.规整棒料直径(0.01, 1), 1.0, 0);
            近似("棒料 0.01 0.5档→0.5", DpCostCalc.规整棒料直径(0.01, 2), 0.5, 0);
            近似("棒料 0.01 0.1档→0.1", DpCostCalc.规整棒料直径(0.01, 3), 0.1, 0);
            近似("棒料 0→0", DpCostCalc.规整棒料直径(0, 1), 0, 0);
            近似("棒料 负数→0", DpCostCalc.规整棒料直径(-3, 2), 0, 0);

            真("档位 2=整料", DpCostCalc.棒料档位(2.0) == 1 && DpCostCalc.棒料档位名(1) == "整料");
            真("档位 2.5=0.5档", DpCostCalc.棒料档位(2.5) == 2 && DpCostCalc.棒料档位名(2) == "0.5档");
            真("档位 1.3=定制", DpCostCalc.棒料档位(1.3) == 3 && DpCostCalc.棒料档位名(3) == "定制");
            真("档位 1.27=定制", DpCostCalc.棒料档位(1.27) == 3);
            真("档位 0=—", DpCostCalc.棒料档位(0) == 0 && DpCostCalc.棒料档位名(0) == "—");
            真("圆整名 整数/0.5档/0.1档", DpCostCalc.棒料圆整名(1) == "整数" && DpCostCalc.棒料圆整名(2) == "0.5档" && DpCostCalc.棒料圆整名(3) == "0.1档");

            // 计算层保底：任意小数直径按 0.1 向上规整，不拿图纸小数直接当棒料
            DpCostInput o1 = DpCostCalc.默认输入(); o1.n直径 = 1.27;
            DpCostInput o2 = DpCostCalc.默认输入(); o2.n直径 = 1.3;
            DpCostResult r1 = DpCostCalc.计算(o1);
            DpCostResult r2 = DpCostCalc.计算(o2);
            近似("计算 1.27 截面积按 Ø1.3", r1.n截面积, Math.PI * 0.65 * 0.65, 1e-12);
            近似("计算 1.27 同 Ø1.3 单只", r1.n单价, r2.n单价, 1e-12);
            DpCostInput o3 = DpCostCalc.默认输入(); o3.n直径 = 2.31;
            DpCostResult r3 = DpCostCalc.计算(o3);
            近似("计算 2.31 截面积按 Ø2.4", r3.n截面积, Math.PI * 1.2 * 1.2, 1e-12);

            // 图纸 Ø1.27 三档示例（默认紫铜、长 9.2、刀宽 1.5、净重 0.048g）
            DpCostInput o4 = DpCostCalc.默认输入(); o4.n直径 = DpCostCalc.规整棒料直径(1.27, 1);
            近似("图纸1.27 整数档 单只=0.124297", DpCostCalc.计算(o4).n单价, 0.124297, 2e-6);
            DpCostInput o5 = DpCostCalc.默认输入(); o5.n直径 = DpCostCalc.规整棒料直径(1.27, 2);
            近似("图纸1.27 0.5档 单只≈0.115700", DpCostCalc.计算(o5).n单价, 0.115700, 2e-6);
            DpCostInput o6 = DpCostCalc.默认输入(); o6.n直径 = DpCostCalc.规整棒料直径(1.27, 3);
            近似("图纸1.27 0.1档 单只≈0.112949", DpCostCalc.计算(o6).n单价, 0.112949, 2e-6);
        }

        static void 测刀宽()
        {
            DpCostInput o0 = DpCostCalc.默认输入(); o0.n刀宽 = 0;
            DpCostInput o1 = DpCostCalc.默认输入(); o1.n刀宽 = 1.5;
            DpCostInput o2 = DpCostCalc.默认输入(); o2.n刀宽 = 2.3;
            DpCostResult r0 = DpCostCalc.计算(o0);
            DpCostResult r1 = DpCostCalc.计算(o1);
            DpCostResult r2 = DpCostCalc.计算(o2);
            近似("刀宽0 下料=9.2", r0.n下料长度, 9.2, 1e-12);
            近似("刀宽1.5 下料=10.7", r1.n下料长度, 10.7, 1e-12);
            近似("刀宽2.3 下料=11.5", r2.n下料长度, 11.5, 1e-12);
            真("刀宽增大→段重量增大", r1.n段重量 > r0.n段重量 && r2.n段重量 > r1.n段重量);
            真("刀宽增大→单根产量降低", r1.n单根产量 < r0.n单根产量 && r2.n单根产量 < r1.n单根产量);
            真("刀宽增大→单件材料增大", r1.n单件材料 > r0.n单件材料 && r2.n单件材料 > r1.n单件材料);
            真("刀宽增大→单只成本增大", r1.n单价 > r0.n单价 && r2.n单价 > r1.n单价);
            // 旧口径（不计刀宽）参考值：0.121542 / 1215.42
            近似("刀宽0 单只≈0.121542", r0.n单价, 0.121542, 2e-6);
            近似("刀宽0 总价≈1215.42", r0.n总价, 1215.42, 0.02);
        }

        static void 测废料与边界()
        {
            DpCostInput o = DpCostCalc.默认输入();
            DpCostResult r = DpCostCalc.计算(o);

            DpCostInput o1 = DpCostCalc.默认输入();
            o1.n净重 = r.n段重量;
            DpCostResult r1 = DpCostCalc.计算(o1);
            近似("净重=段重 → 废料占比0", r1.n废料占比, 0, 1e-12);
            近似("净重=段重 → 单件废料0", r1.n单件废料, 0, 1e-12);

            DpCostInput o2 = DpCostCalc.默认输入();
            o2.n净重 = 0;
            DpCostResult r2 = DpCostCalc.计算(o2);
            近似("净重0 → 废料占比1", r2.n废料占比, 1, 1e-12);
            近似("净重0 → 废料重量=段重×0.9", r2.n废料重量, r2.n段重量 * 0.9, 1e-12);

            DpCostInput o3 = DpCostCalc.默认输入();
            o3.n总量 = 0;
            DpCostResult r3 = DpCostCalc.计算(o3);
            近似("总量0 → 所需根数0", r3.n所需根数, 0, 1e-12);
            近似("总量0 → 棒总成本0", r3.n棒总成本, 0, 1e-12);
            近似("总量0 → 加工工时0", r3.n加工小时, 0, 1e-12);
            近似("总量0 → 总价0", r3.n总价, 0, 1e-12);
            真("总量0 → 单只仍有材料+加工", r3.n单价 > 0);

            DpCostInput o4 = DpCostCalc.默认输入();
            o4.n速度 = 0;
            o4.n料棒长度 = 0;
            DpCostResult r4 = DpCostCalc.计算(o4);
            近似("速度0 → 单件加工0", r4.n单件加工, 0, 1e-12);
            近似("速度0 → 日产量0", r4.n日产量, 0, 1e-12);
            近似("料棒长度0 → 单件材料0", r4.n单件材料, 0, 1e-12);
            真("速度0/棒长0 → 无 NaN/Inf", 全有限(r4));

            DpCostInput o5 = DpCostCalc.默认输入();
            o5.n直径 = -3; o5.n零件长度 = -5; o5.n刀宽 = -1; o5.n总量 = -100;
            DpCostResult r5 = DpCostCalc.计算(o5);
            近似("负直径/长度 → 段重量0", r5.n段重量, 0, 1e-12);
            近似("负总量 → 总价0", r5.n总价, 0, 1e-12);
            真("负值输入 → 无 NaN/Inf", 全有限(r5));

            DpCostResult r6 = DpCostCalc.计算(null);
            近似("null 输入 → 全0", r6.n单价, 0, 1e-12);

            DpCostInput o7 = DpCostCalc.默认输入();
            o7.a工序 = null;
            DpCostResult r7 = DpCostCalc.计算(o7);
            近似("工序 null → 合计0", r7.n工序合计, 0, 1e-12);

            DpCostInput o8 = DpCostCalc.默认输入();
            o8.a工序.Add(新建工序("坏", double.NaN));
            o8.a工序.Add(新建工序("坏2", double.PositiveInfinity));
            DpCostResult r8 = DpCostCalc.计算(o8);
            近似("NaN/Inf 工序价被忽略", r8.n工序合计, 0.06, 1e-12);
        }

        static void 测默认库与匹配()
        {
            List<DpCostMaterial> l = DpCostCalc.默认材料库();
            真("材料库 4 种", l.Count == 4);
            DpCostMaterial m = DpCostCalc.找材料(l, "紫铜");
            真("紫铜存在", m != null);
            if (m != null)
            {
                近似("紫铜单价", m.n单价, 115, 0);
                近似("紫铜密度", m.n密度, 8.9, 0);
                串("紫铜行情品种", m.s行情品种, "T2紫铜棒");
            }
            m = DpCostCalc.找材料(l, "HPb59-1");
            真("HPb59-1 存在", m != null);
            if (m != null)
            {
                近似("HPb59-1 单价", m.n单价, 73.5, 0);
                近似("HPb59-1 密度", m.n密度, 8.9, 0);
                串("HPb59-1 行情品种", m.s行情品种, "H59黄铜棒");
            }
            m = DpCostCalc.找材料(l, "H62");
            真("H62 存在", m != null);
            if (m != null)
            {
                近似("H62 单价", m.n单价, 74, 0);
                近似("H62 密度", m.n密度, 8.5, 0);
                串("H62 行情品种", m.s行情品种, "H62黄铜棒");
            }
            m = DpCostCalc.找材料(l, "锡磷青铜");
            真("锡磷青铜存在", m != null);
            if (m != null)
            {
                近似("锡磷青铜 单价", m.n单价, 120, 0);
                近似("锡磷青铜 密度", m.n密度, 8.8, 0);
                串("锡磷青铜 行情品种", m.s行情品种, "磷铜带");
            }

            串("默认行情品种 C3604", DpCostCalc.默认行情品种("旧黄铜", new List<string> { "C3604" }), "H59黄铜棒");
            串("默认行情品种 QSn6.5-0.1", DpCostCalc.默认行情品种("旧青铜", new List<string> { "QSn6.5-0.1" }), "磷铜带");
            串("默认行情品种 红铜别名T2", DpCostCalc.默认行情品种("红铜", new List<string> { "TU1" }), "T2紫铜棒");
            串("默认行情品种 未知材料留空", DpCostCalc.默认行情品种("ABS", new List<string>()), "");

            DpCostDefaults g = DpCostCalc.默认工艺();
            近似("默认刀宽 1.5", g.n刀宽, 1.5, 0);
            近似("默认总量 10000", g.n总量, 10000, 0);
            近似("默认料棒 2500", g.n料棒长度, 2500, 0);
            近似("默认料尾 250", g.n料尾长度, 250, 0);
            近似("默认损耗 10", g.n损耗率, 10, 0);
            近似("默认废料系数 0.6", g.n废料系数, 0.6, 0);

            List<DpCostProcess> lp = DpCostCalc.默认工序模板();
            真("默认工序 4 道", lp.Count == 4);
            double n合计 = 0;
            for (int i = 0; i < lp.Count; i++) n合计 += lp[i].n单价;
            近似("默认工序合计 0.06", n合计, 0.06, 1e-12);

            串("匹配 紫铜", 名(DpCostCalc.匹配材料(l, "紫铜")), "紫铜");
            串("匹配 T2", 名(DpCostCalc.匹配材料(l, "T2")), "紫铜");
            串("匹配 C11000(紫铜)", 名(DpCostCalc.匹配材料(l, "C11000(紫铜)")), "紫铜");
            串("匹配 H62黄铜", 名(DpCostCalc.匹配材料(l, "H62黄铜")), "H62");
            串("匹配 HPb59-1", 名(DpCostCalc.匹配材料(l, "HPb59-1")), "HPb59-1");
            串("匹配 59-1 铅黄铜", 名(DpCostCalc.匹配材料(l, "59-1 铅黄铜")), "HPb59-1");
            串("匹配 C3604", 名(DpCostCalc.匹配材料(l, "C3604")), "HPb59-1");
            串("匹配 C36000", 名(DpCostCalc.匹配材料(l, "C36000")), "HPb59-1");
            串("匹配 QSn6.5-0.1", 名(DpCostCalc.匹配材料(l, "QSn6.5-0.1")), "锡磷青铜");
            串("匹配 未知材质", 名(DpCostCalc.匹配材料(l, "ABS")), "");
            串("归一 C11000(紫铜)", DpCostCalc.归一(" C11000（紫铜） "), "c11000紫铜");
            串("找材料 去空格", 名(DpCostCalc.找材料(l, "紫 铜")), "紫铜");
            串("找材料 不存在", 名(DpCostCalc.找材料(l, "不存在")), "");
        }

        static void 测文本与取号()
        {
            串("取图号 文件名", DpCostCalc.取图号("DP7.740.1025 JL9A-ZJB直针.SLDPRT"), "DP7.740.1025");
            串("取图号 路径", DpCostCalc.取图号(@"C:\TuZhiTest\产品图纸库\3D\DP3.643.1896 JL11-6TKW.SLDASM"), "DP3.643.1896");
            串("取图号 转大写", DpCostCalc.取图号("dp1.2.3.4 某件.SLDPRT"), "DP1.2.3.4");
            串("取图号 无DP去扩展名", DpCostCalc.取图号("普通零件.SLDPRT"), "普通零件");
            串("取图号 空", DpCostCalc.取图号(""), "");
            串("CSV 逗号", DpCostCalc.Csv转义("a,b"), "\"a,b\"");
            串("CSV 引号", DpCostCalc.Csv转义("a\"b"), "\"a\"\"b\"");
            串("CSV 普通", DpCostCalc.Csv转义("abc"), "abc");
            串("CSV null", DpCostCalc.Csv转义(null), "");
            真("输入文本 1.5", DpCostCalc.输入文本(1.5) == "1.5");
            真("输入文本 三位", DpCostCalc.输入文本(1.23456) == "1.235");
            真("输入文本 NaN", DpCostCalc.输入文本(double.NaN) == "");
            真("数 千分位", DpCostCalc.数(1242.965415, 2) == "1,242.97");
            真("数 NaN", DpCostCalc.数(double.NaN, 2) == "—");
            真("数 0", DpCostCalc.数(0, 2) == "0.00");
            double n;
            真("试取数 合法", DpCostCalc.试取数(" 2.5 ", out n) && Math.Abs(n - 2.5) < 1e-12);
            真("试取数 空", !DpCostCalc.试取数("", out n));
            真("试取数 非法", !DpCostCalc.试取数("abc", out n));
            真("试取数 NaN", !DpCostCalc.试取数("NaN", out n));
            真("试取数 Infinity", !DpCostCalc.试取数("Infinity", out n));
        }

        static DpCostMarketQuote 行情(string s品种, string s市场, double n元每吨, string s时间)
        {
            DpCostMarketQuote q = new DpCostMarketQuote();
            q.b成功 = true;
            q.s品种 = s品种;
            q.s市场 = s市场;
            q.s备注 = "含税";
            q.n元每吨 = n元每吨;
            q.s行情时间 = s时间;
            q.s抓取时间 = "2026-12-21 13:00:00";
            q.s来源 = "长江有色";
            return q;
        }

        static void 测大盘()
        {
            DpCostMarketBatch b = DpCostMarket.解析接口数据(s行情样例, "2026-12-21 13:00:00", "上海地区");
            真("行情解析 成功", b.b成功);
            真("行情解析 跳过停报共9条", b.a报价.Count == 9);
            串("行情解析 来源", b.s来源, "长江有色");

            DpCostMarketQuote q = DpCostMarket.查报价(b.a报价, "T2紫铜棒");
            真("T2紫铜棒 命中", q != null);
            if (q != null)
            {
                近似("紫铜 元每吨", q.n元每吨, 100200, 0);
                近似("紫铜 元每公斤", q.n元每公斤, 100.2, 1e-12);
                串("紫铜 市场", q.s市场, "上海地区");
                串("紫铜 含税备注", q.s备注, "含税");
                串("紫铜 行情时间", q.s行情时间, "2026-12-21 10:40:19");
                串("紫铜 显示名", q.s显示名, "T2紫铜棒（上海地区·含税）");
            }
            DpCostMarketQuote qh62 = DpCostMarket.查报价(b.a报价, "H62黄铜棒");
            真("H62黄铜棒 独立报价 75750", qh62 != null && Math.Abs(qh62.n元每吨 - 75750) < 1e-9 && qh62.s市场 == "上海地区");
            DpCostMarketQuote qh59 = DpCostMarket.查报价(b.a报价, "H59黄铜棒");
            真("H59黄铜棒 独立报价 71400", qh59 != null && Math.Abs(qh59.n元每吨 - 71400) < 1e-9 && qh59.s市场 == "上海地区");
            DpCostMarketQuote qsn = DpCostMarket.查报价(b.a报价, "磷铜带");
            真("磷铜带 独立报价 96450 不含税", qsn != null && Math.Abs(qsn.n元每吨 - 96450) < 1e-9 && qsn.s市场 == "佛山现货" && qsn.s备注 == "不含税");
            if (qsn != null) 串("磷铜带 显示名含不含税", qsn.s显示名, "磷铜带（佛山现货·不含税）");
            DpCostMarketQuote qh65 = DpCostMarket.查报价(b.a报价, "H65黄铜棒");
            真("均价为空取低高均值且市场用默认", qh65 != null && Math.Abs(qh65.n元每吨 - 61000) < 1e-9 && qh65.s市场 == "上海地区");
            DpCostMarketQuote qh70 = DpCostMarket.查报价(b.a报价, "H70黄铜棒");
            真("元每公斤换算为元每吨", qh70 != null && Math.Abs(qh70.n元每吨 - 70500) < 1e-9);
            DpCostMarketQuote q金 = DpCostMarket.查报价(b.a报价, "99黄金@上海地区");
            真("99黄金 元/克换算为元/吨", q金 != null && Math.Abs(q金.n元每吨 - 789000000) < 1e-3
                && Math.Abs(q金.n元每公斤 - 789000) < 1e-6 && Math.Abs(q金.n元每克 - 789) < 1e-9
                && q金.s原始单位 == "元/克" && q金.s价格显示 == "789.00 元/克");
            DpCostMarketQuote q银 = DpCostMarket.查报价(b.a报价, "1#白银@上海地区");
            真("1#白银 元/千克换算为元/吨", q银 != null && Math.Abs(q银.n元每吨 - 10395000) < 1e-3
                && Math.Abs(q银.n元每公斤 - 10395) < 1e-6 && q银.s原始单位 == "元/千克"
                && q银.s价格显示 == "10.395 元/克");
            DpCostMarketQuote q镍 = DpCostMarket.查报价(b.a报价, "1#镍@上海地区");
            真("1#镍 116.6元/kg 显示元/kg", q镍 != null && Math.Abs(q镍.n元每公斤 - 116.6) < 1e-9
                && q镍.s价格显示 == "116.60 元/kg");
            真("停报品种已跳过", DpCostMarket.查报价(b.a报价, "停报品种") == null);
            真("带空格可匹配", DpCostMarket.查报价(b.a报价, " H62黄铜棒 ") == qh62);
            真("未知品种回 null", DpCostMarket.查报价(b.a报价, "不存在品种") == null);
            真("空品种回 null", DpCostMarket.查报价(b.a报价, "") == null);
            串("规整品种 全角括号去空格", DpCostMarket.规整品种(" H62 黄铜棒（上海） "), "H62黄铜棒(上海)");

            List<DpCostMarketQuote> l多市场 = new List<DpCostMarketQuote>();
            l多市场.Add(行情("H59黄铜棒", "上海地区", 71400, "2026-12-21 10:40:19"));
            l多市场.Add(行情("H59黄铜棒", "广东有色", 71850, "2026-12-21 10:40:19"));
            真("同品种多市场 默认取首条", DpCostMarket.查报价(l多市场, "H59黄铜棒").n元每吨 == 71400);
            真("品种@市场 取广东有色", DpCostMarket.查报价(l多市场, "H59黄铜棒@广东有色").n元每吨 == 71850);
            真("品种@市场 取上海地区", DpCostMarket.查报价(l多市场, "H59黄铜棒@上海地区").n元每吨 == 71400);
            真("品种@不存在市场 不回退错价", DpCostMarket.查报价(l多市场, "H59黄铜棒@山东有色") == null);

            DpCostMarketBatch b空 = DpCostMarket.解析接口数据("", "t", "上海地区");
            真("空响应失败", !b空.b成功 && b空.s错误.Length > 0);
            DpCostMarketBatch b坏 = DpCostMarket.解析接口数据("<html><body>没有表格</body></html>", "t", "上海地区");
            真("非JSON失败", !b坏.b成功 && b坏.s错误.Contains("解析失败"));
            DpCostMarketBatch b假 = DpCostMarket.解析接口数据("{\"success\":false,\"msg\":\"系统繁忙\"}", "t", "上海地区");
            真("success=false 带出说明", !b假.b成功 && b假.s错误.Contains("系统繁忙"));
            DpCostMarketBatch b无 = DpCostMarket.解析接口数据("{\"success\":true,\"body\":{}}", "t", "上海地区");
            真("缺报价列表失败", !b无.b成功 && b无.s错误.Contains("未返回报价列表"));

            DpCostMarketCache c = new DpCostMarketCache();
            DpCostMarket.写入缓存(c, b);
            真("缓存 抓取时间", c.s抓取时间 == "2026-12-21 13:00:00" && c.s来源 == "长江有色" && c.a报价.Count == 9);
            DpCostMarketQuote qc金 = DpCostMarket.从缓存(c, "99黄金@上海地区");
            真("缓存 保留黄金原单位与元/克显示", qc金 != null && qc金.s原始单位 == "元/克"
                && Math.Abs(qc金.n元每公斤 - 789000) < 1e-6 && qc金.s价格显示 == "789.00 元/克");
            DpCostMarketQuote qc = DpCostMarket.从缓存(c, "T2紫铜棒");
            真("缓存 按品种读取", qc != null && qc.b成功 && Math.Abs(qc.n元每吨 - 100200) < 1e-9
                && qc.s行情时间 == "2026-12-21 10:40:19" && qc.s市场 == "上海地区" && qc.s备注 == "含税");
            DpCostMarketQuote qc2 = DpCostMarket.从缓存(c, "H62黄铜棒");
            真("缓存 每种材料各取各价", qc2 != null && Math.Abs(qc2.n元每吨 - 75750) < 1e-9);
            DpCostMarketQuote qc3 = DpCostMarket.从缓存(c, "磷铜带");
            真("缓存 保留不含税备注", qc3 != null && qc3.s备注 == "不含税" && Math.Abs(qc3.n元每吨 - 96450) < 1e-9);
            真("缓存 指定市场命中", DpCostMarket.从缓存(c, "H62黄铜棒@上海地区") != null);
            真("缓存 指定市场不符回 null", DpCostMarket.从缓存(c, "H62黄铜棒@佛山现货") == null);
            真("缓存 未匹配回 null", DpCostMarket.从缓存(c, "不存在") == null);
            真("缓存 空回 null", DpCostMarket.从缓存(new DpCostMarketCache(), "T2紫铜棒") == null);
            真("缓存 空品种回 null", DpCostMarket.从缓存(c, "") == null);

            DpCostMarketBatch qn = DpCostMarket.抓全部(1000);
            真("DPCOST_NO_NET 生效", !qn.b成功 && qn.s错误.Contains("禁用联网"));

            string s时效;
            真("缓存时效 当天新鲜", !DpCostMarket.缓存过期("2026-12-21 12:00:00", new DateTime(2026, 12, 21, 13, 0, 0), out s时效)
                && s时效.Contains("有效"));
            真("缓存时效 跨天过期", DpCostMarket.缓存过期("2026-12-20 23:00:00", new DateTime(2026, 12, 21, 13, 0, 0), out s时效)
                && s时效.Contains("过期"));
            真("缓存时效 当天超过12小时较旧", DpCostMarket.缓存过期("2026-12-21 07:00:00", new DateTime(2026, 12, 21, 20, 0, 0), out s时效)
                && s时效.Contains("较旧"));
            真("缓存时效 无抓取时间视为过期", DpCostMarket.缓存过期("", new DateTime(2026, 12, 21, 13, 0, 0), out s时效));
        }

        static void 测参数存储()
        {
            string s配置 = DpCostStore.配置目录();
            真("配置目录指向测试临时目录", s配置.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase));
            if (Directory.Exists(s配置)) Directory.Delete(s配置, true);
            DpCostStoreData d = DpCostStore.加载();
            真("首次加载创建文件", File.Exists(DpCostStore.参数路径()));
            真("首次加载默认 4 材料", d.a材料库.Count == 4);
            真("首次加载默认 7 镀种", d.a镀种库.Count == 7 && DpCostCalc.找镀种(d.a镀种库, "镀金") != null);
            DpCostPlating 金存 = DpCostCalc.找镀种(d.a镀种库, "镀金");
            if (金存 != null) { 金存.n加工费 = 4.5; 金存.n默认厚度 = 0.15; 金存.n损耗系数 = 1.2; }
            近似("首次加载默认刀宽", d.o默认工艺.n刀宽, 1.5, 0);
            真("首次加载默认电镀关闭+镀镍", !d.o默认工艺.b电镀启用 && d.o默认工艺.s电镀名称 == "镀镍"
                && d.o默认工艺.i电镀计价 == 0 && d.o默认工艺.n电镀单价 == 0);

            DpCostMaterial m = DpCostCalc.找材料(d.a材料库, "紫铜");
            m.n单价 = 120;
            m.s行情品种 = "T2紫铜棒@上海地区";
            DpCostMarket.写入缓存(d.o大盘价, DpCostMarket.解析接口数据(s行情样例, "2026-12-21 13:00:00", "上海地区"));
            DpCostTrendSeries 存金走势 = new DpCostTrendSeries();
            存金走势.b成功 = true;
            存金走势.s代码 = "AU0";
            存金走势.s名称 = "沪金连续";
            存金走势.s单位 = "元/克";
            存金走势.s品种 = "99黄金@上海地区";
            存金走势.s抓取时间 = "2026-12-21 13:05:00";
            存金走势.a点.Add(new DpCostTrendPoint { s日期 = "2026-12-20", n收盘 = 780 });
            存金走势.a点.Add(new DpCostTrendPoint { s日期 = "2026-12-21", n收盘 = 789 });
            d.d走势缓存["AU0"] = 存金走势;
            d.a工序模板.Add(新建工序("滚花", 0.08));
            DpCostStore.记住材质映射(d, "红铜", "紫铜");
            DpCostSaved sv = new DpCostSaved();
            sv.s材料 = "H62";
            sv.n刀宽 = 2.2;
            sv.n直径 = 1.3;
            sv.n直径档位 = 3;
            sv.n材料单价 = 80;
            sv.n总量 = 500;
            sv.a工序 = new List<DpCostProcess>();
            sv.a工序.Add(新建工序("倒角", 0.02));
            sv.i电镀启用 = 1;
            sv.s电镀名称 = "镀锡";
            sv.i电镀计价 = 1;
            sv.n电镀单价 = 35.5;
            sv.n电镀面积 = 0.02;
            sv.n电镀最低消费 = 100;
            sv.n电镀挂具费 = 20;
            sv.i电镀用行情 = 1;
            sv.n电镀厚度 = 0.2;
            sv.n电镀加工费 = 5;
            sv.n电镀损耗 = 1.15;
            DpCostStore.存按图号(d, "DP7.740.1025", sv);
            串("材质映射 红铜→紫铜", 名(DpCostStore.匹配材质(d, "红铜")), "紫铜");
            string s错;
            真("保存成功", DpCostStore.试保存(d, out s错));

            DpCostStoreData d2 = DpCostStore.加载();
            近似("材料单价已保存", DpCostCalc.找材料(d2.a材料库, "紫铜").n单价, 120, 0);
            串("材料行情品种已保存", DpCostCalc.找材料(d2.a材料库, "紫铜").s行情品种, "T2紫铜棒@上海地区");
            真("行情缓存已保存 9 条", d2.o大盘价.a报价.Count == 9 && d2.o大盘价.s抓取时间 == "2026-12-21 13:00:00");
            DpCostTrendSeries 走势存 = null;
            d2.d走势缓存.TryGetValue("AU0", out 走势存);
            真("期货走势缓存已保存并读回", 走势存 != null && 走势存.b成功 && 走势存.a点.Count == 2
                && 走势存.s名称 == "沪金连续" && 走势存.s单位 == "元/克" && 走势存.s抓取时间 == "2026-12-21 13:05:00"
                && Math.Abs(走势存.n最新 - 789) < 1e-9);
            DpCostMarketQuote q存走势金 = DpCostMarket.从走势缓存(d2.d走势缓存, "99黄金@上海地区");
            真("走势缓存读回后可直接作为镀种报价", q存走势金 != null && Math.Abs(q存走势金.n元每吨 - 789000000) < 1e-3);
            DpCostPlating 金存2 = DpCostCalc.找镀种(d2.a镀种库, "镀金");
            真("镀种库存已保存 镀金参数", 金存2 != null && Math.Abs(金存2.n加工费 - 4.5) < 1e-9
                && Math.Abs(金存2.n默认厚度 - 0.15) < 1e-9 && Math.Abs(金存2.n损耗系数 - 1.2) < 1e-9
                && 金存2.s行情品种 == "99黄金@上海地区");
            DpCostMarketQuote q存金 = DpCostMarket.从缓存(d2.o大盘价, "99黄金@上海地区");
            真("行情缓存黄金原单位已保存", q存金 != null && q存金.s原始单位 == "元/克"
                && Math.Abs(q存金.n元每公斤 - 789000) < 1e-6);
            DpCostMarketQuote q存 = DpCostMarket.从缓存(d2.o大盘价, "H62黄铜棒");
            真("行情缓存按品种读回", q存 != null && Math.Abs(q存.n元每吨 - 75750) < 1e-9
                && q存.s市场 == "上海地区" && q存.s行情时间 == "2026-12-21 10:40:19" && q存.s来源 == "长江有色" && q存.s备注 == "含税");
            DpCostMarketQuote q存市 = DpCostMarket.从缓存(d2.o大盘价, "T2紫铜棒@上海地区");
            真("行情缓存带市场读回", q存市 != null && Math.Abs(q存市.n元每吨 - 100200) < 1e-9);
            DpCostMarketQuote q存税 = DpCostMarket.从缓存(d2.o大盘价, "磷铜带");
            真("行情缓存备注读回", q存税 != null && q存税.s备注 == "不含税" && q存税.s市场 == "佛山现货");
            真("工序模板已保存", d2.a工序模板.Count == 5 && d2.a工序模板[4].s名称 == "滚花"
                && Math.Abs(d2.a工序模板[4].n单价 - 0.08) < 1e-12);
            串("材质映射已保存", 名(DpCostStore.匹配材质(d2, "红铜")), "紫铜");
            DpCostSaved s2 = DpCostStore.取按图号(d2, "DP7.740.1025");
            真("按图号记忆 存在", s2 != null);
            if (s2 != null)
            {
                串("按图号 材料", s2.s材料, "H62");
                近似("按图号 刀宽", s2.n刀宽, 2.2, 0);
                近似("按图号 材料单价", s2.n材料单价, 80, 0);
                近似("按图号 总量", s2.n总量, 500, 0);
                近似("按图号 棒料直径", s2.n直径, 1.3, 0);
                真("按图号 直径档位=3定制", s2.n直径档位 == 3);
                真("按图号 工序", s2.a工序 != null && s2.a工序.Count == 1 && s2.a工序[0].s名称 == "倒角");
                真("按图号 电镀启用+镀锡+按面积", s2.i电镀启用 == 1 && s2.s电镀名称 == "镀锡" && s2.i电镀计价 == 1);
                近似("按图号 电镀单价", s2.n电镀单价, 35.5, 0);
                近似("按图号 手动电镀面积", s2.n电镀面积, 0.02, 0);
                近似("按图号 电镀最低消费", s2.n电镀最低消费, 100, 0);
                近似("按图号 电镀挂具费", s2.n电镀挂具费, 20, 0);
                真("按图号 电镀用行情=1", s2.i电镀用行情 == 1);
                近似("按图号 电镀厚度", s2.n电镀厚度, 0.2, 0);
                近似("按图号 电镀加工费", s2.n电镀加工费, 5, 0);
                近似("按图号 电镀损耗", s2.n电镀损耗, 1.15, 0);
            }
            真("按图号 大小写键", DpCostStore.取按图号(d2, "dp7.740.1025") != null);

            d2.o默认工艺.n刀宽 = 2;
            d2.o默认工艺.b电镀启用 = true;
            d2.o默认工艺.s电镀名称 = "镀镍";
            d2.o默认工艺.i电镀计价 = 2;
            d2.o默认工艺.n电镀单价 = 1.25;
            d2.o默认工艺.n电镀最低消费 = 80;
            d2.o默认工艺.n电镀挂具费 = 15;
            DpCostStore.保存(d2);
            DpCostStoreData d3 = DpCostStore.加载();
            近似("默认刀宽已保存", d3.o默认工艺.n刀宽, 2, 0);
            真("默认电镀已保存 启用/镀镍/按件", d3.o默认工艺.b电镀启用 && d3.o默认工艺.s电镀名称 == "镀镍" && d3.o默认工艺.i电镀计价 == 2);
            近似("默认电镀单价保存", d3.o默认工艺.n电镀单价, 1.25, 0);
            近似("默认电镀最低消费保存", d3.o默认工艺.n电镀最低消费, 80, 0);
            近似("默认电镀挂具费保存", d3.o默认工艺.n电镀挂具费, 15, 0);

            DpCostStore.恢复模板(d3);
            近似("恢复模板 紫铜单价", DpCostCalc.找材料(d3.a材料库, "紫铜").n单价, 115, 0);
            串("恢复模板 紫铜行情品种", DpCostCalc.找材料(d3.a材料库, "紫铜").s行情品种, "T2紫铜棒");
            串("恢复模板 HPb59-1 行情品种", DpCostCalc.找材料(d3.a材料库, "HPb59-1").s行情品种, "H59黄铜棒");
            近似("恢复模板 刀宽", d3.o默认工艺.n刀宽, 1.5, 0);
            真("恢复模板 电镀恢复关闭+镀镍", !d3.o默认工艺.b电镀启用 && d3.o默认工艺.s电镀名称 == "镀镍"
                && d3.o默认工艺.i电镀计价 == 0 && d3.o默认工艺.n电镀单价 == 0
                && d3.o默认工艺.n电镀最低消费 == 0 && d3.o默认工艺.n电镀挂具费 == 0);
            真("恢复模板 不动按图号", DpCostStore.取按图号(d3, "DP7.740.1025") != null);
            真("恢复模板 不动行情缓存", DpCostMarket.从缓存(d3.o大盘价, "T2紫铜棒") != null);
            DpCostPlating 金复 = DpCostCalc.找镀种(d3.a镀种库, "镀金");
            真("恢复模板 镀种库恢复默认(加工费3)", d3.a镀种库.Count == 7 && 金复 != null && Math.Abs(金复.n加工费 - 3.0) < 1e-9
                && Math.Abs(金复.n默认厚度 - 0.1) < 1e-9);

            DpCostStore.记住材质映射(d3, "H62", "紫铜");
            串("记忆映射优先于别名", 名(DpCostStore.匹配材质(d3, "H62")), "紫铜");

            DpCostStore.存按图号(d3, "DP7.740.1025", new DpCostSaved());
            真("空记忆删除条目", DpCostStore.取按图号(d3, "DP7.740.1025") == null);

            string s旧配置 = "{\"材料库\":[{\"名称\":\"H62\",\"单价\":74,\"密度\":8.5,\"大盘系数\":0.6435,\"别名\":[\"H62\",\"C28000\"]}],"
                + "\"大盘价\":{\"元每吨\":92240,\"行情时间\":\"2026-12-21 11:30:00\",\"抓取时间\":\"2026-12-21 12:00:00\",\"来源\":\"新浪财经\"}}";
            File.WriteAllText(DpCostStore.参数路径(), s旧配置, Encoding.UTF8);
            DpCostStoreData d旧 = DpCostStore.加载();
            DpCostMaterial m旧 = d旧.a材料库.Count == 1 ? DpCostCalc.找材料(d旧.a材料库, "H62") : null;
            真("旧配置推断行情品种 H62→H62黄铜棒", m旧 != null && m旧.s行情品种 == "H62黄铜棒");
            真("旧配置单值大盘价不套到多材料", d旧.o大盘价.a报价.Count == 0
                && DpCostMarket.从缓存(d旧.o大盘价, "H62黄铜棒") == null);
            真("旧配置缺镀种库自动补默认 7 种", d旧.a镀种库.Count == 7 && DpCostCalc.找镀种(d旧.a镀种库, "镀金") != null);

            string s旧缓存 = "{\"大盘价\":{\"抓取时间\":\"2026-12-21 12:00:00\",\"来源\":\"长江有色\",\"报价\":["
                + "{\"品种\":\"99黄金\",\"市场\":\"上海地区\",\"备注\":\"含税\",\"元每吨\":789,\"行情时间\":\"2026-12-21 10:40:19\"},"
                + "{\"品种\":\"1#镍\",\"市场\":\"上海地区\",\"备注\":\"含税\",\"元每吨\":116600,\"行情时间\":\"2026-12-21 10:40:19\"}]}}";
            File.WriteAllText(DpCostStore.参数路径(), s旧缓存, Encoding.UTF8);
            DpCostStoreData d旧缓存 = DpCostStore.加载();
            DpCostMarketQuote q旧金 = DpCostMarket.从缓存(d旧缓存.o大盘价, "99黄金@上海地区");
            真("旧缓存黄金元/克误存迁移", q旧金 != null && Math.Abs(q旧金.n元每吨 - 789000000) < 1e-3
                && q旧金.s原始单位 == "元/克" && q旧金.s价格显示 == "789.00 元/克");
            DpCostMarketQuote q旧镍 = DpCostMarket.从缓存(d旧缓存.o大盘价, "1#镍@上海地区");
            真("旧缓存非黄金不自作换算", q旧镍 != null && Math.Abs(q旧镍.n元每吨 - 116600) < 1e-6
                && q旧镍.s原始单位 == "元/吨");

            try { File.Delete(DpCostStore.参数路径() + ".bak"); } catch { }
            File.WriteAllText(DpCostStore.参数路径(), "{ 这不是 JSON", Encoding.UTF8);
            string s坏提示;
            DpCostStoreData d4 = DpCostStore.加载(out s坏提示);
            真("损坏且无备份配置回退默认", d4.a材料库.Count == 4 && s坏提示.Contains("默认"));
            真("损坏配置生成 .bad 备份", File.Exists(DpCostStore.参数路径() + ".bad"));

            try { File.Delete(DpCostStore.参数路径()); } catch { }
            DpCostStoreData d5 = DpCostStore.加载();
            真("重新生成默认配置", d5.a材料库.Count == 4 && d5.d按图号.Count == 0);

            // 备份/导入导出：保存前保留 .bak；导出 JSON 可再导入，按图号记忆一并往返。
            d5.a材料库[0].n单价 = 88;
            d5.d走势缓存["CU0"] = new DpCostTrendSeries { b成功 = true, s代码 = "CU0", s名称 = "沪铜连续", s单位 = "元/吨", s抓取时间 = "2026-12-21 14:00:00" };
            d5.d走势缓存["CU0"].a点.Add(new DpCostTrendPoint { s日期 = "2026-12-21", n收盘 = 92100 });
            DpCostStore.存按图号(d5, "T-1", new DpCostSaved { s材料 = "紫铜", n刀宽 = 2.5, a工序 = new List<DpCostProcess>() });
            DpCostStore.保存(d5);
            真("正常保存生成 .bak 备份", File.Exists(DpCostStore.参数路径() + ".bak"));
            string s导出 = Path.Combine(Path.GetDirectoryName(DpCostStore.参数路径()), "导出测试.json");
            string s导入错;
            真("导出参数成功", DpCostStore.导出文件(s导出, d5, out s导入错) && File.Exists(s导出));
            DpCostStoreData d导;
            真("导入参数成功", DpCostStore.导入文件(s导出, out d导, out s导入错));
            真("导入往返 材料与按图号记忆", d导 != null && d导.a材料库.Count == 4
                && Math.Abs(d导.a材料库[0].n单价 - 88) < 1e-9 && DpCostStore.取按图号(d导, "t-1") != null
                && Math.Abs(DpCostStore.取按图号(d导, "t-1").n刀宽 - 2.5) < 1e-9);
            DpCostTrendSeries 走势导 = null;
            真("导入往返 期货走势缓存", d导 != null && d导.d走势缓存.TryGetValue("CU0", out 走势导)
                && 走势导 != null && 走势导.a点.Count == 1 && Math.Abs(走势导.n最新 - 92100) < 1e-9);
            string s坏文件 = Path.Combine(Path.GetDirectoryName(DpCostStore.参数路径()), "坏参数.json");
            File.WriteAllText(s坏文件, "{\"hello\":1}", Encoding.UTF8);
            DpCostStoreData d坏导;
            真("导入非参数文件被拒绝", !DpCostStore.导入文件(s坏文件, out d坏导, out s导入错) && s导入错.Contains("HTSW工具箱"));
            File.WriteAllText(s坏文件, "{ 这不是 JSON", Encoding.UTF8);
            真("导入损坏 JSON 被拒绝", !DpCostStore.导入文件(s坏文件, out d坏导, out s导入错) && s导入错.Contains("解析失败"));
            真("导入不存在文件被拒绝", !DpCostStore.导入文件(s坏文件 + ".missing", out d坏导, out s导入错));
        }

        static void 测注塑成本()
        {
            // 默认塑料材料库与匹配
            List<DpInjectionMaterial> l材 = DpInjectionCalc.默认塑料材料库();
            真("注塑 默认材料数", l材.Count == 10);
            串("注塑 默认 PP 单价", DpCostCalc.精度文本(DpInjectionCalc.找材料(l材, "PP").n单价, 2), "10.62");
            近似("注塑 默认 PP 密度", DpInjectionCalc.找材料(l材, "PP").n密度, 0.91, 1e-9);
            真("注塑 默认材料含 POM/PBT", DpInjectionCalc.找材料(l材, "POM") != null && DpInjectionCalc.找材料(l材, "PBT") != null);
            串("注塑 材质匹配 聚丙烯→PP", DpInjectionCalc.匹配材料(l材, "聚丙烯").s名称, "PP");
            串("注塑 材质匹配 Nylon66→PA66", DpInjectionCalc.匹配材料(l材, "Nylon66").s名称, "PA66");
            串("注塑 材质匹配 亚克力→PMMA", DpInjectionCalc.匹配材料(l材, "亚克力").s名称, "PMMA");
            真("注塑 未知材质不匹配", DpInjectionCalc.匹配材料(l材, "HT250") == null);
            串("注塑 PP 默认生意社品种", DpInjectionCalc.找材料(l材, "PP").s行情品种, "PP(拉丝)");
            串("注塑 POM 无行情品种", DpInjectionCalc.找材料(l材, "POM").s行情品种, "");
            真("注塑 默认材料含 PPS", DpInjectionCalc.找材料(l材, "PPS") != null);
            串("注塑 材质匹配 PPS", DpInjectionCalc.匹配材料(l材, "PPS").s名称, "PPS");
            串("注塑 材质匹配 pps 小写", DpInjectionCalc.匹配材料(l材, "pps").s名称, "PPS");
            串("注塑 材质匹配 PPS-GF40", DpInjectionCalc.匹配材料(l材, "PPS-GF40").s名称, "PPS");
            串("注塑 材质匹配 聚苯硫醚", DpInjectionCalc.匹配材料(l材, "聚苯硫醚").s名称, "PPS");
            串("注塑 默认 PPS 单价", DpCostCalc.精度文本(DpInjectionCalc.找材料(l材, "PPS").n单价, 2), "28.5");
            近似("注塑 默认 PPS 密度", DpInjectionCalc.找材料(l材, "PPS").n密度, 1.35, 1e-9);
            串("注塑 PPS 行情品种", DpInjectionCalc.找材料(l材, "PPS").s行情品种, "PPS");

            // 几何估算
            近似("注塑 自动投影方向取最短边", DpInjectionCalc.解析投影方向(100, 100, 2, -1), 2, 1e-9);
            近似("注塑 指定投影方向 X", DpInjectionCalc.解析投影方向(100, 100, 2, 0), 0, 1e-9);
            近似("注塑 投影面积 自动 Z", DpInjectionCalc.估算投影面积cm2(100, 100, 2, -1, 0.75), 75, 1e-9);
            近似("注塑 投影面积 指定 X", DpInjectionCalc.估算投影面积cm2(100, 100, 2, 0, 0.75), 1.5, 1e-9);
            近似("注塑 投影面积 填充系数上限", DpInjectionCalc.估算投影面积cm2(10, 10, 10, 2, 2), 1.0, 1e-9);
            近似("注塑 平均壁厚 薄壁", DpInjectionCalc.估算平均壁厚mm(20, 2.08, 100), 1.923076923, 1e-6);
            近似("注塑 平均壁厚 最短边限幅", DpInjectionCalc.估算平均壁厚mm(20, 2.08, 1), 1, 1e-9);
            近似("注塑 周期估算", DpInjectionCalc.估算周期s(2, 2, 12), 20, 1e-9);

            // 机台匹配
            List<DpInjectionMachine> l台 = DpInjectionCalc.默认机台表();
            近似("注塑 机台匹配 30t→80T", DpInjectionCalc.匹配机台(30, l台).n吨位, 80, 1e-9);
            近似("注塑 机台匹配 100t→100T", DpInjectionCalc.匹配机台(100, l台).n吨位, 100, 1e-9);
            近似("注塑 机台匹配 101t→120T", DpInjectionCalc.匹配机台(101, l台).n吨位, 120, 1e-9);
            近似("注塑 机台匹配 超最大→650T", DpInjectionCalc.匹配机台(9999, l台).n吨位, 650, 1e-9);
            真("注塑 机台匹配 空表返回空", DpInjectionCalc.匹配机台(10, new List<DpInjectionMachine>()) == null);

            // 完整计算（默认 PP、100×100×2 薄片）
            DpInjectionInput o = new DpInjectionInput();
            o.s材料名称 = "PP"; o.n材料单价 = 10.62; o.n材料密度 = 0.91;
            o.n体积cm3 = 20; o.n表面积dm2 = 2.08;
            o.n包围盒Xmm = 100; o.n包围盒Ymm = 100; o.n包围盒Zmm = 2;
            o.n总量 = 10000; o.i模穴数 = 1; o.n型腔压力MPa = 35; o.n安全系数 = 1.15;
            o.n冷却系数 = 2; o.n辅助时间s = 12; o.n损耗率 = 15; o.n良率 = 97;
            o.a机台表 = l台;
            o.a后处理 = new List<DpInjectionPostOp>();
            DpInjectionPostOp p1 = new DpInjectionPostOp(); p1.s名称 = "去水口"; p1.i计价 = 0; p1.n单价 = 0.05; o.a后处理.Add(p1);
            DpInjectionPostOp p2 = new DpInjectionPostOp(); p2.s名称 = "喷涂"; p2.i计价 = 1; p2.n单价 = 60; p2.n工时分钟 = 1.5; o.a后处理.Add(p2);
            DpInjectionResult r = DpInjectionCalc.计算(o);
            近似("注塑 净重", r.n净重g, 18.2, 1e-9);
            近似("注塑 自动投影面积", r.n投影面积cm2, 75, 1e-9);
            近似("注塑 自动壁厚", r.n壁厚mm, 1.923076923, 1e-6);
            近似("注塑 自动周期", r.n周期s, 2 * 1.923076923 * 1.923076923 + 12, 1e-5);
            近似("注塑 锁模力", r.n锁模力T, 75 * 35 / 100.0 * 1.15, 1e-6);
            近似("注塑 推荐 80T", r.n推荐吨位, 80, 1e-9);
            近似("注塑 机台费率", r.n采用小时费率, 45, 1e-9);
            近似("注塑 材料毛费", r.n材料毛费, 18.2 / 1000.0 * 10.62 * 1.15, 1e-9);
            近似("注塑 材料回收默认 0", r.n材料回收抵扣, 0, 1e-12);
            近似("注塑 成型费", r.n单件成型, 45 / 3600.0 * r.n周期s / 1, 1e-9);
            近似("注塑 后处理 按件+按工时", r.n单件后处理, 0.05 + 60.0 / 60.0 * 1.5, 1e-9);
            double n小计 = r.n单件材料 + r.n单件成型 + r.n单件后处理;
            近似("注塑 小计", r.n小计, n小计, 1e-12);
            近似("注塑 良率损失", r.n良率损失, n小计 * (100.0 / 97.0 - 1), 1e-9);
            近似("注塑 单件净成本", r.n单件净成本, n小计 / 0.97, 1e-9);
            近似("注塑 无模具时含模=净成本", r.n含模具单件, r.n单件净成本, 1e-12);
            近似("注塑 总价", r.n总价, r.n单件净成本 * 10000, 1e-6);

            // 手动覆盖 + 多穴 + 模具摊销
            o.i机台自动 = 0; o.n机台吨位 = 160; o.n机台小时费率 = 72;
            o.b投影面积手动 = true; o.n投影面积cm2 = 50;
            o.b壁厚手动 = true; o.n壁厚mm = 2.5;
            o.b周期手动 = true; o.n周期s = 30;
            o.i模穴数 = 2; o.n模具费 = 5000; o.n模具分摊数量 = 10000;
            DpInjectionResult r2 = DpInjectionCalc.计算(o);
            近似("注塑 手动投影面积", r2.n投影面积cm2, 50, 1e-9);
            近似("注塑 手动壁厚", r2.n壁厚mm, 2.5, 1e-9);
            近似("注塑 手动周期", r2.n周期s, 30, 1e-9);
            近似("注塑 多穴锁模力", r2.n锁模力T, 50 * 35 / 100.0 * 2 * 1.15, 1e-6);
            近似("注塑 手动机台费率", r2.n采用小时费率, 72, 1e-9);
            近似("注塑 多穴成型费", r2.n单件成型, 72 / 3600.0 * 30 / 2, 1e-9);
            近似("注塑 单件模具摊销", r2.n单件模具摊销, 0.5, 1e-9);
            近似("注塑 含模具单件", r2.n含模具单件, r2.n单件净成本 + 0.5, 1e-9);

            // 水口回用抵扣 + 电镀（按面积、最低消费、挂具费）
            o.n损耗率 = 20; o.n回用率 = 50; o.n回收系数 = 0.5;
            o.b电镀启用 = true; o.i电镀计价 = 1; o.n电镀面积 = 2; o.n电镀单价 = 5;
            o.n电镀最低消费 = 100; o.n电镀挂具费 = 50; o.n模具费 = 0;
            DpInjectionResult r3 = DpInjectionCalc.计算(o);
            近似("注塑 回用抵扣", r3.n材料回收抵扣, 18.2 / 1000.0 * 10.62 * 0.2 * 0.5 * 0.5, 1e-9);
            近似("注塑 回用后材料费", r3.n单件材料, r3.n材料毛费 - r3.n材料回收抵扣, 1e-9);
            近似("注塑 电镀批量最低消费+挂具", r3.n电镀批量, 2 * 5 * 10000 + 50, 1e-6);
            近似("注塑 单件电镀", r3.n单件电镀, (2 * 5 * 10000 + 50) / 10000.0, 1e-9);
            真("注塑 电镀计入小计", r3.n小计 > r2.n小计 - 10 && r3.n单件电镀 > 0);
            真("注塑 关闭电镀不计费", DpInjectionCalc.计算(new DpInjectionInput { b电镀启用 = false }).n单件电镀 == 0);
            真("注塑 无效良率不崩溃", !double.IsNaN(DpInjectionCalc.计算(new DpInjectionInput { n良率 = -5, n材料单价 = 10, n净重 = 5 }).n单件净成本));

            // 生意社塑料行情解析（离线样例）
            string s样 = "<li>12月24日生意社PP(拉丝)基准价为10616.67元/吨</li>"
                + "<li>12月23日生意社PP(拉丝)基准价为10000.00元/吨</li>"
                + "<li>12月24日生意社ABS基准价为12,150.00元/吨</li>"
                + "<li>12月24日生意社PC基准价为13470.00元/吨</li>";
            List<DpCostMarketQuote> l报 = DpPlasticMarket.解析基准价(s样);
            真("注塑 塑料行情解析条数去重", l报.Count == 3);
            DpCostMarketQuote qPp = DpPlasticMarket.查报价(new DpCostMarketCache { a报价 = l报 }, "PP(拉丝)");
            真("注塑 塑料行情 PP 精确", qPp != null && Math.Abs(qPp.n元每吨 - 10616.67) < 1e-6);
            真("注塑 塑料行情 PP 简称匹配拉丝", DpPlasticMarket.查报价(new DpCostMarketCache { a报价 = l报 }, "PP").s品种 == "PP(拉丝)");
            真("注塑 塑料行情 千分位解析", Math.Abs(DpPlasticMarket.查报价(new DpCostMarketCache { a报价 = l报 }, "ABS").n元每吨 - 12150) < 1e-6);
            真("注塑 塑料行情 无匹配返回空", DpPlasticMarket.查报价(new DpCostMarketCache { a报价 = l报 }, "POM") == null);
            真("注塑 塑料行情 元每公斤", Math.Abs(DpPlasticMarket.报价元每公斤(qPp) - 10.61667) < 1e-6);

            // 存储往返与旧配置兼容
            string s旧配置 = Environment.GetEnvironmentVariable("DPCOST_CONFIG_DIR");
            string s根 = Path.Combine(Path.GetTempPath(), "DpCostInjection_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(s根);
            Environment.SetEnvironmentVariable("DPCOST_CONFIG_DIR", Path.Combine(s根, "配置"));
            try
            {
                DpCostStoreData d = DpCostStore.加载();
                真("注塑 默认配置材料数", d.a塑料材料库.Count == 10);
                真("注塑 默认配置机台数", d.a注塑机台.Count == 10);
                d.a塑料材料库[0].n单价 = 11.11;
                d.a注塑机台[2].n小时费率 = 66;
                d.o注塑默认.n型腔压力MPa = 42;
                d.o注塑默认.n良率 = 96;
                DpInjectionSaved sv = new DpInjectionSaved();
                sv.s材料 = "ABS"; sv.n材料单价 = 13.5; sv.i投影方向 = 0; sv.i投影面积手动 = 1; sv.n投影面积cm2 = 12.5;
                sv.i壁厚手动 = 1; sv.n壁厚mm = 2.2; sv.i周期手动 = 1; sv.n周期s = 25;
                sv.i模穴数 = 4; sv.n损耗率 = 18; sv.n回用率 = 30; sv.n回收系数 = 0.4; sv.n良率 = 95; sv.n总量 = 5000;
                sv.i机台自动 = 0; sv.n机台吨位 = 160; sv.n机台小时费率 = 80;
                sv.a后处理 = new List<DpInjectionPostOp>();
                DpInjectionPostOp pp = new DpInjectionPostOp(); pp.s名称 = "丝印"; pp.i计价 = 1; pp.n单价 = 50; pp.n工时分钟 = 0.8;
                sv.a后处理.Add(pp);
                sv.n模具费 = 30000; sv.n模具分摊数量 = 30000;
                sv.i电镀启用 = 1; sv.s电镀名称 = "镀镍"; sv.i电镀计价 = 1; sv.n电镀单价 = 8.8;
                sv.i电镀面积手动 = 0; sv.n电镀厚度 = 3; sv.n电镀加工费 = 2; sv.n电镀损耗 = 1.1;
                sv.n电镀最低消费 = 120; sv.n电镀挂具费 = 30; sv.i电镀用行情 = 1;
                DpCostStore.存注塑按图号(d, "DP-TEST-01", sv);
                DpCostMarketQuote q = new DpCostMarketQuote();
                q.b成功 = true; q.s品种 = "ABS"; q.s市场 = "基准价"; q.s原始单位 = "元/吨"; q.n元每吨 = 12150;
                q.s行情时间 = "2026-12-24"; q.s来源 = "生意社"; q.s抓取时间 = "2026-12-24 11:00:00";
                d.o塑料行情 = new DpCostMarketCache();
                d.o塑料行情.s来源 = "生意社"; d.o塑料行情.s抓取时间 = "2026-12-24 11:00:00"; d.o塑料行情.a报价.Add(q);
                string s错;
                真("注塑 配置保存成功", DpCostStore.试保存(d, out s错));
                DpCostStoreData d2 = DpCostStore.加载();
                近似("注塑 保存材料单价", d2.a塑料材料库[0].n单价, 11.11, 1e-9);
                近似("注塑 保存机台费率", d2.a注塑机台[2].n小时费率, 66, 1e-9);
                近似("注塑 保存默认压力", d2.o注塑默认.n型腔压力MPa, 42, 1e-9);
                近似("注塑 保存默认良率", d2.o注塑默认.n良率, 96, 1e-9);
                真("注塑 保存塑料行情", d2.o塑料行情.a报价.Count == 1 && Math.Abs(d2.o塑料行情.a报价[0].n元每吨 - 12150) < 1e-9);
                DpInjectionSaved sv2 = DpCostStore.取注塑按图号(d2, "dp-test-01");
                真("注塑 保存按图号存在", sv2 != null);
                if (sv2 != null)
                {
                    串("注塑 保存材料名", sv2.s材料, "ABS");
                    近似("注塑 保存手动投影面积", sv2.n投影面积cm2, 12.5, 1e-9);
                    近似("注塑 保存手动周期", sv2.n周期s, 25, 1e-9);
                    真("注塑 保存后处理", sv2.a后处理 != null && sv2.a后处理.Count == 1
                        && sv2.a后处理[0].s名称 == "丝印" && Math.Abs(sv2.a后处理[0].n工时分钟 - 0.8) < 1e-9);
                    近似("注塑 保存模具费", sv2.n模具费, 30000, 1e-9);
                    真("注塑 保存电镀字段", sv2.i电镀启用 == 1 && sv2.s电镀名称 == "镀镍"
                        && Math.Abs(sv2.n电镀单价 - 8.8) < 1e-9 && sv2.i电镀用行情 == 1);
                }
                DpCostStore.存注塑按图号(d2, "DP-TEST-01", new DpInjectionSaved());
                真("注塑 空记忆删除条目", DpCostStore.取注塑按图号(d2, "DP-TEST-01") == null);

                // 旧版配置（无任何注塑节点）加载后应有默认注塑库且车制库正常
                File.WriteAllText(DpCostStore.参数路径(), "{\"材料库\":[{\"名称\":\"紫铜\",\"单价\":115,\"密度\":8.9,\"行情品种\":\"\"}]}", Encoding.UTF8);
                DpCostStoreData d旧 = DpCostStore.加载();
                真("注塑 旧配置补默认材料库", d旧.a塑料材料库.Count == 10 && d旧.a注塑机台.Count == 10);
                真("注塑 旧配置保留车制材料", d旧.a材料库.Count == 1 && d旧.a材料库[0].s名称 == "紫铜");
                // 已有塑料材料库但没有 PPS 时，加载自动补默认 PPS，不覆盖用户改过的材料
                File.WriteAllText(DpCostStore.参数路径(), "{\"塑料材料库\":[{\"名称\":\"PP\",\"单价\":9.9,\"密度\":0.91,\"别名\":[\"PP\"],\"行情品种\":\"PP(拉丝)\"}]}", Encoding.UTF8);
                DpCostStoreData d补 = DpCostStore.加载();
                真("注塑 已有配置补 PPS 材料数", d补.a塑料材料库.Count == 2 && DpInjectionCalc.找材料(d补.a塑料材料库, "PPS") != null);
                近似("注塑 已有配置补 PPS 保留用户单价", d补.a塑料材料库[0].n单价, 9.9, 1e-9);
            }
            finally
            {
                Environment.SetEnvironmentVariable("DPCOST_CONFIG_DIR", s旧配置);
                try { Directory.Delete(s根, true); } catch { }
            }
        }

        static Dp配置快照 造配置快照(string s活动, params string[] a配置)
        {
            Dp配置快照 快 = new Dp配置快照();
            快.b成功 = true;
            快.s文档名 = "测试零件.SLDPRT";
            快.s活动配置 = s活动;
            for (int i = 0; i < a配置.Length; i++) 快.l配置名.Add(a配置[i]);
            return 快;
        }

        static void 测配置改名()
        {
            // 1) 从快照列出全部配置，只标记活动配置。
            Dp配置快照 快 = 造配置快照("默认", "默认", "默认<派生>", "配置 1", "配置 2", "Alpha", "beta");
            List<Dp配置改名项> l = DpConfigRenameCore.从快照(快);
            真("配置改名 从快照数量", l.Count == 6);
            真("配置改名 从快照新名等于原名", l[2].s新名称 == "配置 1" && l[5].s新名称 == "beta");
            真("配置改名 只标记活动配置", l[0].b当前配置 && !l[1].b当前配置 && !l[5].b当前配置);
            真("配置改名 空快照返回空列表", DpConfigRenameCore.从快照(null).Count == 0);

            // 2) 查找替换：忽略大小写/区分大小写、字面替换（$ 不展开）。
            int n = DpConfigRenameCore.应用查找替换(l, "配置", "型号", false);
            真("配置改名 替换命中数", n == 2);
            串("配置改名 替换第1项", l[2].s新名称, "型号 1");
            串("配置改名 替换第2项", l[3].s新名称, "型号 2");
            真("配置改名 大小写不敏感", DpConfigRenameCore.应用查找替换(l, "alpha", "ALPHA", false) == 1);
            串("配置改名 alpha→ALPHA", l[4].s新名称, "ALPHA");
            真("配置改名 大小写敏感不命中", DpConfigRenameCore.应用查找替换(l, "Beta", "ZZZ", true) == 0);
            串("配置改名 beta 保持", l[5].s新名称, "beta");
            真("配置改名 大小写敏感命中", DpConfigRenameCore.应用查找替换(l, "beta", "BETA", true) == 1);
            串("配置改名 beta→BETA", l[5].s新名称, "BETA");
            真("配置改名 空查找不修改", DpConfigRenameCore.应用查找替换(l, "", "X", false) == 0);
            Dp配置改名项 项字面 = new Dp配置改名项();
            项字面.s原名称 = "A"; 项字面.s新名称 = "A$1B";
            真("配置改名 替换串中的 $ 按字面", DpConfigRenameCore.替换文本("A$1B", "A", "Z", false) == "Z$1B");
            // 非重叠匹配：AAA 中替换 AA -> X 得到 XA。
            串("配置改名 替换非重叠", DpConfigRenameCore.替换文本("AAAA", "AA", "X", false), "XX");

            // 3) 前缀 / 后缀 / 恢复原名。
            Dp配置改名项 l3项 = new Dp配置改名项();
            l3项.s原名称 = "A"; l3项.s新名称 = "A";
            List<Dp配置改名项> l3 = new List<Dp配置改名项> { l3项 };
            真("配置改名 加前缀", DpConfigRenameCore.应用前缀(l3, "P_") == 1);
            串("配置改名 加前缀结果", l3[0].s新名称, "P_A");
            真("配置改名 加后缀", DpConfigRenameCore.应用后缀(l3, "_S") == 1);
            串("配置改名 加后缀结果", l3[0].s新名称, "P_A_S");
            DpConfigRenameCore.恢复原名(l3);
            串("配置改名 恢复原名", l3[0].s新名称, "A");
            真("配置改名 空前缀不修改", DpConfigRenameCore.应用前缀(l3, "") == 0);

            // 4) 校验：空名、非法字符、前后空格允许、重名忽略大小写、待改/已改状态。
            string s原因, s状态;
            真("配置改名 合法名通过", DpConfigRenameCore.名称合法("  Sp  ", out s原因, out s状态));
            真("配置改名 空名不合法", !DpConfigRenameCore.名称合法("   ", out s原因, out s状态) && s状态 == DpConfigRenameCore.s状态_名称为空);
            真("配置改名 斜杠不合法", !DpConfigRenameCore.名称合法("A/B", out s原因, out s状态) && s状态 == DpConfigRenameCore.s状态_非法字符);
            真("配置改名 @ 不合法", !DpConfigRenameCore.名称合法("A@B", out s原因, out s状态) && s状态 == DpConfigRenameCore.s状态_非法字符);
            真("配置改名 换行不合法", !DpConfigRenameCore.名称合法("A\nB", out s原因, out s状态) && s状态 == DpConfigRenameCore.s状态_非法字符);

            List<Dp配置改名项> l校 = DpConfigRenameCore.从快照(造配置快照("A", "A", "B", "C"));
            Dp配置校验结果 r0 = DpConfigRenameCore.校验(l校);
            真("配置改名 初始无错不可执行", r0.i错误数 == 0 && r0.i待改数 == 0 && !r0.b可执行);
            真("配置改名 初始状态未修改", l校[0].s状态 == DpConfigRenameCore.s状态_未修改 && !l校[0].b有错误);
            l校[1].s新名称 = "A"; // B -> A 与 A 重复
            l校[2].s新名称 = "c"; // C -> c 仅大小写变化，允许
            Dp配置校验结果 r1 = DpConfigRenameCore.校验(l校);
            真("配置改名 重名忽略大小写标记两行", r1.i错误数 == 1 && l校[0].b有错误 && l校[1].b有错误
                && l校[0].s状态 == DpConfigRenameCore.s状态_名称重复 && l校[1].s状态 == DpConfigRenameCore.s状态_名称重复);
            真("配置改名 有错不可执行", !r1.b可执行 && r1.i待改数 == 1 && l校[2].s状态 == DpConfigRenameCore.s状态_待改名);
            l校[1].s新名称 = "B"; l校[2].s新名称 = "C";
            l校[0].s新名称 = "  A  ";
            Dp配置校验结果 r2 = DpConfigRenameCore.校验(l校);
            真("配置改名 前后空格合法且待改", r2.i错误数 == 0 && r2.i待改数 == 1 && r2.b可执行
                && l校[0].s状态 == DpConfigRenameCore.s状态_待改名);
            l校[0].s新名称 = "A"; l校[0].b已改 = true;
            Dp配置校验结果 r3 = DpConfigRenameCore.校验(l校);
            真("配置改名 已改回原名显示已改名", r3.i待改数 == 0 && !r3.b可执行 && l校[0].s状态 == DpConfigRenameCore.s状态_已改名);
            l校[0].s新名称 = ""; l校[1].s新名称 = "B/C";
            Dp配置校验结果 r4 = DpConfigRenameCore.校验(l校);
            真("配置改名 空名与非法字符分别报错", r4.i错误数 == 2 && l校[0].s状态 == DpConfigRenameCore.s状态_名称为空
                && l校[1].s状态 == DpConfigRenameCore.s状态_非法字符 && r4.l错误.Count == 2);

            // 5) 改名步骤规划：链式腾挪、互换、三循环、仅改大小写、临时名冲突兜底。
            List<Dp配置改名项> l链 = DpConfigRenameCore.从快照(造配置快照("A", "A", "B", "C"));
            l链[0].s新名称 = "B"; l链[1].s新名称 = "C"; l链[2].s新名称 = "D";
            Dp配置校验结果 r链 = DpConfigRenameCore.校验(l链);
            真("配置改名 链式改名校验通过", r链.i错误数 == 0 && r链.i待改数 == 3);
            List<Dp配置改名步骤> l链步 = DpConfigRenameCore.规划改名步骤(l链, null);
            真("配置改名 链式三步无临时名", l链步.Count == 3 && !l链步[0].b临时 && !l链步[1].b临时 && !l链步[2].b临时);
            串("配置改名 链式先腾 C", l链步[0].s从 + ">" + l链步[0].s到, "C>D");
            串("配置改名 链式再腾 B", l链步[1].s从 + ">" + l链步[1].s到, "B>C");
            串("配置改名 链式最后 A", l链步[2].s从 + ">" + l链步[2].s到, "A>B");

            List<Dp配置改名项> l换 = DpConfigRenameCore.从快照(造配置快照("A", "A", "B"));
            l换[0].s新名称 = "B"; l换[1].s新名称 = "A";
            真("配置改名 互换校验通过", DpConfigRenameCore.校验(l换).b可执行);
            List<Dp配置改名步骤> l换步 = DpConfigRenameCore.规划改名步骤(l换,
                delegate { return "__TMP_HT_U"; });
            真("配置改名 互换需三步且含临时名", l换步.Count == 3 && l换步[0].b临时 && !l换步[1].b临时 && !l换步[2].b临时);
            // 模拟执行步骤得到最终名。
            string[] l模拟名 = new string[] { "A", "B" };
            for (int i = 0; i < l换步.Count; i++)
            {
                int i项 = l换步[i].i配置序号;
                if (l模拟名[i项] != l换步[i].s从) { i失败++; Console.WriteLine("FAIL 配置改名 互换步骤起点不匹配"); }
                l模拟名[i项] = l换步[i].s到;
            }
            真("配置改名 互换最终名正确", l模拟名[0] == "B" && l模拟名[1] == "A");

            List<Dp配置改名项> l循 = DpConfigRenameCore.从快照(造配置快照("A", "A", "B", "C"));
            l循[0].s新名称 = "B"; l循[1].s新名称 = "C"; l循[2].s新名称 = "A";
            真("配置改名 三循环校验通过", DpConfigRenameCore.校验(l循).b可执行);
            List<Dp配置改名步骤> l循步 = DpConfigRenameCore.规划改名步骤(l循, null);
            真("配置改名 三循环需四步且一步临时", l循步.Count == 4);
            int i临 = 0;
            for (int i = 0; i < l循步.Count; i++) if (l循步[i].b临时) i临++;
            真("配置改名 三循环仅一个临时步", i临 == 1);
            string[] l循环名 = new string[] { "A", "B", "C" };
            for (int i = 0; i < l循步.Count; i++) l循环名[l循步[i].i配置序号] = l循步[i].s到;
            真("配置改名 三循环最终名正确", l循环名[0] == "B" && l循环名[1] == "C" && l循环名[2] == "A");

            List<Dp配置改名项> l大小 = DpConfigRenameCore.从快照(造配置快照("Alpha1", "Alpha1"));
            l大小[0].s新名称 = "ALPHA1";
            真("配置改名 仅改大小写校验通过", DpConfigRenameCore.校验(l大小).b可执行);
            List<Dp配置改名步骤> l大小步 = DpConfigRenameCore.规划改名步骤(l大小, null);
            真("配置改名 仅改大小写直接一步", l大小步.Count == 1 && !l大小步[0].b临时 && l大小步[0].s到 == "ALPHA1");

            List<Dp配置改名项> l临冲 = DpConfigRenameCore.从快照(造配置快照("A", "A", "B"));
            l临冲[0].s新名称 = "B"; l临冲[1].s新名称 = "A";
            int i调用 = 0;
            List<Dp配置改名步骤> l临冲步 = DpConfigRenameCore.规划改名步骤(l临冲, delegate
            {
                i调用++;
                if (i调用 == 1) return "B"; // 与现有配置冲突，应丢弃
                if (i调用 == 2) return "A/B"; // 非法，应丢弃
                return "__TMP_OK_HT";
            });
            真("配置改名 临时名冲突与非法时重试", i调用 == 3 && l临冲步.Count == 3 && l临冲步[0].b临时
                && l临冲步[0].s到 == "__TMP_OK_HT");

            // 6) 全链路：从快照、规则、校验到步骤模拟。
            Dp配置快照 快链 = 造配置快照("A", "A", "A<派生>", "B", "C", "D");
            List<Dp配置改名项> l全 = DpConfigRenameCore.从快照(快链);
            真("配置改名 全链路替换", DpConfigRenameCore.应用查找替换(l全, "A", "X", false) == 2);
            真("配置改名 全链路前缀", DpConfigRenameCore.应用前缀(l全, "P-") == 5);
            真("配置改名 全链路后缀", DpConfigRenameCore.应用后缀(l全, "_1") == 5);
            Dp配置校验结果 r全 = DpConfigRenameCore.校验(l全);
            真("配置改名 全链路校验通过", r全.i错误数 == 0 && r全.i待改数 == 5 && r全.b可执行);
            List<Dp配置改名步骤> l全步 = DpConfigRenameCore.规划改名步骤(l全, null);
            真("配置改名 全链路五步无临时", l全步.Count == 5);
            string[] l全名 = new string[] { "A", "A<派生>", "B", "C", "D" };
            for (int i = 0; i < l全步.Count; i++)
            {
                int i项 = l全步[i].i配置序号;
                if (l全名[i项] != l全步[i].s从) { i失败++; Console.WriteLine("FAIL 配置改名 全链路步骤起点不匹配"); }
                l全名[i项] = l全步[i].s到;
            }
            真("配置改名 全链路最终名", l全名[0] == "P-X_1" && l全名[1] == "P-X<派生>_1"
                && l全名[2] == "P-B_1" && l全名[3] == "P-C_1" && l全名[4] == "P-D_1");
        }

        static void 测本轮修复()
        {
            // 1) 回转尺寸推断：短盘/长轴/方块/非回转体
            double nD, nL; bool bHint;
            DpCostGeometry.推断回转尺寸(new double[] { 2, 20, 20 }, Math.PI * 100 * 2 / 1000.0, out nD, out nL, out bHint);
            近似("短盘 Ø20×2 外径", nD, 20, 1e-9);
            近似("短盘 Ø20×2 长度", nL, 2, 1e-9);
            真("短盘圆柱不报非回转体", !bHint);

            DpCostGeometry.推断回转尺寸(new double[] { 35, 10, 10 }, Math.PI * 25 * 35 / 1000.0, out nD, out nL, out bHint);
            近似("长轴 Ø10×35 外径", nD, 10, 1e-9);
            近似("长轴 Ø10×35 长度", nL, 35, 1e-9);
            真("长轴圆柱不报非回转体", !bHint);

            DpCostGeometry.推断回转尺寸(new double[] { 5, 20, 20 }, 2.0, out nD, out nL, out bHint);
            近似("扁方块 外径取相等两维", nD, 20, 1e-9);
            近似("扁方块 长度取小维", nL, 5, 1e-9);
            真("体积大于圆柱报非回转体", bHint);

            DpCostGeometry.推断回转尺寸(new double[] { 20, 20, 20 }, 8.0, out nD, out nL, out bHint);
            近似("立方体外径", nD, 20, 1e-9);
            近似("立方体长度", nL, 20, 1e-9);
            真("立方体体积比>1.1报非回转体", bHint);

            DpCostGeometry.推断回转尺寸(new double[] { 10, 20, 40 }, 0, out nD, out nL, out bHint);
            近似("三向不等 外径取中间值", nD, 20, 1e-9);
            近似("三向不等 长度取最大值", nL, 40, 1e-9);
            真("三向不等直接提示非回转体", bHint);

            // 1.1) 真实外圆柱面同轴回转校验（以 DP7.740.1026 插针 折弯前/默认 为模型）
            DpCost圆柱面 c1026基 = new DpCost圆柱面 { n原点Xmm = 0, n原点Ymm = 0.2, n原点Zmm = 0, n轴X = 0, n轴Y = -1, n轴Z = 0, n半径mm = 0.4, n面积mm2 = 0.5027 };
            DpCost圆柱面 c1026杆 = new DpCost圆柱面 { n原点Xmm = 0, n原点Ymm = 11, n原点Zmm = 0, n轴X = 0, n轴Y = -1, n轴Z = 0, n半径mm = 0.25, n面积mm2 = 16.619 };
            DpCost平面 p1026端1 = new DpCost平面 { n法向X = 0, n法向Y = 1, n法向Z = 0, n面积mm2 = 0.3063 };
            DpCost平面 p1026端2 = new DpCost平面 { n法向X = 0, n法向Y = -1, n法向Z = 0, n面积mm2 = 0.5027 };

            List<DpCost圆柱面> l直外 = new List<DpCost圆柱面> { c1026基, c1026杆 };
            List<DpCost平面> l直平 = new List<DpCost平面> { p1026端1, p1026端2 };
            DpCost回转判定 j直 = DpCostGeometry.判定回转体(l直外, new List<DpCost圆柱面>(), l直平, 18.3, true, 0, 5.3, 0);
            真("折弯前 直针判为纯回转体", j直.b完成 && j直.b是纯回转体 && !j直.b阻断自动计算);
            近似("折弯前 主轴沿 Y", Math.Abs(j直.n轴Y), 1, 1e-9);
            真("折弯前 结论为纯同轴回转体", j直.s结论.Contains("纯同轴回转体"));

            DpCost圆柱面 c1026短 = new DpCost圆柱面 { n原点Xmm = 0, n原点Ymm = 0, n原点Zmm = 0, n轴X = 0, n轴Y = 1, n轴Z = 0, n半径mm = 0.25, n面积mm2 = 0.8639 };
            DpCost圆柱面 c1026长 = new DpCost圆柱面 { n原点Xmm = -0.5, n原点Ymm = 1.3, n原点Zmm = 0, n轴X = -1, n轴Y = 0, n轴Z = 0, n半径mm = 0.25, n面积mm2 = 14.5299 };
            List<DpCost圆柱面> l弯外 = new List<DpCost圆柱面> { c1026基, c1026短, c1026长 };
            DpCost回转判定 j弯 = DpCostGeometry.判定回转体(l弯外, new List<DpCost圆柱面>(), l直平, 18.3, true, -4.4, 1.1, 0);
            真("默认 L形折弯插针被拦截", j弯.b完成 && !j弯.b是纯回转体 && j弯.b阻断自动计算);
            真("L形折弯原因含夹角约90°", j弯.s结论.Contains("90") && j弯.s结论.Contains("折弯"));
            真("L形折弯提示含未自动填入与手填", j弯.s提示.Contains("未自动填入") && j弯.s提示.Contains("手动填写"));

            List<DpCost圆柱面> l偏心 = new List<DpCost圆柱面>
            {
                new DpCost圆柱面 { n原点Xmm = 0, n原点Ymm = 0, n原点Zmm = 0, n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 2, n面积mm2 = 30 },
                new DpCost圆柱面 { n原点Xmm = 5, n原点Ymm = 1, n原点Zmm = 0, n轴X = -1, n轴Y = 0, n轴Z = 0, n半径mm = 1, n面积mm2 = 5 }
            };
            DpCost回转判定 j偏 = DpCostGeometry.判定回转体(l偏心, null, null, 100, false, 0, 0, 0);
            真("平行但偏心的外圆柱被拦截", !j偏.b是纯回转体 && j偏.s结论.Contains("偏心"));

            List<DpCost平面> l扁平 = new List<DpCost平面>
            {
                new DpCost平面 { n法向X = 0, n法向Y = 1, n法向Z = 0, n面积mm2 = 1.0 }
            };
            DpCost回转判定 j扁 = DpCostGeometry.判定回转体(
                new List<DpCost圆柱面> { new DpCost圆柱面 { n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 2, n面积mm2 = 30 } },
                null, l扁平, 100, false, 0, 0, 0);
            真("平行主轴的平面（铣扁）被拦截", !j扁.b是纯回转体 && j扁.s结论.Contains("铣扁"));

            DpCost回转判定 j微平 = DpCostGeometry.判定回转体(
                new List<DpCost圆柱面> { new DpCost圆柱面 { n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 2, n面积mm2 = 30 } },
                null, new List<DpCost平面> { new DpCost平面 { n法向X = 0, n法向Y = 1, n法向Z = 0, n面积mm2 = 0.01 } },
                100, false, 0, 0, 0);
            真("面积可忽略的微小切面不误拦截", j微平.b是纯回转体);

            DpCost回转判定 j斜 = DpCostGeometry.判定回转体(
                new List<DpCost圆柱面> { new DpCost圆柱面 { n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 2, n面积mm2 = 30 } },
                null, new List<DpCost平面> { new DpCost平面 { n法向X = 0.6, n法向Y = 0.8, n法向Z = 0, n面积mm2 = 1 } },
                100, false, 0, 0, 0);
            真("斜面被拦截", !j斜.b是纯回转体 && j斜.s结论.Contains("不垂直"));

            DpCost回转判定 j无柱 = DpCostGeometry.判定回转体(new List<DpCost圆柱面>(), null, null, 100, false, 0, 0, 0);
            真("无外圆柱面判为非回转体", !j无柱.b是纯回转体 && j无柱.s结论.Contains("未识别到外圆柱面"));

            DpCost回转判定 j质心 = DpCostGeometry.判定回转体(
                new List<DpCost圆柱面> { new DpCost圆柱面 { n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 2, n面积mm2 = 30 } },
                null, null, 100, true, 0, 0.5, 0);
            真("质心明显偏离主轴被拦截", !j质心.b是纯回转体 && j质心.s结论.Contains("质心偏离"));

            DpCost回转判定 j侧孔 = DpCostGeometry.判定回转体(
                new List<DpCost圆柱面> { new DpCost圆柱面 { n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 2, n面积mm2 = 30 } },
                new List<DpCost圆柱面> { new DpCost圆柱面 { n轴X = 0, n轴Y = 1, n轴Z = 0, n半径mm = 0.5, n面积mm2 = 1 } },
                null, 100, true, 0, 0, 0);
            真("横向内孔仅提示不阻断", j侧孔.b是纯回转体 && j侧孔.s备注.Contains("横向内孔"));

            List<DpCost圆柱面> l1025外 = new List<DpCost圆柱面>
            {
                new DpCost圆柱面 { n轴X = -1, n轴Y = 0, n轴Z = 0, n半径mm = 0.6, n面积mm2 = 3.5 },
                new DpCost圆柱面 { n轴X = -1, n轴Y = 0, n轴Z = 0, n半径mm = 0.4, n面积mm2 = 9.4 },
                new DpCost圆柱面 { n轴X = -1, n轴Y = 0, n轴Z = 0, n半径mm = 0.3, n面积mm2 = 7.5 },
                new DpCost圆柱面 { n轴X = 1, n轴Y = 0, n轴Z = 0, n半径mm = 0.3, n面积mm2 = 7.8 }
            };
            DpCost回转判定 j1025 = DpCostGeometry.判定回转体(l1025外, null,
                new List<DpCost平面> { new DpCost平面 { n法向X = -1, n法向Y = 0, n法向Z = 0, n面积mm2 = 0.52 } },
                36.8, true, -2.6, 0, 0);
            真("JL9A直针 1025 仍判为纯回转体", j1025.b是纯回转体);

            // 2) 精度文本（4 位净重/成本，8 位面积）
            串("精度文本 4位净重", DpCostCalc.精度文本(0.0481, 4), "0.0481");
            串("精度文本 4位四舍五入", DpCostCalc.精度文本(0.04816, 4), "0.0482");
            串("精度文本 去掉尾0", DpCostCalc.精度文本(1.2000, 4), "1.2");
            串("精度文本 8位面积", DpCostCalc.精度文本(0.00624512, 8), "0.00624512");
            串("重量文本 4位", DpCostCalc.重量文本(0.0481), "0.0481");

            // 3) 二道工序负单价不得冲减成本
            DpCostInput o基 = DpCostCalc.默认输入();
            DpCostResult r基 = DpCostCalc.计算(o基);
            DpCostInput o负 = DpCostCalc.默认输入();
            o负.a工序.Add(新建工序("负价工序", -5));
            DpCostResult r负 = DpCostCalc.计算(o负);
            近似("负工序单价被按0忽略", r负.n工序合计, r基.n工序合计, 1e-12);
            近似("负工序不降低单只成本", r负.n单价, r基.n单价, 1e-12);

            // 4) 59-1 归一后别名能匹配 H59
            串("默认行情品种 59-1", DpCostCalc.默认行情品种("59-1", null), "H59黄铜棒");

            // 5) 整根采购参考
            真("整根采购根数向上取整", r基.n整根采购根数 >= r基.n所需根数
                && Math.Abs(r基.n整根采购根数 - Math.Ceiling(r基.n所需根数 - 1e-9)) < 1e-9);
            真("整根摊薄单件材料有限", !double.IsNaN(r基.n整根单件材料) && r基.n整根单件材料 >= r基.n单件材料 - 1e-9);

            // 6) 非贵金属原始千克/公斤报价按元/kg显示，金银仍按元/克
            DpCostMarketQuote q钼 = new DpCostMarketQuote { s品种 = "1#钼", s原始单位 = "元/千克", n元每吨 = 620000 };
            串("大盘显示 钼 元/千克", q钼.s价格显示, "620 元/kg");
            DpCostMarketQuote q钛 = new DpCostMarketQuote { s品种 = "海绵钛", s原始单位 = "元/公斤", n元每吨 = 40500 };
            串("大盘显示 海绵钛 元/公斤", q钛.s价格显示, "40.5 元/kg");
            DpCostMarketQuote qH70 = new DpCostMarketQuote { s品种 = "H70黄铜棒", s原始单位 = "元/公斤", n元每吨 = 70500 };
            串("大盘显示 H70 元/公斤", qH70.s价格显示, "70.5 元/kg");
            DpCostMarketQuote q金 = new DpCostMarketQuote { s品种 = "99黄金", s原始单位 = "元/克", n元每吨 = 789000000 };
            串("大盘显示 黄金仍元/克", q金.s价格显示, "789.00 元/克");
            DpCostMarketQuote q银 = new DpCostMarketQuote { s品种 = "1#白银", s原始单位 = "元/千克", n元每吨 = 10395000 };
            串("大盘显示 白银仍元/克", q银.s价格显示, "10.395 元/克");
            DpCostMarketQuote q镍 = new DpCostMarketQuote { s品种 = "1#镍", s原始单位 = "元/吨", n元每吨 = 116600 };
            串("大盘显示 镍仍元/kg两位", q镍.s价格显示, "116.60 元/kg");
            DpCostMarketQuote q铝 = new DpCostMarketQuote { s品种 = "A356.2铝合金锭", s原始单位 = "元/吨", n元每吨 = 20150 };
            串("大盘显示 铝合金含金字不误判成金银", q铝.s价格显示, "20.15 元/kg");
            DpCostMarketQuote q金川 = new DpCostMarketQuote { s品种 = "电解镍(金川)", s原始单位 = "元/吨", n元每吨 = 118800 };
            串("大盘显示 金川镍不误判成金银", q金川.s价格显示, "118.80 元/kg");

            // 7) 配置损坏自动从 .bak 恢复；.bak 也坏时回退默认，且后续保存不覆盖 .bak
            string s原配置 = Environment.GetEnvironmentVariable("DPCOST_CONFIG_DIR");
            string s临时 = Path.Combine(Path.GetTempPath(), "DpCostBak_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(s临时);
            Environment.SetEnvironmentVariable("DPCOST_CONFIG_DIR", s临时);
            try
            {
                string s主 = DpCostStore.参数路径();
                string s备 = s主 + ".bak";
                DpCostStoreData a = DpCostStore.加载();
                a.o默认工艺.n刀宽 = 3.3;
                DpCostStore.保存(a);
                a.o默认工艺.n刀宽 = 4.4;
                DpCostStore.保存(a);
                File.WriteAllText(s主, "{损坏主文件", Encoding.UTF8);
                string s提;
                DpCostStoreData b = DpCostStore.加载(out s提);
                近似("损坏主文件自动从.bak恢复", b.o默认工艺.n刀宽, 3.3, 1e-9);
                真("恢复提示包含备份", s提.Contains("备份"));
                真("损坏主文件另存.bad", File.Exists(s主 + ".bad"));
                DpCostStoreData c = DpCostStore.加载();
                近似("恢复后主文件可正常读取", c.o默认工艺.n刀宽, 3.3, 1e-9);

                File.WriteAllText(s主, "{再次损坏", Encoding.UTF8);
                File.WriteAllText(s备, "{备份也损坏", Encoding.UTF8);
                string s提2;
                DpCostStoreData d = DpCostStore.加载(out s提2);
                近似("备份也坏回退默认", d.o默认工艺.n刀宽, 1.5, 1e-9);
                真("备份也坏提示默认", s提2.Contains("默认"));
                d.o默认工艺.n刀宽 = 5.5;
                DpCostStore.保存(d);
                串("坏主文件保存不覆盖.bak", File.ReadAllText(s备, Encoding.UTF8), "{备份也损坏");
                DpCostStoreData e = DpCostStore.加载();
                近似("默认保存后主配置正常", e.o默认工艺.n刀宽, 5.5, 1e-9);
            }
            finally
            {
                Environment.SetEnvironmentVariable("DPCOST_CONFIG_DIR", s原配置);
                try { Directory.Delete(s临时, true); } catch { }
            }
        }

        static string 名称串(List<int> l下标, List<string> l名称)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l下标.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(l名称[l下标[i]]);
            }
            return sb.ToString();
        }

        static void 测属性同步()
        {
            string s零件代号 = DpAttrSyncCore.代号代码(Dp属性文档类型.零件);
            string s零件名称 = DpAttrSyncCore.名称代码(Dp属性文档类型.零件);
            string s装配代号 = DpAttrSyncCore.代号代码(Dp属性文档类型.装配体);
            string s装配名称 = DpAttrSyncCore.名称代码(Dp属性文档类型.装配体);
            真("属性同步 零件代号用part", s零件代号.StartsWith("part.Extension."));
            真("属性同步 零件名称用part", s零件名称.StartsWith("part.Extension."));
            真("属性同步 装配代号用assembly", s装配代号.StartsWith("assembly.Extension."));
            真("属性同步 装配名称用assembly", s装配名称.StartsWith("assembly.Extension."));
            真("属性同步 零件识别SLDPRT/PRTDOT", s零件代号.Contains("\".SLDPRT\"") && s零件代号.Contains("\".PRTDOT\""));
            真("属性同步 装配识别SLDASM/ASMDOT", s装配代号.Contains("\".SLDASM\"") && s装配代号.Contains("\".ASMDOT\""));
            真("属性同步 不再用完整路径", !s零件代号.Contains("GetPathName") && !s装配名称.Contains("GetPathName"));
            真("属性同步 不再用最后空格", !s零件代号.Contains("InStrRev"));
            真("属性同步 代号按第一个空格截取", s零件代号.Contains("InStr(") && s零件代号.Contains(" & \" \""));
            真("属性同步 名称保留中间空格", s零件名称.Contains("Mid(") && s零件名称.Contains("Len(part.GetTitle)"));
            串("属性同步 代号方程式", DpAttrSyncCore.方程式代号(), "\"代号\" = \"代号代码\"");
            串("属性同步 名称方程式", DpAttrSyncCore.方程式名称(), "\"名称\" = \"名称代码\"");
            真("属性同步 识别代号旧/新", DpAttrSyncCore.是代号方程式(" \"代号\"=\"代号代码\" ")
                && !DpAttrSyncCore.是代号方程式("\"代号\" = \"其他\""));
            真("属性同步 识别名称旧/新", DpAttrSyncCore.是名称方程式("\"名称\" = \"名称代码\"")
                && !DpAttrSyncCore.是名称方程式("\"名称\" = \"其他\""));
        }

        static void 测检查更新()
        {
            串("更新 当前批次", DpUpdateCore.当前批次, "2026.12.29.6");
            串("更新 批次解析 release", DpUpdateCore.解析批次("release-2026.12.26.1"), "2026.12.26.1");
            串("更新 批次解析补零", DpUpdateCore.解析批次("2026.2.3.4"), "2026.02.03.4");
            串("更新 批次解析拒绝非法", DpUpdateCore.解析批次("release-2026.13.01.1"), "");
            串("更新 批次解析拒绝其他标签", DpUpdateCore.解析批次("v2.0.0.7"), "");
            真("更新 比较批次同日序号", DpUpdateCore.比较批次("2026.12.26.2", "2026.12.26.1") > 0);
            真("更新 比较批次序号数值", DpUpdateCore.比较批次("2026.12.26.10", "2026.12.26.9") > 0);
            真("更新 比较批次相同", DpUpdateCore.比较批次("2026.12.26.2", "2026.12.26.2") == 0);
            真("更新 比较批次日期优先", DpUpdateCore.比较批次("2026.12.27.1", "2026.12.26.9") > 0);
            真("更新 比较批次非法小于合法", DpUpdateCore.比较批次("bad", "2026.12.26.1") < 0);
            串("更新 标题解析版本", DpUpdateCore.解析版本号("HTSW工具箱 2.0.0.7（发布批次 2026.12.26.2）"), "2.0.0.7");
            串("更新 说明解析版本", DpUpdateCore.解析版本号("本次更新到 2.1.0，修复若干问题"), "2.1.0");

            string s哈希 = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";
            string sJson = @"[
              {""tag_name"":""release-2026.12.26.1"",""name"":""HTSW工具箱 2.0.0.6（发布批次 2026.12.26.1）"",""draft"":false,""prerelease"":false,""body"":""旧批次说明"",""html_url"":""https://github.com/HTcamou/HTSW-Toolbox/releases/tag/release-2026.12.26.1"",""published_at"":""2026-12-26T08:00:00Z"",""assets"":[{""name"":""HTSWToolbox_Setup.exe"",""browser_download_url"":""https://example.test/old/HTSWToolbox_Setup.exe"",""size"":100}]},
              {""tag_name"":""release-2026.12.26.2"",""name"":""HTSW工具箱 2.0.0.7（发布批次 2026.12.26.2）"",""draft"":false,""prerelease"":false,""body"":""新增检查更新"",""html_url"":""https://github.com/HTcamou/HTSW-Toolbox/releases/tag/release-2026.12.26.2"",""published_at"":""2026-12-26T10:00:00Z"",""assets"":[{""name"":""HTSWToolbox_Setup.exe"",""browser_download_url"":""https://example.test/new/HTSWToolbox_Setup.exe"",""size"":200},{""name"":""SHA256SUMS.txt"",""browser_download_url"":""https://example.test/new/SHA256SUMS.txt"",""size"":80}]},
              {""tag_name"":""release-2026.12.26.4"",""name"":""HTSW工具箱 2.0.0.8 草稿"",""draft"":true,""prerelease"":false,""body"":""草稿""},
              {""tag_name"":""release-2026.12.26.9"",""name"":""HTSW工具箱 2.0.0.9 预发布"",""draft"":false,""prerelease"":true,""body"":""预发布""},
              {""tag_name"":""v2026.12.27"",""name"":""非批次标签"",""draft"":false,""prerelease"":false,""body"":""忽略""}
            ]";
            List<DpReleaseInfo> l发布 = DpUpdateCore.解析发布列表(sJson);
            真("更新 解析过滤草稿预发布非批次", l发布.Count == 2);
            DpReleaseInfo 最新 = DpUpdateCore.选择最新发布(l发布);
            真("更新 选择最新批次", 最新 != null && 最新.批次 == "2026.12.26.2"
                && 最新.版本 == "2.0.0.7" && 最新.标题.Contains("2.0.0.7"));
            真("更新 最新发布资产", 最新 != null && 最新.查找资产(DpUpdateCore.安装包资产名) != null
                && 最新.查找资产(DpUpdateCore.安装包资产名).下载地址.Contains("/new/")
                && 最新.查找资产(DpUpdateCore.校验资产名) != null
                && 最新.查找资产(DpUpdateCore.校验资产名).大小 == 80);
            真("更新 资产大小写不敏感", 最新 != null && 最新.查找资产("htswtoolbox_setup.exe") != null
                && 最新.查找资产("not_exists.exe") == null);

            DpUpdateCheckResult r无更新 = DpUpdateCore.检查发布(sJson, "2.0.0.7", "2026.12.26.2");
            真("更新 同批次无更新", r无更新.成功 && !r无更新.有更新 && r无更新.最新发布 != null);
            DpUpdateCheckResult r有更新 = DpUpdateCore.检查发布(sJson, "2.0.0.6", "2026.12.26.1");
            真("更新 旧批次有更新", r有更新.成功 && r有更新.有更新 && r有更新.最新发布.批次 == "2026.12.26.2");
            DpUpdateCheckResult r更高 = DpUpdateCore.检查发布(sJson, "2.1.0", "2026.12.27.1");
            真("更新 本地高于在线无更新", r更高.成功 && !r更高.有更新);
            DpUpdateCheckResult r空 = DpUpdateCore.检查发布("[]", "2.0.0.7", "2026.12.26.2");
            真("更新 空列表失败", !r空.成功 && r空.错误.Contains("批次 Release"));
            DpUpdateCheckResult r坏 = DpUpdateCore.检查发布("{bad", "2.0.0.7", "2026.12.26.2");
            真("更新 坏 JSON 失败", !r坏.成功 && r坏.错误.Length > 0);

            string s求和 = "HTSWToolbox_Setup.exe  " + s哈希.ToLowerInvariant() + "\r\nDpCostSw.dll  AABB\r\n";
            串("更新 提取校验值", DpUpdateCore.提取校验值(s求和, "HTSWToolbox_Setup.exe"), s哈希);
            串("更新 提取校验值 git 格式", DpUpdateCore.提取校验值(s哈希.ToLowerInvariant() + " *HTSWToolbox_Setup.exe\n", "htswtoolbox_setup.exe"), s哈希);
            串("更新 提取校验值缺失", DpUpdateCore.提取校验值(s求和, "Other.exe"), "");
            串("更新 提取校验值空文本", DpUpdateCore.提取校验值("", "HTSWToolbox_Setup.exe"), "");
            真("更新 摘要包含标题说明", DpUpdateCore.摘要文本(最新).Contains("2.0.0.7") && DpUpdateCore.摘要文本(最新).Contains("新增检查更新"));
            真("更新 发布页地址", DpUpdateCore.发布页面地址.StartsWith("https://github.com/HTcamou/HTSW-Toolbox/releases"));
            string s守护脚本 = DpUpdateCore.生成等待安装脚本("C:\\tmp\\c.cancel", "C:\\tmp\\w.log");
            真("更新 守护脚本等待宿主PID", s守护脚本.Contains("WaitPid") && s守护脚本.Contains("Get-Process -Id $WaitPid"));
            真("更新 守护脚本支持取消与提权安装", s守护脚本.Contains("$CancelFile") && s守护脚本.Contains("-ArgumentList '-Yes' -Verb RunAs"));
        }

        static void 测更新窗冻结刷()
        {
            // 检查更新窗每次在独立 STA 线程打开；静态 Brush 未冻结会在第二次打开时抛跨线程 Freezable 异常导致 SolidWorks 崩溃。
            int i检查 = 0;
            foreach (FieldInfo f in typeof(DpWpfUpdateWindow).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (!typeof(Brush).IsAssignableFrom(f.FieldType)) continue;
                i检查++;
                Brush b = f.GetValue(null) as Brush;
                真("更新窗静态刷子已冻结 " + f.Name, b != null && b.IsFrozen);
            }
            真("更新窗静态刷子数量", i检查 >= 5);
        }

        static void 测表格工具()
        {
            // 表格类型判定
            串("表格类型 普通表格", DpTableCore.类型名(DpTableCore.类型_普通), "普通表格");
            串("表格类型 材料明细表", DpTableCore.类型名(DpTableCore.类型_材料明细), "材料明细表");
            串("表格类型 未知", DpTableCore.类型名(99), "表格(99)");
            真("普通表格可批量编辑", DpTableCore.可批量编辑(DpTableCore.类型_普通));
            真("材料明细表不可批量编辑", !DpTableCore.可批量编辑(DpTableCore.类型_材料明细));
            真("材料明细表可整理格式", DpTableCore.可整理格式(DpTableCore.类型_材料明细));
            真("普通表格可整理格式", DpTableCore.可整理格式(DpTableCore.类型_普通));
            真("标题栏不可整理格式", !DpTableCore.可整理格式(DpTableCore.类型_标题栏));

            // 字面查找替换
            串("表格替换 字面", DpTableCore.替换文本("A$1B", "A", "Z", false), "Z$1B");
            串("表格替换 非重叠", DpTableCore.替换文本("AAAA", "AA", "X", false), "XX");
            串("表格替换 区分大小写", DpTableCore.替换文本("Alpha alpha", "alpha", "X", true), "Alpha X");
            串("表格替换 不区分大小写", DpTableCore.替换文本("Alpha alpha", "alpha", "X", false), "X X");
            串("表格替换 空查找", DpTableCore.替换文本("abc", "", "X", false), "abc");

            // 构造 3×3 可编辑快照
            Dp表格数据 原 = new Dp表格数据();
            原.信息.i索引 = 0; 原.信息.s名称 = "表格 1"; 原.信息.i类型 = DpTableCore.类型_普通;
            原.信息.b可批量编辑 = true; 原.信息.b可整理格式 = true;
            string[] l行0 = { "序号", "名称", "备注" };
            string[] l行1 = { "1", "M6螺母", "Alpha" };
            string[] l行2 = { "2", "M8螺栓", "alpha-2" };
            原.l文本.Add(new List<string>(l行0)); 原.l可编辑.Add(new List<bool>(new bool[] { false, false, false }));
            原.l文本.Add(new List<string>(l行1)); 原.l可编辑.Add(new List<bool>(new bool[] { true, true, true }));
            原.l文本.Add(new List<string>(l行2)); 原.l可编辑.Add(new List<bool>(new bool[] { true, true, true }));
            原.l行高mm = new List<double>(new double[] { 6, 6, 6 });
            原.l列宽mm = new List<double>(new double[] { 10, 40, 30 });

            Dp表格数据 克 = DpTableCore.克隆(原);
            克.设文本(1, 1, "改后");
            真("表格克隆深拷贝独立", 原.文本(1, 1) == "M6螺母" && 克.文本(1, 1) == "改后");
            真("表格克隆保留可编辑", 克.可编辑(1, 1) && !克.可编辑(0, 1));

            Dp表格数据 替 = DpTableCore.克隆(原);
            int n替 = DpTableCore.应用查找替换(替, "alpha", "Beta", false);
            真("表格查找替换 只改可编辑单元格", n替 == 2 && 替.文本(1, 2) == "Beta" && 替.文本(2, 2) == "Beta-2"
                && 替.文本(0, 0) == "序号");
            真("表格查找替换 区分大小写计数", DpTableCore.应用查找替换(替, "Beta", "X", true) == 2);

            // 剪贴板解析
            List<List<string>> l剪 = DpTableCore.解析剪贴板表格("a\tb\tc\r\n1\t2\t3\r\n");
            真("剪贴板 TSV 两行三列", l剪.Count == 2 && l剪[0].Count == 3 && l剪[1][2] == "3");
            List<List<string>> l引 = DpTableCore.解析剪贴板表格("\"a\tb\"\t\"c\"\r\n\"x\"\"y\"\tz\r\n");
            真("剪贴板 引号制表符与双引号", l引.Count == 2 && l引[0][0] == "a\tb" && l引[0][1] == "c"
                && l引[1][0] == "x\"y" && l引[1][1] == "z");
            List<List<string>> l引换 = DpTableCore.解析剪贴板表格("\"第一行\n第二行\"\tB\r\nC\tD");
            真("剪贴板 引号内换行", l引换.Count == 2 && l引换[0][0] == "第一行\n第二行" && l引换[1][0] == "C");
            List<List<string>> l逗号 = DpTableCore.解析剪贴板表格("a,b\n1,2");
            真("剪贴板 CSV 自动识别逗号", l逗号.Count == 2 && l逗号[0][1] == "b" && l逗号[1][0] == "1");
            真("剪贴板 空文本返回空", DpTableCore.解析剪贴板表格("").Count == 0);

            // 粘贴：从第2行第2列开始，跳过表头只读与越界
            Dp表格数据 粘 = DpTableCore.克隆(原);
            int i跳;
            List<List<string>> l矩阵 = new List<List<string>>();
            l矩阵.Add(new List<string>(new string[] { "P1", "P2" }));
            l矩阵.Add(new List<string>(new string[] { "P3", "P4" }));
            int n粘 = DpTableCore.应用粘贴(粘, 1, 1, l矩阵, out i跳);
            真("粘贴 更新可编辑范围", n粘 == 4 && 粘.文本(1, 1) == "P1" && 粘.文本(1, 2) == "P2"
                && 粘.文本(2, 1) == "P3" && 粘.文本(2, 2) == "P4");
            真("粘贴 跳过越界", i跳 == 0);
            int i跳2;
            List<List<string>> l超 = new List<List<string>>();
            l超.Add(new List<string>(new string[] { "X", "Y", "Z" }));
            int n超 = DpTableCore.应用粘贴(粘, 1, 2, l超, out i跳2);
            真("粘贴 单行越界跳过", n超 == 1 && 粘.文本(1, 2) == "X" && i跳2 == 2);
            Dp表格数据 粘头 = DpTableCore.克隆(原);
            int i跳3;
            List<List<string>> l表头矩阵 = new List<List<string>>();
            l表头矩阵.Add(new List<string>(new string[] { "X", "Y" }));
            int n头 = DpTableCore.应用粘贴(粘头, 0, 0, l表头矩阵, out i跳3);
            真("粘贴 表头只读跳过", n头 == 0 && i跳3 == 2 && 粘头.文本(0, 0) == "序号" && 粘头.文本(1, 0) == "1");

            // 修改收集
            Dp表格数据 新 = DpTableCore.克隆(原);
            新.设文本(1, 2, "改");
            新.设文本(0, 0, "表头不可改");
            新.设文本(2, 0, "2");
            List<Dp表格单元格修改> l改 = DpTableCore.收集修改(原, 新);
            真("修改收集 仅可编辑变化", l改.Count == 1 && l改[0].i行 == 1 && l改[0].i列 == 2 && l改[0].s新文本 == "改");
            真("统计差异 一致", DpTableCore.统计差异(原, 新) == 1 && DpTableCore.统计差异(原, 原) == 0);

            // 合并区域校验
            string s合错;
            真("合并校验 单格拒绝", !DpTableCore.校验合并区域(1, 1, 1, 1, out s合错) && s合错.Length > 0);
            真("合并校验 两格通过", DpTableCore.校验合并区域(1, 1, 1, 2, out s合错));
            真("合并校验 矩形通过", DpTableCore.校验合并区域(0, 2, 1, 3, out s合错));
            真("合并校验 负坐标拒绝", !DpTableCore.校验合并区域(-1, 1, 0, 1, out s合错));

            // 本地合并/取消合并与插入行列时合并区域平移]
            Dp表格数据 并 = DpTableCore.克隆(原);
            Dp表格合并区域 合1 = new Dp表格合并区域 { i起始行 = 1, i结束行 = 2, i起始列 = 1, i结束列 = 2 };
            真("本地合并 成功", DpTableCore.本地合并区域(并, 1, 2, 1, 2, out s合错));
            真("本地合并 加入列表", 并.l合并.Count == 1 && DpTableCore.合并区域相同(并.l合并[0], 合1));
            真("本地合并 锚点保留文本", 并.文本(1, 1) == "M6螺母");
            真("本地合并 非锚点清空文本", 并.文本(1, 2) == "" && 并.文本(2, 1) == "" && 并.文本(2, 2) == "");
            真("本地合并 仅锚点可编辑", 并.可编辑(1, 1) && !并.可编辑(1, 2) && !并.可编辑(2, 1) && !并.可编辑(2, 2));
            真("取合并区域 命中覆盖格", DpTableCore.取合并区域(并, 2, 2) != null && DpTableCore.合并区域相同(DpTableCore.取合并区域(并, 2, 2), 合1));
            真("本地合并 重叠拒绝", !DpTableCore.本地合并区域(并, 0, 1, 1, 2, out s合错) && s合错.Length > 0);
            真("本地合并 单格拒绝", !DpTableCore.本地合并区域(并, 0, 0, 0, 0, out s合错));
            Dp表格数据 并克 = DpTableCore.克隆(并);
            并克.l合并[0].i结束行 = 1;
            真("合并克隆 深拷贝独立", 并.l合并[0].i结束行 == 2 && 并克.l合并[0].i结束行 == 1);
            真("本地取消合并 成功", DpTableCore.本地取消合并(并, 2, 2) && 并.l合并.Count == 0);
            真("本地取消合并 恢复可编辑", 并.可编辑(1, 2) && 并.可编辑(2, 2));

            List<Dp表格合并区域> l移 = new List<Dp表格合并区域>();
            l移.Add(new Dp表格合并区域 { i起始行 = 1, i结束行 = 2, i起始列 = 1, i结束列 = 2 });
            DpTableCore.插入行后调整合并(l移, 1);
            真("插行调整合并 区间内下移扩张", l移[0].i起始行 == 2 && l移[0].i结束行 == 3);
            DpTableCore.插入行后调整合并(l移, 4);
            真("插行调整合并 区间后不变", l移[0].i起始行 == 2 && l移[0].i结束行 == 3);
            DpTableCore.插入列后调整合并(l移, 1);
            真("插列调整合并 区间内右移扩张", l移[0].i起始列 == 2 && l移[0].i结束列 == 3 && l移[0].i起始行 == 2);
            DpTableCore.插入列后调整合并(l移, 3);
            真("插列调整合并 区间内扩张", l移[0].i起始列 == 2 && l移[0].i结束列 == 4);

            List<Dp表格合并区域> l删 = new List<Dp表格合并区域>();
            l删.Add(new Dp表格合并区域 { i起始行 = 1, i结束行 = 3, i起始列 = 1, i结束列 = 2 });
            DpTableCore.删除行后调整合并(l删, 2, 1);
            真("删行调整合并 中间行收缩", l删.Count == 1 && l删[0].i起始行 == 1 && l删[0].i结束行 == 2 && l删[0].i起始列 == 1 && l删[0].i结束列 == 2);
            DpTableCore.删除行后调整合并(l删, 0, 1);
            真("删行调整合并 区间前平移", l删.Count == 1 && l删[0].i起始行 == 0 && l删[0].i结束行 == 1);
            DpTableCore.删除列后调整合并(l删, 1, 1);
            真("删列调整合并 中间列收缩", l删.Count == 1 && l删[0].i起始列 == 1 && l删[0].i结束列 == 1 && l删[0].i起始行 == 0 && l删[0].i结束行 == 1);
            DpTableCore.删除列后调整合并(l删, 1, 1);
            真("删列调整合并 合并区域全删移除", l删.Count == 0);
            List<Dp表格合并区域> l删整 = new List<Dp表格合并区域>();
            l删整.Add(new Dp表格合并区域 { i起始行 = 1, i结束行 = 2, i起始列 = 1, i结束列 = 2 });
            DpTableCore.删除行后调整合并(l删整, 1, 2);
            真("删行调整合并 合并区域全删移除", l删整.Count == 0);

            // 格式选项校验与摘要
            string s错;
            Dp表格格式选项 o空 = new Dp表格格式选项();
            o空.b锁定行高 = false; o空.b锁定列宽 = false; o空.b水平居中 = false; o空.b垂直居中 = false;
            真("格式校验 全空拒绝", !DpTableCore.校验格式选项(o空, out s错) && s错.Length > 0);
            真("格式校验 null拒绝", !DpTableCore.校验格式选项(null, out s错));
            Dp表格格式选项 o坏 = new Dp表格格式选项();
            o坏.b设置行高 = true; o坏.n行高mm = 0.01;
            真("格式校验 行高过小拒绝", !DpTableCore.校验格式选项(o坏, out s错) && s错.Contains("行高"));
            o坏.b设置行高 = false; o坏.b设置列宽 = true; o坏.n列宽mm = double.NaN;
            真("格式校验 列宽NaN拒绝", !DpTableCore.校验格式选项(o坏, out s错) && s错.Contains("列宽"));
            Dp表格格式选项 o好 = new Dp表格格式选项();
            o好.b设置行高 = true; o好.n行高mm = 6; o好.b设置列宽 = true; o好.n列宽mm = 20;
            o好.b设置末列宽 = true; o好.n末列宽mm = 30;
            真("格式校验 正常通过", DpTableCore.校验格式选项(o好, out s错));
            string s摘 = DpTableCore.格式摘要(o好);
            真("格式摘要 内容", s摘.Contains("行高 6 mm") && s摘.Contains("列宽 20 mm")
                && s摘.Contains("末列宽 30 mm") && s摘.Contains("含末列") && s摘.Contains("水平居中"));
            Dp表格格式选项 o仅锁 = new Dp表格格式选项();
            o仅锁.b水平居中 = false; o仅锁.b垂直居中 = false;
            真("格式校验 仅锁定列宽有效", DpTableCore.校验格式选项(o仅锁, out s错));
            真("格式摘要 仅锁列宽", DpTableCore.格式摘要(o仅锁).Contains("锁定列宽（含末列）"));
        }

        static void 测排序与品牌()
        {
            // 品牌与配置目录
            串("品牌名", DpBrand.产品名, "HTSW工具箱");
            串("窗口标题 车制", DpBrand.窗口标题("车制成本计算"), "HTSW工具箱 / 车制成本计算");
            串("窗口标题 注塑", DpBrand.窗口标题("注塑成本计算"), "HTSW工具箱 / 注塑成本计算");
            串("新配置目录名", DpBrand.配置目录名, "HTSW工具箱");
            串("旧配置目录名", DpBrand.旧配置目录名, "HT工具箱");
            串("三段版本格式", DpBrand.三段版本(new Version(2, 1, 0, 0)), "2.1.0");
            串("三段版本忽略构建号", DpBrand.三段版本(new Version(2, 1, 3, 8)), "2.1.3");
            串("最早配置目录名", DpBrand.最早配置目录名, "车制件成本计算");

            // 自然排序键
            串("自然排序键 零件2", DpSortCore.自然排序键("零件2"), "零件00000002");
            串("自然排序键 多段数字", DpSortCore.自然排序键("T2紫铜棒10"), "T00000002紫铜棒00000010");
            串("自然排序键 无数字", DpSortCore.自然排序键("压盖"), "压盖");

            // 目标顺序：数字自然排序 + 稳定并列
            List<string> l名 = new List<string> { "零件10", "零件2", "零件1", "零件3" };
            DpSortOptions o默认 = new DpSortOptions();
            串("自然升序", 名称串(DpSortCore.计算目标顺序(l名, o默认), l名), "零件1,零件2,零件3,零件10");

            DpSortOptions o倒序 = new DpSortOptions { b倒序排列 = true };
            串("自然倒序", 名称串(DpSortCore.计算目标顺序(l名, o倒序), l名), "零件10,零件3,零件2,零件1");

            List<string> l大小写 = new List<string> { "B", "a", "A", "b10", "b2" };
            DpSortOptions o忽略 = new DpSortOptions { b忽略大小写 = true };
            串("忽略大小写", 名称串(DpSortCore.计算目标顺序(l大小写, o忽略), l大小写), "a,A,B,b2,b10");
            DpSortOptions o区分 = new DpSortOptions { b忽略大小写 = false };
            串("区分大小写", 名称串(DpSortCore.计算目标顺序(l大小写, o区分), l大小写), "A,B,a,b2,b10");

            DpSortOptions o非自然 = new DpSortOptions { b自然排序 = false };
            串("关闭自然排序", 名称串(DpSortCore.计算目标顺序(new List<string> { "零件10", "零件2", "零件1" }, o非自然),
                new List<string> { "零件10", "零件2", "零件1" }), "零件1,零件10,零件2");

            // 第一轮只移动错位件
            int i失败;
            List<DpSortMove> l计划 = DpSortCore.生成第一轮移动计划(new List<int> { 2, 0, 1 }, out i失败);
            真("第一轮移动次数", l计划.Count == 1 && i失败 == 0);
            真("第一轮移动目标", l计划.Count == 1 && l计划[0].i源原下标 == 2 && l计划[0].i锚点原下标 == 0);

            l计划 = DpSortCore.生成第一轮移动计划(new List<int> { 3, 2, 1, 0 }, out i失败);
            真("倒序错位移动", l计划.Count == 3 && i失败 == 0);

            // 兜底轮按名称核对
            l计划 = DpSortCore.生成兜底移动计划(new List<string> { "A", "B", "C" },
                new List<string> { "C", "A", "B" }, out i失败);
            真("兜底移动一次", l计划.Count == 1 && i失败 == 0 && l计划[0].i源原下标 == 2 && l计划[0].i锚点原下标 == 0);
            l计划 = DpSortCore.生成兜底移动计划(new List<string> { "A", "X", "C" },
                new List<string> { "C", "A", "B" }, out i失败);
            真("兜底缺件记失败", l计划.Count == 1 && i失败 == 1);

            真("顺序校验通过", DpSortCore.顺序已达标(new List<string> { "A", "B" }, new List<string> { "A", "B" }));
            真("顺序校验不通过", !DpSortCore.顺序已达标(new List<string> { "B", "A" }, new List<string> { "A", "B" }));

            // 结果文本
            DpSortResult r = new DpSortResult
            {
                b已执行 = true, b校验通过 = true, i件数 = 12, i移动次数 = 3,
                n排序秒 = 0.12, n重排秒 = 0.34, i重排轮次 = 1, i失败次数 = 0
            };
            string s结果 = DpSortCore.构建结果文本(r);
            真("结果文本件数", s结果.Contains("顶级零部件：12 件"));
            真("结果文本移动", s结果.Contains("实际移动：3 次"));
            真("结果文本耗时", s结果.Contains("排序 0.12 秒 ／ 重排 0.34 秒"));
            真("结果文本校验通过", s结果.Contains("顺序校验：通过") && !s结果.Contains("自动重排"));

            DpSortResult r兜底 = new DpSortResult
            {
                b已执行 = true, b校验通过 = false, i件数 = 5, i移动次数 = 2,
                n排序秒 = 0.01, n重排秒 = 0.02, i重排轮次 = 2, i失败次数 = 1
            };
            string s兜底 = DpSortCore.构建结果文本(r兜底);
            真("结果文本重排失败", s兜底.Contains("重排失败：1 次"));
            真("结果文本自动重排", s兜底.Contains("已自动重排一轮"));
            真("结果文本校验失败", s兜底.Contains("顺序校验：未通过"));

            // 旧配置迁移：只复制一次，不覆盖新目录已有文件
            string s迁移根 = Path.Combine(Path.GetTempPath(), "DpCostMigrate_" + Guid.NewGuid().ToString("N"));
            string s旧 = Path.Combine(s迁移根, "车制件成本计算");
            string s新 = Path.Combine(s迁移根, "HTSW工具箱");
            try
            {
                Directory.CreateDirectory(s旧);
                File.WriteAllText(Path.Combine(s旧, "成本参数.json"), "{\"旧\":1}", Encoding.UTF8);
                File.WriteAllText(Path.Combine(s旧, "成本参数.json.bak"), "{\"旧备份\":1}", Encoding.UTF8);
                真("首次迁移成功", DpCostStore.迁移旧配置(s旧, s新));
                串("迁移主配置内容", File.ReadAllText(Path.Combine(s新, "成本参数.json"), Encoding.UTF8), "{\"旧\":1}");
                真("迁移备份存在", File.Exists(Path.Combine(s新, "成本参数.json.bak")));
                真("再次迁移不覆盖", !DpCostStore.迁移旧配置(s旧, s新));
                File.WriteAllText(Path.Combine(s旧, "成本参数.json"), "{\"旧\":2}", Encoding.UTF8);
                真("已有新配置时不迁移", !DpCostStore.迁移旧配置(s旧, s新));
                串("新配置保持原样", File.ReadAllText(Path.Combine(s新, "成本参数.json"), Encoding.UTF8), "{\"旧\":1}");
                真("旧目录不存在返回否", !DpCostStore.迁移旧配置(Path.Combine(s迁移根, "不存在"), s新));
            }
            finally
            {
                try { Directory.Delete(s迁移根, true); } catch { }
            }
        }
    }
}
