using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;

namespace DpCostSw
{
    // 检查更新窗口：通过项目批次 Release 检查最新批次，下载 HTSWToolbox_Setup.exe 并校验 SHA256。
    // 更新只走批次安装包同名覆盖，插件自身不直接替换 DLL。
    public sealed class DpWpfUpdateWindow : IDisposable
    {
        // 检查更新窗每次在独立 STA 线程打开，静态 Brush 若不冻结会在第二次打开时报跨线程 Freezable 异常。
        static Brush 冻结刷(byte r, byte g, byte b)
        {
            SolidColorBrush o刷 = new SolidColorBrush(Color.FromRgb(r, g, b));
            o刷.Freeze();
            return o刷;
        }
        static readonly Brush 刷蓝 = 冻结刷(0x26, 0x6F, 0xD3);
        static readonly Brush 刷绿 = 冻结刷(0x2A, 0x8A, 0x4B);
        static readonly Brush 刷橙 = 冻结刷(0xB8, 0x6A, 0x0B);
        static readonly Brush 刷红 = 冻结刷(0xC9, 0x3E, 0x3E);
        static readonly Brush 刷普通 = 冻结刷(0x7C, 0x8D, 0xA3);

        readonly Dp更新服务 o服务;
        readonly string s当前版本;
        readonly string s当前批次;
        readonly Func<bool> f宿主在运行;
        readonly Func<string, string> f启动等待安装;
        readonly Action<string> f启动安装程序;
        readonly bool b独立线程;
        readonly Window 窗;
        readonly Grid 根;
        readonly TextBlock StatusTitleText, CurrentInfoText, LatestInfoText, StatusBadgeText,
            DownloadHintText, DownloadPathText, FooterStatusText;
        readonly Border StatusBadge;
        readonly ProgressBar CheckProgress;
        readonly TextBox NotesText;
        readonly Button OpenReleaseButton, OpenFolderButton, DownloadButton, CloseButton, MinButton, WinCloseButton;

        DpReleaseInfo o最新发布;
        bool b检查中 = false;
        bool b下载中 = false;
        bool b已关闭 = false;
        bool b等待宿主关闭 = false;
        bool b安装已启动 = false;
        string s下载路径 = "";
        string s取消安装文件 = "";

        public DpWpfUpdateWindow(Dp更新服务 服务, string 当前版本, string 当前批次)
            : this(服务, 当前版本, 当前批次, DpUpdateCore.宿主在运行, DpUpdateCore.启动等待安装,
                DpUpdateCore.启动安装程序, false)
        {
        }

        public DpWpfUpdateWindow(Dp更新服务 服务, string 当前版本, string 当前批次,
            Func<bool> 宿主在运行, Func<string, string> 启动等待安装, Action<string> 启动安装程序, bool 独立线程)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("WPF 检查更新窗必须在 STA 线程打开。");
            if (服务 == null) throw new ArgumentNullException("服务");
            o服务 = 服务;
            s当前版本 = 当前版本 ?? "";
            s当前批次 = 当前批次 ?? "";
            f宿主在运行 = 宿主在运行;
            f启动等待安装 = 启动等待安装;
            f启动安装程序 = 启动安装程序;
            b独立线程 = 独立线程;

            根 = 加载界面();
            StatusTitleText = 查找<TextBlock>("StatusTitleText");
            CurrentInfoText = 查找<TextBlock>("CurrentInfoText");
            LatestInfoText = 查找<TextBlock>("LatestInfoText");
            StatusBadge = 查找<Border>("StatusBadge");
            StatusBadgeText = 查找<TextBlock>("StatusBadgeText");
            CheckProgress = 查找<ProgressBar>("CheckProgress");
            NotesText = 查找<TextBox>("NotesText");
            DownloadHintText = 查找<TextBlock>("DownloadHintText");
            DownloadPathText = 查找<TextBlock>("DownloadPathText");
            FooterStatusText = 查找<TextBlock>("FooterStatusText");
            OpenReleaseButton = 查找<Button>("OpenReleaseButton");
            OpenFolderButton = 查找<Button>("OpenFolderButton");
            DownloadButton = 查找<Button>("DownloadButton");
            CloseButton = 查找<Button>("CloseButton");
            MinButton = 查找<Button>("MinButton");
            WinCloseButton = 查找<Button>("WinCloseButton");

