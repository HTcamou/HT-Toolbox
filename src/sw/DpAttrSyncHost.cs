using System;
using System.Collections;
using System.Collections.Generic;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DpCostSw
{
    // 图号/名称跟随文件名：一键补齐或升级当前零件/装配体的属性代码与方程式。
    // 只改当前打开的文档，不自动保存；公式与 SolidWorks 原生模板 V01 一致。
    public static class DpAttrSyncHost
    {
        public static void 执行并提示(ISldWorks o应用)
        {
            Dp属性同步结果 r = 执行(o应用);
            string s标题 = DpBrand.产品名 + " - 图号名称同步";
            if (!r.b成功)
            {
                DpCostLog.写("图号名称同步未执行：" + r.s错误);
                MessageBox.Show(r.s错误, s标题, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }
            DpCostLog.写("图号名称同步：" + r.s结果文本.Replace("\r\n", "；"));
            MessageBox.Show(r.s结果文本, s标题, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static Dp属性同步结果 执行(ISldWorks o应用)
        {
            Dp属性同步结果 r = new Dp属性同步结果();
            try
            {
                IModelDoc2 o文档 = null;
                try { o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; }
                catch { }
                if (o文档 == null)
                {
                    r.s错误 = "当前没有打开任何文档，请先打开需要处理的零件或装配体。";
                    return r;
                }

                int i类型 = 0;
                try { i类型 = o文档.GetType(); } catch { }
                Dp属性文档类型 e类型;
                if (i类型 == (int)swDocumentTypes_e.swDocPART) e类型 = Dp属性文档类型.零件;
                else if (i类型 == (int)swDocumentTypes_e.swDocASSEMBLY) e类型 = Dp属性文档类型.装配体;
                else
                {
                    r.s错误 = "当前文档不是零件或装配体，图号名称同步只支持零件和装配体。";
                    return r;
                }
                r.s文档类型 = e类型 == Dp属性文档类型.零件 ? "零件" : "装配体";

                string s代号代码 = DpAttrSyncCore.代号代码(e类型);
                string s名称代码 = DpAttrSyncCore.名称代码(e类型);
                List<string> l配置 = 取配置名(o文档);
                if (l配置.Count == 0)
                {
                    string s活动 = 取活动配置名(o文档);
                    if (!string.IsNullOrEmpty(s活动)) l配置.Add(s活动);
                }
                if (l配置.Count == 0)
                {
                    r.s错误 = "当前文档没有读到配置，无法写入配置特定属性。";
                    return r;
                }
                r.i配置数 = l配置.Count;

                // 文件级自定义属性：缺则补空值，由方程式代码在重建时写实际值。
                ICustomPropertyManager o文件属性 = 属性管理器(o文档, "");
                if (o文件属性 != null)
                {
                    确保属性存在(o文件属性, DpAttrSyncCore.属性代号, "");
                    确保属性存在(o文件属性, DpAttrSyncCore.属性名称, "");
                    // 兼容把代码属性放在文件级自定义里的旧文件，一并升级。
                    升级代码属性(o文件属性, DpAttrSyncCore.属性代号代码, s代号代码, ref r.b代号代码更新, true);
                    升级代码属性(o文件属性, DpAttrSyncCore.属性名称代码, s名称代码, ref r.b名称代码更新, true);
                }

                // 配置特定属性：每个配置都写一份，避免切换配置后方程式找不到代码属性。
                foreach (string s配置 in l配置)
                {
                    ICustomPropertyManager o配置属性 = 属性管理器(o文档, s配置);
                    if (o配置属性 == null) continue;
                    升级代码属性(o配置属性, DpAttrSyncCore.属性代号代码, s代号代码, ref r.b代号代码更新, false);
                    升级代码属性(o配置属性, DpAttrSyncCore.属性名称代码, s名称代码, ref r.b名称代码更新, false);
                }

                // 方程式/全局变量：缺则补，旧式则保留原位置，禁用则重新启用。
                IEquationMgr o方程 = o文档.GetEquationMgr();
                bool b有代号 = false, b有名称 = false;
                if (o方程 != null)
                {
                    int i数量 = 0;
                    try { i数量 = o方程.GetCount(); } catch { }
                    for (int i = 0; i < i数量; i++)
                    {
                        string s方 = "";
                        try { s方 = o方程.get_Equation(i) ?? ""; } catch { }
                        if (!b有代号 && DpAttrSyncCore.是代号方程式(s方))
                        {
                            b有代号 = true;
                            启用方程(o方程, i, ref r.b方程式启用);
                        }
                        else if (!b有名称 && DpAttrSyncCore.是名称方程式(s方))
                        {
                            b有名称 = true;
                            启用方程(o方程, i, ref r.b方程式启用);
                        }
                    }
                    if (!b有代号)
                    {
                        if (添加方程(o方程, DpAttrSyncCore.方程式代号())) r.b方程式补齐 = true;
                        else DpCostLog.写("图号名称同步：补加代号方程式返回失败");
                    }
                    if (!b有名称)
                    {
                        if (添加方程(o方程, DpAttrSyncCore.方程式名称())) r.b方程式补齐 = true;
                        else DpCostLog.写("图号名称同步：补加名称方程式返回失败");
                    }
                }
                else
                {
                    DpCostLog.写("图号名称同步：GetEquationMgr 返回空");
                }

                // 重建后让 SolidWorks 执行属性代码；不自动保存。
                bool b重建 = false;
                try { b重建 = o文档.ForceRebuild3(false); }
                catch (Exception ex) { DpCostLog.写("图号名称同步：重建异常 " + ex.Message); }
                try { o文档.SetSaveFlag(); } catch { }

                string s当前代号 = 读属性(属性管理器(o文档, ""), DpAttrSyncCore.属性代号);
                string s当前名称 = 读属性(属性管理器(o文档, ""), DpAttrSyncCore.属性名称);
                r.b已修改 = r.b代号代码更新 || r.b名称代码更新 || r.b方程式补齐 || r.b方程式启用 || b重建;
                r.b成功 = true;

                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("类型：" + r.s文档类型 + "，配置：" + r.i配置数 + " 个");
                sb.AppendLine("代号代码：" + (r.b代号代码更新 ? "已更新" : "已是新公式"));
                sb.AppendLine("名称代码：" + (r.b名称代码更新 ? "已更新" : "已是新公式"));
                sb.AppendLine("方程式：" + (r.b方程式补齐 ? "已补齐" : "已存在")
                    + (r.b方程式启用 ? "（已启用）" : ""));
                sb.AppendLine("当前属性：代号=[" + (s当前代号 ?? "") + "]，名称=[" + (s当前名称 ?? "") + "]");
                sb.Append("已标记修改，未自动保存；请确认后保存文档。");
                if (!b重建) sb.Append("\r\n注意：本次重建返回失败，可手动重建后再检查属性。");
                r.s结果文本 = sb.ToString();
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false;
                r.s错误 = "图号名称同步失败：" + ex.Message;
                DpCostLog.写("图号名称同步异常：" + ex);
                return r;
            }
        }

        static ICustomPropertyManager 属性管理器(IModelDoc2 o文档, string s配置)
        {
            try
            {
                return o文档.Extension.CustomPropertyManager[s配置] as ICustomPropertyManager;
            }
            catch (Exception ex)
            {
                DpCostLog.写("读取属性管理器失败（" + s配置 + "）：" + ex.Message);
                return null;
            }
        }

        static List<string> 取配置名(IModelDoc2 o文档)
        {
            List<string> l = new List<string>();
            object o = null;
            try { o = o文档.GetConfigurationNames(); }
            catch { return l; }
            if (o == null) return l;
            string[] a = o as string[];
            if (a != null)
            {
                for (int i = 0; i < a.Length; i++) if (!string.IsNullOrEmpty(a[i])) l.Add(a[i]);
                return l;
            }
            string s单个 = o as string;
            if (s单个 != null)
            {
                if (!string.IsNullOrEmpty(s单个)) l.Add(s单个);
                return l;
            }
            IEnumerable e = o as IEnumerable;
            if (e != null)
            {
                foreach (object 项 in e)
                    if (项 != null && !string.IsNullOrEmpty(项.ToString())) l.Add(项.ToString());
            }
            return l;
        }

        static string 取活动配置名(IModelDoc2 o文档)
        {
            try
            {
                Configuration o配置 = o文档.GetActiveConfiguration() as Configuration;
                if (o配置 != null) return o配置.Name ?? "";
            }
            catch { }
            return "";
        }

        static bool 有属性(ICustomPropertyManager o属性, string s名)
        {
            if (o属性 == null) return false;
            try
            {
                object o = o属性.GetNames();
                Array a = o as Array;
                if (a == null) return false;
                for (int i = 0; i < a.Length; i++)
                    if (string.Equals(Convert.ToString(a.GetValue(i)), s名, StringComparison.Ordinal)) return true;
            }
            catch { }
            return false;
        }

        static string 读属性(ICustomPropertyManager o属性, string s名)
        {
            if (o属性 == null) return "";
            try
            {
                string s值 = "", s解析 = "";
                o属性.Get2(s名, out s值, out s解析);
                return s值 ?? "";
            }
            catch { return ""; }
        }

        static void 确保属性存在(ICustomPropertyManager o属性, string s名, string s默认值)
        {
            if (o属性 == null || 有属性(o属性, s名)) return;
            try
            {
                o属性.Add3(s名, (int)swCustomInfoType_e.swCustomInfoText, s默认值 ?? "",
                    (int)swCustomPropertyAddOption_e.swCustomPropertyOnlyIfNew);
            }
            catch (Exception ex)
            {
                DpCostLog.写("补属性失败 " + s名 + "：" + ex.Message);
            }
        }

        static void 升级代码属性(ICustomPropertyManager o属性, string s名, string s新值,
            ref bool b有更新, bool b只改已有)
        {
            if (o属性 == null) return;
            bool b已有 = 有属性(o属性, s名);
            if (!b已有 && b只改已有) return;
            string s旧值 = b已有 ? 读属性(o属性, s名) : "";
            if (b已有 && string.Equals(s旧值, s新值, StringComparison.Ordinal)) return;
            try
            {
                if (b已有)
                    o属性.Set2(s名, s新值);
                else
                    o属性.Add3(s名, (int)swCustomInfoType_e.swCustomInfoText, s新值,
                        (int)swCustomPropertyAddOption_e.swCustomPropertyOnlyIfNew);
                b有更新 = true;
                string s回读 = 读属性(o属性, s名);
                if (!string.Equals(s回读, s新值, StringComparison.Ordinal))
                    DpCostLog.写("代码属性回读不一致 " + s名);
            }
            catch (Exception ex)
            {
                DpCostLog.写("写代码属性失败 " + s名 + "：" + ex.Message);
            }
        }

        static void 启用方程(IEquationMgr o方程, int i索引, ref bool b已启用)
        {
            try
            {
                if (o方程.get_Disabled(i索引))
                {
                    o方程.set_Disabled(i索引, false);
                    b已启用 = true;
                }
            }
            catch (Exception ex)
            {
                DpCostLog.写("启用方程失败（索引 " + i索引 + "）：" + ex.Message);
            }
        }

        static bool 添加方程(IEquationMgr o方程, string s方程式)
        {
            try
            {
                // SW2020 的 Add3 在本机单配置/全局变量上返回 -1；Add2 对全局变量同样写入所有配置。
                int i索引 = o方程.GetCount();
                int i返回 = o方程.Add2(i索引, s方程式, true);
                if (i返回 >= 0) return true;
                try
                {
                    i返回 = o方程.Add2(0, s方程式, true);
                    return i返回 >= 0;
                }
                catch { return false; }
            }
            catch { return false; }
        }
    }
}