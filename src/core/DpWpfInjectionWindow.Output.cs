using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace DpCostSw
{
    public sealed partial class DpWpfInjectionWindow
    {
        string 当前零件名()
        {
            if (o取数 != null && o取数.b成功)
            {
                if (!string.IsNullOrWhiteSpace(o取数.s零件标题)) return o取数.s零件标题;
                if (!string.IsNullOrWhiteSpace(o取数.s当前文档标题)) return o取数.s当前文档标题;
            }
            return "未命名零件";
        }

        string 生成明细文本()
        {
            DpInjectionResult r = o结果;
            DpInjectionInput o = o当前输入;
            List<string> l = new List<string>();
            l.Add("零件：" + 当前零件名() + (string.IsNullOrEmpty(s图纸键) ? "" : "（" + s图纸键 + "）"));
            l.Add("材料：" + (string.IsNullOrEmpty(o.s材料名称) ? "未选择" : o.s材料名称)
                + "，单价 " + DpCostCalc.数(o.n材料单价, 4) + " 元/kg，密度 " + DpCostCalc.数(o.n材料密度, 3) + " g/cm³");
            l.Add("几何：体积 " + DpCostCalc.数(o.n体积cm3, 4) + " cm³，表面积 " + DpCostCalc.数(o.n表面积dm2, 4)
                + " dm²，包围盒 " + DpCostCalc.精度文本(o.n包围盒Xmm, 3) + "×" + DpCostCalc.精度文本(o.n包围盒Ymm, 3)
                + "×" + DpCostCalc.精度文本(o.n包围盒Zmm, 3) + " mm，净重 " + DpCostCalc.数(r.n净重g, 3) + " g");
            l.Add("估算：投影方向 " + DpInjectionCalc.投影方向名((int)r.n投影方向实际)
                + "，投影面积 " + (o.b投影面积手动 ? "手动 " : "自动 ") + DpCostCalc.数(r.n投影面积cm2, 3) + " cm²（估算值 "
                + DpCostCalc.数(r.n估算投影面积cm2, 3) + "），平均壁厚 " + (o.b壁厚手动 ? "手动 " : "自动 ")
                + DpCostCalc.数(r.n壁厚mm, 3) + " mm（估算值 " + DpCostCalc.数(r.n估算壁厚mm, 3) + "），周期 "
                + (o.b周期手动 ? "手动 " : "自动 ") + DpCostCalc.数(r.n周期s, 2) + " s（估算值 " + DpCostCalc.数(r.n估算周期s, 2) + "）");
            l.Add("锁模力：" + DpCostCalc.数(r.n锁模力T, 2) + " t；推荐机台 " + DpCostCalc.数(r.n推荐吨位, 0)
                + " T；采用 " + DpCostCalc.数(r.n选用吨位, 0) + " T / " + DpCostCalc.数(r.n采用小时费率, 2) + " 元/h；模穴数 " + o.i模穴数);
            l.Add("");
            l.Add("单件材料毛费：" + DpCostCalc.数(r.n材料毛费, 4) + " 元（净重 × 单价 × (1+损耗率 " + DpCostCalc.数(o.n损耗率, 2) + "%)）");
            if (r.n材料回收抵扣 > 0)
                l.Add("水口回用抵扣：-" + DpCostCalc.数(r.n材料回收抵扣, 4) + " 元（回用率 " + DpCostCalc.数(o.n回用率, 2)
                    + "%，折算系数 " + DpCostCalc.数(o.n回收系数, 3) + "）");
            l.Add("单件材料费：" + DpCostCalc.数(r.n单件材料, 4) + " 元");
            l.Add("单件成型加工费：" + DpCostCalc.数(r.n单件成型, 4) + " 元（" + DpCostCalc.数(r.n采用小时费率, 2)
                + " 元/h ÷ 3600 × " + DpCostCalc.数(r.n周期s, 2) + " s ÷ " + o.i模穴数 + " 穴）");
            l.Add("单件后处理：" + DpCostCalc.数(r.n单件后处理, 4) + " 元");
            if (o.b电镀启用)
                l.Add("单件电镀：" + DpCostCalc.数(r.n单件电镀, 4) + " 元（" + (string.IsNullOrEmpty(o.s电镀名称) ? "电镀" : o.s电镀名称)
                    + "，" + DpInjectionCalc.电镀方式名(o.i电镀计价) + "，批量 " + DpCostCalc.数(r.n电镀批量, 2) + " 元）");
            l.Add("良率：" + DpCostCalc.数(o.n良率, 2) + "% → 良率损失 " + DpCostCalc.数(r.n良率损失, 4) + " 元");
            l.Add("单件净成本（不含模具）：" + DpCostCalc.数(r.n单件净成本, 4) + " 元/只");
            l.Add("模具费：" + DpCostCalc.数(o.n模具费, 2) + " 元 ÷ 分摊 " + DpCostCalc.数(o.n模具分摊数量, 0)
                + " 只 → 单件模具摊销 " + DpCostCalc.数(r.n单件模具摊销, 4) + " 元");
            l.Add("含模具摊销单件：" + DpCostCalc.数(r.n含模具单件, 4) + " 元/只");
            l.Add("总价（不含模具）：" + DpCostCalc.数(r.n总价, 2) + " 元（" + DpCostCalc.数(o.n总量, 0) + " 只）");
            l.Add("含模具总价：" + DpCostCalc.数(r.n含模具总价, 2) + " 元");
            if (l.Count > 0) return string.Join(Environment.NewLine, l.ToArray());
            return "";
        }

        void 更新明细文本()
        {
            if (DetailText == null) return;
            DetailText.Text = 生成明细文本();
        }

        string 生成复制文本()
        {
            DpInjectionResult r = o结果;
            DpInjectionInput o = o当前输入;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("【注塑成本计算】" + 当前零件名());
            sb.AppendLine("材料：" + (string.IsNullOrEmpty(o.s材料名称) ? "—" : o.s材料名称) + "  " + DpCostCalc.数(o.n材料单价, 4) + " 元/kg");
            sb.AppendLine("净重：" + DpCostCalc.数(r.n净重g, 3) + " g  投影面积：" + DpCostCalc.数(r.n投影面积cm2, 3) + " cm²  平均壁厚："
                + DpCostCalc.数(r.n壁厚mm, 3) + " mm  周期：" + DpCostCalc.数(r.n周期s, 2) + " s");
            sb.AppendLine("锁模力：" + DpCostCalc.数(r.n锁模力T, 2) + " t  机台：" + DpCostCalc.数(r.n选用吨位, 0)
                + " T / " + DpCostCalc.数(r.n采用小时费率, 2) + " 元/h  模穴：" + o.i模穴数);
            sb.AppendLine("单件净成本（不含模具）：" + DpCostCalc.数(r.n单件净成本, 4) + " 元/只");
            sb.AppendLine("含模具摊销单件：" + DpCostCalc.数(r.n含模具单件, 4) + " 元/只");
            sb.AppendLine("总价（不含模具）：" + DpCostCalc.数(r.n总价, 2) + " 元（" + DpCostCalc.数(o.n总量, 0) + " 只）");
            sb.AppendLine("构成：材料 " + DpCostCalc.数(r.n单件材料, 4) + " / 成型 " + DpCostCalc.数(r.n单件成型, 4)
                + " / 后处理 " + DpCostCalc.数(r.n单件后处理, 4) + " / 电镀 " + DpCostCalc.数(r.n单件电镀, 4)
                + " / 良率损失 " + DpCostCalc.数(r.n良率损失, 4) + " 元/只");
            return sb.ToString().TrimEnd();
        }

        void 复制结果()
        {
            try
            {
                string s文本 = 生成复制文本();
                Clipboard.SetText(s文本);
                FooterStatusText.Text = "已复制注塑成本结果到剪贴板。";
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "复制失败：" + ex.Message;
            }
        }

        void 导出CSV()
        {
            try
            {
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.Title = "导出注塑成本计算 CSV";
                dlg.Filter = "CSV 文件 (*.csv)|*.csv";
                string s名 = 当前零件名();
                foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s名 = s名.Replace(c, '_');
                if (s名.Length > 40) s名 = s名.Substring(0, 40);
                dlg.FileName = "注塑成本计算_" + s名 + ".csv";
                if (dlg.ShowDialog() != true) return;

                DpInjectionResult r = o结果;
                DpInjectionInput o = o当前输入;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("项目,数值,单位,说明");
                sb.AppendLine("零件," + Csv(当前零件名()) + ",,图号 " + Csv(s图纸键));
                sb.AppendLine("材料," + Csv(o.s材料名称) + "," + DpCostCalc.精度文本(o.n材料单价, 6) + ",材料单价,元/kg; 密度 " + DpCostCalc.精度文本(o.n材料密度, 3) + " g/cm³" + (b单价手动 ? "（手动）" : ""));
                sb.AppendLine("净重," + DpCostCalc.精度文本(r.n净重g, 4) + ",g,体积 × 密度或模型质量");
                sb.AppendLine("投影面积," + DpCostCalc.精度文本(r.n投影面积cm2, 4) + ",cm²," + (o.b投影面积手动 ? "手动" : "自动估算") + "；估算值 " + DpCostCalc.精度文本(r.n估算投影面积cm2, 4));
                sb.AppendLine("平均壁厚," + DpCostCalc.精度文本(r.n壁厚mm, 4) + ",mm," + (o.b壁厚手动 ? "手动" : "自动估算") + "；估算值 " + DpCostCalc.精度文本(r.n估算壁厚mm, 4));
                sb.AppendLine("成型周期," + DpCostCalc.精度文本(r.n周期s, 3) + ",s," + (o.b周期手动 ? "手动" : "自动估算") + "；估算值 " + DpCostCalc.精度文本(r.n估算周期s, 3));
                sb.AppendLine("模穴数," + o.i模穴数 + ",穴,");
                sb.AppendLine("锁模力," + DpCostCalc.精度文本(r.n锁模力T, 3) + ",t,投影面积 × 型腔压力 ÷ 100 × 模穴数 × 安全系数");
                sb.AppendLine("推荐机台," + DpCostCalc.精度文本(r.n推荐吨位, 2) + ",T,");
                sb.AppendLine("采用机台," + DpCostCalc.精度文本(r.n选用吨位, 2) + ",T," + (b机台手动 ? "手动选择" : "自动匹配"));
                sb.AppendLine("机台小时费率," + DpCostCalc.精度文本(r.n采用小时费率, 3) + ",元/h,");
                sb.AppendLine("材料毛费," + DpCostCalc.精度文本(r.n材料毛费, 4) + ",元/只,净重 × 单价 × (1+损耗率)");
                sb.AppendLine("水口回用抵扣," + DpCostCalc.精度文本(r.n材料回收抵扣, 4) + ",元/只,");
                sb.AppendLine("单件材料费," + DpCostCalc.精度文本(r.n单件材料, 4) + ",元/只,");
                sb.AppendLine("单件成型费," + DpCostCalc.精度文本(r.n单件成型, 4) + ",元/只,");
                sb.AppendLine("单件后处理," + DpCostCalc.精度文本(r.n单件后处理, 4) + ",元/只,");
                sb.AppendLine("单件电镀," + DpCostCalc.精度文本(r.n单件电镀, 4) + ",元/只," + (o.b电镀启用 ? Csv(o.s电镀名称) : "未启用"));
                sb.AppendLine("良率损失," + DpCostCalc.精度文本(r.n良率损失, 4) + ",元/只,良率 " + DpCostCalc.精度文本(o.n良率, 3) + "%");
                sb.AppendLine("单件净成本（不含模具）," + DpCostCalc.精度文本(r.n单件净成本, 4) + ",元/只,");
                sb.AppendLine("单件模具摊销," + DpCostCalc.精度文本(r.n单件模具摊销, 4) + ",元/只,模具费 " + DpCostCalc.精度文本(o.n模具费, 2) + " 元 / " + DpCostCalc.精度文本(o.n模具分摊数量, 0) + " 只");
                sb.AppendLine("含模具摊销单件," + DpCostCalc.精度文本(r.n含模具单件, 4) + ",元/只,");
                sb.AppendLine("总量," + DpCostCalc.精度文本(o.n总量, 2) + ",只,");
                sb.AppendLine("总价（不含模具）," + DpCostCalc.精度文本(r.n总价, 2) + ",元,");
                sb.AppendLine("含模具总价," + DpCostCalc.精度文本(r.n含模具总价, 2) + ",元,");
                for (int i = 0; i < o.a后处理.Count; i++)
                {
                    DpInjectionPostOp p = o.a后处理[i];
                    sb.AppendLine("后处理-" + (i + 1) + "," + DpCostCalc.精度文本(p.单件金额(), 4) + ",元/只,"
                        + Csv(p.s名称) + "；" + (p.i计价 == 1 ? "按工时 " + DpCostCalc.精度文本(p.n单价, 4) + " 元/h × " + DpCostCalc.精度文本(p.n工时分钟, 3) + " 分/只" : "按件 " + DpCostCalc.精度文本(p.n单价, 4) + " 元/只"));
                }
                File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                FooterStatusText.Text = "已导出 CSV：" + dlg.FileName;
            }
            catch (Exception ex)
            {
                FooterStatusText.Text = "导出失败：" + ex.Message;
            }
        }

        static string Csv(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}