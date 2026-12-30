using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swpublished;
using SolidWorks.Interop.swconst;

namespace DpCostSw
{
    // SolidWorks Add-in 入口。GUID / ProgId 必须与安装脚本里的注册信息一致。
    // 产品对外名称为 HTSW工具箱；程序集与 CLSID 沿用旧标识，保证覆盖安装无重复加载项。
    [ComVisible(true)]
    [Guid("B43914BF-D9D8-49AE-BC57-C39EBC709C62")]
    [ProgId("DpCostSw.Addin")]
    public class DpCostAddin : ISwAddin
    {
        ISldWorks o应用;
        int iCookie;
        DpCostRibbon o功能区;
        DpCostTaskPane o任务窗格;

        class 菜单记录
        {
            public int i类型;
            public int i菜单ID;
            public List<int> l项ID = new List<int>();
        }
        readonly List<菜单记录> l菜单 = new List<菜单记录>();

        public bool ConnectToSW(object ThisSW, int Cookie)
        {
            try
            {
                o应用 = ThisSW as ISldWorks;
                iCookie = Cookie;
                if (o应用 == null) return false;
                o应用.SetAddinCallbackInfo2(0, this, iCookie);

                DpCostLog.写(DpBrand.产品名 + " 加载：v" + 版本() + "；" + 环境信息());

                o功能区 = new DpCostRibbon(o应用, iCookie);
                bool b功能区 = false;
                try { b功能区 = o功能区.创建(); }
                catch (Exception ex) { DpCostLog.写("创建功能区失败：" + ex.Message); }

                // 顶部菜单兜底入口（某些工作区会把第三方选项卡折叠）。
                try { 创建菜单(); }
                catch (Exception ex) { DpCostLog.写("创建顶部菜单失败：" + ex.Message); }

                // 右侧任务窗格作为分组工具箱入口。
                try
                {
                    o任务窗格 = new DpCostTaskPane(o应用, this);
                    if (!o任务窗格.创建())
                        DpCostLog.写("任务窗格不可用，保留功能区/菜单入口。");
                }
                catch (Exception ex) { DpCostLog.写("创建任务窗格异常：" + ex.Message); }

                DpCostLog.写(b功能区 ? "功能区可用，顶部菜单已创建。" : "功能区不可用，已创建顶部菜单。");
                return true;
            }
            catch (Exception ex)
            {
                DpCostLog.写("ConnectToSW 失败：" + ex);
                return false;
            }
        }

        public bool DisconnectFromSW()
        {
            try
            {
                if (o应用 != null)
                {
                    try { 移除菜单(); }
                    catch (Exception ex) { DpCostLog.写("移除顶部菜单失败：" + ex.Message); }
                }
                if (o任务窗格 != null)
                {
                    try { o任务窗格.移除(); }
                    catch (Exception ex) { DpCostLog.写("移除任务窗格失败：" + ex.Message); }
                    o任务窗格 = null;
                }
                if (o功能区 != null)
                {
                    try { o功能区.移除(); }
                    catch (Exception ex) { DpCostLog.写("移除功能区失败：" + ex.Message); }
                    o功能区 = null;
                }
                o应用 = null;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                DpCostLog.写(DpBrand.产品名 + " 已卸载。");
                return true;
            }
            catch (Exception ex)
            {
                DpCostLog.写("DisconnectFromSW 失败：" + ex);
                return false;
            }
        }