            窗 = new Window();
            窗.Title = DpBrand.窗口标题("检查更新");
            double n工作宽 = SystemParameters.WorkArea.Width;
            double n工作高 = SystemParameters.WorkArea.Height;
            double n初宽 = Math.Min(780, Math.Max(620, n工作宽 - 24));
            double n初高 = Math.Min(580, Math.Max(500, n工作高 - 24));
            窗.Width = n初宽;
            窗.Height = n初高;
            窗.MinWidth = Math.Min(680, n初宽);
            窗.MinHeight = Math.Min(500, n初高);
            窗.WindowStyle = WindowStyle.None;
            窗.ResizeMode = ResizeMode.CanResize;
            DpWpfWindowChrome.启用缩放(窗);
            窗.AllowsTransparency = false;
            窗.Background = Brushes.White;
            窗.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            窗.ShowInTaskbar = b独立线程;
            Grid 画布 = new Grid();
            画布.Background = Brushes.White;
            画布.Children.Add(根);
            窗.Content = 画布;
            // 独立线程 UI 异常兜底：只记录并改为失败提示，绝不让异常冒泡终止 SolidWorks 宿主。
            窗.Dispatcher.UnhandledException += delegate(object o发送者, DispatcherUnhandledExceptionEventArgs e)
            {
                try { DpCostLog.写("检查更新窗界面异常：" + (e.Exception == null ? "" : e.Exception.ToString())); } catch { }
                e.Handled = true;
                try
                {
                    if (!b已关闭)
                    {
                        b检查中 = false;
                        b下载中 = false;
                        CheckProgress.Visibility = Visibility.Collapsed;
                        显示检查失败("界面异常：" + (e.Exception == null ? "" : e.Exception.Message));
                    }
                }
                catch { }
            };
            DpWpfWindowChrome.启用圆角(窗);
            DpCostWindowIcon.应用(窗, 根, "update");
            if (!b独立线程)
            {
                IntPtr h宿主 = Process.GetCurrentProcess().MainWindowHandle;
                if (h宿主 != IntPtr.Zero)
                {
                    new WindowInteropHelper(窗).Owner = h宿主;
                    窗.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }
            }

            FrameworkElement o标题栏 = 根.FindName("TitleBar") as FrameworkElement;
            if (o标题栏 != null)
                o标题栏.MouseLeftButtonDown += delegate(object o发送者, MouseButtonEventArgs e)
                {
                    if (e.ButtonState != MouseButtonState.Pressed) return;
                    if (查找祖先<Button>(e.OriginalSource as DependencyObject) != null) return;
                    窗.DragMove();
                };
            MinButton.Click += delegate { 窗.WindowState = WindowState.Minimized; };
            WinCloseButton.Click += delegate { 窗.Close(); };
            CloseButton.Click += delegate { 窗.Close(); };
            OpenReleaseButton.Click += delegate { 打开Release页面(); };
            OpenFolderButton.Click += delegate { 打开下载目录(); };
            DownloadButton.Click += delegate { 开始下载(); };

            CurrentInfoText.Text = "当前版本：" + s当前版本 + "（批次 " + s当前批次 + "）";
            NotesText.Text = "";
            窗.Loaded += delegate { 开始检查(); };
            窗.Closed += delegate
            {
                b已关闭 = true;
                取消等待安装();
                if (b独立线程)
                {
                    try { Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
                    catch { }
                }
            };
        }

        public bool? ShowDialog()
        {
            return 窗.ShowDialog();
        }

        // 非模态独立 STA 线程打开：不阻塞 SolidWorks 主线程、不设 Owner 禁用宿主主窗口，
        // 用户可以先把安装包下完，再正常保存并关闭 SolidWorks，由后台守护进程继续自动安装。
        public static void 打开独立(Dp更新服务 服务, string 当前版本, string 当前批次)
        {
            Thread o线程 = new Thread(delegate()
            {
                try
                {
                    DpWpfUpdateWindow 窗 = new DpWpfUpdateWindow(服务, 当前版本, 当前批次,
                        DpUpdateCore.宿主在运行, DpUpdateCore.启动等待安装, DpUpdateCore.启动安装程序, true);
                    窗.窗.Show();
                    Dispatcher.Run();
                }
                catch (Exception ex)
                {
                    try { DpCostLog.写("独立检查更新窗打开失败：" + ex.Message); } catch { }
                }
            });
            o线程.SetApartmentState(ApartmentState.STA);
            o线程.IsBackground = true;
            o线程.Start();
        }

