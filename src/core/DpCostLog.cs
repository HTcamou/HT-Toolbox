using System;
using System.IO;
using System.Text;

namespace DpCostSw
{
    // 简单滚动日志：超过 2 MB 自动切成 .1，避免长期运行把盘写满。
    public static class DpCostLog
    {
        static readonly object o锁 = new object();

        public static string 目录()
        {
            string s环境 = Environment.GetEnvironmentVariable("DPCOST_LOG_DIR");
            if (!string.IsNullOrEmpty(s环境)) return s环境;
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                DpBrand.配置目录名, "日志");
        }

        public static string 日志路径()
        {
            return Path.Combine(目录(), "插件.log");
        }

        public static void 写(string 文本)
        {
            try
            {
                lock (o锁)
                {
                    string s目录 = 目录();
                    if (!Directory.Exists(s目录)) Directory.CreateDirectory(s目录);
                    string s文件 = 日志路径();
                    FileInfo o信息 = new FileInfo(s文件);
                    if (o信息.Exists && o信息.Length > 2 * 1024 * 1024)
                    {
                        string s旧 = s文件 + ".1";
                        if (File.Exists(s旧)) File.Delete(s旧);
                        File.Move(s文件, s旧);
                    }
                    File.AppendAllText(s文件,
                        "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + (文本 ?? "") + "\r\n",
                        new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }
}