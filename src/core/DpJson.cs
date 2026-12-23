using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DpCostSw
{
    // 只处理成本参数用到的 JSON 子集；不引第三方库，保证 csc 单文件编译。
    public static class DpJson
    {
        public static object 解析(string 文本)
        {
            if (文本 == null) return null;
            int i = 0;
            object 值 = 读值(文本, ref i);
            跳过空白(文本, ref i);
            if (i < 文本.Length) throw new FormatException("JSON 末尾还有多余内容。");
            return 值;
        }

        public static Dictionary<string, object> 对象(object 值)
        {
            Dictionary<string, object> d = 值 as Dictionary<string, object>;
            return d ?? new Dictionary<string, object>();
        }

        public static List<object> 数组(object 值)
        {
            List<object> l = 值 as List<object>;
            return l ?? new List<object>();
        }

        public static string 字符串(Dictionary<string, object> d, string 键)
        {
            if (d == null || !d.ContainsKey(键) || d[键] == null) return "";
            object 值 = d[键];
            if (值 is string) return (string)值;
            if (值 is bool) return ((bool)值) ? "true" : "false";
            return Convert.ToString(值, CultureInfo.InvariantCulture);
        }

        public static bool 布尔(Dictionary<string, object> d, string 键)
        {
            if (d == null || !d.ContainsKey(键)) return false;
            object 值 = d[键];
            if (值 is bool) return (bool)值;
            if (值 is string) return string.Equals((string)值, "true", StringComparison.OrdinalIgnoreCase)
                || (string)值 == "1" || (string)值 == "是";
            try { return Convert.ToInt32(值, CultureInfo.InvariantCulture) != 0; }
            catch { return false; }
        }

        public static int 整数(Dictionary<string, object> d, string 键)
        {
            if (d == null || !d.ContainsKey(键)) return 0;
            try { return Convert.ToInt32(d[键], CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        public static string 序列化(object 值)
        {
            StringBuilder sb = new StringBuilder();
            写值(sb, 值);
            return sb.ToString();
        }

        static void 写值(StringBuilder sb, object 值)
        {
            if (值 == null) { sb.Append("null"); return; }
            if (值 is string) { 写字符串(sb, (string)值); return; }
            if (值 is bool) { sb.Append(((bool)值) ? "true" : "false"); return; }
            if (值 is IDictionary)
            {
                sb.Append('{');
                bool 第一 = true;
                foreach (DictionaryEntry 项 in (IDictionary)值)
                {
                    if (!第一) sb.Append(',');
                    第一 = false;
                    写字符串(sb, Convert.ToString(项.Key, CultureInfo.InvariantCulture));
                    sb.Append(':');
                    写值(sb, 项.Value);
                }
                sb.Append('}');
                return;
            }
            if (值 is IEnumerable)
            {
                sb.Append('[');
                bool 第一 = true;
                foreach (object 项 in (IEnumerable)值)
                {
                    if (!第一) sb.Append(',');
                    第一 = false;
                    写值(sb, 项);
                }
                sb.Append(']');
                return;
            }
            if (值 is float || 值 is double || 值 is decimal)
            {
                sb.Append(Convert.ToString(值, CultureInfo.InvariantCulture));
                return;
            }
            if (值 is byte || 值 is sbyte || 值 is short || 值 is ushort
                || 值 is int || 值 is uint || 值 is long || 值 is ulong)
            {
                sb.Append(Convert.ToString(值, CultureInfo.InvariantCulture));
                return;
            }
            写字符串(sb, Convert.ToString(值, CultureInfo.InvariantCulture));
        }

        static void 写字符串(StringBuilder sb, string 文本)
        {
            sb.Append('"');
            for (int i = 0; i < 文本.Length; i++)
            {
                char c = 文本[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u" + ((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        static object 读值(string 文本, ref int i)
        {
            跳过空白(文本, ref i);
            if (i >= 文本.Length) throw new FormatException("JSON 为空。");
            char c = 文本[i];
            if (c == '{') return 读对象(文本, ref i);
            if (c == '[') return 读数组(文本, ref i);
            if (c == '"') return 读字符串(文本, ref i);
            if (c == 't') { 需要(文本, ref i, "true"); return true; }
            if (c == 'f') { 需要(文本, ref i, "false"); return false; }
            if (c == 'n') { 需要(文本, ref i, "null"); return null; }
            return 读数字(文本, ref i);
        }

        static Dictionary<string, object> 读对象(string 文本, ref int i)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            i++; // {
            跳过空白(文本, ref i);
            if (i < 文本.Length && 文本[i] == '}') { i++; return d; }
            while (true)
            {
                跳过空白(文本, ref i);
                if (i >= 文本.Length || 文本[i] != '"') throw new FormatException("JSON 对象的键必须是字符串。");
                string 键 = 读字符串(文本, ref i);
                跳过空白(文本, ref i);
                if (i >= 文本.Length || 文本[i] != ':') throw new FormatException("JSON 对象缺少冒号。");
                i++;
                d[键] = 读值(文本, ref i);
                跳过空白(文本, ref i);
                if (i >= 文本.Length) throw new FormatException("JSON 对象没有结束。");
                if (文本[i] == ',') { i++; continue; }
                if (文本[i] == '}') { i++; return d; }
                throw new FormatException("JSON 对象分隔符不对。");
            }
        }

        static List<object> 读数组(string 文本, ref int i)
        {
            List<object> l = new List<object>();
            i++; // [
            跳过空白(文本, ref i);
            if (i < 文本.Length && 文本[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(读值(文本, ref i));
                跳过空白(文本, ref i);
                if (i >= 文本.Length) throw new FormatException("JSON 数组没有结束。");
                if (文本[i] == ',') { i++; continue; }
                if (文本[i] == ']') { i++; return l; }
                throw new FormatException("JSON 数组分隔符不对。");
            }
        }

        static string 读字符串(string 文本, ref int i)
        {
            i++; // "
            StringBuilder sb = new StringBuilder();
            while (i < 文本.Length)
            {
                char c = 文本[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= 文本.Length) throw new FormatException("JSON 字符串转义不完整。");
                char e = 文本[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > 文本.Length) throw new FormatException("JSON Unicode 转义不完整。");
                        int 码;
                        if (!int.TryParse(文本.Substring(i, 4), NumberStyles.HexNumber,
                            CultureInfo.InvariantCulture, out 码))
                            throw new FormatException("JSON Unicode 转义不对。");
                        sb.Append((char)码);
                        i += 4;
                        break;
                    default: throw new FormatException("未知的 JSON 转义：" + e);
                }
            }
            throw new FormatException("JSON 字符串没有结束。");
        }

        static object 读数字(string 文本, ref int i)
        {
            int 起 = i;
            while (i < 文本.Length)
            {
                char c = 文本[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.'
                    || c == 'e' || c == 'E') { i++; continue; }
                break;
            }
            if (i == 起) throw new FormatException("JSON 值无法识别。");
            string s = 文本.Substring(起, i - 起);
            long l;
            if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out l)) return l;
            double d;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            throw new FormatException("JSON 数字不对：" + s);
        }

        static void 跳过空白(string 文本, ref int i)
        {
            while (i < 文本.Length)
            {
                char c = 文本[i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') { i++; continue; }
                break;
            }
        }

        static void 需要(string 文本, ref int i, string 词)
        {
            if (i + 词.Length > 文本.Length
                || string.Compare(文本, i, 词, 0, 词.Length, StringComparison.Ordinal) != 0)
                throw new FormatException("JSON 值不是 " + 词 + "。");
            i += 词.Length;
        }
    }
}