        void 取消等待安装()
        {
            try
            {
                if (b等待宿主关闭 && !b安装已启动 && s取消安装文件.Length > 0)
                    File.WriteAllText(s取消安装文件, "cancel", new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        public void Dispose()
        {
            b已关闭 = true;
            try { if (窗 != null && 窗.IsVisible) 窗.Close(); } catch { }
        }

        Grid 加载界面()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WpfUpdateWindow.xaml"))
            {
                if (s == null) throw new InvalidOperationException("缺少嵌入资源 WpfUpdateWindow.xaml。");
                using (XmlReader r = XmlReader.Create(s)) return (Grid)XamlReader.Load(r);
            }
        }

        T 查找<T>(string s名) where T : class
        {
            T t = 根.FindName(s名) as T;
            if (t == null) throw new InvalidOperationException("WPF 缺少控件：" + s名);
            return t;
        }

        static T 查找祖先<T>(DependencyObject o) where T : DependencyObject
        {
            while (o != null)
            {
                T t = o as T;
                if (t != null) return t;
                o = VisualTreeHelper.GetParent(o);
            }
            return null;
        }

        void 设状态(string 标题, string 徽标, Brush 徽标前景)
        {
            StatusTitleText.Text = 标题 ?? "";
            StatusBadgeText.Text = 徽标 ?? "";
            StatusBadgeText.Foreground = 徽标前景;
            if (徽标前景 == 刷红) StatusBadge.Background = new SolidColorBrush(Color.FromRgb(0xFD, 0xEC, 0xEC));
            else if (徽标前景 == 刷绿) StatusBadge.Background = new SolidColorBrush(Color.FromRgb(0xE9, 0xF6, 0xED));
            else if (徽标前景 == 刷橙) StatusBadge.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xE0));
            else StatusBadge.Background = new SolidColorBrush(Color.FromRgb(0xEA, 0xF2, 0xFF));
        }

        void 设页脚(string 文本, bool 错误)
        {
            FooterStatusText.Text = 文本 ?? "";
            FooterStatusText.Foreground = 错误 ? 刷红 : 刷普通;
            FooterStatusText.ToolTip = 文本 ?? "";
        }

        async void 开始检查()
        {
            if (b检查中) return;
            b检查中 = true;
            o最新发布 = null;
            s下载路径 = "";
            LatestInfoText.Text = "";
            NotesText.Text = "";
            DownloadPathText.Text = "";
            DownloadPathText.Visibility = Visibility.Collapsed;
            DownloadButton.Visibility = Visibility.Collapsed;
            DownloadButton.IsEnabled = false;
            OpenFolderButton.Visibility = Visibility.Collapsed;
            CheckProgress.Visibility = Visibility.Visible;
            CheckProgress.IsIndeterminate = true;
            DownloadHintText.Text = "正在从项目批次 Release 检查最新版本，请稍候…";
            设状态("正在检查更新…", "检查中", 刷蓝);
            设页脚("正在连接 GitHub Release…", false);
            string s版本 = s当前版本;
            string s批次 = s当前批次;
            try
            {
                DpUpdateCheckResult 结 = await Task.Run(delegate { return o服务.检查更新(s版本, s批次); });
                if (b已关闭) return;
                if (结 == null)
                {
                    显示检查失败("检查更新没有返回结果。");
                    return;
                }
                if (!结.成功)
                {
                    显示检查失败(string.IsNullOrEmpty(结.错误) ? "检查更新失败。" : 结.错误);
                    return;
                }
                o最新发布 = 结.最新发布;
                if (o最新发布 == null)
                {
                    显示检查失败("没有找到可用的批次 Release。");
                    return;
                }
                string s版本显示 = string.IsNullOrEmpty(o最新发布.版本) ? o最新发布.标题 : o最新发布.版本;
                string s最新 = "最新版本：" + s版本显示 + " · 批次 " + o最新发布.批次;
                if (!string.IsNullOrEmpty(o最新发布.发布时间))
                {
                    string s时间 = o最新发布.发布时间;
                    if (s时间.Length >= 10) s时间 = s时间.Substring(0, 10);
                    s最新 += " · 发布 " + s时间;
                }
                LatestInfoText.Text = s最新;
                NotesText.Text = DpUpdateCore.摘要文本(o最新发布);
                if (结.有更新)
                {
                    设状态("发现新版本 · 批次 " + o最新发布.批次, "发现新版本", 刷橙);
                    DownloadHintText.Text = "点击「下载安装包」获取该批次 " + DpUpdateCore.安装包资产名
                        + " 并校验 SHA256；下载完成后请保存并关闭 SolidWorks，关闭后会自动启动安装程序同名覆盖安装，无需卸载旧版；等待期间关闭本窗口会取消自动安装。";
                    DownloadButton.Content = "下载安装包";
                    DownloadButton.Visibility = Visibility.Visible;
                    DownloadButton.IsEnabled = true;
                    设页脚("发现新版本，当前版本 " + s当前版本 + "（批次 " + s当前批次 + "）。", false);
                }
                else
                {
                    设状态("已是最新版本", "已是最新", 刷绿);
                    DownloadHintText.Text = "当前插件版本不低于线上最新批次，无需更新。以后发布新批次时点击「检查更新」即可获取安装包。";
                    设页脚("当前版本 " + s当前版本 + "（批次 " + s当前批次 + "）已是最新。", false);
                }
            }
            catch (Exception ex)
            {
                if (!b已关闭) 显示检查失败(ex.Message);
            }
            finally
            {
                if (!b已关闭)
                {
                    b检查中 = false;
                    CheckProgress.Visibility = Visibility.Collapsed;
                }
            }
        }

