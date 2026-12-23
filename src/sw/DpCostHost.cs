using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DpCostSw
{
    // SolidWorks 2020 宿主实现：从当前零件 / 工程图引用 / 装配体选中组件读取
    // 包围盒（推断料棒直径与零件长度）、材料体积/质量、模型材质名、图号。
    // 所有 SolidWorks COM 调用都收在这里，WPF 窗口只依赖 Dp成本取数 快照。
    public sealed class DpCostHost : Dp成本宿主
    {
        readonly ISldWorks o应用;

        public DpCostHost(ISldWorks o应用)
        {
            this.o应用 = o应用;
        }

        public Dp成本取数 取成本取数()
        {
            Dp成本取数 s = new Dp成本取数();
            try
            {
                IModelDoc2 o活动 = null;
                try { o活动 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2; }
                catch { }
                if (o活动 == null)
                {
                    s.s错误 = "当前没有打开的图纸或零件，请先打开零件/工程图。";
                    return s;
                }
                int i类型 = 0;
                try { i类型 = o活动.GetType(); } catch { }
                s.s当前文档标题 = 安全标题(o活动);
                s.s当前文档路径 = 安全路径(o活动);

                if (i类型 == (int)swDocumentTypes_e.swDocPART)
                {
                    s.s来源 = "当前零件";
                    s.s零件路径 = s.s当前文档路径;
                    s.s零件标题 = 文件名(s.s零件路径, o活动);
                    return 从零件(o活动, s);
                }
                if (i类型 == (int)swDocumentTypes_e.swDocDRAWING)
                {
                    return 从工程图(o活动, s);
                }
                if (i类型 == (int)swDocumentTypes_e.swDocASSEMBLY)
                {
                    return 从装配体(o活动, s);
                }
                s.s错误 = "当前文档类型不支持，请打开零件、工程图，或在装配体中选中一个零件组件。";
                return s;
            }
            catch (Exception ex)
            {
                s.b成功 = false;
                s.s错误 = "读取当前图纸失败：" + ex.Message;
                写日志("取数异常：" + ex.Message);
                return s;
            }
        }

        // ---- 工程图引用 ----

        Dp成本取数 从工程图(IModelDoc2 o图文档, Dp成本取数 s)
        {
            s.s来源 = "工程图引用";
            IDrawingDoc o图 = o图文档 as IDrawingDoc;
            if (o图 == null)
            {
                s.s错误 = "当前工程图无法访问，请激活工程图窗口后重试。";
                return s;
            }
            string s首个引用 = "";
            string s其他类型 = "";
            IView o视图 = null;
            try { o视图 = o图.GetFirstView() as IView; } catch { }
            int i保护 = 0;
            while (o视图 != null && i保护 < 500)
            {
                i保护++;
                string s引用 = "";
                try { s引用 = o视图.GetReferencedModelName() ?? ""; } catch { }
                if (s引用.Length > 0)
                {
                    IModelDoc2 o引用 = null;
                    try { o引用 = o视图.ReferencedDocument as IModelDoc2; } catch { }
                    if (o引用 == null)
                    {
                        try { o引用 = o应用.GetOpenDocumentByName(s引用) as IModelDoc2; } catch { }
                    }
                    if (o引用 != null)
                    {
                        int i类型 = 0;
                        try { i类型 = o引用.GetType(); } catch { }
                        if (i类型 == (int)swDocumentTypes_e.swDocPART)
                        {
                            s.s零件路径 = 安全路径(o引用);
                            if (s.s零件路径.Length == 0) s.s零件路径 = s引用;
                            s.s零件标题 = 文件名(s.s零件路径, o引用);
                            return 从零件(o引用, s);
                        }
                        if (s其他类型.Length == 0) s其他类型 = s引用;
                    }
                    else if (s首个引用.Length == 0)
                    {
                        s首个引用 = s引用;
                    }
                }
                try { o视图 = o视图.GetNextView() as IView; } catch { break; }
            }

            if (s首个引用.Length > 0)
            {
                s.s错误 = "工程图引用的零件未加载：" + s首个引用 + "（请先打开该零件或解除轻化后重试）。";
                return s;
            }
            if (s其他类型.Length > 0)
            {
                s.s错误 = "工程图引用的是装配体或非零件模型：" + s其他类型 + "，请在零件工程图中使用。";
                return s;
            }
            s.s错误 = "当前工程图没有找到引用的零件视图。";
            return s;
        }

        // ---- 装配体选中组件 ----

        Dp成本取数 从装配体(IModelDoc2 o装配, Dp成本取数 s)
        {
            s.s来源 = "装配体选中";
            s.s装配体标题 = 文件名(s.s当前文档路径, o装配);
            List<IComponent2> l组件 = 取已选组件(o装配);
            if (l组件.Count == 0)
            {
                s.s错误 = "当前是装配体：请先选中一个要算成本的零件组件再点「成本计算」。";
                return s;
            }
            if (l组件.Count > 1)
            {
                s.s错误 = "装配体中选中了 " + l组件.Count + " 个不同组件，请只选一个零件组件再点「成本计算」。";
                return s;
            }
            IComponent2 o组件 = l组件[0];
            try { s.s实例名 = o组件.Name2 ?? ""; } catch { }
            int i压缩 = -1;
            try { i压缩 = o组件.GetSuppression(); } catch { }
            // swComponentSuppressed = 0；轻化/还原（1~4）都能取数，只拒绝被压缩的组件。
            if (i压缩 == 0)
            {
                s.s错误 = "选中的组件已压缩，无法读取成本数据。";
                return s;
            }
            string s组件路径 = "";
            try { s组件路径 = o组件.GetPathName() ?? ""; } catch { }
            IModelDoc2 o零件文档 = null;
            try { o零件文档 = o组件.GetModelDoc2() as IModelDoc2; } catch { }
            if (o零件文档 == null && s组件路径.Length > 0)
            {
                try { o零件文档 = o应用.GetOpenDocumentByName(s组件路径) as IModelDoc2; } catch { }
            }
            if (o零件文档 == null)
            {
                s.s错误 = "选中的组件文件未加载：" + (s组件路径.Length > 0 ? s组件路径 : "（未知路径）");
                return s;
            }
            int i类型 = 0;
            try { i类型 = o零件文档.GetType(); } catch { }
            if (i类型 != (int)swDocumentTypes_e.swDocPART)
            {
                s.s错误 = "选中的是子装配体或其他类型文档，请选中一个零件组件。";
                return s;
            }
            s.s零件路径 = 安全路径(o零件文档);
            if (s.s零件路径.Length == 0) s.s零件路径 = s组件路径;
            s.s零件标题 = 文件名(s.s零件路径, o零件文档);
            return 从零件(o零件文档, s);
        }

        static List<IComponent2> 取已选组件(IModelDoc2 o文档)
        {
            List<IComponent2> l结果 = new List<IComponent2>();
            HashSet<string> h已见 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                ISelectionMgr o选择 = o文档.SelectionManager as ISelectionMgr;
                if (o选择 == null) return l结果;
                int n = o选择.GetSelectedObjectCount2(-1);
                for (int i = 1; i <= n; i++)
                {
                    IComponent2 o组件 = null;
                    try { o组件 = o选择.GetSelectedObjectsComponent4(i, -1) as IComponent2; }
                    catch { }
                    if (o组件 == null) continue;
                    string s名 = "";
                    try { s名 = o组件.Name2 ?? ""; } catch { }
                    if (s名.Length == 0) s名 = RuntimeHelpers.GetHashCode(o组件).ToString();
                    if (!h已见.Add(s名)) continue;
                    l结果.Add(o组件);
                }
            }
            catch { }
            return l结果;
        }

        // ---- 零件取数 ----

        Dp成本取数 从零件(IModelDoc2 o零件文档, Dp成本取数 s)
        {
            IPartDoc o零件 = o零件文档 as IPartDoc;
            if (o零件 == null)
            {
                s.b成功 = false;
                s.s错误 = "读取的文档不是可用零件。";
                return s;
            }

            // 1) 包围盒：毫米。先校验尺寸>0；外径/长度在读到体积后一起推断（短盘类两个相等维度才是直径）。
            double[] a盒 = 取包围盒mm(o零件);
            if (a盒 == null)
            {
                s.b成功 = false;
                s.s错误 = "零件没有实体或无法读取外形尺寸（包围盒为空）。";
                return s;
            }
            s.n包围盒Xmm = a盒[0];
            s.n包围盒Ymm = a盒[1];
            s.n包围盒Zmm = a盒[2];
            if (Math.Max(a盒[0], Math.Max(a盒[1], a盒[2])) <= 0)
            {
                s.b成功 = false;
                s.s错误 = "零件尺寸为 0，无法自动取数。";
                return s;
            }

            // 2) 质量属性：体积（cm³）、模型质量（g）、质心（mm，供回转体对称性校验）
            double n质心Xmm = 0, n质心Ymm = 0, n质心Zmm = 0;
            bool b有质心 = false;
            try
            {
                ModelDocExtension o扩展 = o零件文档.Extension;
                if (o扩展 != null)
                {
                    MassProperty o质量 = o扩展.CreateMassProperty();
                    if (o质量 != null)
                    {
                        try { o质量.UseSystemUnits = true; } catch { }
                        try
                        {
                            double n质量kg = o质量.Mass;
                            if (n质量kg > 0) s.n模型质量g = n质量kg * 1000.0;
                        }
                        catch { }
                        try
                        {
                            double n体积m3 = o质量.Volume;
                            if (n体积m3 > 0) s.n体积cm3 = n体积m3 * 1e6;
                        }
                        catch { }
                        try
                        {
                            // UseSystemUnits=true 时 SurfaceArea 单位为 m²，1 m² = 100 dm²
                            double n面积m2 = o质量.SurfaceArea;
                            if (n面积m2 > 0) s.n表面积dm2 = n面积m2 * 100.0;
                        }
                        catch { }
                        try
                        {
                            double[] a心 = 取double数组(o质量.CenterOfMass);
                            if (a心 != null && a心.Length >= 3
                                && !double.IsNaN(a心[0]) && !double.IsNaN(a心[1]) && !double.IsNaN(a心[2]))
                            {
                                n质心Xmm = a心[0] * 1000.0;
                                n质心Ymm = a心[1] * 1000.0;
                                n质心Zmm = a心[2] * 1000.0;
                                b有质心 = true;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                追加诊断(s, "质量属性读取失败：" + ex.Message);
            }

            // 1.5) 优先按真实外圆柱面做同轴回转体校验：只有外圆柱面轴线全部同轴、端面垂直主轴、
            //      质心在主轴上的纯回转体才自动取外径/长度；折弯/多向结构不自动填尺寸并提示。
            //      宿主拿不到面几何时，才退回包围盒+体积估算并提示核对。
            bool b已定尺寸 = false;
            try
            {
                List<DpCost圆柱面> l外圆柱 = new List<DpCost圆柱面>();
                List<DpCost圆柱面> l内圆柱 = new List<DpCost圆柱面>();
                List<DpCost平面> l平面 = new List<DpCost平面>();
                string s几何原因;
                if (收集实体几何(o零件, l外圆柱, l内圆柱, l平面, out s几何原因))
                {
                    DpCost回转判定 j = DpCostGeometry.判定回转体(
                        l外圆柱, l内圆柱, l平面, Math.Max(0, s.n表面积dm2) * 10000.0,
                        b有质心, n质心Xmm, n质心Ymm, n质心Zmm);
                    if (j.b完成)
                    {
                        s.b已做回转校验 = true;
                        s.b是纯回转体 = j.b是纯回转体;
                        s.s回转结论 = j.s结论 ?? "";
                        s.s回转提示 = j.s提示 ?? "";
                        s.s回转备注 = j.s备注 ?? "";
                        if (j.b是纯回转体)
                        {
                            double n轴长, n轴径;
                            int n缺采样面;
                            if (取轴向范围mm(o零件, j, out n轴长, out n轴径, out n缺采样面))
                            {
                                s.n外径mm = Math.Round(n轴径, 4);
                                s.n零件长度mm = Math.Round(n轴长, 4);
                                s.b非回转体提示 = false;
                                b已定尺寸 = true;
                                if (n缺采样面 > 0) 追加诊断(s, "部分面未取得三角采样，自动尺寸请核对");
                            }
                            else
                            {
                                s.b已做回转校验 = false;
                                s.b是纯回转体 = false;
                                s.s回转结论 = "";
                                s.s回转提示 = "";
                                s.s回转备注 = "";
                                追加诊断(s, "实体轮廓采样失败，回转尺寸退回包围盒估算");
                            }
                        }
                        else
                        {
                            // 明确判为非纯回转体：不自动填尺寸，但保留手工填写继续测算的入口。
                            s.n外径mm = 0;
                            s.n零件长度mm = 0;
                            s.b非回转体提示 = true;
                            b已定尺寸 = true;
                            追加诊断(s, "回转校验未通过：" + j.s结论);
                        }
                    }
                    else
                    {
                        追加诊断(s, "回转体几何校验未完成，退回包围盒估算");
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(s几何原因))
                        追加诊断(s, "回转体几何校验不可用（" + s几何原因 + "），退回包围盒估算");
                }
            }
            catch (Exception ex)
            {
                追加诊断(s, "回转体几何校验异常（" + ex.Message + "），退回包围盒估算");
            }

            if (!b已定尺寸)
            {
                double n推断外径, n推断长度;
                bool b非回转体;
                DpCostGeometry.推断回转尺寸(a盒, s.n体积cm3, out n推断外径, out n推断长度, out b非回转体);
                s.n外径mm = n推断外径;
                s.n零件长度mm = n推断长度;
                s.b非回转体提示 = b非回转体;
            }

            // 3) 模型材质名
            try
            {
                string s库 = "";
                string s名 = o零件.GetMaterialPropertyName2("", out s库);
                if (!string.IsNullOrWhiteSpace(s名))
                {
                    s.s材质名 = s名.Trim();
                    s.s材质来源 = string.IsNullOrWhiteSpace(s库) ? "模型材质" : "模型材质（" + s库.Trim() + "）";
                }
            }
            catch { }
            if (s.s材质名.Length == 0)
            {
                try
                {
                    string s名 = o零件文档.MaterialUserName;
                    if (!string.IsNullOrWhiteSpace(s名) && !s名.Trim().StartsWith("@"))
                        s.s材质名 = s名.Trim();
                }
                catch { }
            }

            // 4) 图号：自定义属性“图号”优先，其次文件名/路径里的 DP 图号，最后工程图标题。
            string s图号 = "";
            try
            {
                string s值 = o零件文档.get_CustomInfo("图号");
                if (!string.IsNullOrWhiteSpace(s值)) s图号 = DpCostCalc.取图号(s值);
            }
            catch { }
            if (s图号.Length == 0 && !string.IsNullOrWhiteSpace(s.s零件标题))
                s图号 = DpCostCalc.取图号(s.s零件标题);
            if (s图号.Length == 0 && !string.IsNullOrWhiteSpace(s.s零件路径))
                s图号 = DpCostCalc.取图号(s.s零件路径);
            if (s图号.Length == 0 && !string.IsNullOrWhiteSpace(s.s当前文档标题))
                s图号 = DpCostCalc.取图号(s.s当前文档标题);
            s.s图号 = s图号;

            s.b成功 = true;
            if (s.b已做回转校验 && !s.b是纯回转体)
            {
                写日志("取数完成但回转校验未通过：" + s.s来源 + " " + s.s图号 + " " + s.s回转结论);
            }
            else
            {
                写日志("取数成功：" + s.s来源 + " " + s.s图号 + " Ø" + DpCostCalc.数(s.n外径mm, 3)
                    + "×" + DpCostCalc.数(s.n零件长度mm, 3) + "mm 体积" + DpCostCalc.数(s.n体积cm3, 4)
                    + "cm³ 表面积" + DpCostCalc.数(s.n表面积dm2, 4) + "dm² 质量" + DpCostCalc.数(s.n模型质量g, 3) + "g 材质" + s.s材质名
                    + (s.b已做回转校验 ? " 回转=" + s.s回转结论 : ""));
            }
            return s;
        }

        static double[] 取包围盒mm(IPartDoc o零件)
        {
            try
            {
                object o箱 = o零件.GetPartBox(true);
                double[] a = o箱 as double[];
                if (a == null && o箱 is Array)
                {
                    Array ar = (Array)o箱;
                    if (ar.Length >= 6)
                    {
                        a = new double[6];
                        for (int i = 0; i < 6; i++) a[i] = Convert.ToDouble(ar.GetValue(i));
                    }
                }
                if (a == null || a.Length < 6) return null;
                return new double[]
                {
                    Math.Abs(a[3] - a[0]) * 1000.0,
                    Math.Abs(a[4] - a[1]) * 1000.0,
                    Math.Abs(a[5] - a[2]) * 1000.0
                };
            }
            catch { return null; }
        }

        // ---- 实体面几何读取（回转体校验） ----

        static bool 收集实体几何(IPartDoc o零件,
            List<DpCost圆柱面> l外圆柱, List<DpCost圆柱面> l内圆柱, List<DpCost平面> l平面,
            out string s原因)
        {
            s原因 = "";
            int n圆柱无法判定 = 0;
            try
            {
                object[] a实体 = 转对象数组(o零件.GetBodies2((int)swBodyType_e.swSolidBody, true));
                if (a实体.Length == 0)
                {
                    s原因 = "没有可见实体";
                    return false;
                }
                for (int i = 0; i < a实体.Length; i++)
                {
                    Body2 o体 = a实体[i] as Body2;
                    if (o体 == null) continue;
                    object[] a面 = 转对象数组(o体.GetFaces());
                    for (int k = 0; k < a面.Length; k++)
                    {
                        Face2 o面 = a面[k] as Face2;
                        if (o面 == null) continue;
                        Surface o表 = null;
                        try { o表 = o面.GetSurface() as Surface; } catch { }
                        if (o表 == null) continue;
                        bool b圆柱 = false, b平面 = false;
                        try
                        {
                            b圆柱 = o表.IsCylinder();
                            if (!b圆柱) b平面 = o表.IsPlane();
                        }
                        catch { continue; }
                        if (!b圆柱 && !b平面) continue;

                        double n面积 = 0;
                        try { n面积 = o面.GetArea() * 1e6; } catch { }
                        if (double.IsNaN(n面积) || double.IsInfinity(n面积) || n面积 < 0) n面积 = 0;

                        if (b圆柱)
                        {
                            double[] a参 = null;
                            try { a参 = 取double数组(o表.CylinderParams); } catch { }
                            if (a参 == null || a参.Length < 7) continue;
                            double ux, uy, uz;
                            if (!单位向量(a参[3], a参[4], a参[5], out ux, out uy, out uz))
                            {
                                n圆柱无法判定++;
                                continue;
                            }
                            float[] a三, a法;
                            bool b有采样 = 取圆柱采样(o面, out a三, out a法);
                            int i内外 = b有采样 ? 圆柱面内外(a三, a法, a参) : 0;
                            if (i内外 == 0)
                            {
                                n圆柱无法判定++;
                                continue;
                            }
                            DpCost圆柱面 c = new DpCost圆柱面();
                            c.n原点Xmm = a参[0] * 1000.0;
                            c.n原点Ymm = a参[1] * 1000.0;
                            c.n原点Zmm = a参[2] * 1000.0;
                            c.n轴X = ux;
                            c.n轴Y = uy;
                            c.n轴Z = uz;
                            c.n半径mm = a参[6] * 1000.0;
                            c.n面积mm2 = n面积;
                            if (i内外 > 0) l外圆柱.Add(c);
                            else l内圆柱.Add(c);
                        }
                        else
                        {
                            double[] a参 = null;
                            try { a参 = 取double数组(o表.PlaneParams); } catch { }
                            if (a参 == null || a参.Length < 3) continue;
                            double nx, ny, nz;
                            if (!单位向量(a参[0], a参[1], a参[2], out nx, out ny, out nz)) continue;
                            DpCost平面 p = new DpCost平面();
                            p.n法向X = nx;
                            p.n法向Y = ny;
                            p.n法向Z = nz;
                            p.n面积mm2 = n面积;
                            l平面.Add(p);
                        }
                    }
                }
                if (n圆柱无法判定 > 0)
                {
                    s原因 = n圆柱无法判定 + " 个圆柱面无法判定内外侧（三角采样缺失）";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                s原因 = ex.Message;
                return false;
            }
        }

        static bool 取圆柱采样(Face2 o面, out float[] a三角, out float[] a法向)
        {
            a三角 = null;
            a法向 = null;
            try { a三角 = 取float数组(o面.GetTessTriangles(true)); } catch { }
            try { a法向 = 取float数组(o面.GetTessNorms()); } catch { }
            return a三角 != null && a法向 != null && a三角.Length >= 9 && a法向.Length >= 9;
        }

        // 三角采样单位为米；用三角面片法向点乘“离开圆柱轴线的径向”判断内外侧：
        // 外圆柱法向朝外（点积合计>0），内孔法向朝轴心（<0）。
        static int 圆柱面内外(float[] a三角, float[] a法向, double[] a参)
        {
            if (a三角 == null || a法向 == null) return 0;
            double ox = a参[0], oy = a参[1], oz = a参[2];
            double ux, uy, uz;
            if (!单位向量(a参[3], a参[4], a参[5], out ux, out uy, out uz)) return 0;
            int n三角 = Math.Min(a三角.Length, a法向.Length) / 9;
            if (n三角 <= 0) return 0;
            double n合计 = 0;
            for (int t = 0; t < n三角; t++)
            {
                int b = t * 9;
                double cx = (a三角[b] + a三角[b + 3] + a三角[b + 6]) / 3.0;
                double cy = (a三角[b + 1] + a三角[b + 4] + a三角[b + 7]) / 3.0;
                double cz = (a三角[b + 2] + a三角[b + 5] + a三角[b + 8]) / 3.0;
                double nx = (a法向[b] + a法向[b + 3] + a法向[b + 6]) / 3.0;
                double ny = (a法向[b + 1] + a法向[b + 4] + a法向[b + 7]) / 3.0;
                double nz = (a法向[b + 2] + a法向[b + 5] + a法向[b + 8]) / 3.0;
                double rx = cx - ox, ry = cy - oy, rz = cz - oz;
                double n轴投 = rx * ux + ry * uy + rz * uz;
                rx -= n轴投 * ux;
                ry -= n轴投 * uy;
                rz -= n轴投 * uz;
                n合计 += nx * rx + ny * ry + nz * rz;
            }
            if (n合计 > 0) return 1;
            if (n合计 < 0) return -1;
            return 0;
        }

        // 沿已确认的回转主轴投影全部实体面三角采样，得到零件长度与最大外径。
        // 不再依赖全局包围盒，斜放/带小台阶的纯回转体也能沿真实轴线取数。
        static bool 取轴向范围mm(IPartDoc o零件, DpCost回转判定 j,
            out double n长度mm, out double n外径mm, out int n缺采样面)
        {
            n长度mm = 0;
            n外径mm = 0;
            n缺采样面 = 0;
            double n最小 = double.MaxValue, n最大 = double.MinValue, n最大半径 = 0;
            long n点数 = 0;
            try
            {
                object[] a实体 = 转对象数组(o零件.GetBodies2((int)swBodyType_e.swSolidBody, true));
                for (int i = 0; i < a实体.Length; i++)
                {
                    Body2 o体 = a实体[i] as Body2;
                    if (o体 == null) continue;
                    object[] a面 = 转对象数组(o体.GetFaces());
                    for (int k = 0; k < a面.Length; k++)
                    {
                        Face2 o面 = a面[k] as Face2;
                        if (o面 == null) continue;
                        float[] a三角 = null;
                        try { a三角 = 取float数组(o面.GetTessTriangles(true)); } catch { }
                        if (a三角 == null || a三角.Length < 9)
                        {
                            n缺采样面++;
                            continue;
                        }
                        int n顶点 = a三角.Length / 3;
                        for (int v = 0; v < n顶点; v++)
                        {
                            int b = v * 3;
                            double x = a三角[b] * 1000.0;
                            double y = a三角[b + 1] * 1000.0;
                            double z = a三角[b + 2] * 1000.0;
                            double wx = x - j.n轴原点Xmm;
                            double wy = y - j.n轴原点Ymm;
                            double wz = z - j.n轴原点Zmm;
                            double t = wx * j.n轴X + wy * j.n轴Y + wz * j.n轴Z;
                            double rx = wx - t * j.n轴X;
                            double ry = wy - t * j.n轴Y;
                            double rz = wz - t * j.n轴Z;
                            double r = Math.Sqrt(rx * rx + ry * ry + rz * rz);
                            if (t < n最小) n最小 = t;
                            if (t > n最大) n最大 = t;
                            if (r > n最大半径) n最大半径 = r;
                            n点数++;
                        }
                    }
                }
            }
            catch
            {
                return false;
            }
            if (n点数 == 0) return false;
            n长度mm = n最大 - n最小;
            n外径mm = n最大半径 * 2.0;
            return n长度mm > 1e-9 && n外径mm > 1e-9;
        }

        static bool 单位向量(double x, double y, double z, out double ux, out double uy, out double uz)
        {
            ux = uy = uz = 0;
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)
                || double.IsNaN(z) || double.IsInfinity(z)) return false;
            double n长 = Math.Sqrt(x * x + y * y + z * z);
            if (n长 <= 1e-12) return false;
            ux = x / n长;
            uy = y / n长;
            uz = z / n长;
            return true;
        }

        static object[] 转对象数组(object o)
        {
            if (o == null) return new object[0];
            object[] a = o as object[];
            if (a != null) return a;
            Array ar = o as Array;
            if (ar == null) return new object[0];
            object[] r = new object[ar.Length];
            for (int i = 0; i < ar.Length; i++) r[i] = ar.GetValue(i);
            return r;
        }

        static float[] 取float数组(object o)
        {
            if (o == null) return null;
            float[] f = o as float[];
            if (f != null) return f;
            double[] d = o as double[];
            if (d != null)
            {
                float[] r = new float[d.Length];
                for (int i = 0; i < d.Length; i++) r[i] = (float)d[i];
                return r;
            }
            Array ar = o as Array;
            if (ar == null) return null;
            float[] rf = new float[ar.Length];
            for (int i = 0; i < ar.Length; i++) rf[i] = Convert.ToSingle(ar.GetValue(i), CultureInfo.InvariantCulture);
            return rf;
        }

        static double[] 取double数组(object o)
        {
            if (o == null) return null;
            double[] d = o as double[];
            if (d != null) return d;
            float[] f = o as float[];
            if (f != null)
            {
                double[] r = new double[f.Length];
                for (int i = 0; i < f.Length; i++) r[i] = f[i];
                return r;
            }
            Array ar = o as Array;
            if (ar == null) return null;
            double[] rd = new double[ar.Length];
            for (int i = 0; i < ar.Length; i++) rd[i] = Convert.ToDouble(ar.GetValue(i), CultureInfo.InvariantCulture);
            return rd;
        }

        static void 追加诊断(Dp成本取数 s, string s文本)
        {
            if (s == null || string.IsNullOrEmpty(s文本)) return;
            if (string.IsNullOrEmpty(s.s诊断)) s.s诊断 = s文本;
            else s.s诊断 += "；" + s文本;
        }

        static string 安全路径(IModelDoc2 d)
        {
            try { return d == null ? "" : (d.GetPathName() ?? ""); }
            catch { return ""; }
        }

        static string 安全标题(IModelDoc2 d)
        {
            try { return d == null ? "" : (d.GetTitle() ?? ""); }
            catch { return ""; }
        }

        static string 文件名(string s路径, IModelDoc2 d)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(s路径)) return Path.GetFileName(s路径);
            }
            catch { }
            return 安全标题(d);
        }

        static void 写日志(string s文本)
        {
            try { DpCostLog.写(s文本); } catch { }
        }
    }
}