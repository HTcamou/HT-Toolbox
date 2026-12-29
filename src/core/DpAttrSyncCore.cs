using System;

namespace DpCostSw
{
    // 图号/名称跟随文件名：原生模板属性与方程式所使用的代码块。
    // 与 SolidWorks 模板里配置特定属性「代号代码」「名称代码」保持完全一致；
    // 新文件/旧文件统一由 SolidWorks 宿主按当前文档类型写入。
    public enum Dp属性文档类型
    {
        未知 = 0,
        零件 = 1,
        装配体 = 2
    }

    public class Dp属性同步结果
    {
        public bool b成功 = false;
        public bool b已修改 = false;
        public string s错误 = "";
        public string s文档类型 = "";
        public int i配置数 = 0;
        public bool b代号代码更新 = false;
        public bool b名称代码更新 = false;
        public bool b方程式补齐 = false;
        public bool b方程式启用 = false;
        public string s结果文本 = "";
    }

    public static class DpAttrSyncCore
    {
        public const string 属性代号 = "代号";
        public const string 属性名称 = "名称";
        public const string 属性代号代码 = "代号代码";
        public const string 属性名称代码 = "名称代码";

        public static string 代码对象名(Dp属性文档类型 类型)
        {
            return 类型 == Dp属性文档类型.装配体 ? "assembly" : "part";
        }

        public static string 基础名表达式(Dp属性文档类型 类型)
        {
            string s对象 = 代码对象名(类型);
            string s扩展1 = 类型 == Dp属性文档类型.装配体 ? ".SLDASM" : ".SLDPRT";
            string s扩展2 = 类型 == Dp属性文档类型.装配体 ? ".ASMDOT" : ".PRTDOT";
            return "Left(" + s对象 + ".GetTitle, Len(" + s对象 + ".GetTitle) - IIf(Right(UCase("
                + s对象 + ".GetTitle), 7) = \"" + s扩展1 + "\" Or Right(UCase("
                + s对象 + ".GetTitle), 7) = \"" + s扩展2 + "\", 7, 0))";
        }

        public static string 代号代码(Dp属性文档类型 类型)
        {
            string s对象 = 代码对象名(类型);
            string s基础 = 基础名表达式(类型);
            return s对象 + ".Extension.CustomPropertyManager(\"\").Add3(\""
                + 属性代号 + "\", swCustomInfoText, Left(" + s基础 + ", InStr(" + s基础
                + " & \" \", \" \") - 1), 1)";
        }

        public static string 名称代码(Dp属性文档类型 类型)
        {
            string s对象 = 代码对象名(类型);
            string s基础 = 基础名表达式(类型);
            return s对象 + ".Extension.CustomPropertyManager(\"\").Add3(\""
                + 属性名称 + "\", swCustomInfoText, Mid(" + s基础 + ", InStr(" + s基础
                + " & \" \", \" \") + 1, Len(" + s对象 + ".GetTitle)), 1)";
        }

        public static string 方程式代号()
        {
            return "\"" + 属性代号 + "\" = \"" + 属性代号代码 + "\"";
        }

        public static string 方程式名称()
        {
            return "\"" + 属性名称 + "\" = \"" + 属性名称代码 + "\"";
        }

        public static bool 是代号方程式(string s方程)
        {
            return 规整方程(s方程) == 规整方程(方程式代号());
        }

        public static bool 是名称方程式(string s方程)
        {
            return 规整方程(s方程) == 规整方程(方程式名称());
        }

        // 兼容 SolidWorks 返回时可能带空格、大小写差异；只比较全局变量赋值骨架。
        public static string 规整方程(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace(" ", "").Replace("\t", "").Replace("\r", "").Replace("\n", "")
                .ToUpperInvariant();
        }
    }
}