        void 显示检查失败(string 错误)
        {
            string s错误 = string.IsNullOrEmpty(错误) ? "检查更新失败。" : 错误;
            o最新发布 = null;
            设状态("检查更新失败", "检查失败", 刷红);
            DownloadHintText.Text = "无法自动获取最新批次：" + s错误
                + "\r\n可点击「打开 Release 页面」在浏览器中查看并手动下载安装包。";
            DownloadButton.Visibility = Visibility.Collapsed;
            DownloadButton.IsEnabled = false;
            OpenFolderButton.Visibility = Visibility.Collapsed;
            设页脚("检查更新失败：" + s错误, true);
        }

        async void 开始下载()
        {
            if (b下载中 || o最新发布 == null) return;
            b下载中 = true;
            DownloadButton.IsEnabled = false;
            OpenFolderButton.Visibility = Visibility.Collapsed;
            DownloadPathText.Visibility = Visibility.Collapsed;
            CheckProgress.Visibility = Visibility.Visible;
            CheckProgress.IsIndeterminate = true;
            DownloadHintText.Text = "正在下载并校验批次安装包，请稍候…";
            设状态("正在下载安装包…", "下载中", 刷蓝);
            设页脚("正在下载安装包…", false);
            DpReleaseInfo o发布 = o最新发布;
            string s根 = DpUpdateCore.下载根目录();
            try
            {
                DpUpdateDownloadResult 结 = await Task.Run(delegate
                {
                    return o服务.下载安装包(o发布, s根, delegate(string s进度)
                    {
                        try
                        {
                            窗.Dispatcher.BeginInvoke(new Action(delegate
                            {
                                if (!b已关闭 && !string.IsNullOrEmpty(s进度)) 设页脚(s进度, false);
                            }));
                        }
                        catch { }
                    });
                });
                if (b已关闭) return;
                if (结 == null || !结.成功)
                {
                    显示下载失败(结 == null ? "下载安装包失败。" : (string.IsNullOrEmpty(结.错误) ? "下载安装包失败。" : 结.错误));
                    return;
                }
                s下载路径 = 结.安装包路径 ?? "";
                DownloadPathText.Text = "安装包：" + s下载路径 + "\r\nSHA256：" + (结.校验值 ?? "");
                DownloadPathText.Visibility = Visibility.Visible;
                OpenFolderButton.Visibility = Visibility.Visible;

                bool b宿主在 = f宿主在运行 != null && f宿主在运行();
                if (b宿主在)
                {
                    // 插件在 SLDWORKS.exe 进程内，不能自己等自己退出；交给独立隐藏守护进程等待 SW 关闭后启动安装包。
                    try
                    {
                        s取消安装文件 = f启动等待安装 == null ? "" : (f启动等待安装(s下载路径) ?? "");
                        b等待宿主关闭 = true;
                        if (b已关闭) { 取消等待安装(); return; }
                        设状态("请保存并关闭 SolidWorks", "等待关闭", 刷橙);
                        DownloadHintText.Text = "安装包已下载并校验 SHA256。请保存并关闭 SolidWorks，关闭后会自动启动安装程序同名覆盖安装（无需卸载旧版）。关闭本窗口将取消本次自动安装。";
                        DownloadButton.Visibility = Visibility.Collapsed;
                        设页脚("等待 SolidWorks 关闭，关闭后自动继续安装（关闭本窗口取消）…", false);
                        return;
                    }
                    catch (Exception ex启动)
                    {
                        设状态("自动安装启动失败", "启动失败", 刷红);
                        DownloadHintText.Text = "安装包已下载并校验 SHA256，但启动自动安装守护进程失败：" + ex启动.Message
                            + "\r\n请保存并关闭 SolidWorks 后点击「打开所在文件夹」手动运行安装包。";
                        DownloadButton.Content = "重新下载安装包";
                        DownloadButton.Visibility = Visibility.Visible;
                        DownloadButton.IsEnabled = true;
                        设页脚("自动安装启动失败：" + ex启动.Message, true);
                        return;
                    }
                }

                // SolidWorks 未运行：直接以管理员权限启动批次安装包（-Yes 同名覆盖）。
                try
                {
                    if (f启动安装程序 != null) f启动安装程序(s下载路径);
                    b安装已启动 = true;
                    设状态("安装程序已启动", "已启动安装", 刷绿);
                    DownloadHintText.Text = "安装程序已启动，请按提示完成安装；安装完成后重新打开 SolidWorks 即可。";
                    DownloadButton.Visibility = Visibility.Collapsed;
                    设页脚("安装程序已启动，请按提示完成安装。", false);
                }
                catch (Exception ex安装)
                {
                    设状态("启动安装程序失败", "启动失败", 刷红);
                    DownloadHintText.Text = "安装包已下载并校验 SHA256，但启动安装程序失败：" + ex安装.Message
                        + "\r\n请点击「打开所在文件夹」手动运行安装包。";
                    DownloadButton.Content = "重新下载安装包";
                    DownloadButton.Visibility = Visibility.Visible;
                    DownloadButton.IsEnabled = true;
                    设页脚("启动安装程序失败：" + ex安装.Message, true);
                }
            }
            catch (Exception ex)
            {
                if (!b已关闭) 显示下载失败(ex.Message);
            }
            finally
            {
                if (!b已关闭)
                {
                    b下载中 = false;
                    CheckProgress.Visibility = Visibility.Collapsed;
                    if (DownloadButton.Visibility == Visibility.Visible) DownloadButton.IsEnabled = true;
                }
            }
        }

