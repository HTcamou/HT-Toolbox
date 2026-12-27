using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DpCostSw
{
    public class DpCostMarketCache
    {
        public List<DpCostMarketQuote> a报价 = new List<DpCostMarketQuote>();
        public string s抓取时间 = "";
        public string s来源 = "长江有色";
    }

    // 按图号记忆的上次输入：-1 表示未保存（跟随自动读数/默认值）。
    public class DpCostSaved
    {
        public string s材料 = "";
        public double n材料单价 = -1;
        public double n直径 = -1;
        public int n直径档位 = -1;
        public double n零件长度 = -1;
        public double n刀宽 = -1;
        public double n净重 = -1;
        public double n总量 = -1;
        public double n料棒长度 = -1;
        public double n料尾长度 = -1;
        public double n损耗率 = -1;
        public double n废料系数 = -1;
        public double n速度 = -1;
        public double n工时价 = -1;
        public double n每天时长 = -1;
        public List<DpCostProcess> a工序 = null;
        public int i电镀启用 = -1;        // -1 未保存，0 否，1 是
        public string s电镀名称 = "";
        public int i电镀计价 = -1;        // 0 按重量，1 按面积，2 按件
        public double n电镀单价 = -1;
        public double n电镀面积 = -1;     // 仅手动面积时保存（dm²）
        public double n电镀最低消费 = -1;
        public double n电镀挂具费 = -1;
        public int i电镀用行情 = -1;     // -1 未保存，0 手动单价，1 按镀种行情自动算单价
        public double n电镀厚度 = -1;     // μm（仅按面积时使用）
        public double n电镀加工费 = -1;   // 元/dm²
        public double n电镀损耗 = -1;     // 损耗系数

        public bool 为空()
        {
            return string.IsNullOrEmpty(s材料) && n材料单价 < 0 && n直径 < 0 && n直径档位 < 0 && n零件长度 < 0
                && n刀宽 < 0 && n净重 < 0 && n总量 < 0 && n料棒长度 < 0 && n料尾长度 < 0
                && n损耗率 < 0 && n废料系数 < 0 && n速度 < 0 && n工时价 < 0 && n每天时长 < 0
                && a工序 == null && i电镀启用 < 0 && string.IsNullOrEmpty(s电镀名称) && i电镀计价 < 0
                && n电镀单价 < 0 && n电镀面积 < 0 && n电镀最低消费 < 0 && n电镀挂具费 < 0
                && i电镀用行情 < 0 && n电镀厚度 < 0 && n电镀加工费 < 0 && n电镀损耗 < 0;
        }
    }

    public class DpCostStoreData
    {
        public List<DpCostMaterial> a材料库 = DpCostCalc.默认材料库();
        public List<DpCostPlating> a镀种库 = DpCostCalc.默认镀种库();
        public DpCostDefaults o默认工艺 = DpCostCalc.默认工艺();
        public List<DpCostProcess> a工序模板 = DpCostCalc.默认工序模板();
        public Dictionary<string, string> d材质映射 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, DpCostSaved> d按图号 = new Dictionary<string, DpCostSaved>(StringComparer.OrdinalIgnoreCase);
        public DpCostMarketCache o大盘价 = new DpCostMarketCache();
        // 期货连续合约日线本地缓存（按合约代码，如 AU0 / CU0）；镀种金属价与断网走势回退共用。
        public Dictionary<string, DpCostTrendSeries> d走势缓存 = new Dictionary<string, DpCostTrendSeries>(StringComparer.OrdinalIgnoreCase);

        // ---- 注塑成本（与车制参数共用同一个 成本参数.json，各节点互不影响） ----
        public List<DpInjectionMaterial> a塑料材料库 = DpInjectionCalc.默认塑料材料库();
        public DpInjectionDefaults o注塑默认 = DpInjectionCalc.默认注塑参数();
        public List<DpInjectionMachine> a注塑机台 = DpInjectionCalc.默认机台表();
        public DpCostMarketCache o塑料行情 = new DpCostMarketCache();
        public Dictionary<string, DpInjectionSaved> d注塑按图号 = new Dictionary<string, DpInjectionSaved>(StringComparer.OrdinalIgnoreCase);
    }

    // 成本参数.json 读写：材料库、默认工艺参数、工序模板、材质映射、按图号记忆、各材料行情缓存。
    public static class DpCostStore
    {
        static readonly object o锁 = new object();
        // 主配置文件曾损坏且未能从 .bak 恢复：下一次保存不要把损坏文件轮换覆盖到 .bak。
        static bool b主文件损坏未恢复 = false;

        public static string 配置目录()
        {
            string s环境 = Environment.GetEnvironmentVariable("DPCOST_CONFIG_DIR");
            if (!string.IsNullOrEmpty(s环境)) return s环境;
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                DpBrand.配置目录名);
        }

        // 首次以 HTSW工具箱 启动时，把旧目录（HT工具箱 / 车制件成本计算）的参数文件复制到新目录；
        // 不覆盖新目录已有配置，也不删除旧目录，便于回退。
        public static bool 迁移旧配置(string s旧目录, string s新目录)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s旧目录) || string.IsNullOrWhiteSpace(s新目录)) return false;
                string s旧文件 = Path.Combine(s旧目录, "成本参数.json");
                string s新文件 = Path.Combine(s新目录, "成本参数.json");
                if (!File.Exists(s旧文件) || File.Exists(s新文件)) return false;
                Directory.CreateDirectory(s新目录);
                File.Copy(s旧文件, s新文件, false);
                string s旧备 = s旧文件 + ".bak";
                string s新备 = s新文件 + ".bak";
                try
                {
                    if (File.Exists(s旧备) && !File.Exists(s新备)) File.Copy(s旧备, s新备, false);
                }
                catch { }
                return true;
            }
            catch { return false; }
        }

        static void 尝试迁移旧配置()
        {
            try
            {
                string s环境 = Environment.GetEnvironmentVariable("DPCOST_CONFIG_DIR");
                if (!string.IsNullOrEmpty(s环境)) return;
                string s新目录 = 配置目录();
                string s本地 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string[] a旧目录名 = new string[] { DpBrand.旧配置目录名, DpBrand.最早配置目录名 };
                for (int i = 0; i < a旧目录名.Length; i++)
                {
                    string s旧目录 = Path.Combine(s本地, a旧目录名[i]);
                    if (迁移旧配置(s旧目录, s新目录))
                    {
                        DpCostLog.写("已将旧配置从「" + a旧目录名[i] + "」迁移到：" + s新目录);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                DpCostLog.写("迁移旧配置失败：" + ex.Message);
            }
        }

        public static string 参数路径()
        {
            return Path.Combine(配置目录(), "成本参数.json");
        }

        public static DpCostStoreData 默认数据()
        {
            return new DpCostStoreData();
        }

        public static DpCostStoreData 加载()
        {
            string s提示;
            return 加载(out s提示);
        }

        // 加载配置；主文件损坏时自动尝试 .bak 恢复，并通过 s提示 告诉界面是否需要提醒用户。
        public static DpCostStoreData 加载(out string s提示)
        {
            s提示 = "";
            lock (o锁)
            {
                尝试迁移旧配置();
                string s路径 = 参数路径();
                if (!File.Exists(s路径))
                {
                    b主文件损坏未恢复 = false;
                    DpCostStoreData o新 = 默认数据();
                    保存_无锁(o新);
                    return o新;
                }
                try
                {
                    string s文本 = File.ReadAllText(s路径, Encoding.UTF8);
                    if (s文本.Trim().Length == 0) throw new InvalidDataException("参数文件为空");
                    Dictionary<string, object> d = DpJson.对象(DpJson.解析(s文本));
                    DpCostStoreData o数据 = 从字典(d);
                    b主文件损坏未恢复 = false;
                    return o数据;
                }
                catch (Exception ex)
                {
                    DpCostLog.写("读取成本参数失败：" + ex.Message);
                    try { File.Copy(s路径, s路径 + ".bad", true); } catch { }
                }

                // 主文件损坏：先尝试从 .bak 恢复，恢复成功后直接把主文件写回（不轮换 .bak）。
                string s备份 = s路径 + ".bak";
                if (File.Exists(s备份))
                {
                    try
                    {
                        string s备文 = File.ReadAllText(s备份, Encoding.UTF8);
                        if (s备文.Trim().Length == 0) throw new InvalidDataException("备份参数文件为空");
                        Dictionary<string, object> d备 = DpJson.对象(DpJson.解析(s备文));
                        DpCostStoreData o备 = 从字典(d备);
                        bool b写回 = false;
                        try
                        {
                            写参数文件(s路径, DpJson.序列化(转字典(o备)), false);
                            b写回 = true;
                        }
                        catch (Exception ex写)
                        {
                            DpCostLog.写("从 .bak 恢复后写回主配置失败：" + ex写.Message);
                        }
                        b主文件损坏未恢复 = !b写回;
                        s提示 = "主配置文件损坏，已自动从备份 .bak 恢复（原文件另存为 .bad）";
                        DpCostLog.写(s提示);
                        return o备;
                    }
                    catch (Exception ex备)
                    {
                        DpCostLog.写("读取备份参数文件 .bak 也失败：" + ex备.Message);
                    }
                }

                // .bak 不可用：保留 .bak 不被覆盖，本次回退默认参数并提醒用户。
                b主文件损坏未恢复 = true;
                s提示 = "主配置文件损坏且备份不可用，已恢复默认参数（原文件另存为 .bad，.bak 已保留）";
                DpCostLog.写(s提示);
                return 默认数据();
            }
        }

        public static bool 试保存(DpCostStoreData o数据, out string s错误)
        {
            s错误 = "";
            lock (o锁)
            {
                try
                {
                    尝试迁移旧配置();
                    保存_无锁(o数据);
                    return true;
                }
                catch (Exception ex)
                {
                    s错误 = ex.Message;
                    DpCostLog.写("保存成本参数失败：" + ex.Message);
                    return false;
                }
            }
        }

        public static void 保存(DpCostStoreData o数据)
        {
            string s错误;
            试保存(o数据, out s错误);
        }

        // 导出/导入成本参数文件（用于备份、迁移到另一台电脑或另一个 Windows 用户）。
        public static bool 导出文件(string s路径, DpCostStoreData o数据, out string s错误)
        {
            s错误 = "";
            try
            {
                if (string.IsNullOrWhiteSpace(s路径)) { s错误 = "导出路径为空"; return false; }
                string s目录 = Path.GetDirectoryName(s路径);
                if (!string.IsNullOrEmpty(s目录) && !Directory.Exists(s目录)) Directory.CreateDirectory(s目录);
                string s临时 = s路径 + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(s临时, DpJson.序列化(转字典(o数据 ?? 默认数据())), new UTF8Encoding(false));
                try
                {
                    if (File.Exists(s路径))
                    {
                        try { File.Replace(s临时, s路径, null); }
                        catch
                        {
                            File.Copy(s临时, s路径, true);
                            File.Delete(s临时);
                        }
                    }
                    else File.Move(s临时, s路径);
                }
                finally
                {
                    if (File.Exists(s临时)) { try { File.Delete(s临时); } catch { } }
                }
                return true;
            }
            catch (Exception ex)
            {
                s错误 = ex.Message;
                DpCostLog.写("导出成本参数失败：" + ex.Message);
                return false;
            }
        }

        public static bool 导入文件(string s路径, out DpCostStoreData o数据, out string s错误)
        {
            o数据 = null;
            s错误 = "";
            try
            {
                if (string.IsNullOrWhiteSpace(s路径) || !File.Exists(s路径)) { s错误 = "找不到参数文件"; return false; }
                string s文本 = File.ReadAllText(s路径, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(s文本)) { s错误 = "参数文件为空"; return false; }
                Dictionary<string, object> d = DpJson.对象(DpJson.解析(s文本));
                if (!d.ContainsKey("材料库") && !d.ContainsKey("镀种库") && !d.ContainsKey("默认工艺")
                    && !d.ContainsKey("工序模板") && !d.ContainsKey("按图号")
                    && !d.ContainsKey("塑料材料库") && !d.ContainsKey("注塑默认"))
                {
                    s错误 = "不是 " + DpBrand.产品名 + " 的参数文件（缺少材料库/工艺参数等字段）";
                    return false;
                }
                o数据 = 从字典(d);
                return true;
            }
            catch (Exception ex)
            {
                s错误 = "解析失败：" + ex.Message;
                return false;
            }
        }

        static void 保存_无锁(DpCostStoreData o数据)
        {
            if (o数据 == null) o数据 = 默认数据();
            string s目录 = 配置目录();
            if (!Directory.Exists(s目录)) Directory.CreateDirectory(s目录);
            string s路径 = 参数路径();
            string s文本 = DpJson.序列化(转字典(o数据));
            bool b跳过备份 = b主文件损坏未恢复;
            写参数文件(s路径, s文本, !b跳过备份);
            b主文件损坏未恢复 = false;
        }

        // 原子写入主配置；b保留备份=true 时先把上一版主文件保留为 .bak。
        static void 写参数文件(string s路径, string s文本, bool b保留备份)
        {
            string s临时 = s路径 + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(s临时, s文本, new UTF8Encoding(false));
            try
            {
                if (File.Exists(s路径))
                {
                    // 正常保存前保留上一版 .bak，配置改坏时可直接把 .bak 当参数文件导入。
                    if (b保留备份) { try { File.Copy(s路径, s路径 + ".bak", true); } catch { } }
                    try { File.Replace(s临时, s路径, null); }
                    catch
                    {
                        File.Copy(s临时, s路径, true);
                        File.Delete(s临时);
                    }
                }
                else
                {
                    File.Move(s临时, s路径);
                }
            }
            finally
            {
                if (File.Exists(s临时)) { try { File.Delete(s临时); } catch { } }
            }
        }

        // ---- 序列化 ----

        static Dictionary<string, object> 转字典(DpCostStoreData o)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["i版本"] = 1;

            List<object> l材料 = new List<object>();
            if (o.a材料库 != null)
            {
                for (int i = 0; i < o.a材料库.Count; i++)
                {
                    DpCostMaterial m = o.a材料库[i];
                    if (m == null) continue;
                    Dictionary<string, object> dm = new Dictionary<string, object>();
                    dm["名称"] = m.s名称 ?? "";
                    dm["单价"] = m.n单价;
                    dm["密度"] = m.n密度;
                    dm["行情品种"] = m.s行情品种 ?? "";
                    List<object> l别名 = new List<object>();
                    if (m.a别名 != null)
                        for (int j = 0; j < m.a别名.Count; j++) l别名.Add(m.a别名[j] ?? "");
                    dm["别名"] = l别名;
                    l材料.Add(dm);
                }
            }
            d["材料库"] = l材料;

            List<object> l镀 = new List<object>();
            if (o.a镀种库 != null)
            {
                for (int i = 0; i < o.a镀种库.Count; i++)
                {
                    DpCostPlating p = o.a镀种库[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.s名称)) continue;
                    Dictionary<string, object> dp = new Dictionary<string, object>();
                    dp["名称"] = p.s名称 ?? "";
                    dp["行情品种"] = p.s行情品种 ?? "";
                    dp["密度"] = p.n密度;
                    dp["默认厚度"] = p.n默认厚度;
                    dp["加工费"] = p.n加工费;
                    dp["损耗系数"] = p.n损耗系数;
                    l镀.Add(dp);
                }
            }
            d["镀种库"] = l镀;

            DpCostDefaults g = o.o默认工艺 ?? DpCostCalc.默认工艺();
            Dictionary<string, object> dg = new Dictionary<string, object>();
            dg["总量"] = g.n总量;
            dg["料棒长度"] = g.n料棒长度;
            dg["料尾长度"] = g.n料尾长度;
            dg["损耗率"] = g.n损耗率;
            dg["废料系数"] = g.n废料系数;
            dg["速度"] = g.n速度;
            dg["工时价"] = g.n工时价;
            dg["每天时长"] = g.n每天时长;
            dg["刀宽"] = g.n刀宽;
            dg["电镀启用"] = g.b电镀启用;
            dg["电镀名称"] = g.s电镀名称 ?? "";
            dg["电镀方式"] = g.i电镀计价;
            dg["电镀单价"] = g.n电镀单价;
            dg["电镀最低消费"] = g.n电镀最低消费;
            dg["电镀挂具费"] = g.n电镀挂具费;
            d["默认工艺"] = dg;

            d["工序模板"] = 转工序列表(o.a工序模板);

            Dictionary<string, object> d映射 = new Dictionary<string, object>();
            if (o.d材质映射 != null)
                foreach (KeyValuePair<string, string> kv in o.d材质映射) d映射[kv.Key] = kv.Value ?? "";
            d["材质映射"] = d映射;

            Dictionary<string, object> d按图号 = new Dictionary<string, object>();
            if (o.d按图号 != null)
            {
                foreach (KeyValuePair<string, DpCostSaved> kv in o.d按图号)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value == null || kv.Value.为空()) continue;
                    d按图号[kv.Key] = 转保存项(kv.Value);
                }
            }
            d["按图号"] = d按图号;

            DpCostMarketCache c = o.o大盘价 ?? new DpCostMarketCache();
            Dictionary<string, object> dc = new Dictionary<string, object>();
            dc["抓取时间"] = c.s抓取时间 ?? "";
            dc["来源"] = c.s来源 ?? "长江有色";
            List<object> l报价 = new List<object>();
            if (c.a报价 != null)
            {
                for (int i = 0; i < c.a报价.Count; i++)
                {
                    DpCostMarketQuote q = c.a报价[i];
                    if (q == null || !q.b成功 || string.IsNullOrWhiteSpace(q.s品种) || q.n元每吨 <= 0) continue;
                    Dictionary<string, object> dq = new Dictionary<string, object>();
                    dq["品种"] = q.s品种 ?? "";
                    dq["市场"] = q.s市场 ?? "";
                    dq["备注"] = q.s备注 ?? "";
                    dq["原始单位"] = string.IsNullOrEmpty(q.s原始单位) ? "元/吨" : q.s原始单位;
                    dq["元每吨"] = q.n元每吨;
                    dq["行情时间"] = q.s行情时间 ?? "";
                    dq["来源"] = q.s来源 ?? "";
                    l报价.Add(dq);
                }
            }
            dc["报价"] = l报价;
            d["大盘价"] = dc;

            Dictionary<string, object> d走势 = new Dictionary<string, object>();
            if (o.d走势缓存 != null)
            {
                foreach (KeyValuePair<string, DpCostTrendSeries> kv in o.d走势缓存)
                {
                    DpCostTrendSeries s = kv.Value;
                    if (s == null || s.a点 == null || s.a点.Count == 0) continue;
                    string s键 = !string.IsNullOrWhiteSpace(kv.Key) ? kv.Key.Trim()
                        : (string.IsNullOrWhiteSpace(s.s代码) ? "" : s.s代码.Trim());
                    if (s键.Length == 0) continue;
                    Dictionary<string, object> ds = new Dictionary<string, object>();
                    ds["代码"] = string.IsNullOrEmpty(s.s代码) ? s键 : s.s代码;
                    ds["名称"] = s.s名称 ?? "";
                    ds["单位"] = string.IsNullOrEmpty(s.s单位) ? "元/吨" : s.s单位;
                    ds["品种"] = s.s品种 ?? "";
                    ds["抓取时间"] = s.s抓取时间 ?? "";
                    List<object> l点 = new List<object>();
                    int i起 = Math.Max(0, s.a点.Count - 60);
                    for (int i = i起; i < s.a点.Count; i++)
                    {
                        DpCostTrendPoint p = s.a点[i];
                        if (p == null || p.n收盘 <= 0) continue;
                        Dictionary<string, object> dp = new Dictionary<string, object>();
                        dp["日期"] = p.s日期 ?? "";
                        dp["收盘"] = p.n收盘;
                        l点.Add(dp);
                    }
                    if (l点.Count == 0) continue;
                    ds["点"] = l点;
                    d走势[s键] = ds;
                }
            }
            d["走势缓存"] = d走势;

            // ---- 注塑成本 ----
            List<object> l塑料 = new List<object>();
            if (o.a塑料材料库 != null)
            {
                for (int i = 0; i < o.a塑料材料库.Count; i++)
                {
                    DpInjectionMaterial m = o.a塑料材料库[i];
                    if (m == null || string.IsNullOrWhiteSpace(m.s名称)) continue;
                    Dictionary<string, object> dm = new Dictionary<string, object>();
                    dm["名称"] = m.s名称 ?? "";
                    dm["单价"] = m.n单价;
                    dm["密度"] = m.n密度;
                    dm["行情品种"] = m.s行情品种 ?? "";
                    List<object> l别名 = new List<object>();
                    if (m.a别名 != null)
                        for (int j = 0; j < m.a别名.Count; j++) l别名.Add(m.a别名[j] ?? "");
                    dm["别名"] = l别名;
                    l塑料.Add(dm);
                }
            }
            d["塑料材料库"] = l塑料;

            DpInjectionDefaults ig = o.o注塑默认 ?? DpInjectionCalc.默认注塑参数();
            Dictionary<string, object> dig = new Dictionary<string, object>();
            dig["总量"] = ig.n总量;
            dig["模穴数"] = ig.i模穴数;
            dig["型腔压力"] = ig.n型腔压力MPa;
            dig["安全系数"] = ig.n安全系数;
            dig["冷却系数"] = ig.n冷却系数;
            dig["辅助时间"] = ig.n辅助时间s;
            dig["损耗率"] = ig.n损耗率;
            dig["回用率"] = ig.n回用率;
            dig["回收系数"] = ig.n回收系数;
            dig["良率"] = ig.n良率;
            dig["模具费"] = ig.n模具费;
            dig["模具分摊数量"] = ig.n模具分摊数量;
            d["注塑默认"] = dig;

            List<object> l机台 = new List<object>();
            if (o.a注塑机台 != null)
            {
                for (int i = 0; i < o.a注塑机台.Count; i++)
                {
                    DpInjectionMachine mc = o.a注塑机台[i];
                    if (mc == null || mc.n吨位 <= 0) continue;
                    Dictionary<string, object> dmc = new Dictionary<string, object>();
                    dmc["吨位"] = mc.n吨位;
                    dmc["小时费率"] = mc.n小时费率;
                    l机台.Add(dmc);
                }
            }
            d["注塑机台"] = l机台;

            DpCostMarketCache pc = o.o塑料行情 ?? new DpCostMarketCache();
            Dictionary<string, object> dpc = new Dictionary<string, object>();
            dpc["抓取时间"] = pc.s抓取时间 ?? "";
            dpc["来源"] = string.IsNullOrEmpty(pc.s来源) ? DpPlasticMarket.来源名 : pc.s来源;
            List<object> l塑报价 = new List<object>();
            if (pc.a报价 != null)
            {
                for (int i = 0; i < pc.a报价.Count; i++)
                {
                    DpCostMarketQuote q = pc.a报价[i];
                    if (q == null || !q.b成功 || string.IsNullOrWhiteSpace(q.s品种) || q.n元每吨 <= 0) continue;
                    Dictionary<string, object> dq = new Dictionary<string, object>();
                    dq["品种"] = q.s品种 ?? "";
                    dq["元每吨"] = q.n元每吨;
                    dq["行情时间"] = q.s行情时间 ?? "";
                    dq["来源"] = q.s来源 ?? "";
                    l塑报价.Add(dq);
                }
            }
            dpc["报价"] = l塑报价;
            d["塑料行情"] = dpc;

            Dictionary<string, object> d注塑按图号 = new Dictionary<string, object>();
            if (o.d注塑按图号 != null)
            {
                foreach (KeyValuePair<string, DpInjectionSaved> kv in o.d注塑按图号)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value == null || kv.Value.为空()) continue;
                    d注塑按图号[kv.Key] = 转注塑保存项(kv.Value);
                }
            }
            d["注塑按图号"] = d注塑按图号;
            return d;
        }

        static List<object> 转工序列表(List<DpCostProcess> a)
        {
            List<object> l = new List<object>();
            if (a == null) return l;
            for (int i = 0; i < a.Count; i++)
            {
                DpCostProcess p = a[i];
                if (p == null) continue;
                Dictionary<string, object> dp = new Dictionary<string, object>();
                dp["名称"] = p.s名称 ?? "";
                dp["单价"] = p.n单价;
                l.Add(dp);
            }
            return l;
        }

        static Dictionary<string, object> 转保存项(DpCostSaved s)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(s.s材料)) d["材料"] = s.s材料;
            if (s.n材料单价 >= 0) d["单价"] = s.n材料单价;
            if (s.n直径 >= 0) d["直径"] = s.n直径;
            if (s.n直径档位 >= 0) d["直径档位"] = s.n直径档位;
            if (s.n零件长度 >= 0) d["零件长度"] = s.n零件长度;
            if (s.n刀宽 >= 0) d["刀宽"] = s.n刀宽;
            if (s.n净重 >= 0) d["净重"] = s.n净重;
            if (s.n总量 >= 0) d["总量"] = s.n总量;
            if (s.n料棒长度 >= 0) d["料棒长度"] = s.n料棒长度;
            if (s.n料尾长度 >= 0) d["料尾长度"] = s.n料尾长度;
            if (s.n损耗率 >= 0) d["损耗率"] = s.n损耗率;
            if (s.n废料系数 >= 0) d["废料系数"] = s.n废料系数;
            if (s.n速度 >= 0) d["速度"] = s.n速度;
            if (s.n工时价 >= 0) d["工时价"] = s.n工时价;
            if (s.n每天时长 >= 0) d["每天时长"] = s.n每天时长;
            if (s.a工序 != null) d["工序"] = 转工序列表(s.a工序);
            if (s.i电镀启用 >= 0) d["电镀启用"] = s.i电镀启用;
            if (!string.IsNullOrEmpty(s.s电镀名称)) d["电镀名称"] = s.s电镀名称;
            if (s.i电镀计价 >= 0) d["电镀方式"] = s.i电镀计价;
            if (s.n电镀单价 >= 0) d["电镀单价"] = s.n电镀单价;
            if (s.n电镀面积 >= 0) d["电镀面积"] = s.n电镀面积;
            if (s.n电镀最低消费 >= 0) d["电镀最低消费"] = s.n电镀最低消费;
            if (s.n电镀挂具费 >= 0) d["电镀挂具费"] = s.n电镀挂具费;
            if (s.i电镀用行情 >= 0) d["电镀用行情"] = s.i电镀用行情;
            if (s.n电镀厚度 >= 0) d["电镀厚度"] = s.n电镀厚度;
            if (s.n电镀加工费 >= 0) d["电镀加工费"] = s.n电镀加工费;
            if (s.n电镀损耗 >= 0) d["电镀损耗"] = s.n电镀损耗;
            return d;
        }

        static List<object> 转后处理列表(List<DpInjectionPostOp> a)
        {
            List<object> l = new List<object>();
            if (a == null) return l;
            for (int i = 0; i < a.Count; i++)
            {
                DpInjectionPostOp p = a[i];
                if (p == null) continue;
                Dictionary<string, object> dp = new Dictionary<string, object>();
                dp["名称"] = p.s名称 ?? "";
                dp["计价方式"] = p.i计价;
                dp["单价"] = p.n单价;
                dp["工时分钟"] = p.n工时分钟;
                l.Add(dp);
            }
            return l;
        }

        static Dictionary<string, object> 转注塑保存项(DpInjectionSaved s)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(s.s材料)) d["材料"] = s.s材料;
            if (s.n材料单价 >= 0) d["材料单价"] = s.n材料单价;
            if (s.i投影方向 >= -1) d["投影方向"] = s.i投影方向;
            if (s.i投影面积手动 >= 0) d["投影面积手动"] = s.i投影面积手动;
            if (s.n投影面积cm2 >= 0) d["投影面积"] = s.n投影面积cm2;
            if (s.i壁厚手动 >= 0) d["壁厚手动"] = s.i壁厚手动;
            if (s.n壁厚mm >= 0) d["壁厚"] = s.n壁厚mm;
            if (s.i模穴数 >= 0) d["模穴数"] = s.i模穴数;
            if (s.i周期手动 >= 0) d["周期手动"] = s.i周期手动;
            if (s.n周期s >= 0) d["周期"] = s.n周期s;
            if (s.n损耗率 >= 0) d["损耗率"] = s.n损耗率;
            if (s.n回用率 >= 0) d["回用率"] = s.n回用率;
            if (s.n回收系数 >= 0) d["回收系数"] = s.n回收系数;
            if (s.n良率 >= 0) d["良率"] = s.n良率;
            if (s.n总量 >= 0) d["总量"] = s.n总量;
            if (s.i机台自动 >= 0) d["机台自动"] = s.i机台自动;
            if (s.n机台吨位 >= 0) d["机台吨位"] = s.n机台吨位;
            if (s.n机台小时费率 >= 0) d["机台小时费率"] = s.n机台小时费率;
            if (s.a后处理 != null) d["后处理"] = 转后处理列表(s.a后处理);
            if (s.n模具费 >= 0) d["模具费"] = s.n模具费;
            if (s.n模具分摊数量 >= 0) d["模具分摊数量"] = s.n模具分摊数量;
            if (s.i电镀启用 >= 0) d["电镀启用"] = s.i电镀启用;
            if (!string.IsNullOrEmpty(s.s电镀名称)) d["电镀名称"] = s.s电镀名称;
            if (s.i电镀计价 >= 0) d["电镀方式"] = s.i电镀计价;
            if (s.n电镀单价 >= 0) d["电镀单价"] = s.n电镀单价;
            if (s.n电镀面积 >= 0) d["电镀面积"] = s.n电镀面积;
            if (s.i电镀面积手动 >= 0) d["电镀面积手动"] = s.i电镀面积手动;
            if (s.n电镀厚度 >= 0) d["电镀厚度"] = s.n电镀厚度;
            if (s.n电镀加工费 >= 0) d["电镀加工费"] = s.n电镀加工费;
            if (s.n电镀损耗 >= 0) d["电镀损耗"] = s.n电镀损耗;
            if (s.n电镀最低消费 >= 0) d["电镀最低消费"] = s.n电镀最低消费;
            if (s.n电镀挂具费 >= 0) d["电镀挂具费"] = s.n电镀挂具费;
            if (s.i电镀用行情 >= 0) d["电镀用行情"] = s.i电镀用行情;
            return d;
        }

        // ---- 反序列化 ----

        static DpCostStoreData 从字典(Dictionary<string, object> d)
        {
            DpCostStoreData o = new DpCostStoreData();
            o.a材料库 = new List<DpCostMaterial>();
            List<object> l材料 = DpJson.数组(取对象(d, "材料库"));
            for (int i = 0; i < l材料.Count; i++)
            {
                Dictionary<string, object> dm = DpJson.对象(l材料[i]);
                DpCostMaterial m = new DpCostMaterial();
                m.s名称 = 取串(dm, "名称", "");
                if (m.s名称.Length == 0) continue;
                m.n单价 = Math.Max(0, 取数(dm, "单价", 0));
                m.n密度 = Math.Max(0, 取数(dm, "密度", 0));
                m.a别名 = new List<string>();
                List<object> l别名 = DpJson.数组(取对象(dm, "别名"));
                for (int j = 0; j < l别名.Count; j++) m.a别名.Add((l别名[j] ?? "").ToString());
                m.s行情品种 = 取串(dm, "行情品种", "").Trim();
                if (m.s行情品种.Length == 0)
                    m.s行情品种 = DpCostCalc.默认行情品种(m.s名称, m.a别名);
                o.a材料库.Add(m);
            }
            if (o.a材料库.Count == 0) o.a材料库 = DpCostCalc.默认材料库();

            o.a镀种库 = new List<DpCostPlating>();
            List<object> l镀 = DpJson.数组(取对象(d, "镀种库"));
            for (int i = 0; i < l镀.Count; i++)
            {
                Dictionary<string, object> dp = DpJson.对象(l镀[i]);
                string s名 = 取串(dp, "名称", "").Trim();
                if (s名.Length == 0) continue;
                DpCostPlating p = new DpCostPlating();
                p.s名称 = s名;
                p.s行情品种 = 取串(dp, "行情品种", "").Trim();
                p.n密度 = Math.Max(0, 取数(dp, "密度", 0));
                p.n默认厚度 = Math.Max(0, 取数(dp, "默认厚度", 0));
                p.n加工费 = Math.Max(0, 取数(dp, "加工费", 0));
                p.n损耗系数 = Math.Max(0, 取数(dp, "损耗系数", 1));
                if (p.n损耗系数 <= 0) p.n损耗系数 = 1;
                o.a镀种库.Add(p);
            }
            if (o.a镀种库.Count == 0) o.a镀种库 = DpCostCalc.默认镀种库();

            o.o默认工艺 = DpCostCalc.默认工艺();
            if (d.ContainsKey("默认工艺"))
            {
                Dictionary<string, object> dg = DpJson.对象(d["默认工艺"]);
                if (dg.Count > 0)
                {
                    DpCostDefaults g0 = o.o默认工艺;
                    o.o默认工艺 = new DpCostDefaults();
                    o.o默认工艺.n总量 = 取数(dg, "总量", g0.n总量);
                    o.o默认工艺.n料棒长度 = 取数(dg, "料棒长度", g0.n料棒长度);
                    o.o默认工艺.n料尾长度 = 取数(dg, "料尾长度", g0.n料尾长度);
                    o.o默认工艺.n损耗率 = 取数(dg, "损耗率", g0.n损耗率);
                    o.o默认工艺.n废料系数 = 取数(dg, "废料系数", g0.n废料系数);
                    o.o默认工艺.n速度 = 取数(dg, "速度", g0.n速度);
                    o.o默认工艺.n工时价 = 取数(dg, "工时价", g0.n工时价);
                    o.o默认工艺.n每天时长 = 取数(dg, "每天时长", g0.n每天时长);
                    o.o默认工艺.n刀宽 = 取数(dg, "刀宽", g0.n刀宽);
                    o.o默认工艺.b电镀启用 = 取布尔(dg, "电镀启用", g0.b电镀启用);
                    o.o默认工艺.s电镀名称 = 取串(dg, "电镀名称", g0.s电镀名称);
                    o.o默认工艺.i电镀计价 = (int)Math.Round(取数(dg, "电镀方式", g0.i电镀计价));
                    if (o.o默认工艺.i电镀计价 < 0 || o.o默认工艺.i电镀计价 > 2) o.o默认工艺.i电镀计价 = 0;
                    o.o默认工艺.n电镀单价 = Math.Max(0, 取数(dg, "电镀单价", g0.n电镀单价));
                    o.o默认工艺.n电镀最低消费 = Math.Max(0, 取数(dg, "电镀最低消费", g0.n电镀最低消费));
                    o.o默认工艺.n电镀挂具费 = Math.Max(0, 取数(dg, "电镀挂具费", g0.n电镀挂具费));
                }
            }

            o.a工序模板 = new List<DpCostProcess>();
            List<object> l工序 = DpJson.数组(取对象(d, "工序模板"));
            for (int i = 0; i < l工序.Count; i++)
            {
                Dictionary<string, object> dp = DpJson.对象(l工序[i]);
                DpCostProcess p = new DpCostProcess();
                p.s名称 = 取串(dp, "名称", "");
                p.n单价 = Math.Max(0, 取数(dp, "单价", 0));
                if (p.s名称.Length == 0 && p.n单价 == 0) continue;
                o.a工序模板.Add(p);
            }
            if (o.a工序模板.Count == 0) o.a工序模板 = DpCostCalc.默认工序模板();

            o.d材质映射 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (d.ContainsKey("材质映射"))
            {
                Dictionary<string, object> d映 = DpJson.对象(d["材质映射"]);
                foreach (KeyValuePair<string, object> kv in d映)
                    o.d材质映射[kv.Key] = (kv.Value ?? "").ToString();
            }

            o.d按图号 = new Dictionary<string, DpCostSaved>(StringComparer.OrdinalIgnoreCase);
            if (d.ContainsKey("按图号"))
            {
                Dictionary<string, object> d按 = DpJson.对象(d["按图号"]);
                foreach (KeyValuePair<string, object> kv in d按)
                {
                    Dictionary<string, object> ds = DpJson.对象(kv.Value);
                    if (ds.Count == 0) continue;
                    o.d按图号[kv.Key] = 读保存项(ds);
                }
            }

            o.o大盘价 = new DpCostMarketCache();
            if (d.ContainsKey("大盘价"))
            {
                Dictionary<string, object> dc = DpJson.对象(d["大盘价"]);
                o.o大盘价.s抓取时间 = 取串(dc, "抓取时间", "");
                o.o大盘价.s来源 = 取串(dc, "来源", "长江有色");
                List<object> l报价 = DpJson.数组(取对象(dc, "报价"));
                for (int i = 0; i < l报价.Count; i++)
                {
                    Dictionary<string, object> dq = DpJson.对象(l报价[i]);
                    string s品种 = 取串(dq, "品种", "").Trim();
                    double n元每吨 = 取数(dq, "元每吨", 0);
                    if (s品种.Length == 0 || n元每吨 <= 0) continue;
                    DpCostMarketQuote q = new DpCostMarketQuote();
                    q.b成功 = true;
                    q.s品种 = s品种;
                    q.s市场 = 取串(dq, "市场", "").Trim();
                    string s原始 = 取串(dq, "原始单位", "").Trim();
                    if (s原始.Length == 0)
                    {
                        // 旧版解析把 元/克 当 元/吨 存；黄金 99 报价 789 元/克 会被存成 789，迁移时补正。
                        if (s品种.IndexOf("金") >= 0 && n元每吨 < 10000)
                        {
                            n元每吨 = n元每吨 * 1000000.0;
                            s原始 = "元/克";
                        }
                        else s原始 = "元/吨";
                    }
                    q.s备注 = 取串(dq, "备注", "").Trim();
                    q.s原始单位 = s原始;
                    q.n元每吨 = n元每吨;
                    q.s行情时间 = 取串(dq, "行情时间", "");
                    q.s抓取时间 = o.o大盘价.s抓取时间;
                    q.s来源 = 取串(dq, "来源", o.o大盘价.s来源);
                    if (string.IsNullOrWhiteSpace(q.s来源)) q.s来源 = "长江有色";
                    o.o大盘价.a报价.Add(q);
                }
            }

            o.d走势缓存 = new Dictionary<string, DpCostTrendSeries>(StringComparer.OrdinalIgnoreCase);
            if (d.ContainsKey("走势缓存"))
            {
                Dictionary<string, object> d走 = DpJson.对象(d["走势缓存"]);
                foreach (KeyValuePair<string, object> kv in d走)
                {
                    Dictionary<string, object> ds = DpJson.对象(kv.Value);
                    if (ds.Count == 0) continue;
                    string s代码 = 取串(ds, "代码", kv.Key).Trim();
                    if (s代码.Length == 0) s代码 = (kv.Key ?? "").Trim();
                    if (s代码.Length == 0) continue;
                    DpCostTrendSeries s = new DpCostTrendSeries();
                    s.s代码 = s代码;
                    s.s名称 = 取串(ds, "名称", "").Trim();
                    s.s单位 = 取串(ds, "单位", "元/吨").Trim();
                    if (s.s单位.Length == 0) s.s单位 = "元/吨";
                    s.s品种 = 取串(ds, "品种", "").Trim();
                    s.s抓取时间 = 取串(ds, "抓取时间", "").Trim();
                    List<object> l点 = DpJson.数组(取对象(ds, "点"));
                    for (int i = 0; i < l点.Count; i++)
                    {
                        Dictionary<string, object> dp = DpJson.对象(l点[i]);
                        string s日期 = 取串(dp, "日期", "").Trim();
                        double n收盘 = 取数(dp, "收盘", 0);
                        if (s日期.Length == 0 || n收盘 <= 0) continue;
                        s.a点.Add(new DpCostTrendPoint { s日期 = s日期, n收盘 = n收盘 });
                    }
                    if (s.a点.Count > 60) s.a点.RemoveRange(0, s.a点.Count - 60);
                    if (s.a点.Count > 0)
                    {
                        s.b成功 = true;
                        o.d走势缓存[s代码] = s;
                    }
                }
            }

            // ---- 注塑成本 ----
            o.a塑料材料库 = new List<DpInjectionMaterial>();
            List<object> l塑料 = DpJson.数组(取对象(d, "塑料材料库"));
            for (int i = 0; i < l塑料.Count; i++)
            {
                Dictionary<string, object> dm = DpJson.对象(l塑料[i]);
                DpInjectionMaterial m = new DpInjectionMaterial();
                m.s名称 = 取串(dm, "名称", "").Trim();
                if (m.s名称.Length == 0) continue;
                m.n单价 = Math.Max(0, 取数(dm, "单价", 0));
                m.n密度 = Math.Max(0, 取数(dm, "密度", 0));
                m.a别名 = new List<string>();
                List<object> l别名 = DpJson.数组(取对象(dm, "别名"));
                for (int j = 0; j < l别名.Count; j++) m.a别名.Add((l别名[j] ?? "").ToString());
                m.s行情品种 = 取串(dm, "行情品种", "").Trim();
                if (!dm.ContainsKey("行情品种"))
                    m.s行情品种 = DpInjectionCalc.默认塑料行情品种(m.s名称, m.a别名);
                o.a塑料材料库.Add(m);
            }
            if (o.a塑料材料库.Count == 0) o.a塑料材料库 = DpInjectionCalc.默认塑料材料库();
            else if (DpInjectionCalc.找材料(o.a塑料材料库, "PPS") == null)
            {
                // 2.1.5 起默认库新增 PPS：已有配置加载时补一条默认 PPS，不覆盖用户已改材料。
                List<DpInjectionMaterial> l默认塑料 = DpInjectionCalc.默认塑料材料库();
                DpInjectionMaterial pps默认 = DpInjectionCalc.找材料(l默认塑料, "PPS");
                if (pps默认 != null) o.a塑料材料库.Add(pps默认);
            }

            o.o注塑默认 = DpInjectionCalc.默认注塑参数();
            if (d.ContainsKey("注塑默认"))
            {
                Dictionary<string, object> dig = DpJson.对象(d["注塑默认"]);
                if (dig.Count > 0)
                {
                    DpInjectionDefaults g0 = o.o注塑默认;
                    o.o注塑默认 = new DpInjectionDefaults();
                    o.o注塑默认.n总量 = Math.Max(0, 取数(dig, "总量", g0.n总量));
                    o.o注塑默认.i模穴数 = Math.Max(1, (int)Math.Round(取数(dig, "模穴数", g0.i模穴数)));
                    o.o注塑默认.n型腔压力MPa = Math.Max(0, 取数(dig, "型腔压力", g0.n型腔压力MPa));
                    o.o注塑默认.n安全系数 = Math.Max(0, 取数(dig, "安全系数", g0.n安全系数));
                    o.o注塑默认.n冷却系数 = Math.Max(0, 取数(dig, "冷却系数", g0.n冷却系数));
                    o.o注塑默认.n辅助时间s = Math.Max(0, 取数(dig, "辅助时间", g0.n辅助时间s));
                    o.o注塑默认.n损耗率 = 取数(dig, "损耗率", g0.n损耗率);
                    o.o注塑默认.n回用率 = 取数(dig, "回用率", g0.n回用率);
                    o.o注塑默认.n回收系数 = 取数(dig, "回收系数", g0.n回收系数);
                    o.o注塑默认.n良率 = 取数(dig, "良率", g0.n良率);
                    o.o注塑默认.n模具费 = Math.Max(0, 取数(dig, "模具费", g0.n模具费));
                    o.o注塑默认.n模具分摊数量 = Math.Max(0, 取数(dig, "模具分摊数量", g0.n模具分摊数量));
                }
            }

            o.a注塑机台 = new List<DpInjectionMachine>();
            List<object> l机台 = DpJson.数组(取对象(d, "注塑机台"));
            for (int i = 0; i < l机台.Count; i++)
            {
                Dictionary<string, object> dmc = DpJson.对象(l机台[i]);
                DpInjectionMachine mc = new DpInjectionMachine();
                mc.n吨位 = 取数(dmc, "吨位", 0);
                mc.n小时费率 = Math.Max(0, 取数(dmc, "小时费率", 0));
                if (mc.n吨位 <= 0) continue;
                o.a注塑机台.Add(mc);
            }
            if (o.a注塑机台.Count == 0) o.a注塑机台 = DpInjectionCalc.默认机台表();
            o.a注塑机台.Sort(delegate(DpInjectionMachine a, DpInjectionMachine b) { return a.n吨位.CompareTo(b.n吨位); });

            o.o塑料行情 = new DpCostMarketCache();
            o.o塑料行情.s来源 = DpPlasticMarket.来源名;
            if (d.ContainsKey("塑料行情"))
            {
                Dictionary<string, object> dpc = DpJson.对象(d["塑料行情"]);
                o.o塑料行情.s抓取时间 = 取串(dpc, "抓取时间", "");
                o.o塑料行情.s来源 = 取串(dpc, "来源", DpPlasticMarket.来源名);
                List<object> l塑报价 = DpJson.数组(取对象(dpc, "报价"));
                for (int i = 0; i < l塑报价.Count; i++)
                {
                    Dictionary<string, object> dq = DpJson.对象(l塑报价[i]);
                    string s品种 = 取串(dq, "品种", "").Trim();
                    double n元每吨 = 取数(dq, "元每吨", 0);
                    if (s品种.Length == 0 || n元每吨 <= 0) continue;
                    DpCostMarketQuote q = new DpCostMarketQuote();
                    q.b成功 = true;
                    q.s品种 = s品种;
                    q.s市场 = "基准价";
                    q.s原始单位 = "元/吨";
                    q.n元每吨 = n元每吨;
                    q.s行情时间 = 取串(dq, "行情时间", "");
                    q.s抓取时间 = o.o塑料行情.s抓取时间;
                    q.s来源 = 取串(dq, "来源", o.o塑料行情.s来源);
                    if (string.IsNullOrWhiteSpace(q.s来源)) q.s来源 = DpPlasticMarket.来源名;
                    o.o塑料行情.a报价.Add(q);
                }
            }

            o.d注塑按图号 = new Dictionary<string, DpInjectionSaved>(StringComparer.OrdinalIgnoreCase);
            if (d.ContainsKey("注塑按图号"))
            {
                Dictionary<string, object> d注 = DpJson.对象(d["注塑按图号"]);
                foreach (KeyValuePair<string, object> kv in d注)
                {
                    Dictionary<string, object> ds = DpJson.对象(kv.Value);
                    if (ds.Count == 0) continue;
                    o.d注塑按图号[kv.Key] = 读注塑保存项(ds);
                }
            }
            return o;
        }

        static object 取对象(Dictionary<string, object> d, string s键)
        {
            if (d == null || !d.ContainsKey(s键)) return null;
            return d[s键];
        }

        static string 取串(Dictionary<string, object> d, string s键, string s缺省)
        {
            if (d == null || !d.ContainsKey(s键) || d[s键] == null) return s缺省;
            return Convert.ToString(d[s键], CultureInfo.InvariantCulture);
        }

        static double 取数(Dictionary<string, object> d, string s键, double n缺省)
        {
            if (d == null || !d.ContainsKey(s键) || d[s键] == null) return n缺省;
            try { return Convert.ToDouble(d[s键], CultureInfo.InvariantCulture); }
            catch { return n缺省; }
        }

        static bool 取布尔(Dictionary<string, object> d, string s键, bool b缺省)
        {
            if (d == null || !d.ContainsKey(s键) || d[s键] == null) return b缺省;
            object v = d[s键];
            if (v is bool) return (bool)v;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim().ToLowerInvariant();
            if (s == "true" || s == "1") return true;
            if (s == "false" || s == "0") return false;
            return b缺省;
        }

        static DpCostSaved 读保存项(Dictionary<string, object> d)
        {
            DpCostSaved s = new DpCostSaved();
            s.s材料 = 取串(d, "材料", "");
            s.n材料单价 = 取数(d, "单价", -1);
            s.n直径 = 取数(d, "直径", -1);
            s.n直径档位 = (int)Math.Round(取数(d, "直径档位", -1));
            if (s.n直径档位 != 1 && s.n直径档位 != 2 && s.n直径档位 != 3) s.n直径档位 = -1;
            s.n零件长度 = 取数(d, "零件长度", -1);
            s.n刀宽 = 取数(d, "刀宽", -1);
            s.n净重 = 取数(d, "净重", -1);
            s.n总量 = 取数(d, "总量", -1);
            s.n料棒长度 = 取数(d, "料棒长度", -1);
            s.n料尾长度 = 取数(d, "料尾长度", -1);
            s.n损耗率 = 取数(d, "损耗率", -1);
            s.n废料系数 = 取数(d, "废料系数", -1);
            s.n速度 = 取数(d, "速度", -1);
            s.n工时价 = 取数(d, "工时价", -1);
            s.n每天时长 = 取数(d, "每天时长", -1);
            if (d.ContainsKey("工序"))
            {
                List<object> l = DpJson.数组(d["工序"]);
                s.a工序 = new List<DpCostProcess>();
                for (int i = 0; i < l.Count; i++)
                {
                    Dictionary<string, object> dp = DpJson.对象(l[i]);
                    DpCostProcess p = new DpCostProcess();
                    p.s名称 = 取串(dp, "名称", "");
                    p.n单价 = 取数(dp, "单价", 0);
                    s.a工序.Add(p);
                }
            }
            s.i电镀启用 = (int)Math.Round(取数(d, "电镀启用", -1));
            if (s.i电镀启用 != 0 && s.i电镀启用 != 1) s.i电镀启用 = -1;
            s.s电镀名称 = 取串(d, "电镀名称", "");
            s.i电镀计价 = (int)Math.Round(取数(d, "电镀方式", -1));
            if (s.i电镀计价 < 0 || s.i电镀计价 > 2) s.i电镀计价 = -1;
            s.n电镀单价 = 取数(d, "电镀单价", -1);
            s.n电镀面积 = 取数(d, "电镀面积", -1);
            s.n电镀最低消费 = 取数(d, "电镀最低消费", -1);
            s.n电镀挂具费 = 取数(d, "电镀挂具费", -1);
            s.i电镀用行情 = (int)Math.Round(取数(d, "电镀用行情", -1));
            if (s.i电镀用行情 != 0 && s.i电镀用行情 != 1) s.i电镀用行情 = -1;
            s.n电镀厚度 = 取数(d, "电镀厚度", -1);
            s.n电镀加工费 = 取数(d, "电镀加工费", -1);
            s.n电镀损耗 = 取数(d, "电镀损耗", -1);
            return s;
        }

        static DpInjectionSaved 读注塑保存项(Dictionary<string, object> d)
        {
            DpInjectionSaved s = new DpInjectionSaved();
            s.s材料 = 取串(d, "材料", "");
            s.n材料单价 = 取数(d, "材料单价", -1);
            s.i投影方向 = (int)Math.Round(取数(d, "投影方向", -2));
            if (s.i投影方向 < -1 || s.i投影方向 > 2) s.i投影方向 = -2;
            s.i投影面积手动 = (int)Math.Round(取数(d, "投影面积手动", -1));
            if (s.i投影面积手动 != 0 && s.i投影面积手动 != 1) s.i投影面积手动 = -1;
            s.n投影面积cm2 = 取数(d, "投影面积", -1);
            s.i壁厚手动 = (int)Math.Round(取数(d, "壁厚手动", -1));
            if (s.i壁厚手动 != 0 && s.i壁厚手动 != 1) s.i壁厚手动 = -1;
            s.n壁厚mm = 取数(d, "壁厚", -1);
            s.i模穴数 = (int)Math.Round(取数(d, "模穴数", -1));
            s.i周期手动 = (int)Math.Round(取数(d, "周期手动", -1));
            if (s.i周期手动 != 0 && s.i周期手动 != 1) s.i周期手动 = -1;
            s.n周期s = 取数(d, "周期", -1);
            s.n损耗率 = 取数(d, "损耗率", -1);
            s.n回用率 = 取数(d, "回用率", -1);
            s.n回收系数 = 取数(d, "回收系数", -1);
            s.n良率 = 取数(d, "良率", -1);
            s.n总量 = 取数(d, "总量", -1);
            s.i机台自动 = (int)Math.Round(取数(d, "机台自动", -1));
            if (s.i机台自动 != 0 && s.i机台自动 != 1) s.i机台自动 = -1;
            s.n机台吨位 = 取数(d, "机台吨位", -1);
            s.n机台小时费率 = 取数(d, "机台小时费率", -1);
            if (d.ContainsKey("后处理"))
            {
                List<object> l = DpJson.数组(d["后处理"]);
                s.a后处理 = new List<DpInjectionPostOp>();
                for (int i = 0; i < l.Count; i++)
                {
                    Dictionary<string, object> dp = DpJson.对象(l[i]);
                    DpInjectionPostOp p = new DpInjectionPostOp();
                    p.s名称 = 取串(dp, "名称", "");
                    p.i计价 = (int)Math.Round(取数(dp, "计价方式", 0));
                    if (p.i计价 < 0 || p.i计价 > 1) p.i计价 = 0;
                    p.n单价 = 取数(dp, "单价", 0);
                    p.n工时分钟 = 取数(dp, "工时分钟", 0);
                    s.a后处理.Add(p);
                }
            }
            s.n模具费 = 取数(d, "模具费", -1);
            s.n模具分摊数量 = 取数(d, "模具分摊数量", -1);
            s.i电镀启用 = (int)Math.Round(取数(d, "电镀启用", -1));
            if (s.i电镀启用 != 0 && s.i电镀启用 != 1) s.i电镀启用 = -1;
            s.s电镀名称 = 取串(d, "电镀名称", "");
            s.i电镀计价 = (int)Math.Round(取数(d, "电镀方式", -1));
            if (s.i电镀计价 < 0 || s.i电镀计价 > 2) s.i电镀计价 = -1;
            s.n电镀单价 = 取数(d, "电镀单价", -1);
            s.n电镀面积 = 取数(d, "电镀面积", -1);
            s.i电镀面积手动 = (int)Math.Round(取数(d, "电镀面积手动", -1));
            if (s.i电镀面积手动 != 0 && s.i电镀面积手动 != 1) s.i电镀面积手动 = -1;
            s.n电镀厚度 = 取数(d, "电镀厚度", -1);
            s.n电镀加工费 = 取数(d, "电镀加工费", -1);
            s.n电镀损耗 = 取数(d, "电镀损耗", -1);
            s.n电镀最低消费 = 取数(d, "电镀最低消费", -1);
            s.n电镀挂具费 = 取数(d, "电镀挂具费", -1);
            s.i电镀用行情 = (int)Math.Round(取数(d, "电镀用行情", -1));
            if (s.i电镀用行情 != 0 && s.i电镀用行情 != 1) s.i电镀用行情 = -1;
            return s;
        }

        // ---- 业务辅助 ----

        public static DpCostMaterial 匹配材质(DpCostStoreData o数据, string s材质名)
        {
            if (o数据 == null || string.IsNullOrWhiteSpace(s材质名)) return null;
            string s归一 = DpCostCalc.归一(s材质名);
            if (s归一.Length > 0 && o数据.d材质映射 != null && o数据.d材质映射.ContainsKey(s归一))
            {
                DpCostMaterial m = DpCostCalc.找材料(o数据.a材料库, o数据.d材质映射[s归一]);
                if (m != null) return m;
            }
            return DpCostCalc.匹配材料(o数据.a材料库, s材质名);
        }

        public static void 记住材质映射(DpCostStoreData o数据, string s材质名, string s材料名)
        {
            if (o数据 == null || string.IsNullOrWhiteSpace(s材质名) || string.IsNullOrWhiteSpace(s材料名)) return;
            string s归一 = DpCostCalc.归一(s材质名);
            if (s归一.Length == 0) return;
            if (o数据.d材质映射 == null) o数据.d材质映射 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            o数据.d材质映射[s归一] = s材料名;
        }

        public static DpCostSaved 取按图号(DpCostStoreData o数据, string s键)
        {
            if (o数据 == null || string.IsNullOrEmpty(s键) || o数据.d按图号 == null) return null;
            DpCostSaved s;
            if (o数据.d按图号.TryGetValue(s键, out s)) return s;
            return null;
        }

        public static void 存按图号(DpCostStoreData o数据, string s键, DpCostSaved o保存)
        {
            if (o数据 == null || string.IsNullOrEmpty(s键)) return;
            if (o数据.d按图号 == null) o数据.d按图号 = new Dictionary<string, DpCostSaved>(StringComparer.OrdinalIgnoreCase);
            if (o保存 == null || o保存.为空()) o数据.d按图号.Remove(s键);
            else o数据.d按图号[s键] = o保存;
        }

        public static void 清除按图号(DpCostStoreData o数据, string s键)
        {
            存按图号(o数据, s键, null);
        }

        public static DpInjectionSaved 取注塑按图号(DpCostStoreData o数据, string s键)
        {
            if (o数据 == null || string.IsNullOrEmpty(s键) || o数据.d注塑按图号 == null) return null;
            DpInjectionSaved s;
            if (o数据.d注塑按图号.TryGetValue(s键, out s)) return s;
            return null;
        }

        public static void 存注塑按图号(DpCostStoreData o数据, string s键, DpInjectionSaved o保存)
        {
            if (o数据 == null || string.IsNullOrEmpty(s键)) return;
            if (o数据.d注塑按图号 == null) o数据.d注塑按图号 = new Dictionary<string, DpInjectionSaved>(StringComparer.OrdinalIgnoreCase);
            if (o保存 == null || o保存.为空()) o数据.d注塑按图号.Remove(s键);
            else o数据.d注塑按图号[s键] = o保存;
        }

        public static void 清除注塑按图号(DpCostStoreData o数据, string s键)
        {
            存注塑按图号(o数据, s键, null);
        }

        // 恢复材料库、默认工艺、工序模板为模板值；不动材质映射、按图号记忆和大盘价缓存。
        public static void 恢复模板(DpCostStoreData o数据)
        {
            if (o数据 == null) return;
            o数据.a材料库 = DpCostCalc.默认材料库();
            o数据.a镀种库 = DpCostCalc.默认镀种库();
            o数据.o默认工艺 = DpCostCalc.默认工艺();
            o数据.a工序模板 = DpCostCalc.默认工序模板();
        }
    }
}