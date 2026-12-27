using System;
using System.IO;
using System.Text;
using System.Windows;
using IoPath = System.IO.Path;

namespace DpCostSw
{
    // 车制件成本计算主窗（部分类）：复制结果文本 / 导出 CSV。
    public sealed partial class DpWpfCostWindow
    {
        // ---- 复制 / 导出 ----

        string 构建结果文本(out DpCostInput o输入, out DpCostResult r)
        {
            DpCostMaterial m;
            o输入 = 收集输入(out m);
            r = DpCostCalc.计算(o输入);
            StringBuilder sb = new StringBuilder();
            sb.Append(s图纸键).Append(" 车制成本计算\r\n");
            sb.Append("材料：").Append(string.IsNullOrEmpty(o输入.s材料名称) ? "—" : o输入.s材料名称)
                .Append(" ").Append(DpCostCalc.数(o输入.n材料单价, 2)).Append(" 元/kg")
                .Append("｜料棒 Ø").Append(DpCostCalc.数(o输入.n直径, 2))
                .Append("（").Append(DpCostCalc.棒料档位名(DpCostCalc.棒料档位(o输入.n直径))).Append("）")
                .Append(" × ").Append(DpCostCalc.数(o输入.n零件长度, 2)).Append("mm")
                .Append("（刀宽 ").Append(DpCostCalc.数(o输入.n刀宽, 2)).Append("mm，下料 ").Append(DpCostCalc.数(r.n下料长度, 2)).Append("mm）")
                .Append("｜净重 ").Append(DpCostCalc.数(o输入.n净重, 4)).Append("g\r\n");
            sb.Append("总量：").Append(DpCostCalc.数(Math.Max(0, o输入.n总量), 0)).Append(" 只\r\n");
            sb.Append("单只净成本：").Append(DpCostCalc.数(r.n单价, 4)).Append(" 元/只\r\n");
            sb.Append("总价：").Append(DpCostCalc.数(r.n总价, 2)).Append(" 元\r\n");
            sb.Append("加工成本：").Append(DpCostCalc.数(r.n单件加工 + r.n工序合计, 4))
                .Append(" 元/只（车削 ").Append(DpCostCalc.数(r.n单件加工, 4))
                .Append(" + 二道工序 ").Append(DpCostCalc.数(r.n工序合计, 4)).Append("）\r\n");
            sb.Append("电镀成本：").Append(DpCostCalc.数(r.n单件电镀, 4)).Append(" 元/只\r\n");
            sb.Append("（材料 ").Append(DpCostCalc.数(r.n单件材料, 4))
                .Append(" + 加工 ").Append(DpCostCalc.数(r.n单件加工, 4))
                .Append(" − 废料回收 ").Append(DpCostCalc.数(Math.Abs(r.n单件废料), 4))
                .Append(" + 二道工序 ").Append(DpCostCalc.数(r.n工序合计, 4))
                .Append(" + 电镀 ").Append(DpCostCalc.数(r.n单件电镀, 4)).Append("）");
            if (o输入.b电镀启用)
            {
                string s镀名 = string.IsNullOrWhiteSpace(o输入.s电镀名称) ? "电镀" : o输入.s电镀名称.Trim();
                sb.Append("\r\n电镀：").Append(s镀名).Append(" ").Append(DpCostCalc.电镀方式名(o输入.i电镀计价))
                    .Append(" 单价 ").Append(DpCostCalc.数(o输入.n电镀单价, 3)).Append(" ").Append(DpCostCalc.电镀单位名(o输入.i电镀计价));
                if (o输入.i电镀计价 == 1)
                {
                    sb.Append("｜面积 ").Append(DpCostCalc.面积文本(o输入.n电镀面积)).Append(" dm²（").Append(b电镀面积手动 ? "手动" : "自动").Append("）")
                        .Append("｜厚度 ").Append(Csv数(当前电镀厚度())).Append(" μm")
                        .Append("｜加工费 ").Append(DpCostCalc.数(当前电镀加工费(), 2)).Append(" 元/dm²")
                        .Append("｜损耗×").Append(Csv数(当前电镀损耗()))
                        .Append("｜单价来源 ").Append(b电镀单价随行情 ? "镀种行情" : "手动");
                    DpCostPlating 镀 = 当前镀种行情();
                    DpCostMarketQuote q = 当前镀种金属行情();
                    if (镀 != null && q != null)
                        sb.Append("｜").Append(q.s显示名).Append(" ").Append(q.s价格显示);
                }
                if (o输入.n电镀最低消费 > 0 || o输入.n电镀挂具费 > 0)
                    sb.Append("｜最低消费 ").Append(DpCostCalc.数(o输入.n电镀最低消费, 2)).Append(" 元/批 + 挂具 ").Append(DpCostCalc.数(o输入.n电镀挂具费, 2)).Append(" 元/批");
                sb.Append("｜单件电镀 ").Append(DpCostCalc.数(r.n单件电镀, 4)).Append(" 元/只");
            }
            return sb.ToString();
        }

