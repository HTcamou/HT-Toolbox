using System;

namespace DpCostSw
{
    // 宿主（SolidWorks）一次性读出的图纸取数快照。core 不直接碰 COM。
    public class Dp成本取数
    {
        public bool b成功;
        public string s错误 = "";

        // 来源：当前零件 / 工程图引用 / 装配体选中 / 手工
        public string s来源 = "";
        public string s当前文档标题 = "";
        public string s当前文档路径 = "";
        public string s零件标题 = "";
        public string s零件路径 = "";
        public string s装配体标题 = "";
        public string s实例名 = "";
        public string s图号 = "";

        // 模型材质名与来源（模型材质）
        public string s材质名 = "";
        public string s材质来源 = "";

        // 包围盒三向尺寸（mm）与推断结果
        public double n包围盒Xmm;
        public double n包围盒Ymm;
        public double n包围盒Zmm;
        public double n外径mm;
        public double n零件长度mm;
        public bool b非回转体提示;

        // 几何回转校验：宿主读到真实实体面并完成外圆柱同轴校验时 b已做回转校验=true。
        // 校验未通过（折弯/多轴/扁位等）时 b是纯回转体=false，宿主不会自动填外径/长度。
        public bool b已做回转校验;
        public bool b是纯回转体;
        public string s回转结论 = "";
        public string s回转提示 = "";
        public string s回转备注 = "";

        // 体积（cm³）、模型质量（g，按模型材质密度）与表面积（dm²，供按面积电镀计价）
        public double n体积cm3;
        public double n模型质量g;
        public double n表面积dm2;

        // 诊断提示（可展示给用户）
        public string s诊断 = "";
    }

    // 窗口只通过这个接口向宿主取数，便于无 SolidWorks 的冒烟测试。
    public interface Dp成本宿主
    {
        Dp成本取数 取成本取数();
    }
}