using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DpCostSw
{
    // GitHub 批次 Release 里的单个资产文件。
    public class DpReleaseAsset
    {
        public string 名称 = "";
        public string 下载地址 = "";
        public long 大小 = 0;
    }

    // 一个批次 Release（标签固定 release-YYYY.MM.DD.N）。
    public class DpReleaseInfo
    {
        public string 标签 = "";
        public string 批次 = "";
        public string 标题 = "";
        public string 版本 = "";
        public string 说明 = "";
        public string 页面地址 = "";
        public string 发布时间 = "";
        public List<DpReleaseAsset> 资产 = new List<DpReleaseAsset>();

        public DpReleaseAsset 查找资产(string 名称)
        {
            if (string.IsNullOrEmpty(名称) || 资产 == null) return null;
            for (int i = 0; i < 资产.Count; i++)
            {
                if (资产[i] != null && string.Equals(资产[i].名称, 名称, StringComparison.OrdinalIgnoreCase))
                    return 资产[i];
            }
            return null;
        }
    }

    public class DpUpdateCheckResult
    {
        public bool 成功 = false;
        public string 错误 = "";
        public string 当前版本 = "";
        public string 当前批次 = "";
        public DpReleaseInfo 最新发布 = null;
        public bool 有更新 = false;
    }

    public class DpUpdateDownloadResult
    {
        public bool 成功 = false;
        public string 错误 = "";
        public string 安装包路径 = "";
        public string 校验值 = "";
    }

    // 检查更新数据源接口：生产实现走 GitHub，烟测可替换为模拟实现。
    public interface Dp更新服务
    {
        DpUpdateCheckResult 检查更新(string 当前版本, string 当前批次);
        DpUpdateDownloadResult 下载安装包(DpReleaseInfo 发布, string 下载根目录, Action<string> 进度);
    }

    // 检查更新的纯逻辑：解析 GitHub Releases JSON、比较批次、提取校验值。
    public static class DpUpdateCore
    {
        public const string 仓库 = "HTcamou/HTSW-Toolbox";
        public const string 发布页面地址 = "https://github.com/HTcamou/HTSW-Toolbox/releases";
        public const string 发布接口地址 = "https://api.github.com/repos/HTcamou/HTSW-Toolbox/releases?per_page=100";
        public const string 安装包资产名 = "HTSWToolbox_Setup.exe";
        public const string 校验资产名 = "SHA256SUMS.txt";
        // 当前安装包对应的发布批次；以后每个批次发布前同步更新这里。
        public const string 当前批次 = "2026.12.29.6";

        static readonly Regex o批次 = new Regex(@"^(?:release-)?(\d{4})\.(\d{1,2})\.(\d{1,2})\.(\d+)$",
            RegexOptions.CultureInvariant);
        static readonly Regex o版本号 = new Regex(@"(\d+\.\d+\.\d+(?:\.\d+)?)",
            RegexOptions.CultureInvariant);
        static readonly Regex o校验行 = new Regex(@"^([0-9a-fA-F]{64})\s+\*?(.+)$|^(.+?)\s+([0-9a-fA-F]{64})$",
            RegexOptions.CultureInvariant);

        public static string 下载根目录()
        {
            string s环境 = Environment.GetEnvironmentVariable("DPCOST_UPDATE_DIR");
            if (!string.IsNullOrWhiteSpace(s环境)) return s环境;
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                DpBrand.配置目录名, "更新");
        }

        // 接受 release-YYYY.MM.DD.N 或 YYYY.MM.DD.N，返回规范化批次；不是合法批次返回空。
        public static string 解析批次(string 标签或批次)
        {
            if (string.IsNullOrWhiteSpace(标签或批次)) return "";
            Match m = o批次.Match(标签或批次.Trim());
            if (!m.Success) return "";
            int i年, i月, i日, i序;
            if (!int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out i年)) return "";
            if (!int.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out i月)) return "";
            if (!int.TryParse(m.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out i日)) return "";
            if (!int.TryParse(m.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out i序)) return "";
            if (i年 < 2000 || i月 < 1 || i月 > 12 || i日 < 1 || i日 > 31 || i序 < 1) return "";
            return i年.ToString("0000", CultureInfo.InvariantCulture) + "."
                + i月.ToString("00", CultureInfo.InvariantCulture) + "."
                + i日.ToString("00", CultureInfo.InvariantCulture) + "."
                + i序.ToString(CultureInfo.InvariantCulture);
        }

        // 批次先后比较：日期逐段按数值，同日序号按数值（10 排在 9 后）。
        public static int 比较批次(string 左, string 右)
        {
            int[] a = 拆批次(左);
            int[] b = 拆批次(右);
            if (a == null && b == null) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            for (int i = 0; i < 4; i++)
            {
                if (a[i] < b[i]) return -1;
                if (a[i] > b[i]) return 1;
            }
            return 0;
        }

        static int[] 拆批次(string 文本)
        {
            string s = 解析批次(文本);
            if (s.Length == 0) return null;
            string[] a = s.Split('.');
            if (a.Length != 4) return null;
            int[] r = new int[4];
            for (int i = 0; i < 4; i++)
            {
                if (!int.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out r[i])) return null;
            }
            return r;
        }

        public static string 解析版本号(string 文本)
        {
            if (string.IsNullOrEmpty(文本)) return "";
            Match m = o版本号.Match(文本);
            return m.Success ? m.Groups[1].Value : "";
        }

        // 解析 GitHub Releases API 返回的 JSON 数组；只保留非草稿、非预发布且标签符合批次规则的 Release。
        public static List<DpReleaseInfo> 解析发布列表(string json)
        {
            List<DpReleaseInfo> l结果 = new List<DpReleaseInfo>();
            object o根 = DpJson.解析(json);
            List<object> l项 = DpJson.数组(o根);
            for (int i = 0; i < l项.Count; i++)
            {
                Dictionary<string, object> o = o根是对象(o根, l项[i]);
                if (o == null) continue;
                if (DpJson.布尔(o, "draft") || DpJson.布尔(o, "prerelease")) continue;
                string s标签 = DpJson.字符串(o, "tag_name");
                string s批次 = 解析批次(s标签);
                if (s批次.Length == 0) continue;

                DpReleaseInfo 发布 = new DpReleaseInfo();
                发布.标签 = s标签;
                发布.批次 = s批次;
                发布.标题 = DpJson.字符串(o, "name");
                if (string.IsNullOrWhiteSpace(发布.标题)) 发布.标题 = s标签;
                发布.说明 = DpJson.字符串(o, "body");
                发布.页面地址 = DpJson.字符串(o, "html_url");
                发布.发布时间 = DpJson.字符串(o, "published_at");
                if (发布.发布时间.Length == 0) 发布.发布时间 = DpJson.字符串(o, "created_at");
                发布.版本 = 解析版本号(发布.标题);
                if (发布.版本.Length == 0) 发布.版本 = 解析版本号(发布.说明);

                List<object> l资产 = DpJson.数组(o.ContainsKey("assets") ? o["assets"] : null);
                for (int k = 0; k < l资产.Count; k++)
                {
                    Dictionary<string, object> o资 = l资产[k] as Dictionary<string, object>;
                    if (o资 == null) continue;
                    DpReleaseAsset 资 = new DpReleaseAsset();
                    资.名称 = DpJson.字符串(o资, "name");
                    资.下载地址 = DpJson.字符串(o资, "browser_download_url");
                    if (o资.ContainsKey("size") && o资["size"] != null)
                    {
                        try { 资.大小 = Convert.ToInt64(o资["size"], CultureInfo.InvariantCulture); }
                        catch { 资.大小 = 0; }
                    }
                    if (资.名称.Length > 0) 发布.资产.Add(资);
                }
                l结果.Add(发布);
            }
            return l结果;
        }

        static Dictionary<string, object> o根是对象(object o根, object 项)
        {
            // 列表元素的字典直接返回；保留辅助方法便于将来兼容不同结构。
            return 项 as Dictionary<string, object>;
        }

        public static DpReleaseInfo 选择最新发布(List<DpReleaseInfo> l发布)
        {
            if (l发布 == null || l发布.Count == 0) return null;
            DpReleaseInfo 最新 = null;
            for (int i = 0; i < l发布.Count; i++)
            {
                DpReleaseInfo p = l发布[i];
                if (p == null || string.IsNullOrEmpty(p.批次)) continue;
                if (最新 == null || 比较批次(p.批次, 最新.批次) > 0) 最新 = p;
            }
            return 最新;
        }

        public static DpUpdateCheckResult 检查发布(string json, string 当前版本, string 当前批次)
        {
            DpUpdateCheckResult 结果 = new DpUpdateCheckResult();
            结果.当前版本 = 当前版本 ?? "";
            结果.当前批次 = 当前批次 ?? "";
            try
            {
                List<DpReleaseInfo> l发布 = 解析发布列表(json);
                结果.最新发布 = 选择最新发布(l发布);
                if (结果.最新发布 == null)
                {
                    结果.成功 = false;
                    结果.错误 = "仓库里还没有批次 Release（release-YYYY.MM.DD.N）。";
                    return 结果;
                }
                结果.成功 = true;
                结果.有更新 = 比较批次(结果.最新发布.批次, 结果.当前批次) > 0;
                return 结果;
            }
            catch (Exception ex)
            {
                结果.成功 = false;
                结果.错误 = "解析 Release 信息失败：" + ex.Message;
                return 结果;
            }
        }

        // 从 SHA256SUMS.txt 提取指定文件的 SHA256（支持 "name  hash" 与 "hash  name" 两种格式）。
        public static string 提取校验值(string 校验文本, string 文件名)
        {
            if (string.IsNullOrEmpty(校验文本) || string.IsNullOrEmpty(文件名)) return "";
            string[] a行 = 校验文本.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < a行.Length; i++)
            {
                string s行 = (a行[i] ?? "").Trim();
                if (s行.Length == 0) continue;
                Match m = o校验行.Match(s行);
                if (!m.Success) continue;
                string s哈希 = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[4].Value;
                string s名 = m.Groups[2].Success ? m.Groups[2].Value.Trim() : m.Groups[3].Value.Trim();
                s名 = s名.TrimStart('*').Trim();
                if (string.Equals(s名, 文件名, StringComparison.OrdinalIgnoreCase))
                    return s哈希.ToUpperInvariant();
            }
            return "";
        }

        public static string 摘要文本(DpReleaseInfo 发布)
        {
            if (发布 == null) return "";
            string s = 发布.标题 ?? "";
            if (!string.IsNullOrWhiteSpace(发布.说明))
            {
                s += "\r\n\r\n" + 发布.说明.Trim();
            }
            return s.Trim();
        }

        // 当前宿主进程是否在运行（插件运行在 SLDWORKS.exe 内，下载完成后需等它退出再安装）。
        public static bool 宿主在运行()
        {
            try
            {
                Process[] a进程 = Process.GetProcessesByName("SLDWORKS");
                if (a进程 == null) return false;
                bool b在 = a进程.Length > 0;
                for (int i = 0; i < a进程.Length; i++)
                {
                    try { a进程[i].Dispose(); } catch { }
                }
                return b在;
            }
            catch { return false; }
        }

        public static void 启动安装程序(string 安装包路径)
        {
            if (string.IsNullOrWhiteSpace(安装包路径) || !File.Exists(安装包路径))
                throw new InvalidOperationException("安装包不存在：" + (安装包路径 ?? ""));
            ProcessStartInfo o启动 = new ProcessStartInfo(安装包路径);
            o启动.Arguments = "-Yes";
            o启动.UseShellExecute = true;
            o启动.Verb = "RunAs";
            Process.Start(o启动);
        }

        // 生成独立 PowerShell 守护脚本内容：等待宿主 PID 退出后以管理员权限启动批次安装包；关闭更新窗写入取消文件则放弃安装。
        public static string 生成等待安装脚本(string 取消文件, string 日志文件)
        {
            return string.Join("\r\n", new string[]
            {
                "param([string]$SetupPath, [string]$CancelFile, [string]$LogFile, [int]$WaitPid)",
                "$ErrorActionPreference = 'SilentlyContinue'",
                "function Write-Log([string]$m) { try { Add-Content -LiteralPath $LogFile -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $m) -Encoding UTF8 } catch {} }",
                "Write-Log ('watcher started pid=' + $WaitPid)",
                "while (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue) {",
                "  if (Test-Path -LiteralPath $CancelFile) { Write-Log 'cancelled'; exit 0 }",
                "  Start-Sleep -Milliseconds 400",
                "}",
                "if (Test-Path -LiteralPath $CancelFile) { Write-Log 'cancelled'; exit 0 }",
                "Start-Sleep -Milliseconds 700",
                "try {",
                "  Start-Process -FilePath $SetupPath -ArgumentList '-Yes' -Verb RunAs",
                "  Write-Log ('installer started: ' + $SetupPath)",
                "} catch {",
                "  Write-Log ('installer failed: ' + $_.Exception.Message)",
                "}",
                ""
            });
        }

        // 下载校验后拉起独立隐藏 PowerShell 守护进程，返回取消文件路径；关闭更新窗时写入该文件取消自动安装。
        public static string 启动等待安装(string 安装包路径)
        {
            if (string.IsNullOrWhiteSpace(安装包路径) || !File.Exists(安装包路径))
                throw new InvalidOperationException("安装包不存在：" + (安装包路径 ?? ""));
            string s目录 = Path.Combine(下载根目录(), "等待安装");
            if (!Directory.Exists(s目录)) Directory.CreateDirectory(s目录);
            string s脚本 = Path.Combine(s目录, "等待关闭安装.ps1");
            string s取消 = Path.Combine(s目录, "等待关闭安装.cancel");
            string s日志 = Path.Combine(s目录, "等待关闭安装.log");
            try { if (File.Exists(s取消)) File.Delete(s取消); } catch { }
            File.WriteAllText(s脚本, 生成等待安装脚本(s取消, s日志), new UTF8Encoding(false));

            string s系统 = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string s程序 = Path.Combine(s系统, @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(s程序)) s程序 = "powershell.exe";
            ProcessStartInfo o启动 = new ProcessStartInfo(s程序);
            o启动.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \""
                + s脚本 + "\" -SetupPath \"" + 安装包路径 + "\" -CancelFile \"" + s取消
                + "\" -LogFile \"" + s日志 + "\" -WaitPid "
                + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
            o启动.UseShellExecute = false;
            o启动.CreateNoWindow = true;
            o启动.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(o启动);
            return s取消;
        }
    }

    // 生产实现：通过公开 GitHub API 读取 Release，下载安装包并按 SHA256SUMS.txt 校验。
    public class DpUpdateClient : Dp更新服务
    {
        public DpUpdateCheckResult 检查更新(string 当前版本, string 当前批次)
        {
            try
            {
                string sJson = 获取文本(DpUpdateCore.发布接口地址, 15000);
                return DpUpdateCore.检查发布(sJson, 当前版本, 当前批次);
            }
            catch (Exception ex)
            {
                DpUpdateCheckResult 结果 = new DpUpdateCheckResult();
                结果.成功 = false;
                结果.当前版本 = 当前版本 ?? "";
                结果.当前批次 = 当前批次 ?? "";
                结果.错误 = 友好错误(ex);
                return 结果;
            }
        }

        public DpUpdateDownloadResult 下载安装包(DpReleaseInfo 发布, string 下载根目录, Action<string> 进度)
        {
            DpUpdateDownloadResult 结果 = new DpUpdateDownloadResult();
            try
            {
                if (发布 == null) throw new InvalidOperationException("没有可下载的 Release。");
                DpReleaseAsset o安装包 = 发布.查找资产(DpUpdateCore.安装包资产名);
                if (o安装包 == null || string.IsNullOrWhiteSpace(o安装包.下载地址))
                    throw new InvalidOperationException("该 Release 缺少 " + DpUpdateCore.安装包资产名 + " 安装包。");
                DpReleaseAsset o校验 = 发布.查找资产(DpUpdateCore.校验资产名);
                if (o校验 == null || string.IsNullOrWhiteSpace(o校验.下载地址))
                    throw new InvalidOperationException("该 Release 缺少 " + DpUpdateCore.校验资产名 + " 校验文件。");

                string s根 = string.IsNullOrWhiteSpace(下载根目录) ? DpUpdateCore.下载根目录() : 下载根目录;
                string s目录 = System.IO.Path.Combine(s根, 发布.批次);
                System.IO.Directory.CreateDirectory(s目录);
                string s目标 = System.IO.Path.Combine(s目录, DpUpdateCore.安装包资产名);
                string s临时 = s目标 + ".part";
                try { if (System.IO.File.Exists(s临时)) System.IO.File.Delete(s临时); } catch { }

                if (进度 != null) 进度("正在下载安装包…");
                下载文件(o安装包.下载地址, s临时);
                if (!System.IO.File.Exists(s临时) || new System.IO.FileInfo(s临时).Length == 0)
                    throw new InvalidOperationException("下载的安装包为空。");

                if (进度 != null) 进度("正在读取 SHA256 校验文件…");
                string s校验文本 = 获取文本(o校验.下载地址, 15000);
                string s预期 = DpUpdateCore.提取校验值(s校验文本, DpUpdateCore.安装包资产名);
                if (string.IsNullOrEmpty(s预期))
                    throw new InvalidOperationException("SHA256SUMS.txt 中没有 " + DpUpdateCore.安装包资产名 + " 的校验值。");

                if (进度 != null) 进度("正在校验 SHA256…");
                string s实际 = 计算SHA256(s临时);
                if (!string.Equals(s实际, s预期, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("安装包 SHA256 校验失败，已删除下载文件。");

                if (System.IO.File.Exists(s目标)) System.IO.File.Delete(s目标);
                System.IO.File.Move(s临时, s目标);
                结果.成功 = true;
                结果.安装包路径 = s目标;
                结果.校验值 = s实际;
                return 结果;
            }
            catch (Exception ex)
            {
                try
                {
                    if (发布 != null)
                    {
                        string s根 = string.IsNullOrWhiteSpace(下载根目录) ? DpUpdateCore.下载根目录() : 下载根目录;
                        string s临时 = System.IO.Path.Combine(s根, 发布.批次, DpUpdateCore.安装包资产名 + ".part");
                        if (System.IO.File.Exists(s临时)) System.IO.File.Delete(s临时);
                    }
                }
                catch { }
                结果.成功 = false;
                结果.错误 = 友好错误(ex);
                return 结果;
            }
        }

        static string 获取文本(string 地址, int 超时毫秒)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            HttpWebRequest o请求 = (HttpWebRequest)WebRequest.Create(地址);
            o请求.Method = "GET";
            o请求.Timeout = 超时毫秒;
            o请求.ReadWriteTimeout = 超时毫秒;
            o请求.UserAgent = "HTSWToolbox-UpdateCheck/1.0";
            o请求.Accept = "application/vnd.github+json, application/json, */*";
            using (HttpWebResponse o响应 = (HttpWebResponse)o请求.GetResponse())
            using (System.IO.Stream o流 = o响应.GetResponseStream())
            using (System.IO.StreamReader o读 = new System.IO.StreamReader(o流, Encoding.UTF8))
                return o读.ReadToEnd();
        }

        static void 下载文件(string 地址, string 目标路径)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            HttpWebRequest o请求 = (HttpWebRequest)WebRequest.Create(地址);
            o请求.Method = "GET";
            o请求.Timeout = 60000;
            o请求.ReadWriteTimeout = 60000;
            o请求.UserAgent = "HTSWToolbox-UpdateCheck/1.0";
            o请求.Accept = "application/octet-stream, */*";
            using (HttpWebResponse o响应 = (HttpWebResponse)o请求.GetResponse())
            using (System.IO.Stream o进 = o响应.GetResponseStream())
            using (System.IO.FileStream o出 = new System.IO.FileStream(目标路径, System.IO.FileMode.Create,
                System.IO.FileAccess.Write, System.IO.FileShare.None))
            {
                byte[] a缓冲 = new byte[81920];
                int i读;
                while ((i读 = o进.Read(a缓冲, 0, a缓冲.Length)) > 0) o出.Write(a缓冲, 0, i读);
            }
        }

        static string 计算SHA256(string 路径)
        {
            using (SHA256 o = SHA256.Create())
            using (System.IO.FileStream o流 = System.IO.File.OpenRead(路径))
            {
                byte[] a = o.ComputeHash(o流);
                StringBuilder sb = new StringBuilder(a.Length * 2);
                for (int i = 0; i < a.Length; i++) sb.Append(a[i].ToString("X2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static string 友好错误(Exception ex)
        {
            WebException o网 = ex as WebException;
            if (o网 != null)
            {
                HttpWebResponse o响应 = o网.Response as HttpWebResponse;
                if (o响应 != null)
                    return "无法访问 GitHub Release（HTTP " + (int)o响应.StatusCode + " " + o响应.StatusDescription + "）。";
                return "无法连接 GitHub：" + o网.Message;
            }
            return ex.Message;
        }
    }
}