        void 复制结果()
        {
            try
            {
                DpCostInput o输入; DpCostResult r;
                string s = 构建结果文本(out o输入, out r);
                try { Clipboard.SetDataObject(s, true); }
                catch { Clipboard.SetText(s); }
                FooterStatusText.Text = "已复制结果文本";
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "复制失败：" + ex.Message;
            }
        }

        void 导出Csv()
        {
            try
            {
                DpCostInput o输入; DpCostResult r;
                构建结果文本(out o输入, out r);
                Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
                dlg.Title = "导出 " + DpBrand.产品名 + " 车制成本计算 CSV";
                dlg.Filter = "CSV 文件 (*.csv)|*.csv";
                dlg.FileName = 安全文件名(s图纸键) + "_车制成本计算_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
                if (dlg.ShowDialog(窗) != true) return;

                StringBuilder sb = new StringBuilder();
                Csv行(sb, "项目", "数值", "单位");
                Csv行(sb, "图纸", s图纸键, "");
                Csv行(sb, "零件", o取数 != null && o取数.b成功 ? 空替(o取数.s零件标题, "") : "手工录入", "");
                Csv行(sb, "来源", o取数 != null && o取数.b成功 ? o取数.s来源 : "手工", "");
                Csv行(sb, "材料", o输入.s材料名称, "");
                Csv行(sb, "材料单价", Csv数(o输入.n材料单价), "元/kg");
                Csv行(sb, "单价来源", b单价手动 ? "手动" : ((o大盘 != null && o大盘.b成功) ? "大盘价" : "库价"), "");
                if (o大盘 != null && o大盘.b成功)
                    Csv行(sb, "材料行情", o大盘.s显示名 + " " + Csv数(o大盘.n元每吨) + " 元/吨"
                        + (string.IsNullOrEmpty(o大盘.s行情时间) ? "" : "，" + o大盘.s行情时间)
                        + (string.IsNullOrEmpty(o大盘.s来源) ? "" : "，" + o大盘.s来源), "");
                Csv行(sb, "材料密度", Csv数(o输入.n材料密度), "g/cm³");
                Csv行(sb, "料棒直径", Csv数(o输入.n直径), "mm");
                Csv行(sb, "棒料档位", DpCostCalc.棒料档位名(DpCostCalc.棒料档位(o输入.n直径)), "");
                if (n自动直径原始 > 0) Csv行(sb, "图纸外径", Csv数(Math.Round(n自动直径原始, 3)), "mm");
                Csv行(sb, "零件长度", Csv数(o输入.n零件长度), "mm");
                Csv行(sb, "刀宽余量", Csv数(o输入.n刀宽), "mm");
                Csv行(sb, "下料长度", Csv数(r.n下料长度), "mm");
                Csv行(sb, "零件净重", Csv数(o输入.n净重), "g");
                Csv行(sb, "总量", Csv数(o输入.n总量), "只");
                Csv行(sb, "料棒长度", Csv数(o输入.n料棒长度), "mm");
                Csv行(sb, "料尾长度", Csv数(o输入.n料尾长度), "mm");
                Csv行(sb, "废料损耗率", Csv数(o输入.n损耗率), "%");
                Csv行(sb, "废料折算系数", Csv数(o输入.n废料系数), "");
                Csv行(sb, "加工速度", Csv数(o输入.n速度), "件/分");
                Csv行(sb, "工时价", Csv数(o输入.n工时价), "元/时");
                Csv行(sb, "每天时长", Csv数(o输入.n每天时长), "小时");
                for (int i = 0; i < (o输入.a工序 != null ? o输入.a工序.Count : 0); i++)
                {
                    DpCostProcess p = o输入.a工序[i];
                    Csv行(sb, "二道工序", (p.s名称 ?? "") + " " + Csv数(p.n单价), "元/只");
                }
                Csv行(sb, "电镀", o输入.b电镀启用 ? "启用" : "未启用", "");
                Csv行(sb, "电镀镀种", o输入.s电镀名称, "");
                Csv行(sb, "电镀计价方式", DpCostCalc.电镀方式名(o输入.i电镀计价), "");
                Csv行(sb, "电镀单价", Csv数(o输入.n电镀单价), DpCostCalc.电镀单位名(o输入.i电镀计价));
                if (o输入.b电镀启用 && o输入.i电镀计价 == 1)
                {
                    Csv行(sb, "电镀面积", DpCostCalc.面积文本(o输入.n电镀面积), "dm²");
                    Csv行(sb, "电镀面积来源", b电镀面积手动 ? "手动" : ((o取数 != null && o取数.b成功 && o取数.n表面积dm2 > 0) ? "自动" : "无"), "");
                    Csv行(sb, "镀层厚度", Csv数(当前电镀厚度()), "μm");
                    Csv行(sb, "电镀加工费", Csv数(当前电镀加工费()), "元/dm²");
                    Csv行(sb, "电镀损耗系数", Csv数(当前电镀损耗()), "");
                    Csv行(sb, "电镀单价来源", b电镀单价随行情 ? "镀种行情" : "手动", "");
                    DpCostPlating 镀 = 当前镀种行情();
                    DpCostMarketQuote q = 当前镀种金属行情();
                    if (镀 != null && q != null)
                        Csv行(sb, "镀种行情", q.s显示名 + " " + q.s价格显示
                            + (string.IsNullOrEmpty(q.s行情时间) ? "" : "，" + q.s行情时间), "");
                }
                Csv行(sb, "电镀最低消费", Csv数(o输入.n电镀最低消费), "元/批");
                Csv行(sb, "电镀挂具/开缸费", Csv数(o输入.n电镀挂具费), "元/批");
                Csv行(sb, "", "", "");
                Csv行(sb, "截面积", Csv数(r.n截面积), "mm²");
                Csv行(sb, "料棒段重量", Csv数(r.n段重量), "g");
                Csv行(sb, "单根料棒重量", Csv数(r.n棒重量), "g");
                Csv行(sb, "单根料棒单价", Csv数(r.n棒单价), "元");
                Csv行(sb, "单根产量", Csv数(r.n单根产量), "只");
                Csv行(sb, "单件材料成本", Csv数(r.n单件材料), "元");
                Csv行(sb, "所需根数", Csv数(r.n所需根数), "根");
                Csv行(sb, "整根采购参考根数", Csv数(r.n整根采购根数), "根");
                Csv行(sb, "整根摊薄单件材料（参考）", Csv数(r.n整根单件材料), "元/只");
                Csv行(sb, "料棒总成本", Csv数(r.n棒总成本), "元");
                Csv行(sb, "废料单价", Csv数(r.n废料单价), "元/kg");
                Csv行(sb, "废料占比", Csv数(r.n废料占比 * 100), "%");
                Csv行(sb, "单件废料重量", Csv数(r.n废料重量), "g");
                Csv行(sb, "单件废料价值", Csv数(r.n单件废料), "元");
                Csv行(sb, "单件加工成本", Csv数(r.n单件加工), "元");
                Csv行(sb, "加工工时", Csv数(r.n加工小时), "h");
                Csv行(sb, "加工工期", Csv数(r.n加工天数), "天");
                Csv行(sb, "日产量", Csv数(r.n日产量), "只");
                Csv行(sb, "二道工序合计", Csv数(r.n工序合计), "元");
                Csv行(sb, "单件电镀裸费", Csv数(r.n电镀裸费), "元");
                Csv行(sb, "电镀批量费用", Csv数(r.n电镀批量), "元");
                Csv行(sb, "单件电镀成本", Csv数(r.n单件电镀), "元");
                Csv行(sb, "加工成本（车削+二道工序）", Csv数(r.n单件加工 + r.n工序合计), "元/只");
                Csv行(sb, "电镀成本", Csv数(r.n单件电镀), "元/只");
                Csv行(sb, "单只净成本", Csv数(r.n单价), "元/只");
                Csv行(sb, "总价", Csv数(r.n总价), "元");

                File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                FooterStatusText.Text = "已导出 CSV：" + IoPath.GetFileName(dlg.FileName);
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "导出失败：" + ex.Message;
            }
        }

        static string Csv数(double n)
        {
            return DpCostCalc.精度文本(n, 4);
        }

        static string 安全文件名(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "手工录入";
            char[] a非法 = IoPath.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            string s原 = s.Trim();
            for (int i = 0; i < s原.Length; i++)
            {
                char c = s原[i];
                bool b非法 = c == '\r' || c == '\n' || c == '\t' || Array.IndexOf(a非法, c) >= 0;
                sb.Append(b非法 ? '_' : c);
            }
            string s结果 = sb.ToString().Trim().TrimEnd('.');
            if (s结果.Length > 80) s结果 = s结果.Substring(0, 80).Trim().TrimEnd('.');
            return s结果.Length > 0 ? s结果 : "手工录入";
        }

        static void Csv行(StringBuilder sb, string s1, string s2, string s3)
        {
            sb.Append(DpCostCalc.Csv转义(s1)).Append(',')
              .Append(DpCostCalc.Csv转义(s2)).Append(',')
              .Append(DpCostCalc.Csv转义(s3)).Append("\r\n");
        }
    }
}
