using System;
using System.Collections.Generic;
using System.Globalization;

namespace DpCostSw
{
    // 宿主从当前激活配置的实体面提取的圆柱面（毫米/单位法向）。
    public sealed class DpCost圆柱面
    {
        public double n原点Xmm, n原点Ymm, n原点Zmm;
        public double n轴X, n轴Y, n轴Z;
        public double n半径mm;
        public double n面积mm2;
    }

    // 宿主从实体提取的平面（法向为单位向量，面积为 mm²）。
    public sealed class DpCost平面
    {
        public double n法向X, n法向Y, n法向Z;
        public double n面积mm2;
    }

    public sealed class DpCost回转判定
    {
        public bool b完成;
        public bool b是纯回转体;
        public bool b阻断自动计算;
        public double n轴原点Xmm, n轴原点Ymm, n轴原点Zmm;
        public double n轴X, n轴Y, n轴Z;
        public double n主轴半径mm;
        public string s结论 = "";
        public string s提示 = "";
        public string s备注 = "";
    }

    public static class DpCostGeometry
    {
        // 由 SolidWorks 轴对齐包围盒（AABB）和模型体积推断车制件回转尺寸。
        // 兼容宿主拿不到圆柱面几何时的兜底路径；正常路径优先使用下方“判定回转体”。
        public static void 推断回转尺寸(double[] a盒, double n体积cm3,
            out double n外径mm, out double n长度mm, out bool b非回转体提示)
        {
            n外径mm = 0;
            n长度mm = 0;
            b非回转体提示 = false;
            if (a盒 == null || a盒.Length < 3) return;

            double[] a = new double[3];
            for (int i = 0; i < 3; i++)
            {
                double v = a盒[i];
                if (double.IsNaN(v) || double.IsInfinity(v) || v < 0) v = 0;
                a[i] = v;
            }
            Array.Sort(a);
            double d0 = a[0], d1 = a[1], d2 = a[2];
            if (d2 <= 1e-9)
            {
                n外径mm = 0;
                n长度mm = 0;
                b非回转体提示 = false;
                return;
            }

            double n容差 = Math.Max(1e-4, d2 * 0.002); // 0.2% 相对容差，兼容浮点/倒角造成的极小差异
            bool b大两维相等 = Math.Abs(d2 - d1) <= n容差;
            bool b小两维相等 = Math.Abs(d1 - d0) <= n容差;

            double n直径, n长度;
            if (b大两维相等)
            {
                // 短盘/圆片：两个大维度相等才是直径，最小维度是长度（如 Ø20×2）。
                n直径 = (d1 + d2) / 2.0;
                n长度 = d0;
            }
            else if (b小两维相等)
            {
                // 长轴零件：两个小维度相等是直径，最大维度是长度（如 Ø10×35）。
                n直径 = (d0 + d1) / 2.0;
                n长度 = d2;
            }
            else
            {
                // 三向都不等：按原口径近似取中间值为直径、最大值为长度，但提示用户核对（可能非回转体或轴向未对齐）。
                n直径 = d1;
                n长度 = d2;
                b非回转体提示 = true;
            }

            // 体积校验：实体体积不可能大于同直径×长度的圆柱包围体积。
            // 若明显更大（如方料/方块/六角料，体积比约 1.05~1.27），说明不是该圆柱，提示用户核对。
            double n体积mm3 = (double.IsNaN(n体积cm3) || double.IsInfinity(n体积cm3) || n体积cm3 < 0) ? 0 : n体积cm3 * 1000.0;
            double n圆柱体积 = Math.PI * Math.Pow(n直径 / 2.0, 2) * n长度;
            if (n体积mm3 > 1e-9 && n圆柱体积 > 1e-9 && n体积mm3 > n圆柱体积 * 1.10)
                b非回转体提示 = true;

            n外径mm = Math.Round(n直径, 4);
            n长度mm = Math.Round(n长度, 4);
        }

