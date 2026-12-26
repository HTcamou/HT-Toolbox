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
    }
}