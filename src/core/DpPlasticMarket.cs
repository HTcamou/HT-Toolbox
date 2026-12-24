using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DpCostSw
{
    public class DpPlasticMarketResult
    {
        public bool b成功;
        public string s错误 = "";
        public DpCostMarketCache o缓存 = new DpCostMarketCache();
    }

    // 生意社橡塑基准价：公开行情列表页（PP(拉丝)、ABS、PC、PA66、PA6、PMMA、PS 等）。
    // 页面带简单 HW_CHECK 挑战，解析令牌后带 Cookie 重试一次即可。
    public static class DpPlasticMarket
    {
        public const string 来源名 = "生意社";
        public const string 列表地址 = "https://www.100ppi.com/news/list-15-12-1.html";
        public const string 备用地址 = "https://www.100ppi.com/news/list-15---1.html";

        static readonly Regex o基准价正则 = new Regex(
            @"(\d{1,2})月(\d{1,2})日生意社\s*([^<]+?)\s*基准价为\s*([0-9,]+(?:\.[0-9]+)?)\s*元/吨",
            RegexOptions.Compiled);

        public static DpPlasticMarketResult 抓取(int i超时毫秒)
        {
            DpPlasticMarketResult o = new DpPlasticMarketResult();
            if (Environment.GetEnvironmentVariable("DPCOST_NO_NET") == "1")
            {
                o.s错误 = "已禁用联网（测试）";
                return o;
            }
            if (i超时毫秒 <= 0) i超时毫秒 = 8000;
            string s最后错误 = "";
            string[] a地址 = new string[] { 列表地址, 备用地址 };
            for (int i = 0; i < a地址.Length; i++)
            {
                try
                {
                    string s文本 = 读页面(a地址[i], i超时毫秒);
                    List<DpCostMarketQuote> l = 解析基准价(s文本);
                    if (l.Count > 0)
                    {
                        o.o缓存.a报价 = l;
                        o.o缓存.s抓取时间 = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        o.o缓存.s来源 = 来源名;
                        o.b成功 = true;
                        return o;
                    }
                    s最后错误 = "未解析到橡塑基准价";
                }
                catch (Exception ex)
                {
                    s最后错误 = ex.Message;
                    DpCostLog.写("抓取塑料行情失败（" + a地址[i] + "）：" + ex.Message);
                }
            }
            o.s错误 = string.IsNullOrEmpty(s最后错误) ? "塑料行情获取失败" : s最后错误;
            return o;
        }

        public static List<DpCostMarketQuote> 解析基准价(string s文本)
        {
            List<DpCostMarketQuote> l = new List<DpCostMarketQuote>();
            if (string.IsNullOrWhiteSpace(s文本)) return l;
            int i今年 = DateTime.Now.Year;
            int i本月 = DateTime.Now.Month;
            HashSet<string> s已见 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MatchCollection 匹配 = o基准价正则.Matches(s文本);
            for (int i = 0; i < 匹配.Count; i++)
            {
                Match m = 匹配[i];
                string s名 = (m.Groups[3].Value ?? "").Trim();
                if (s名.Length == 0) continue;
                string s键 = DpCostCalc.归一(s名);
                if (s键.Length == 0 || s已见.Contains(s键)) continue;
                double n价;
                if (!double.TryParse(m.Groups[4].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out n价) || n价 <= 0)
                    continue;
                int i月, i日;
                int.TryParse(m.Groups[1].Value, out i月);
                int.TryParse(m.Groups[2].Value, out i日);
                int i年 = i今年;
                if (i月 == 12 && i本月 == 1) i年 = i今年 - 1;
                string s日期 = "";
                try
                {
                    s日期 = new DateTime(i年, Math.Min(12, Math.Max(1, i月)), Math.Min(28, Math.Max(1, i日)))
                        .ToString("yyyy-MM-dd");
                }
                catch { s日期 = DateTime.Now.ToString("yyyy-MM-dd"); }
                DpCostMarketQuote q = new DpCostMarketQuote();
                q.b成功 = true;
                q.s品种 = s名;
                q.s市场 = "基准价";
                q.s备注 = "";
                q.s原始单位 = "元/吨";
                q.n元每吨 = n价;
                q.s行情时间 = s日期;
                q.s抓取时间 = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                q.s来源 = 来源名;
                l.Add(q);
                s已见.Add(s键);
            }
            return l;
        }

        public static DpCostMarketQuote 查报价(DpCostMarketCache o缓存, string s品种)
        {
            if (o缓存 == null || o缓存.a报价 == null || string.IsNullOrWhiteSpace(s品种)) return null;
            string s键 = DpCostCalc.归一(s品种);
            if (s键.Length == 0) return null;
            DpCostMarketQuote o前缀 = null;
            for (int i = 0; i < o缓存.a报价.Count; i++)
            {
                DpCostMarketQuote q = o缓存.a报价[i];
                if (q == null || !q.b成功 || q.n元每吨 <= 0 || string.IsNullOrWhiteSpace(q.s品种)) continue;
                string s报价键 = DpCostCalc.归一(q.s品种);
                if (s报价键 == s键) return q;
                if (o前缀 == null && s报价键.StartsWith(s键, StringComparison.OrdinalIgnoreCase))
                {
                    // PP 优先匹配 PP(拉丝)（通用注塑牌号参考价）
                    if (s键 == "pp" && s报价键.IndexOf("拉丝") < 0) continue;
                    o前缀 = q;
                }
            }
            return o前缀;
        }

        public static double 报价元每公斤(DpCostMarketQuote q)
        {
            return q != null && q.n元每吨 > 0 ? q.n元每吨 / 1000.0 : 0;
        }

        static string 读页面(string s地址, int i超时毫秒)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch { }
            CookieContainer oCookie = new CookieContainer();
            string s文本 = 请求页面(s地址, i超时毫秒, oCookie);
            // 生意社反爬会先返回一段设置 HW_CHECK Cookie 的脚本，带令牌重试一次。
            if (s文本.IndexOf("HW_CHECK", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Match m = Regex.Match(s文本, @"_0x2\s*=\s*""([^""]+)""");
                if (m.Success)
                {
                    try
                    {
                        Cookie c = new Cookie("HW_CHECK", m.Groups[1].Value, "/", "www.100ppi.com");
                        oCookie.Add(c);
                    }
                    catch { }
                    s文本 = 请求页面(s地址, i超时毫秒, oCookie);
                }
            }
            return s文本;
        }

        static string 请求页面(string s地址, int i超时毫秒, CookieContainer oCookie)
        {
            HttpWebRequest o请求 = (HttpWebRequest)WebRequest.Create(s地址);
            o请求.Method = "GET";
            o请求.Timeout = i超时毫秒;
            o请求.ReadWriteTimeout = i超时毫秒;
            o请求.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";
            o请求.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
            o请求.Headers["Accept-Language"] = "zh-CN,zh;q=0.9";
            o请求.Referer = "https://www.100ppi.com/";
            o请求.CookieContainer = oCookie;
            o请求.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            o请求.KeepAlive = false;
            using (HttpWebResponse o响应 = (HttpWebResponse)o请求.GetResponse())
            using (Stream o流 = o响应.GetResponseStream())
            using (MemoryStream o内存 = new MemoryStream())
            {
                byte[] a缓冲 = new byte[8192];
                int n;
                while ((n = o流.Read(a缓冲, 0, a缓冲.Length)) > 0) o内存.Write(a缓冲, 0, n);
                return Encoding.UTF8.GetString(o内存.ToArray());
            }
        }
    }
}