        void 创建菜单()
        {
            l菜单.Clear();
            string s菜单 = DpBrand.产品名 + "(&H)";
            int[] i类型 = new int[] { 1, 2, 3 }; // 零件/装配体/工程图
            foreach (int i in i类型)
            {
                菜单记录 记 = new 菜单记录();
                记.i类型 = i;
                try
                {
                    记.i菜单ID = o应用.AddMenu(i, s菜单, 0);
                    if (记.i菜单ID < 0) continue;
                }
                catch (Exception ex)
                {
                    DpCostLog.写("AddMenu 失败（类型 " + i + "）：" + ex.Message);
                    continue;
                }
                try
                {
                    int i计算 = o应用.AddMenuItem4(i, iCookie, "车制成本计算(&C)...@" + s菜单, 0,
                        "CmdCost", "EnableDoc", "计算当前图纸（车制零件）的成本价格", "");
                    int i注塑 = o应用.AddMenuItem4(i, iCookie, "注塑成本计算(&I)...@" + s菜单, 1,
                        "CmdInjection", "EnableAlways", "估算注塑件单件净成本（材料、机台、后处理、电镀、模具摊销）", "");
                    int i参数 = o应用.AddMenuItem4(i, iCookie, "材料与参数(&P)...@" + s菜单, 2,
                        "CmdParams", "EnableAlways", "维护材料库、镀种行情库、默认工艺、电镀默认与工序模板", "");
                    int i排序 = o应用.AddMenuItem4(i, iCookie, "零件自动排序(&S)...@" + s菜单, 3,
                        "CmdSort", "EnableSort", "按名称自然排序当前装配体的顶级零部件", "");
                    int i改名 = o应用.AddMenuItem4(i, iCookie, "配置改名(&R)...@" + s菜单, 4,
                        "CmdRenameConfig", "EnableRenameConfig", "列出当前零件/装配体的配置并批量改名（不自动保存）", "");
                    int i属性 = o应用.AddMenuItem4(i, iCookie, "图号分离(&N)...@" + s菜单, 5,
                        "CmdAttrSync", "EnableAttrSync", "自动识别零件/装配体，为当前文档补齐或升级图号/名称跟随文件名的属性代码与方程式", "");
                    int i表格 = o应用.AddMenuItem4(i, iCookie, "表格工具(&T)...@" + s菜单, 6,
                        "CmdTableTools", "EnableTableTools", "批量编辑工程图普通表格并一键整理格式（不自动保存）", "");
                    int i面板 = o应用.AddMenuItem4(i, iCookie, "表格面板(&M)...@" + s菜单, 7,
                        "CmdTablePanel", "EnableTablePanel", "原生表格操作面板：插删行列、合并、粘贴、查找替换与一键整理格式（不自动保存）", "");
                    int i更新 = o应用.AddMenuItem4(i, iCookie, "检查更新(&U)...@" + s菜单, 8,
                        "CmdCheckUpdate", "EnableAlways", "从项目 GitHub 批次 Release 检查并下载最新安装包", "");
                    int i关于 = o应用.AddMenuItem4(i, iCookie, "关于(&A)...@" + s菜单, 9,
                        "CmdAbout", "EnableAlways", "关于 " + DpBrand.产品名 + " SolidWorks 插件", "");
                    if (i计算 >= 0) 记.l项ID.Add(i计算);
                    if (i注塑 >= 0) 记.l项ID.Add(i注塑);
                    if (i参数 >= 0) 记.l项ID.Add(i参数);
                    if (i排序 >= 0) 记.l项ID.Add(i排序);
                    if (i改名 >= 0) 记.l项ID.Add(i改名);
                    if (i属性 >= 0) 记.l项ID.Add(i属性);
                    if (i表格 >= 0) 记.l项ID.Add(i表格);
                    if (i面板 >= 0) 记.l项ID.Add(i面板);
                    if (i更新 >= 0) 记.l项ID.Add(i更新);
                    if (i关于 >= 0) 记.l项ID.Add(i关于);
                    l菜单.Add(记);
                    DpCostLog.写("菜单项（类型 " + i + "）：计算=" + i计算 + "，注塑=" + i注塑 + "，参数=" + i参数
                        + "，排序=" + i排序 + "，配置改名=" + i改名 + "，图号分离=" + i属性 + "，表格工具=" + i表格
                        + "，表格面板=" + i面板 + "，检查更新=" + i更新 + "，关于=" + i关于);
                }
                catch (Exception ex)
                {
                    DpCostLog.写("创建菜单失败（类型 " + i + "）：" + ex.Message);
                }
            }
        }

        void 移除菜单()
        {
            if (o应用 == null) return;
            for (int k = 0; k < l菜单.Count; k++)
            {
                菜单记录 记 = l菜单[k];
                for (int j = 0; j < 记.l项ID.Count; j++)
                {
                    try
                    {
                        int i项 = 记.l项ID[j];
                        bool b父项也删 = j == 记.l项ID.Count - 1;
                        o应用.RemoveFromMenu(i项, 记.i类型, 0, b父项也删);
                    }
                    catch (Exception ex)
                    {
                        DpCostLog.写("移除菜单项失败（类型 " + 记.i类型 + "，ID " + 记.l项ID[j] + "）：" + ex.Message);
                    }
                }
            }
            l菜单.Clear();
        }

        // ---- SolidWorks 回调：必须是 public、无参 ----