        void 显示下载失败(string 错误)
        {
            string s错误 = string.IsNullOrEmpty(错误) ? "下载安装包失败。" : 错误;
            设状态("下载安装包失败", "下载失败", 刷红);
            DownloadHintText.Text = "下载或校验失败：" + s错误 + "\r\n可重试下载，或点击「打开 Release 页面」手动下载安装包。";
            DownloadButton.IsEnabled = true;
            设页脚("下载安装包失败：" + s错误, true);
        }

        void 打开Release页面()
        {
            string s地址 = o最新发布 != null && !string.IsNullOrWhiteSpace(o最新发布.页面地址)
                ? o最新发布.页面地址 : DpUpdateCore.发布页面地址;
            打开地址(s地址);
        }

        void 打开下载目录()
        {
            try
            {
                if (!string.IsNullOrEmpty(s下载路径) && File.Exists(s下载路径))
                {
                    ProcessStartInfo o启动 = new ProcessStartInfo("explorer.exe", "/select,\"" + s下载路径 + "\"");
                    o启动.UseShellExecute = true;
                    Process.Start(o启动);
                    return;
                }
                string s目录 = Path.Combine(DpUpdateCore.下载根目录(), o最新发布 == null ? "" : o最新发布.批次);
                if (Directory.Exists(s目录)) 打开地址(s目录);
                else 设页脚("还没有下载安装包。", true);
            }
            catch (Exception ex)
            {
                设页脚("打开文件夹失败：" + ex.Message, true);
            }
        }

        void 打开地址(string 地址)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(地址)) return;
                ProcessStartInfo o启动 = new ProcessStartInfo(地址);
                o启动.UseShellExecute = true;
                Process.Start(o启动);
            }
            catch (Exception ex)
            {
                设页脚("打开链接失败：" + ex.Message, true);
            }
        }
    }
}