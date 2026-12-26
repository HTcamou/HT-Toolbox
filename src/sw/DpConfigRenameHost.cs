using System;
using System.Collections;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DpCostSw
{
    // 当前打开的 SolidWorks 零件/装配体配置改名宿主。
    // 读取用 IModelDoc2.GetConfigurationNames；改名用 IConfiguration.Name 属性（保留配置属性、派生关系与引用），不自动保存文档。
    public class DpConfigRenameHost : Dp配置改名宿主
    {
        readonly ISldWorks o应用;

        public DpConfigRenameHost(ISldWorks o应用)
        {
            this.o应用 = o应用;
        }

        public Dp配置快照 读取配置()
        {
            Dp配置快照 r = new Dp配置快照();
            try
            {
                IModelDoc2 o文档 = 取当前文档(out r.s错误);
                if (o文档 == null) return r;
                r.s文档名 = "";
                try { r.s文档名 = o文档.GetTitle() ?? ""; } catch { }
                r.l配置名 = 取配置名(o文档);
                if (r.l配置名.Count == 0)
                {
                    r.s错误 = "当前文档没有读到配置。";
                    return r;
                }
                r.s活动配置 = 取活动配置名(o文档);
                r.b成功 = true;
                return r;
            }
            catch (Exception ex)
            {
                r.b成功 = false;
                r.s错误 = "读取配置失败：" + ex.Message;
                return r;
            }
        }

        public Dp配置改名结果 执行改名(Dp配置快照 快照, IList<Dp配置改名项> l项)
        {
            Dp配置改名结果 r = new Dp配置改名结果();
            IModelDoc2 o文档 = null;
            List<Dp配置改名步骤> l已做 = new List<Dp配置改名步骤>();
            try
            {
                string s文档错误;
                o文档 = 取当前文档(out s文档错误);
                if (o文档 == null)
                {
                    r.s错误 = s文档错误;
                    return r;
                }

                Dp配置校验结果 校 = DpConfigRenameCore.校验(l项);
                if (校.i错误数 > 0)
                {
                    r.s错误 = 校.l错误.Count > 0 ? 校.l错误[0] : "配置名称校验未通过。";
                    r.l最终配置名 = 取配置名(o文档);
                    r.s活动配置 = 取活动配置名(o文档);
                    return r;
                }
                if (校.i待改数 == 0)
                {
                    r.s错误 = "没有需要改名的配置。";
                    r.l最终配置名 = 取配置名(o文档);
                    r.s活动配置 = 取活动配置名(o文档);
                    return r;
                }

                List<Dp配置改名步骤> l步骤 = DpConfigRenameCore.规划改名步骤(l项, delegate
                {
                    return "__HT改临时_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                });

                int i已改 = 0;
                string s失败 = "";
                for (int i = 0; i < l步骤.Count; i++)
                {
                    Dp配置改名步骤 步 = l步骤[i];
                    string s原因;
                    if (!执行单步(o文档, 步.s从, 步.s到, out s原因))
                    {
                        s失败 = "第 " + (i + 1) + " 步改名失败（" + 步.s从 + " → " + 步.s到 + "）：" + s原因;
                        break;
                    }
                    l已做.Add(步);
                    if (!步.b临时) i已改++;
                }

                if (s失败.Length == 0)
                {
                    // 全部步骤做完后再核对一遍最终名称，防止 SolidWorks 静默拒绝某项改名。
                    List<string> l最终 = 取配置名(o文档);
                    for (int i = 0; i < l项.Count; i++)
                    {
                        Dp配置改名项 项 = l项[i];
                        if (项 == null) continue;
                        string s目标 = 项.s新名称 ?? "";
                        if (!包含名称(l最终, s目标, StringComparison.Ordinal))
                        {
                            s失败 = "改名完成后未找到配置「" + s目标 + "」。";
                            break;
                        }
                    }
                    if (s失败.Length == 0)
                    {
                        r.b成功 = true;
                        r.i已改数 = i已改;
                        r.l最终配置名 = l最终;
                        r.s活动配置 = 取活动配置名(o文档);
                        DpCostLog.写("配置改名完成：文档=" + 快照文档名(快照)
                            + "，改名 " + i已改 + " 项，总步骤 " + l步骤.Count + " 步（不自动保存）。");
                        return r;
                    }
                }

                string s回滚错误;
                bool b已回滚 = 回滚已做步骤(o文档, l已做, out s回滚错误);
                r.b成功 = false;
                r.i已改数 = 0;
                r.s错误 = s失败 + (b已回滚 ? "（已回滚已改项）" : "（回滚未全部完成：" + s回滚错误 + "）");
                r.l最终配置名 = 取配置名(o文档);
                r.s活动配置 = 取活动配置名(o文档);
                DpCostLog.写("配置改名失败并回滚：" + r.s错误);
                return r;
            }
            catch (Exception ex)
            {
                string s回滚错误;
                bool b已回滚 = o文档 == null || 回滚已做步骤(o文档, l已做, out s回滚错误);
                r.b成功 = false;
                r.i已改数 = 0;
                r.s错误 = "配置改名异常：" + ex.Message + (b已回滚 ? "（已回滚已改项）" : "（回滚未全部完成）");
                if (o文档 != null)
                {
                    r.l最终配置名 = 取配置名(o文档);
                    r.s活动配置 = 取活动配置名(o文档);
                }
                DpCostLog.写("配置改名异常：" + ex);
                return r;
            }
        }

        IModelDoc2 取当前文档(out string s错误)
        {
            s错误 = "";
            IModelDoc2 o文档 = null;
            try { o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; }
            catch { o文档 = null; }
            if (o文档 == null)
            {
                s错误 = "当前没有打开任何文档，请先打开零件或装配体。";
                return null;
            }
            int i类型 = 0;
            try { i类型 = o文档.GetType(); } catch { }
            if (i类型 != (int)swDocumentTypes_e.swDocPART && i类型 != (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                s错误 = "当前文档不是零件或装配体，配置改名只支持零件和装配体。";
                return null;
            }
            return o文档;
        }

        static string 快照文档名(Dp配置快照 快照)
        {
            return 快照 == null ? "" : (快照.s文档名 ?? "");
        }

        static bool 包含名称(List<string> l名称, string s目标, StringComparison 比较)
        {
            for (int i = 0; i < l名称.Count; i++)
                if (string.Equals(l名称[i], s目标, 比较)) return true;
            return false;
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
                for (int i = 0; i < a.Length; i++) if (a[i] != null) l.Add(a[i]);
                return l;
            }
            string s单个 = o as string;
            if (s单个 != null)
            {
                l.Add(s单个);
                return l;
            }
            IEnumerable e = o as IEnumerable;
            if (e != null)
            {
                foreach (object 项 in e)
                    if (项 != null) l.Add(项.ToString());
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

        // 用 IConfiguration.Name 改名：实测可保留配置属性、自定义属性、显示状态，并自动更新派生子配置的父关系。
        static bool 执行单步(IModelDoc2 o文档, string s从, string s到, out string s原因)
        {
            s原因 = "";
            if (string.IsNullOrEmpty(s从) || string.IsNullOrEmpty(s到))
            {
                s原因 = "配置名称为空。";
                return false;
            }
            Configuration o配置 = null;
            try { o配置 = o文档.GetConfigurationByName(s从) as Configuration; }
            catch (Exception ex)
            {
                s原因 = "找不到配置「" + s从 + "」：" + ex.Message;
                return false;
            }
            if (o配置 == null)
            {
                s原因 = "找不到配置「" + s从 + "」。";
                return false;
            }
            try { o配置.Name = s到; }
            catch (Exception ex)
            {
                s原因 = "SolidWorks 拒绝改名：" + ex.Message;
                return false;
            }
            List<string> l后 = 取配置名(o文档);
            bool b有新 = 包含名称(l后, s到, StringComparison.Ordinal);
            bool b旧还在 = 包含名称(l后, s从, StringComparison.Ordinal);
            if (!b有新 || b旧还在)
            {
                s原因 = "名称可能无效、重复或被锁定，SolidWorks 未接受「" + s到 + "」。";
                return false;
            }
            return true;
        }

        static bool 回滚已做步骤(IModelDoc2 o文档, List<Dp配置改名步骤> l已做, out string s错误)
        {
            s错误 = "";
            if (o文档 == null || l已做 == null || l已做.Count == 0) return true;
            bool b成功 = true;
            for (int i = l已做.Count - 1; i >= 0; i--)
            {
                Dp配置改名步骤 步 = l已做[i];
                string s原因;
                if (!执行单步(o文档, 步.s到, 步.s从, out s原因))
                {
                    b成功 = false;
                    if (s错误.Length > 0) s错误 += "；";
                    s错误 += "还原 " + 步.s到 + " → " + 步.s从 + " 失败：" + s原因;
                }
            }
            return b成功;
        }
    }
}