        // 真正的回转体判定：以面积最大的外圆柱面轴线为主轴，要求其余外圆柱面轴线与主轴平行且共线；
        // 端面/台阶等平面必须垂直于主轴；质心必须落在主轴附近。折弯件（两段轴线成 90° 等）会被拦截。
        // l内圆柱 仅用于非阻断提示横向内孔，不参与外轮廓同轴判断。
        public static DpCost回转判定 判定回转体(
            IList<DpCost圆柱面> l外圆柱,
            IList<DpCost圆柱面> l内圆柱,
            IList<DpCost平面> l平面,
            double n总表面积mm2,
            bool b有质心, double n质心Xmm, double n质心Ymm, double n质心Zmm)
        {
            DpCost回转判定 j = new DpCost回转判定();
            j.b完成 = true;
            j.b是纯回转体 = false;
            j.b阻断自动计算 = true;

            DpCost圆柱面 o主 = null;
            for (int i = 0; l外圆柱 != null && i < l外圆柱.Count; i++)
            {
                DpCost圆柱面 c = l外圆柱[i];
                if (!有效圆柱(c)) continue;
                if (o主 == null || c.n面积mm2 > o主.n面积mm2) o主 = c;
            }
            if (o主 == null)
                return 判定失败(j, "未识别到外圆柱面（可能为方料/六角料或非回转体）");

            double ux, uy, uz;
            if (!取单位向量(o主.n轴X, o主.n轴Y, o主.n轴Z, out ux, out uy, out uz))
                return 判定失败(j, "外圆柱面轴线无效，无法校验回转体");

            j.n轴原点Xmm = o主.n原点Xmm;
            j.n轴原点Ymm = o主.n原点Ymm;
            j.n轴原点Zmm = o主.n原点Zmm;
            j.n轴X = ux;
            j.n轴Y = uy;
            j.n轴Z = uz;
            j.n主轴半径mm = Math.Max(0, o主.n半径mm);

            const double n平行阈值 = 0.9999619230641713; // cos(0.5°)
            double n同轴容差 = Math.Max(0.02, 0.002 * 2.0 * j.n主轴半径mm);

            for (int i = 0; l外圆柱 != null && i < l外圆柱.Count; i++)
            {
                DpCost圆柱面 c = l外圆柱[i];
                if (!有效圆柱(c)) continue;
                double cx, cy, cz;
                if (!取单位向量(c.n轴X, c.n轴Y, c.n轴Z, out cx, out cy, out cz)) continue;

                double n点积 = Math.Abs(ux * cx + uy * cy + uz * cz);
                if (n点积 < n平行阈值)
                {
                    double n角度 = Math.Acos(Math.Max(-1.0, Math.Min(1.0, n点积))) * 180.0 / Math.PI;
                    string s角 = n角度.ToString("0.#", CultureInfo.InvariantCulture);
                    return 判定失败(j, "外圆柱面轴线方向不一致（与主轴夹角约 " + s角 + "°），疑似折弯/多向结构");
                }

                double n偏 = 到轴线距离(c.n原点Xmm, c.n原点Ymm, c.n原点Zmm, j);
                if (n偏 > n同轴容差)
                {
                    return 判定失败(j, "存在与主轴偏心 " + n偏.ToString("0.###", CultureInfo.InvariantCulture)
                        + " mm 的外圆柱面，疑似非回转/多轴结构");
                }
            }

            // 纯回转体的所有平面（端面、台阶面）都应垂直于主轴；与主轴平行的平面多为铣扁/方身/槽，斜面也是非回转特征。
            double n平阈值 = Math.Max(0.05, Math.Max(0.0, n总表面积mm2) * 0.001);
            for (int i = 0; l平面 != null && i < l平面.Count; i++)
            {
                DpCost平面 p = l平面[i];
                if (p == null || p.n面积mm2 < n平阈值) continue;
                double px, py, pz;
                if (!取单位向量(p.n法向X, p.n法向Y, p.n法向Z, out px, out py, out pz)) continue;
                double n点积 = Math.Abs(ux * px + uy * py + uz * pz);
                if (n点积 < 0.999)
                {
                    if (n点积 <= 0.05)
                        return 判定失败(j, "存在与外圆柱主轴平行的平面，疑似铣扁/方身/槽等非圆特征");
                    return 判定失败(j, "存在与主轴不垂直的平面，疑似斜面/非回转特征");
                }
            }

            if (b有质心)
            {
                double n偏 = 到轴线距离(n质心Xmm, n质心Ymm, n质心Zmm, j);
                double n质心容差 = Math.Max(0.1, 0.03 * 2.0 * j.n主轴半径mm);
                if (n偏 > n质心容差)
                {
                    return 判定失败(j, "质心偏离回转轴 " + n偏.ToString("0.###", CultureInfo.InvariantCulture)
                        + " mm，疑似非对称/折弯结构");
                }
            }

            // 内孔若与主轴横向，属于二道工序常见侧孔；只提示，不阻断车制外轮廓取数。
            bool b横向内孔 = false;
            for (int i = 0; l内圆柱 != null && i < l内圆柱.Count; i++)
            {
                DpCost圆柱面 c = l内圆柱[i];
                if (!有效圆柱(c)) continue;
                double cx, cy, cz;
                if (!取单位向量(c.n轴X, c.n轴Y, c.n轴Z, out cx, out cy, out cz)) continue;
                double n点积 = Math.Abs(ux * cx + uy * cy + uz * cz);
                if (n点积 < n平行阈值)
                {
                    b横向内孔 = true;
                    break;
                }
            }

            j.b是纯回转体 = true;
            j.b阻断自动计算 = false;
            j.s结论 = "纯同轴回转体";
            if (b横向内孔)
                j.s备注 = "检测到横向内孔（侧向孔）；外径与长度仍按外圆柱主轴取值，侧孔加工请确认已计入二道工序。";
            return j;
        }

