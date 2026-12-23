using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DpCostSw
{
    public class DpCostMarketQuote
    {
        public bool b成功;
        public string s错误 = "";
        public string s品种 = "";
        public string s市场 = "";
        public string s备注 = "";
        public string s来源 = "长江有色";
        public string s原始单位 = "元/吨"; // 接口原单位：元/吨、元/千克(公斤)、元/克
        public double n元每吨 = 0;
        public string s行情时间 = "";
        public string s抓取时间 = "";

        public double n元每公斤
        {
            get { return n元每吨 / 1000.0; }
        }

        public double n元每克
        {
            get { return n元每吨 / 1000000.0; }
        }

        // 贵金属按 元/克 显示（黄金/白银），其余金属按 元/kg 显示（电镀用料按 kg/克 计量更直观）。
        public string s价格显示
        {
            get
            {
                // 金银贵金属与原始“元/克”报价按 元/克 显示；原始“元/千克/公斤”报价按 元/kg 保留原精度；
                // 其余按元/吨换算后的普通金属仍按 元/kg 两位小数显示。
                string u = s原始单位 ?? "";
                string s名 = s品种 ?? "";
                bool b克原单位 = u.IndexOf("克") >= 0 && u.IndexOf("千克") < 0 && u.IndexOf("公斤") < 0;
                bool b千克原单位 = u.IndexOf("千克") >= 0 || u.IndexOf("公斤") >= 0;
                bool b金银 = s名.IndexOf("黄金") >= 0 || s名.IndexOf("白银") >= 0;
                if ((b金银 || b克原单位) && n元每克 > 0)
                {
                    double n克 = n元每克;
                    return n克.ToString(n克 < 100 ? "N3" : "N2", CultureInfo.InvariantCulture) + " 元/克";
                }
                if (b千克原单位 && n元每公斤 > 0)
                    return n元每公斤.ToString("0.####", CultureInfo.InvariantCulture) + " 元/kg";
                if (n元每公斤 > 0)
                    return n元每公斤.ToString("N2", CultureInfo.InvariantCulture) + " 元/kg";
                return n元每吨.ToString("N0", CultureInfo.InvariantCulture) + " 元/吨";
            }
        }

        public string s显示名
        {
            get
            {
                string s品种名 = s品种 ?? "";
                string s括 = (s市场 ?? "").Trim();
                string s税 = (s备注 ?? "").Trim();
                if (s税.Length > 0) s括 = s括.Length > 0 ? (s括 + "·" + s税) : s税;
                if (s括.Length == 0) return s品种名;
                return s品种名 + "（" + s括 + "）";
            }
        }
    }

    public class DpCostMarketBatch
    {
        public bool b成功;
        public string s错误 = "";
        public string s来源 = "长江有色";
        public string s抓取时间 = "";
        public List<DpCostMarketQuote> a报价 = new List<DpCostMarketQuote>();
    }

    public class DpCostTrendPoint
    {
        public string s日期 = "";
        public double n收盘 = 0;
    }

    // 公开期货连续合约日线：作趋势参考；镀种金属行情也直接采用对应合约最新收盘价并本地缓存。
    public class DpCostTrendSeries
    {
        public bool b成功;
        public bool b来自缓存;
        public string s错误 = "";
        public string s品种 = "";
        public string s代码 = "";
        public string s名称 = "";
        public string s单位 = "元/吨";
        public string s抓取时间 = "";
        public List<DpCostTrendPoint> a点 = new List<DpCostTrendPoint>();

        public double n最新
        {
            get { return a点 != null && a点.Count > 0 ? a点[a点.Count - 1].n收盘 : 0; }
        }

        public double n最高
        {
            get
            {
                if (a点 == null || a点.Count == 0) return 0;
                double n = a点[0].n收盘;
                for (int i = 1; i < a点.Count; i++) if (a点[i].n收盘 > n) n = a点[i].n收盘;
                return n;
            }
        }

        public double n最低
        {
            get
            {
                if (a点 == null || a点.Count == 0) return 0;
                double n = a点[0].n收盘;
                for (int i = 1; i < a点.Count; i++) if (a点[i].n收盘 < n) n = a点[i].n收盘;
                return n;
            }
        }

        public double n涨跌
        {
            get
            {
                if (a点 == null || a点.Count < 2) return 0;
                return a点[a点.Count - 1].n收盘 - a点[a点.Count - 2].n收盘;
            }
        }

        public double n涨跌幅
        {
            get
            {
                if (a点 == null || a点.Count < 2) return 0;
                double n前 = a点[a点.Count - 2].n收盘;
                if (Math.Abs(n前) < 1e-12) return 0;
                return (a点[a点.Count - 1].n收盘 - n前) / n前 * 100.0;
            }
        }
    }

    // 一次批量抓取镀种对应期货连续合约的结果。
    public class DpCostTrendFetchBatch
    {
        public int n请求;
        public int n成功;
        public string s错误 = "";
        public Dictionary<string, DpCostTrendSeries> d序列 =
            new Dictionary<string, DpCostTrendSeries>(StringComparer.OrdinalIgnoreCase);
    }

    // 从长江有色金属网移动行情接口分别抓取上海地区、佛山现货、广东有色的报价（JSON，元/吨）。
    // 材料库每种材料用“行情品种”对应到自己的行情行，不再用单一沪铜价×系数折算。
    public static class DpCostMarket
    {
        public const string 行情页 = "https://m.ccmn.cn/mhangqing/";
        public const string 来源名 = "长江有色";

        class Dp行情市场
        {
            public string s名;
            public string s地址;
            public string s页;

            public Dp行情市场(string s名, string s地址, string s页)
            {
                this.s名 = s名;
                this.s地址 = s地址;
                this.s页 = s页;
            }
        }

        class Dp走势映射
        {
            public string s代码;
            public string s名称;
            public string s单位;
        }

        // marketVmid 取自各市场移动行情页的隐藏字段，接口无需登录、无需 Cookie。
        static readonly Dp行情市场[] a市场 = new Dp行情市场[]
        {
            new Dp行情市场("上海地区",
                "https://m.ccmn.cn/mhangqing/getCorpStmarketPriceList?marketVmid=4028809232fb12120132fb47a1f00002",
                "https://m.ccmn.cn/mhangqing/mshdc/"),
            new Dp行情市场("佛山现货",
                "https://m.ccmn.cn/mhangqing/getCorpStmarketPriceList?marketVmid=4028809232715753013271606e470004",
                "https://m.ccmn.cn/mhangqing/mfsxh/"),
            new Dp行情市场("广东有色",
                "https://m.ccmn.cn/mhangqing/getCorpStmarketPriceList?marketVmid=fff6d96b0b444772840ede0bb36b4e8d",
                "https://m.ccmn.cn/mhangqing/mgdys/")
        };

        public static List<DpCostMarketQuote> 从缓存全部(DpCostMarketCache o缓存)
        {
            List<DpCostMarketQuote> l = new List<DpCostMarketQuote>();
            if (o缓存 == null || o缓存.a报价 == null) return l;
            for (int i = 0; i < o缓存.a报价.Count; i++)
            {
                DpCostMarketQuote q = o缓存.a报价[i];
                if (q == null || !q.b成功 || q.n元每吨 <= 0 || string.IsNullOrWhiteSpace(q.s品种)) continue;
                DpCostMarketQuote c = new DpCostMarketQuote();
                c.b成功 = true;
                c.s品种 = q.s品种;
                c.s市场 = q.s市场 ?? "";
                c.s备注 = q.s备注 ?? "";
                c.s原始单位 = string.IsNullOrEmpty(q.s原始单位) ? "元/吨" : q.s原始单位;
                c.n元每吨 = q.n元每吨;
                c.s行情时间 = q.s行情时间 ?? "";
                c.s抓取时间 = !string.IsNullOrEmpty(q.s抓取时间) ? q.s抓取时间 : (o缓存.s抓取时间 ?? "");
                c.s来源 = !string.IsNullOrEmpty(q.s来源) ? q.s来源 : (string.IsNullOrEmpty(o缓存.s来源) ? 来源名 : o缓存.s来源);
                l.Add(c);
            }
            return l;
        }

        // 按材料的行情品种取对应报价；品种可写“H62黄铜棒”或“H62黄铜棒@上海地区”指定市场。
        public static DpCostMarketQuote 从缓存(DpCostMarketCache o缓存, string s品种)
        {
            return 查报价(从缓存全部(o缓存), s品种);
        }

        public static DpCostMarketQuote 查报价(List<DpCostMarketQuote> a报价, string s品种)
        {
            if (a报价 == null || a报价.Count == 0) return null;
            string s = (s品种 ?? "").Trim();
            if (s.Length == 0) return null;
            int iAt = s.IndexOfAny(new char[] { '@', '＠' });
            string s名 = 规整品种(iAt >= 0 ? s.Substring(0, iAt) : s);
            string s市 = 规整品种(iAt >= 0 ? s.Substring(iAt + 1) : "");
            if (s名.Length == 0) return null;
            for (int i = 0; i < a报价.Count; i++)
            {
                DpCostMarketQuote q = a报价[i];
                if (q == null || !q.b成功 || q.n元每吨 <= 0) continue;
                if (规整品种(q.s品种) != s名) continue;
                if (s市.Length == 0) return q;
                if (规整品种(q.s市场) == s市) return q;
            }
            return null;
        }

        public static void 写入缓存(DpCostMarketCache o缓存, DpCostMarketBatch o批次)
        {
            if (o缓存 == null || o批次 == null || !o批次.b成功) return;
            List<DpCostMarketQuote> l = new List<DpCostMarketQuote>();
            if (o批次.a报价 != null)
            {
                for (int i = 0; i < o批次.a报价.Count; i++)
                {
                    DpCostMarketQuote q = o批次.a报价[i];
                    if (q == null || !q.b成功 || q.n元每吨 <= 0 || string.IsNullOrWhiteSpace(q.s品种)) continue;
                    DpCostMarketQuote c = new DpCostMarketQuote();
                    c.b成功 = true;
                    c.s品种 = q.s品种;
                    c.s市场 = q.s市场 ?? "";
                    c.s备注 = q.s备注 ?? "";
                    c.s原始单位 = string.IsNullOrEmpty(q.s原始单位) ? "元/吨" : q.s原始单位;
                    c.n元每吨 = q.n元每吨;
                    c.s行情时间 = q.s行情时间 ?? "";
                    c.s抓取时间 = !string.IsNullOrEmpty(q.s抓取时间) ? q.s抓取时间 : (o批次.s抓取时间 ?? "");
                    c.s来源 = !string.IsNullOrEmpty(q.s来源) ? q.s来源 : 来源名;
                    l.Add(c);
                }
            }
            if (l.Count == 0) return;
            o缓存.a报价 = l;
            o缓存.s抓取时间 = o批次.s抓取时间 ?? "";
            o缓存.s来源 = string.IsNullOrEmpty(o批次.s来源) ? 来源名 : o批次.s来源;
        }

        static Dp走势映射 映射走势(string s品种)
        {
            string s = 规整品种(s品种 ?? "");
            int iAt = s.IndexOf('@');
            if (iAt > 0) s = s.Substring(0, iAt);
            if (s.Length == 0) return null;
            if (s.IndexOf("黄金") >= 0 || s.IndexOf("镀金") >= 0 || s.IndexOf("金") == 0)
                return new Dp走势映射 { s代码 = "AU0", s名称 = "沪金连续", s单位 = "元/克" };
            if (s.IndexOf("银") >= 0)
                return new Dp走势映射 { s代码 = "AG0", s名称 = "沪银连续", s单位 = "元/千克" };
            if (s.IndexOf("铜") >= 0 || s.IndexOf("黄铜") >= 0 || s.IndexOf("磷铜") >= 0 || s.IndexOf("紫铜") >= 0 || s.IndexOf("青铜") >= 0)
                return new Dp走势映射 { s代码 = "CU0", s名称 = "沪铜连续", s单位 = "元/吨" };
            if (s.IndexOf("镍") >= 0)
                return new Dp走势映射 { s代码 = "NI0", s名称 = "沪镍连续", s单位 = "元/吨" };
            if (s.IndexOf("锡") >= 0)
                return new Dp走势映射 { s代码 = "SN0", s名称 = "沪锡连续", s单位 = "元/吨" };
            if (s.IndexOf("锌") >= 0)
                return new Dp走势映射 { s代码 = "ZN0", s名称 = "沪锌连续", s单位 = "元/吨" };
            return null;
        }

        // 供独立走势窗判断当前材料行情品种对应哪个连续合约（找不到返回空串）。
        public static string 查走势代码(string s品种)
        {
            Dp走势映射 m = 映射走势(s品种);
            return m == null ? "" : m.s代码;
        }

        // 抓取新浪财经公开期货连续合约日线。材料侧仅看趋势；镀种侧取最新收盘价并缓存。
        public static DpCostTrendSeries 抓走势(string s品种, int i天数, int i超时毫秒)
        {
            DpCostTrendSeries o = new DpCostTrendSeries();
            o.s品种 = s品种 ?? "";
            Dp走势映射 m = 映射走势(s品种);
            if (m == null)
            {
                o.s错误 = "该品种暂无公开参考走势";
                return o;
            }
            o.s代码 = m.s代码;
            o.s名称 = m.s名称;
            o.s单位 = m.s单位;
            if (Environment.GetEnvironmentVariable("DPCOST_NO_NET") == "1")
            {
                o.s错误 = "已禁用联网（测试）";
                return o;
            }
            return 抓走势代码(m, o.s品种, i天数, i超时毫秒);
        }

        static DpCostTrendSeries 抓走势代码(Dp走势映射 m, string s品种, int i天数, int i超时毫秒)
        {
            DpCostTrendSeries o = new DpCostTrendSeries();
            o.s品种 = s品种 ?? "";
            o.s代码 = m.s代码;
            o.s名称 = m.s名称;
            o.s单位 = m.s单位;
            if (i天数 <= 0) i天数 = 30;
            if (i超时毫秒 <= 0) i超时毫秒 = 6000;
            try
            {
                string s地址 = "https://stock2.finance.sina.com.cn/futures/api/jsonp.php/var%20_" + m.s代码
                    + "=/InnerFuturesNewService.getDailyKLine?symbol=" + m.s代码;
                string s文本 = 读走势链接(s地址, i超时毫秒);
                DpCostTrendSeries r = 解析新浪日线(s文本, m.s代码, m.s名称, m.s单位, i天数);
                r.s品种 = o.s品种;
                if (r.b成功 && r.a点 != null && r.a点.Count > 0)
                    r.s抓取时间 = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                return r;
            }
            catch (Exception ex)
            {
                o.s错误 = "走势获取失败：" + ex.Message;
                DpCostLog.写("抓取大盘参考走势失败（" + o.s品种 + "）：" + ex.Message);
                return o;
            }
        }

        // 按镀种库中配置的行情品种，批量抓取其对应的期货连续合约日线（按合约代码去重）。
        public static DpCostTrendFetchBatch 抓镀种走势(System.Collections.Generic.IList<DpCostPlating> a镀种, int i天数, int i超时毫秒)
        {
            DpCostTrendFetchBatch b = new DpCostTrendFetchBatch();
            List<Dp走势映射> l映射 = new List<Dp走势映射>();
            HashSet<string> s已见 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (a镀种 != null)
            {
                for (int i = 0; i < a镀种.Count; i++)
                {
                    DpCostPlating p = a镀种[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.s行情品种)) continue;
                    Dp走势映射 m = 映射走势(p.s行情品种);
                    if (m != null && s已见.Add(m.s代码)) l映射.Add(m);
                }
            }
            b.n请求 = l映射.Count;
            if (l映射.Count == 0)
            {
                b.s错误 = "镀种库未配置可映射到期货连续合约的行情品种";
                return b;
            }
            if (Environment.GetEnvironmentVariable("DPCOST_NO_NET") == "1")
            {
                b.s错误 = "已禁用联网（测试）";
                return b;
            }
            if (i天数 <= 0) i天数 = 30;
            if (i超时毫秒 <= 0) i超时毫秒 = 6000;
            DpCostTrendSeries[] a结果 = new DpCostTrendSeries[l映射.Count];
            Task[] a任务 = new Task[l映射.Count];
            for (int i = 0; i < l映射.Count; i++)
            {
                int i索引 = i;
                Dp走势映射 m = l映射[i];
                a任务[i] = Task.Factory.StartNew(delegate
                {
                    try { a结果[i索引] = 抓走势代码(m, m.s名称, i天数, i超时毫秒); }
                    catch (Exception ex)
                    {
                        DpCostTrendSeries o错 = new DpCostTrendSeries();
                        o错.s代码 = m.s代码;
                        o错.s名称 = m.s名称;
                        o错.s单位 = m.s单位;
                        o错.s错误 = "走势获取失败：" + ex.Message;
                        a结果[i索引] = o错;
                    }
                });
            }
            try { Task.WaitAll(a任务, Math.Max(1000, i超时毫秒 * 2 + 1000)); }
            catch { }
            List<string> l错 = new List<string>();
            for (int i = 0; i < l映射.Count; i++)
            {
                Dp走势映射 m = l映射[i];
                DpCostTrendSeries r = a结果[i];
                if (r == null)
                {
                    l错.Add(m.s名称 + "：走势获取超时");
                    continue;
                }
                if (!r.b成功 || r.a点 == null || r.a点.Count == 0)
                {
                    l错.Add(m.s名称 + "：" + (string.IsNullOrEmpty(r.s错误) ? "暂无走势数据" : r.s错误));
                    continue;
                }
                b.d序列[m.s代码] = r;
                b.n成功++;
            }
            if (l错.Count > 0)
            {
                b.s错误 = string.Join("；", l错.ToArray());
                DpCostLog.写("抓取镀种金属走势部分失败：" + b.s错误);
            }
            return b;
        }

        // 抓走势；网络失败时回退到本地缓存的最近日线，保证曲线与镀种价格不空白。
        public static DpCostTrendSeries 抓走势或缓存(string s品种, int i天数, int i超时毫秒,
            Dictionary<string, DpCostTrendSeries> d缓存)
        {
            DpCostTrendSeries o新 = 抓走势(s品种, i天数, i超时毫秒);
            if (o新.b成功) return o新;
            string s代码 = !string.IsNullOrEmpty(o新.s代码) ? o新.s代码 : 查走势代码(s品种);
            if (string.IsNullOrEmpty(s代码) || d缓存 == null) return o新;
            DpCostTrendSeries old;
            if (!d缓存.TryGetValue(s代码, out old) || old == null || old.a点 == null || old.a点.Count == 0)
                return o新;
            DpCostTrendSeries c = 克隆走势(old, i天数 <= 0 ? 30 : i天数);
            c.b成功 = true;
            c.b来自缓存 = true;
            c.s品种 = s品种 ?? c.s品种;
            c.s错误 = o新.s错误 ?? "";
            return c;
        }

        public static DpCostTrendSeries 克隆走势(DpCostTrendSeries o, int i保留点)
        {
            DpCostTrendSeries c = new DpCostTrendSeries();
            if (o == null) return c;
            c.b成功 = o.b成功;
            c.b来自缓存 = o.b来自缓存;
            c.s错误 = o.s错误 ?? "";
            c.s品种 = o.s品种 ?? "";
            c.s代码 = o.s代码 ?? "";
            c.s名称 = o.s名称 ?? "";
            c.s单位 = string.IsNullOrEmpty(o.s单位) ? "元/吨" : o.s单位;
            c.s抓取时间 = o.s抓取时间 ?? "";
            if (i保留点 <= 0) i保留点 = 30;
            if (o.a点 != null)
            {
                int i起 = Math.Max(0, o.a点.Count - i保留点);
                for (int i = i起; i < o.a点.Count; i++)
                {
                    DpCostTrendPoint p = o.a点[i];
                    if (p == null) continue;
                    c.a点.Add(new DpCostTrendPoint { s日期 = p.s日期 ?? "", n收盘 = p.n收盘 });
                }
            }
            return c;
        }

        // 把镀种对应连续合约的最新日线收盘价转成统一报价（元/吨），供电镀金属成本计算。
        public static DpCostMarketQuote 走势转镀种报价(DpCostTrendSeries o)
        {
            if (o == null || !o.b成功 || o.a点 == null || o.a点.Count == 0 || o.n最新 <= 0) return null;
            string u = o.s单位 ?? "";
            double n吨;
            if (u.IndexOf("克") >= 0 && u.IndexOf("千克") < 0 && u.IndexOf("公斤") < 0)
                n吨 = o.n最新 * 1000000.0;
            else if (u.IndexOf("千克") >= 0 || u.IndexOf("公斤") >= 0)
                n吨 = o.n最新 * 1000.0;
            else
                n吨 = o.n最新;
            if (n吨 <= 0) return null;
            DpCostMarketQuote q = new DpCostMarketQuote();
            q.b成功 = true;
            q.s品种 = string.IsNullOrEmpty(o.s名称) ? o.s代码 : o.s名称;
            q.s市场 = "期货连续";
            q.s备注 = "日线收盘";
            q.s原始单位 = string.IsNullOrEmpty(u) ? "元/吨" : u;
            q.n元每吨 = n吨;
            q.s行情时间 = o.a点[o.a点.Count - 1].s日期 ?? "";
            q.s抓取时间 = o.s抓取时间 ?? "";
            q.s来源 = "新浪财经";
            return q;
        }

        // 从走势缓存取镀种金属报价；无对应合约或无缓存返回 null。
        public static DpCostMarketQuote 从走势缓存(Dictionary<string, DpCostTrendSeries> d缓存, string s品种)
        {
            if (d缓存 == null) return null;
            string s代码 = 查走势代码(s品种);
            if (string.IsNullOrEmpty(s代码)) return null;
            DpCostTrendSeries s;
            if (!d缓存.TryGetValue(s代码, out s) || s == null) return null;
            return 走势转镀种报价(s);
        }

        static string 读走势链接(string s地址, int i超时毫秒)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch { }
            HttpWebRequest o请求 = (HttpWebRequest)WebRequest.Create(s地址);
            o请求.Method = "GET";
            o请求.Timeout = i超时毫秒;
            o请求.ReadWriteTimeout = i超时毫秒;
            o请求.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            o请求.Referer = "https://finance.sina.com.cn/";
            o请求.Accept = "*/*";
            o请求.KeepAlive = false;
            byte[] a字节;
            using (HttpWebResponse o响应 = (HttpWebResponse)o请求.GetResponse())
            using (Stream o流 = o响应.GetResponseStream())
            using (MemoryStream o内存 = new MemoryStream())
            {
                byte[] a缓冲 = new byte[8192];
                int n;
                while ((n = o流.Read(a缓冲, 0, a缓冲.Length)) > 0) o内存.Write(a缓冲, 0, n);
                a字节 = o内存.ToArray();
            }
            return Encoding.UTF8.GetString(a字节);
        }

        public static DpCostTrendSeries 解析新浪日线(string s文本, string s代码, string s名称, string s单位, int i天数)
        {
            DpCostTrendSeries r = new DpCostTrendSeries();
            r.s代码 = s代码 ?? "";
            r.s名称 = s名称 ?? "";
            r.s单位 = string.IsNullOrEmpty(s单位) ? "元/吨" : s单位;
            try
            {
                if (string.IsNullOrWhiteSpace(s文本)) { r.s错误 = "走势接口返回为空"; return r; }
                int i起 = s文本.IndexOf('[');
                int i止 = s文本.LastIndexOf(']');
                if (i起 < 0 || i止 <= i起) { r.s错误 = "走势接口未返回日线数组"; return r; }
                string sJson = s文本.Substring(i起, i止 - i起 + 1);
                List<object> l列表 = DpJson.数组(DpJson.解析(sJson));
                List<DpCostTrendPoint> l点 = new List<DpCostTrendPoint>();
                for (int i = 0; i < l列表.Count; i++)
                {
                    Dictionary<string, object> d = DpJson.对象(l列表[i]);
                    string s日期 = 清理文本(DpJson.字符串(d, "d"));
                    double n收 = 读数值(d, "c");
                    if (s日期.Length == 0 || n收 <= 0) continue;
                    DpCostTrendPoint p = new DpCostTrendPoint();
                    p.s日期 = s日期;
                    p.n收盘 = n收;
                    l点.Add(p);
                }
                l点.Sort(delegate(DpCostTrendPoint a, DpCostTrendPoint b)
                {
                    return string.CompareOrdinal(a.s日期 ?? "", b.s日期 ?? "");
                });
                int i保留 = i天数 > 0 ? i天数 : 30;
                int i从 = Math.Max(0, l点.Count - i保留);
                for (int i = i从; i < l点.Count; i++) r.a点.Add(l点[i]);
                r.b成功 = r.a点.Count > 0;
                if (!r.b成功) r.s错误 = "走势接口未解析到有效日线";
            }
            catch (Exception ex)
            {
                r.s错误 = "走势解析失败：" + ex.Message;
            }
            return r;
        }

        public static DpCostMarketBatch 抓全部(int i超时毫秒)
        {
            string s抓取时间 = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            DpCostMarketBatch b = new DpCostMarketBatch();
            b.s来源 = 来源名;
            b.s抓取时间 = s抓取时间;
            if (Environment.GetEnvironmentVariable("DPCOST_NO_NET") == "1")
            {
                b.s错误 = "已禁用联网（测试）";
                return b;
            }

            // 三个市场并发抓取：单市场超时互不累加，合并仍按 a市场 原顺序去重，保证结果确定。
            DpCostMarketBatch[] a批次 = new DpCostMarketBatch[a市场.Length];
            string[] a异常 = new string[a市场.Length];
            Task[] a任务 = new Task[a市场.Length];
            for (int i = 0; i < a市场.Length; i++)
            {
                int i索引 = i;
                Dp行情市场 m = a市场[i];
                a任务[i] = Task.Factory.StartNew(delegate
                {
                    try
                    {
                        string s文本 = 读链接(m, i超时毫秒);
                        a批次[i索引] = 解析接口数据(s文本, s抓取时间, m.s名);
                    }
                    catch (Exception ex)
                    {
                        a异常[i索引] = ex.Message;
                    }
                });
            }
            try { Task.WaitAll(a任务, Math.Max(1000, i超时毫秒) * 2 + 1000); }
            catch { }

            List<DpCostMarketQuote> l全部 = new List<DpCostMarketQuote>();
            HashSet<string> s已见 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> l错 = new List<string>();
            for (int i = 0; i < a市场.Length; i++)
            {
                Dp行情市场 m = a市场[i];
                if (!string.IsNullOrEmpty(a异常[i]))
                {
                    l错.Add(m.s名 + "：" + a异常[i]);
                    DpCostLog.写("抓取" + m.s名 + "材料行情失败：" + a异常[i]);
                    continue;
                }
                DpCostMarketBatch q = a批次[i];
                if (q == null)
                {
                    l错.Add(m.s名 + "：请求超时");
                    DpCostLog.写("抓取" + m.s名 + "材料行情超时");
                    continue;
                }
                if (!q.b成功)
                {
                    l错.Add(m.s名 + "：" + q.s错误);
                    DpCostLog.写("抓取" + m.s名 + "材料行情失败：" + q.s错误);
                    continue;
                }
                for (int j = 0; j < q.a报价.Count; j++)
                {
                    DpCostMarketQuote x = q.a报价[j];
                    if (x == null || !x.b成功 || x.n元每吨 <= 0 || string.IsNullOrWhiteSpace(x.s品种)) continue;
                    string s键 = 规整品种(x.s品种) + "@" + 规整品种(x.s市场);
                    if (!s已见.Add(s键)) continue;
                    l全部.Add(x);
                }
            }

            if (l全部.Count > 0)
            {
                b.b成功 = true;
                b.a报价 = l全部;
                if (l错.Count > 0) DpCostLog.写("部分市场行情抓取失败：" + string.Join("；", l错.ToArray()));
                return b;
            }
            b.s错误 = l错.Count > 0 ? string.Join("；", l错.ToArray()) : "行情接口未返回报价";
            DpCostLog.写("抓取材料大盘价失败：" + b.s错误);
            return b;
        }

        // 判断行情缓存是否过期：跨天或当天超过 12 小时视为过期/较旧，提醒用户刷新。
        public static bool 缓存过期(string s抓取时间, DateTime t现在, out string s说明)
        {
            s说明 = "";
            DateTime t抓取;
            if (string.IsNullOrWhiteSpace(s抓取时间) || !DateTime.TryParse(s抓取时间, out t抓取))
            {
                s说明 = "未记录抓取时间";
                return true;
            }
            if (t抓取 > t现在.AddMinutes(5))
            {
                s说明 = "抓取时间异常";
                return true;
            }
            if (t抓取.Date < t现在.Date)
            {
                int i天 = (int)(t现在.Date - t抓取.Date).TotalDays;
                s说明 = "缓存已过期（" + i天 + " 天前 " + t抓取.ToString("MM-dd HH:mm") + " 抓取）";
                return true;
            }
            double n小时 = (t现在 - t抓取).TotalHours;
            if (n小时 > 12)
            {
                s说明 = "缓存较旧（" + t抓取.ToString("HH:mm") + " 抓取，已超过 12 小时）";
                return true;
            }
            s说明 = "缓存有效（" + t抓取.ToString("MM-dd HH:mm") + " 抓取）";
            return false;
        }

        static string 读链接(Dp行情市场 m, int i超时毫秒)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch { }
            HttpWebRequest o请求 = (HttpWebRequest)WebRequest.Create(m.s地址);
            o请求.Method = "GET";
            o请求.Timeout = i超时毫秒;
            o请求.ReadWriteTimeout = i超时毫秒;
            o请求.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            o请求.Referer = m.s页;
            o请求.Accept = "application/json, text/plain, */*";
            o请求.KeepAlive = false;

            byte[] a字节;
            using (HttpWebResponse o响应 = (HttpWebResponse)o请求.GetResponse())
            using (Stream o流 = o响应.GetResponseStream())
            using (MemoryStream o内存 = new MemoryStream())
            {
                byte[] a缓冲 = new byte[8192];
                int n;
                while ((n = o流.Read(a缓冲, 0, a缓冲.Length)) > 0) o内存.Write(a缓冲, 0, n);
                a字节 = o内存.ToArray();
            }
            return Encoding.UTF8.GetString(a字节);
        }

        // 解析长江有色移动接口 JSON：
        // {success:true, body:{priceList:[{productSortName, marketName, avgPrice, minPrice, maxPrice,
        //   unit:"元/吨", remark:"含税"/"不含税", publishDateTime, ...}]}}
        public static DpCostMarketBatch 解析接口数据(string s文本, string s抓取时间, string s市场默认)
        {
            DpCostMarketBatch b = new DpCostMarketBatch();
            b.s抓取时间 = s抓取时间 ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            b.s来源 = 来源名;
            try
            {
                if (string.IsNullOrWhiteSpace(s文本)) { b.s错误 = "行情接口返回为空"; return b; }
                Dictionary<string, object> d根 = DpJson.对象(DpJson.解析(s文本));
                if (!DpJson.布尔(d根, "success"))
                {
                    string s说明 = DpJson.字符串(d根, "msg");
                    if (s说明.Length == 0) s说明 = DpJson.字符串(d根, "message");
                    b.s错误 = "接口返回失败" + (s说明.Length > 0 ? "：" + s说明 : "");
                    return b;
                }
                object o身 = d根.ContainsKey("body") ? d根["body"] : null;
                Dictionary<string, object> d身 = DpJson.对象(o身);
                if (!d身.ContainsKey("priceList")) { b.s错误 = "接口未返回报价列表"; return b; }
                List<object> l列表 = DpJson.数组(d身["priceList"]);
                Dictionary<string, DpCostMarketQuote> d去重 = new Dictionary<string, DpCostMarketQuote>(StringComparer.OrdinalIgnoreCase);
                List<DpCostMarketQuote> l = new List<DpCostMarketQuote>();
                for (int i = 0; i < l列表.Count; i++)
                {
                    Dictionary<string, object> dp = DpJson.对象(l列表[i]);
                    string s名 = 清理文本(DpJson.字符串(dp, "productSortName"));
                    if (s名.Length == 0) continue;
                    double n价 = 读数值(dp, "avgPrice");
                    if (n价 <= 0)
                    {
                        double n低 = 读数值(dp, "minPrice");
                        double n高 = 读数值(dp, "maxPrice");
                        if (n低 > 0 && n高 > 0) n价 = (n低 + n高) / 2.0;
                    }
                    if (n价 <= 0) continue;
                    string s单位 = DpJson.字符串(dp, "unit").Trim();
                    // 统一折算为元/吨：元/克 ×1,000,000；元/千克或元/公斤 ×1,000。
                    if (s单位.IndexOf("公斤") >= 0 || s单位.IndexOf("千克") >= 0) n价 = n价 * 1000.0;
                    else if (s单位.IndexOf("克") >= 0) n价 = n价 * 1000000.0;
                    else if (s单位.IndexOf("斤") >= 0) n价 = n价 * 2000.0;
                    string s市场 = 清理文本(DpJson.字符串(dp, "marketName"));
                    if (s市场.Length == 0) s市场 = (s市场默认 ?? "").Trim();
                    string s备注 = 清理文本(DpJson.字符串(dp, "remark"));
                    string s时间 = 清理文本(DpJson.字符串(dp, "publishDateTime"));
                    if (s时间.Length == 0) s时间 = 清理文本(DpJson.字符串(dp, "publishDate"));
                    string s键 = 规整品种(s名) + "@" + 规整品种(s市场);
                    if (d去重.ContainsKey(s键)) continue;
                    DpCostMarketQuote q = new DpCostMarketQuote();
                    q.b成功 = true;
                    q.s品种 = s名;
                    q.s市场 = s市场;
                    q.s备注 = s备注;
                    q.s原始单位 = string.IsNullOrEmpty(s单位) ? "元/吨" : s单位;
                    q.n元每吨 = n价;
                    q.s行情时间 = s时间;
                    q.s抓取时间 = b.s抓取时间;
                    q.s来源 = 来源名;
                    d去重[s键] = q;
                    l.Add(q);
                }
                b.a报价 = l;
                b.b成功 = l.Count > 0;
                if (!b.b成功) b.s错误 = "接口未解析到报价（接口结构可能变化）";
            }
            catch (Exception ex)
            {
                b.s错误 = "行情接口解析失败：" + ex.Message;
            }
            return b;
        }

        static double 读数值(Dictionary<string, object> d, string 键)
        {
            if (d == null || !d.ContainsKey(键) || d[键] == null) return 0;
            object v = d[键];
            if (v is string)
            {
                double n;
                return double.TryParse(((string)v).Trim().Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : 0;
            }
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        static string 清理文本(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = Regex.Replace(s, "<[^>]+>", "");
            t = WebUtility.HtmlDecode(t);
            t = t.Replace('\u00A0', ' ');
            return Regex.Replace(t, "\\s+", " ").Trim();
        }

        // 统一全角括号与空白，方便材料里手填“H62黄铜棒 ”也能匹配接口返回的“H62黄铜棒”。
        public static string 规整品种(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string t = s.Trim().Replace('（', '(').Replace('）', ')');
            return Regex.Replace(t, "\\s+", "");
        }
    }
}