using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DpCostSw
{
    // 《零件自动排序（优化版）》宏的 SolidWorks 宿主实现。
    // 只处理当前装配体的顶级零部件：按名称自然排序，只移动错位件，校验失败自动兜底一轮。
    public static class DpSortHost
    {
        const int i重排方式_之前 = (int)swReorderComponentsWhere_e.swReorderComponents_Before;

        public static void 执行并提示(ISldWorks o应用)
        {
            DpSortResult r = 执行(o应用);
            string s标题 = DpBrand.产品名 + " - 零件自动排序";
            if (!r.b已执行)
            {
                if (!string.IsNullOrEmpty(r.s错误))
                {
                    DpCostLog.写("零件自动排序未执行：" + r.s错误);
                    MessageBoxIcon e图标 = r.s错误.StartsWith("该装配体") && (r.s错误.Contains("没有") || r.s错误.Contains("只有"))
                        ? MessageBoxIcon.Information : MessageBoxIcon.Exclamation;
                    MessageBox.Show(r.s错误, s标题, MessageBoxButtons.OK, e图标);
                }
                return;
            }

            DpCostLog.写("零件自动排序：" + r.s结果文本.Replace("\r\n", "；"));
            DpSortOptions o = new DpSortOptions();
            if (o.b显示结果提示)
            {
                MessageBox.Show(r.s结果文本, s标题, MessageBoxButtons.OK,
                    r.b校验通过 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
        }

        public static DpSortResult 执行(ISldWorks o应用)
        {
            DpSortResult r = new DpSortResult();
            try
            {
                IModelDoc2 o文档 = null;
                try { o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; }
                catch { }
                if (o文档 == null)
                {
                    r.s错误 = "当前没有打开任何文档，请先打开需要排序的装配体。";
                    return r;
                }

                int i类型 = 0;
                try { i类型 = o文档.GetType(); } catch { }
                if (i类型 != (int)swDocumentTypes_e.swDocASSEMBLY)
                {
                    r.s错误 = "当前文档不是装配体，本功能只能在装配体中使用。";
                    return r;
                }

                IAssemblyDoc o装配 = o文档 as IAssemblyDoc;
                if (o装配 == null)
                {
                    r.s错误 = "当前装配体无法访问，请关闭已打开的对话框后重试。";
                    return r;
                }

                List<IComponent2> l组件 = 取顶级组件(o装配);
                if (l组件.Count == 0)
                {
                    r.s错误 = "该装配体中没有顶级零部件，无需排序。";
                    return r;
                }
                if (l组件.Count < 2)
                {
                    r.s错误 = "该装配体只有 " + l组件.Count + " 个顶级零部件，无需排序。";
                    return r;
                }

                DpSortOptions o选 = new DpSortOptions();
                r.i件数 = l组件.Count;
                List<string> l名称 = 取名称列表(l组件);

                Stopwatch sw总 = Stopwatch.StartNew();
                List<int> l目标 = DpSortCore.计算目标顺序(l名称, o选);
                r.n排序秒 = sw总.Elapsed.TotalSeconds;

                List<string> l目标名 = new List<string>();
                for (int i = 0; i < l目标.Count; i++) l目标名.Add(l名称[l目标[i]]);

                IFeatureManager o特征树 = null;
                try { o特征树 = o文档.FeatureManager as IFeatureManager; }
                catch { }
                bool b树已关闭 = false;
                try
                {
                    if (o特征树 != null)
                    {
                        try { o特征树.EnableFeatureTree = false; b树已关闭 = true; }
                        catch { }
                    }

                    r.i重排轮次 = 1;
                    r.i移动次数 = 0;
                    r.i失败次数 = 0;
                    执行第一轮(o装配, l组件, l目标, r);
                }
                finally
                {
                    if (b树已关闭)
                    {
                        try { o特征树.EnableFeatureTree = true; } catch { }
                    }
                    try { if (o特征树 != null) o特征树.UpdateFeatureTree(); } catch { }
                }

                // 自校验：按模型真实顺序重新读取；不通过则做兜底一轮。
                bool b校验通过 = 校验顺序(o装配, l目标名);
                if (!b校验通过)
                {
                    r.i重排轮次 = 2;
                    r.i移动次数 = 0;
                    r.i失败次数 = 0;
                    执行兜底轮(o装配, l目标名, r);
                    try { if (o特征树 != null) o特征树.UpdateFeatureTree(); } catch { }
                    b校验通过 = 校验顺序(o装配, l目标名);
                }

                r.n重排秒 = sw总.Elapsed.TotalSeconds - r.n排序秒;
                if (r.n重排秒 < 0) r.n重排秒 = 0;
                r.b校验通过 = b校验通过;
                r.b已执行 = true;
                r.s结果文本 = DpSortCore.构建结果文本(r);
                return r;
            }
            catch (Exception ex)
            {
                DpCostLog.写("零件自动排序异常：" + ex);
                r.b已执行 = false;
                r.s错误 = "零件自动排序失败：" + ex.Message;
                return r;
            }
        }

        // 第一轮：按开工快照顺序，只移动错位的零件；成功才同步内存顺序。
        static void 执行第一轮(IAssemblyDoc o装配, List<IComponent2> l组件, List<int> l目标, DpSortResult r)
        {
            int n = l组件.Count;
            List<int> l当前 = new List<int>(n);
            for (int i = 0; i < n; i++) l当前.Add(i);

            for (int i = 0; i < n; i++)
            {
                if (l当前[i] == l目标[i]) continue;
                int j = -1;
                for (int k = i + 1; k < n; k++)
                {
                    if (l当前[k] == l目标[i]) { j = k; break; }
                }
                if (j < 0)
                {
                    r.i失败次数++;
                    continue;
                }

                IComponent2 o源 = l组件[l当前[j]];
                IComponent2 o锚 = l组件[l当前[i]];
                bool b成功 = false;
                try { b成功 = o装配.ReorderComponents(o源, o锚, i重排方式_之前); }
                catch { b成功 = false; }
                if (b成功)
                {
                    r.i移动次数++;
                    int i暂存 = l当前[j];
                    for (int k = j; k > i; k--) l当前[k] = l当前[k - 1];
                    l当前[i] = i暂存;
                }
                else
                {
                    r.i失败次数++;
                }
            }
        }

        // 兜底轮：重新读取真实顺序，按目标名称逐个就位。
        static void 执行兜底轮(IAssemblyDoc o装配, List<string> l目标名, DpSortResult r)
        {
            List<IComponent2> l新 = 取顶级组件(o装配);
            if (l新.Count != l目标名.Count) return;
            List<string> l新名 = 取名称列表(l新);
            int n = l目标名.Count;
            for (int i = 0; i < n; i++)
            {
                if (string.Equals(l新名[i] ?? "", l目标名[i] ?? "", StringComparison.Ordinal)) continue;
                int j = -1;
                for (int k = i + 1; k < n; k++)
                {
                    if (string.Equals(l新名[k] ?? "", l目标名[i] ?? "", StringComparison.Ordinal)) { j = k; break; }
                }
                if (j < 0)
                {
                    r.i失败次数++;
                    continue;
                }

                IComponent2 o源 = l新[j];
                IComponent2 o锚 = l新[i];
                bool b成功 = false;
                try { b成功 = o装配.ReorderComponents(o源, o锚, i重排方式_之前); }
                catch { b成功 = false; }
                if (b成功)
                {
                    r.i移动次数++;
                    IComponent2 o暂存 = l新[j];
                    string s暂存 = l新名[j];
                    for (int k = j; k > i; k--)
                    {
                        l新[k] = l新[k - 1];
                        l新名[k] = l新名[k - 1];
                    }
                    l新[i] = o暂存;
                    l新名[i] = s暂存;
                }
                else
                {
                    r.i失败次数++;
                }
            }
        }

        static bool 校验顺序(IAssemblyDoc o装配, List<string> l目标名)
        {
            List<IComponent2> l新 = 取顶级组件(o装配);
            List<string> l新名 = 取名称列表(l新);
            return DpSortCore.顺序已达标(l新名, l目标名);
        }

        static List<IComponent2> 取顶级组件(IAssemblyDoc o装配)
        {
            List<IComponent2> l = new List<IComponent2>();
            object v = null;
            try { v = o装配.GetComponents(true); }
            catch { return l; }
            if (v == null) return l;
            IComponent2 单 = v as IComponent2;
            if (单 != null)
            {
                l.Add(单);
                return l;
            }
            IEnumerable e = v as IEnumerable;
            if (e == null || v is string) return l;
            foreach (object o in e)
            {
                IComponent2 c = o as IComponent2;
                if (c == null && o is Component2) c = (Component2)o;
                if (c != null) l.Add(c);
            }
            return l;
        }

        static List<string> 取名称列表(List<IComponent2> l组件)
        {
            List<string> l = new List<string>(l组件.Count);
            for (int i = 0; i < l组件.Count; i++)
            {
                string s名 = "";
                try { s名 = l组件[i] == null ? "" : (l组件[i].Name2 ?? ""); }
                catch { }
                l.Add(s名);
            }
            return l;
        }
    }
}