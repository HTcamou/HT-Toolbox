namespace DpCostSw
{
    // 产品统一品牌与目录名，避免界面、配置与安装包各自写一份。
    public static class DpBrand
    {
        public const string 产品名 = "HTSW工具箱";
        public const string 旧产品名 = "HT工具箱";
        public const string 最早产品名 = "车制件成本计算";
        public const string 配置目录名 = "HTSW工具箱";
        public const string 旧配置目录名 = "HT工具箱";
        public const string 最早配置目录名 = "车制件成本计算";
        public const string 副标题 = "SolidWorks 效率工具集";

        public static string 窗口标题(string s页面)
        {
            return string.IsNullOrEmpty(s页面) ? 产品名 : 产品名 + " / " + s页面;
        }

        // 程序版本统一按三段式 ×.×.× 展示；程序集/文件版本仍保留四段（构建号 0）供 Windows 资源使用。
        public static string 三段版本(System.Version 版本)
        {
            if (版本 == null) return "";
            int i构建 = 版本.Build < 0 ? 0 : 版本.Build;
            return 版本.Major.ToString() + "." + 版本.Minor.ToString() + "." + i构建.ToString();
        }
    }
}