        static bool 有效圆柱(DpCost圆柱面 c)
        {
            if (c == null) return false;
            if (double.IsNaN(c.n半径mm) || double.IsInfinity(c.n半径mm) || c.n半径mm <= 1e-5) return false;
            if (double.IsNaN(c.n面积mm2) || double.IsInfinity(c.n面积mm2) || c.n面积mm2 <= 1e-5) return false;
            if (double.IsNaN(c.n原点Xmm) || double.IsInfinity(c.n原点Xmm)
                || double.IsNaN(c.n原点Ymm) || double.IsInfinity(c.n原点Ymm)
                || double.IsNaN(c.n原点Zmm) || double.IsInfinity(c.n原点Zmm)) return false;
            return true;
        }

        static bool 取单位向量(double x, double y, double z, out double ux, out double uy, out double uz)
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

        static double 到轴线距离(double x, double y, double z, DpCost回转判定 j)
        {
            double wx = x - j.n轴原点Xmm;
            double wy = y - j.n轴原点Ymm;
            double wz = z - j.n轴原点Zmm;
            double t = wx * j.n轴X + wy * j.n轴Y + wz * j.n轴Z;
            double rx = wx - t * j.n轴X;
            double ry = wy - t * j.n轴Y;
            double rz = wz - t * j.n轴Z;
            return Math.Sqrt(rx * rx + ry * ry + rz * rz);
        }

        static DpCost回转判定 判定失败(DpCost回转判定 j, string s结论)
        {
            j.b是纯回转体 = false;
            j.b阻断自动计算 = true;
            j.s结论 = s结论;
            j.s提示 = "检测到非纯回转体：" + s结论 + "。未自动填入外径与零件长度；如确认可按车制毛坯估算，请手动填写料棒外径/零件长度（折弯/多向加工未计入）。";
            return j;
        }
    }
}