        public void CmdCost()
        {
            try
            {
                string s版本 = 版本();
                Dp成本宿主 宿主 = new DpCostHost(o应用);
                using (DpWpfCostWindow 窗 = new DpWpfCostWindow(宿主, s版本))
                    窗.ShowDialog();
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdCost 失败：" + ex);
                MessageBox.Show("打开车制成本计算失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdInjection()
        {
            try
            {
                string s版本 = 版本();
                Dp成本宿主 宿主 = new DpCostHost(o应用);
                using (DpWpfInjectionWindow 窗 = new DpWpfInjectionWindow(宿主, s版本))
                    窗.ShowDialog();
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdInjection 失败：" + ex);
                MessageBox.Show("打开注塑成本计算失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdParams()
        {
            try
            {
                using (DpWpfCostSettingsWindow 窗 = new DpWpfCostSettingsWindow())
                    窗.ShowDialog();
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdParams 失败：" + ex);
                MessageBox.Show("打开材料与参数失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdSort()
        {
            try
            {
                DpSortHost.执行并提示(o应用);
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdSort 失败：" + ex);
                MessageBox.Show("零件自动排序失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdRenameConfig()
        {
            try
            {
                DpConfigRenameHost 宿主 = new DpConfigRenameHost(o应用);
                using (DpWpfConfigRenameWindow 窗 = new DpWpfConfigRenameWindow(宿主))
                    窗.ShowDialog();
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdRenameConfig 失败：" + ex);
                MessageBox.Show("打开配置改名失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdAttrSync()
        {
            try
            {
                DpAttrSyncHost.执行并提示(o应用);
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdAttrSync 失败：" + ex);
                MessageBox.Show("图号分离失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdTableTools()
        {
            try
            {
                DpTableHost 宿主 = new DpTableHost(o应用);
                using (DpReoTableWindow 窗 = new DpReoTableWindow(宿主))
                    窗.ShowDialog();
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdTableTools 失败：" + ex);
                MessageBox.Show("打开表格工具失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdTablePanel()
        {
            try
            {
                DpTableHost 宿主 = new DpTableHost(o应用);
                DpNativeTableWindow.打开或激活(宿主);
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdTablePanel 失败：" + ex);
                MessageBox.Show("打开表格面板失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void CmdCheckUpdate()
        {
            try
            {
                DpUpdateClient 客户端 = new DpUpdateClient();
                // 非模态独立 STA 线程窗口：不阻塞/不禁用 SolidWorks，下载后用户可正常关闭 SolidWorks 自动安装。
                DpWpfUpdateWindow.打开独立(客户端, 版本(), DpUpdateCore.当前批次);
            }
            catch (Exception ex)
            {
                DpCostLog.写("CmdCheckUpdate 失败：" + ex);
                MessageBox.Show("打开检查更新失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        public void CmdAbout()
        {
            try
            {
                string s版本 = 版本();
                string s = DpBrand.产品名 + " · SolidWorks 插件\r\n\r\n"
                    + "版本：" + s版本 + "（批次 " + DpUpdateCore.当前批次 + "）\r\n"
                    + "宿主：" + 环境信息() + "\r\n\r\n"
                    + "配置：" + DpCostStore.参数路径() + "\r\n"
                    + "日志：" + DpCostLog.日志路径();
                MessageBox.Show(s, "关于 " + DpBrand.产品名, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取版本信息失败：" + ex.Message, DpBrand.产品名 + " - 错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public int EnableDoc()
        {
            try { return o应用 != null && o应用.ActiveDoc != null ? 1 : 0; }
            catch { return 0; }
        }

        public int EnableSort()
        {
            try
            {
                IModelDoc2 o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2;
                if (o文档 == null) return 0;
                return o文档.GetType() == (int)swDocumentTypes_e.swDocASSEMBLY ? 1 : 0;
            }
            catch { return 0; }
        }

        public int EnableRenameConfig()
        {
            try
            {
                IModelDoc2 o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2;
                if (o文档 == null) return 0;
                int i类型 = o文档.GetType();
                return i类型 == (int)swDocumentTypes_e.swDocPART || i类型 == (int)swDocumentTypes_e.swDocASSEMBLY ? 1 : 0;
            }
            catch { return 0; }
        }

        public int EnableAttrSync()
        {
            try
            {
                IModelDoc2 o文档 = o应用 == null ? null : o应用.ActiveDoc as IModelDoc2;
                if (o文档 == null) return 0;
                int i类型 = o文档.GetType();
                return i类型 == (int)swDocumentTypes_e.swDocPART || i类型 == (int)swDocumentTypes_e.swDocASSEMBLY ? 1 : 0;
            }
            catch { return 0; }
        }

        public int EnableTableTools()
        {
            return 1;
        }

        public int EnableTablePanel()
        {
            return 1;
        }

        static string 版本()
        {
            try
            {
                return DpBrand.三段版本(Assembly.GetExecutingAssembly().GetName().Version);
            }
            catch { return "2.2.0"; }
        }

        string 环境信息()
        {
            try
            {
                if (o应用 == null) return "SolidWorks";
                return "SolidWorks " + (o应用.RevisionNumber() ?? "");
            }
            catch { return "SolidWorks"; }
        }
    }
}