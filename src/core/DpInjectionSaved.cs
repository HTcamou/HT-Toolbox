using System.Collections.Generic;

namespace DpCostSw
{
    // 注塑件按图号记忆：-1（或 -2）表示未保存，跟随自动读数/默认工艺。
    public class DpInjectionSaved
    {
        public string s材料 = "";
        public double n材料单价 = -1;
        public int i投影方向 = -2;       // -2 未保存；-1 自动；0/1/2 指定方向
        public int i投影面积手动 = -1;    // -1 未保存，0 自动估算，1 手动
        public double n投影面积cm2 = -1;
        public int i壁厚手动 = -1;
        public double n壁厚mm = -1;
        public int i模穴数 = -1;
        public int i周期手动 = -1;
        public double n周期s = -1;
        public double n损耗率 = -1;
        public double n回用率 = -1;
        public double n回收系数 = -1;
        public double n良率 = -1;
        public double n总量 = -1;
        public int i机台自动 = -1;
        public double n机台吨位 = -1;
        public double n机台小时费率 = -1;
        public List<DpInjectionPostOp> a后处理 = null;
        public double n模具费 = -1;
        public double n模具分摊数量 = -1;

        public int i电镀启用 = -1;
        public string s电镀名称 = "";
        public int i电镀计价 = -1;
        public double n电镀单价 = -1;
        public double n电镀面积 = -1;
        public int i电镀面积手动 = -1;
        public double n电镀厚度 = -1;
        public double n电镀加工费 = -1;
        public double n电镀损耗 = -1;
        public double n电镀最低消费 = -1;
        public double n电镀挂具费 = -1;
        public int i电镀用行情 = -1;

        public bool 为空()
        {
            return string.IsNullOrEmpty(s材料) && n材料单价 < 0 && i投影方向 < -1
                && i投影面积手动 < 0 && n投影面积cm2 < 0 && i壁厚手动 < 0 && n壁厚mm < 0
                && i模穴数 < 0 && i周期手动 < 0 && n周期s < 0 && n损耗率 < 0 && n回用率 < 0
                && n回收系数 < 0 && n良率 < 0 && n总量 < 0 && i机台自动 < 0 && n机台吨位 < 0
                && n机台小时费率 < 0 && a后处理 == null && n模具费 < 0 && n模具分摊数量 < 0
                && i电镀启用 < 0 && string.IsNullOrEmpty(s电镀名称) && i电镀计价 < 0
                && n电镀单价 < 0 && n电镀面积 < 0 && i电镀面积手动 < 0 && n电镀厚度 < 0
                && n电镀加工费 < 0 && n电镀损耗 < 0 && n电镀最低消费 < 0 && n电镀挂具费 < 0
                && i电镀用行情 < 0;
        }
    }
}