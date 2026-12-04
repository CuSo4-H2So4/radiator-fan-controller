using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

namespace CPUwenduhuoqu
{
    /// <summary>
    /// 主窗体：读取本机 CPU/GPU 温度（LibreHardwareMonitor），每 5 秒交替以
    /// "CPUxx.x" / "GPUxx.x"（换行结尾）发送到串口，驱动 ESP32 风扇控制器；
    /// 最小化时隐藏到系统托盘。
    /// </summary>
    public partial class Form1 : Form
    {
        private const int UpdateIntervalMs = 5000;

        // 常驻的硬件监控实例：只创建/打开一次，不再每 5 秒 new + Open/Close
        private Computer computer;
        // 硬件监控实例的赋值（后台初始化）与释放（退出）来自不同线程，加锁避免"关闭后才初始化完成"的泄漏
        private readonly object hardwareLock = new object();

        private SerialPort serialPort;
        // 串口的打开/关闭/发送与退出清理可能来自不同线程（UI、定时器工作线程、串口事件线程），统一加锁
        private readonly object serialLock = new object();

        // 串口事件线程只置标志、不直接关串口（在事件回调线程里 Close 可能卡死），由下一次定时任务关闭
        private volatile SerialErrorReceivedEventArgs pendingSerialError;

        // 串口重连状态机（详见 "串口管理" region）：目标串口名、断开后的节拍计数与重试次数
        private string desiredPortName;
        private int faultedTicks;
        private int reconnectAttempts;

        private System.Windows.Forms.Timer updateTimer;
        // 当前正在执行的温度读取任务：退出时等它结束再释放串口/硬件监控
        private Task updateTask;

        // 系统托盘：最小化时隐藏窗口，只留托盘图标
        private System.Windows.Forms.NotifyIcon trayIcon;
        private System.Windows.Forms.ContextMenuStrip trayMenu;

        // 交替发送计数器：偶数拍发 CPU，奇数拍发 GPU
        private int timerCounter = 0;

        // 防止上一次读取尚未完成时定时器重入
        private volatile bool isUpdating = false;

        // 窗体已进入关闭流程：后台线程不再触碰 UI / 串口 / 硬件监控
        private volatile bool isClosing = false;

        public Form1()
        {
            // 整窗双缓冲：大号温度数字每 5 秒刷新时不闪烁
            this.DoubleBuffered = true;
            InitializeComponent();
            SetupTrayIcon();
            this.Resize += Form1_Resize;
        }

        #region 系统托盘（最小化到托盘）

        private void SetupTrayIcon()
        {
            trayIcon = new System.Windows.Forms.NotifyIcon();
            // 程序自绘的青色风扇图标（项目没有 .ico 资源）；绘制失败再退回 exe 图标 / 系统默认图标
            Icon icon;
            try
            {
                icon = Theme.CreateTrayIcon();
            }
            catch
            {
                icon = null;
            }
            trayIcon.Icon = icon ?? LoadTrayIcon();
            trayIcon.Text = TrayText(null, null);
            trayIcon.Visible = true;

            trayMenu = new System.Windows.Forms.ContextMenuStrip();
            trayMenu.Items.Add("显示主窗口", null, (s, e) => ShowFromTray());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, (s, e) => ExitFromTray());
            trayIcon.ContextMenuStrip = trayMenu;

            trayIcon.DoubleClick += (s, e) => ShowFromTray();
        }

        /// <summary>
        /// 兜底托盘图标：程序自身图标。注意 ExtractAssociatedIcon 取不到图标时不抛异常而是返回 null，
        /// 必须显式判空并退回系统默认图标；否则托盘里没有图标，窗口最小化后无从恢复。
        /// </summary>
        private static Icon LoadTrayIcon()
        {
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    return icon;
                }
            }
            catch
            {
                // 落到下面的默认图标
            }
            return SystemIcons.Application;
        }

        /// <summary>
        /// 托盘悬停文字：名称 + 实时温度 + 串口状态。.NET Framework 的 NotifyIcon.Text 上限 63 字符，
        /// 固定控制在 45 字符以内。
        /// </summary>
        private string TrayText(float? cpu, float? gpu)
        {
            string state = linkState == LinkState.Connected
                ? "已连接"
                : linkState == LinkState.Faulted ? "重连中" : "未连接";
            string port = string.IsNullOrEmpty(desiredPortName) ? "" : " " + desiredPortName;
            return string.Format("风扇控制器 | CPU {0} GPU {1} | {2}{3}", TrayTemperature(cpu), TrayTemperature(gpu), state, port);
        }

        private static string TrayTemperature(float? temperature)
        {
            return temperature.HasValue ? temperature.Value.ToString("F1") + "°C" : "--";
        }

        // 最小化时隐藏窗口，只留托盘图标
        private void Form1_Resize(object sender, EventArgs e)
        {
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.Hide();

                // 首次最小化弹一次气泡，说明程序仍在后台给 ESP32 发温度
                if (!trayHintShown && trayIcon != null)
                {
                    trayHintShown = true;
                    trayIcon.BalloonTipTitle = "风扇控制器仍在后台运行";
                    trayIcon.BalloonTipText = "每 5 秒交替向 ESP32 发送 CPU / GPU 温度。双击托盘图标恢复窗口，右键可退出。";
                    trayIcon.BalloonTipIcon = ToolTipIcon.Info;
                    trayIcon.ShowBalloonTip(5000);
                }
            }
        }

        private void ShowFromTray()
        {
            // 先恢复窗口状态再显示：先 Show 再改 WindowState 时，窗口可能停在最小化位置
            this.WindowState = FormWindowState.Normal;
            this.Show();
            this.Activate();
        }

        private void ExitFromTray()
        {
            // 先摘掉托盘图标，再走正常关闭流程，避免图标残留
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
            }
            this.Close();
        }

        #endregion

        #region LibreHardwareMonitor 0.9.3 遍历

        private class UpdateVisitor : IVisitor
        {
            public void VisitComputer(IComputer computer) => computer.Traverse(this);

            public void VisitHardware(IHardware hardware)
            {
                hardware.Update();
                foreach (IHardware subHardware in hardware.SubHardware)
                {
                    subHardware.Accept(this);
                }
            }

            public void VisitSensor(ISensor sensor) { }
            public void VisitParameter(IParameter parameter) { }
        }

        #endregion

        #region 温度读取

        /// <summary>
        /// 在指定的硬件类型（含子硬件）中读取第一个温度传感器的值，四舍五入保留 1 位小数；
        /// 读不到时返回 null。
        /// </summary>
        private static float? ReadFirstTemperature(IEnumerable<IHardware> hardwareList, params HardwareType[] hardwareTypes)
        {
            foreach (IHardware hardware in hardwareList)
            {
                float? value = ReadFirstTemperatureFromHardware(hardware, hardwareTypes);
                if (value.HasValue)
                {
                    return value;
                }
            }
            return null;
        }

        private static float? ReadFirstTemperatureFromHardware(IHardware hardware, HardwareType[] hardwareTypes)
        {
            if (hardwareTypes.Contains(hardware.HardwareType))
            {
                foreach (ISensor sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                    {
                        return (float?)Math.Round(sensor.Value.Value, 1);
                    }
                }
            }

            foreach (IHardware subHardware in hardware.SubHardware)
            {
                float? value = ReadFirstTemperatureFromHardware(subHardware, hardwareTypes);
                if (value.HasValue)
                {
                    return value;
                }
            }

            return null;
        }

        #endregion

        #region 跨线程 UI 辅助

        /// <summary>跨线程安全地更新 UI：在工作线程中自动切回 UI 线程执行。</summary>
        private void BeginInvokeIfNeeded(Action action)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            try
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(() => SafeRun(action)));
                }
                else
                {
                    SafeRun(action);
                }
            }
            catch (InvalidOperationException)
            {
                // 窗体已关闭，忽略
            }
        }

        private static void SafeRun(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                // UI 更新失败不崩 UI
                System.Diagnostics.Debug.WriteLine("UI update error: " + ex.Message);
            }
        }

        private void ShowStatus(string message)
        {
            BeginInvokeIfNeeded(() => labelStatus.Text = message);
        }

        /// <summary>串口连接状态（三态）。所有变更经 SetLinkState() 汇总，去重后刷到 UI。</summary>
        private enum LinkState
        {
            /// <summary>未连接：用户没点过连接，或手动连接失败（不自动重试）</summary>
            Idle,
            /// <summary>串口已打开，发送正常</summary>
            Connected,
            /// <summary>连上之后断开（拔线 / 发送失败 / 串口异常），按节拍自动重连</summary>
            Faulted
        }

        private LinkState linkState = LinkState.Idle;
        private string linkMessage = string.Empty;

        // 最近一次读数（供托盘悬停文字使用）
        private float? lastCpu;
        private float? lastGpu;

        // 首次最小化到托盘时弹一次气泡提示
        private bool trayHintShown;

        /// <summary>
        /// 记录状态并（仅在状态或文案变化时）刷 UI。
        /// 旧实现每拍无条件 BeginInvoke 把标签写成 Disconnected，现在未连接时不再反复刷。
        /// </summary>
        private void SetLinkState(LinkState state, string message)
        {
            if (state == linkState && message == linkMessage)
            {
                return;
            }
            linkState = state;
            linkMessage = message;
            BeginInvokeIfNeeded(() => ApplyLinkState(state, message));
        }

        /// <summary>把串口三态画到界面上（UI 线程）：右上角胶囊的文字 + 前景/底色，状态栏说明，托盘文字。</summary>
        private void ApplyLinkState(LinkState state, string message)
        {
            Color foreground;
            Color background;
            string text;
            switch (state)
            {
                case LinkState.Connected:
                    foreground = Theme.StateConnected;
                    background = Theme.StateConnectedBackground;
                    text = "● 已连接";
                    break;
                case LinkState.Faulted:
                    foreground = Theme.StateFaulted;
                    background = Theme.StateFaultedBackground;
                    text = "● 重连中";
                    break;
                default:
                    foreground = Theme.StateDisconnected;
                    background = Theme.StateDisconnectedBackground;
                    text = "● 未连接";
                    break;
            }

            panelStatus.FillColor = background;
            panelStatus.Invalidate();
            labelConnectionStatus.Text = text;
            labelConnectionStatus.ForeColor = foreground;
            labelStatus.Text = message;

            if (trayIcon != null)
            {
                trayIcon.Text = TrayText(lastCpu, lastGpu);
            }
        }

        #endregion

        #region 串口管理

        // 断开后退避重连：前 FastRetryTicks 拍每拍（5 秒）试一次，之后每 SlowRetryEveryTicks 拍（30 秒）试一次。
        // 重连只在 5 秒节拍上进行，不另起定时器 —— CPU/GPU 交替节奏不受影响。
        private const int FastRetryTicks = 3;
        private const int SlowRetryEveryTicks = 6;

        private void RefreshSerialPorts()
        {
            try
            {
                string previous = comboBoxSerialPorts.SelectedItem?.ToString();
                comboBoxSerialPorts.Items.Clear();
                comboBoxSerialPorts.Items.AddRange(SerialPort.GetPortNames());
                if (previous != null && comboBoxSerialPorts.Items.Contains(previous))
                {
                    comboBoxSerialPorts.SelectedItem = previous;
                }
            }
            catch (Exception ex)
            {
                ShowStatus("刷新串口失败: " + ex.Message);
            }
        }

        private void buttonRefreshPorts_Click(object sender, EventArgs e)
        {
            RefreshSerialPorts();
        }

        /// <summary>
        /// 手动连接：成功则记为目标串口（之后断开会自动重连）；
        /// 失败（串口被占用 / 不存在）进入 Idle 且不自动重试，避免对着一个占用了串口的程序反复开门。
        /// </summary>
        private void buttonConnect_Click(object sender, EventArgs e)
        {
            if (comboBoxSerialPorts.SelectedItem == null)
            {
                SetLinkState(LinkState.Idle, "请先在列表中选择串口");
                return;
            }

            string portName = comboBoxSerialPorts.SelectedItem.ToString();
            bool ok;
            string error;
            lock (serialLock)
            {
                ok = OpenSerialPortLocked(portName, out error);
                if (ok)
                {
                    desiredPortName = portName;
                    faultedTicks = 0;
                    reconnectAttempts = 0;
                }
                else
                {
                    desiredPortName = null;
                }
            }

            if (ok)
            {
                SetLinkState(LinkState.Connected, "串口已连接: " + portName);
            }
            else
            {
                SetLinkState(LinkState.Idle, "连接失败（串口被占用或不存在）: " + error);
            }
        }

        /// <summary>创建串口对象。协议参数集中在此处，手动连接与自动重连共用。</summary>
        private static SerialPort CreateSerialPort(string portName)
        {
            return new SerialPort(portName)
            {
                BaudRate = 115200,
                DataBits = 8,
                Parity = Parity.None,
                StopBits = StopBits.One,
                // 与 ESP32 端协议一致：数据以换行符结尾
                NewLine = "\n",
                WriteTimeout = 1000
            };
        }

        /// <summary>打开串口。调用方必须持有 serialLock；失败时保证串口已关闭、字段已清空。</summary>
        private bool OpenSerialPortLocked(string portName, out string error)
        {
            CloseSerialPortLocked();
            try
            {
                SerialPort port = CreateSerialPort(portName);
                // 先赋值给字段再 Open：Open 期间就可能触发 ErrorReceived，回调里要能找到这个实例
                serialPort = port;
                port.ErrorReceived += SerialPort_ErrorReceived;
                port.Open();
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                CloseSerialPortLocked();
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// 串口异常（如设备被拔出）。运行在串口库的后台事件线程上：
        /// 这里只记录标志，不在本线程里 Close —— SerialPort.Close 要等事件线程自己退出，
        /// 在回调线程里关闭会卡死；真正的关闭交给定时器工作线程（下一个节拍）。
        /// </summary>
        private void SerialPort_ErrorReceived(object sender, SerialErrorReceivedEventArgs e)
        {
            pendingSerialError = e;
        }

        private void TryCloseSerialPort()
        {
            lock (serialLock)
            {
                CloseSerialPortLocked();
            }
        }

        /// <summary>调用方必须持有 serialLock。</summary>
        private void CloseSerialPortLocked()
        {
            try
            {
                if (serialPort != null)
                {
                    if (serialPort.IsOpen)
                    {
                        serialPort.Close();
                    }
                    serialPort.Dispose();
                }
            }
            catch
            {
                // 关闭时的异常忽略
            }
            finally
            {
                serialPort = null;
                pendingSerialError = null;
            }
        }

        /// <summary>连接断开：进入 Faulted，重置退避计数。调用方必须持有 serialLock。</summary>
        private void EnterFaultedStateLocked(string reason)
        {
            faultedTicks = 0;
            reconnectAttempts = 0;
            SetLinkState(LinkState.Faulted, reason + "，将自动重连 " + desiredPortName);
        }

        /// <summary>
        /// 串口链路状态机，定时器工作线程每个节拍（5 秒）调用一次：
        ///   Idle      —— 用户没连过 / 手动连接失败：什么都不做；
        ///   Connected —— 发送一行数据；
        ///   Faulted   —— 按 退避节拍尝试重连，连上则回到 Connected 并继续发送。
        /// 同时在这里处理串口事件线程上报的异常（此刻不在回调线程里，可以安全 Close）。
        /// 返回 true 表示本次发送成功。
        /// </summary>
        private bool ServiceSerialLink(string data)
        {
            lock (serialLock)
            {
                if (pendingSerialError != null)
                {
                    string reason = "串口异常断开: " + pendingSerialError.EventType;
                    CloseSerialPortLocked();
                    EnterFaultedStateLocked(reason);
                }

                if (serialPort == null || !serialPort.IsOpen)
                {
                    if (desiredPortName == null)
                    {
                        return false; // Idle：不自动重试
                    }

                    // Faulted：退避重连
                    faultedTicks++;
                    bool retryDue = faultedTicks <= FastRetryTicks
                        || faultedTicks % SlowRetryEveryTicks == 0;
                    if (!retryDue)
                    {
                        return false;
                    }

                    reconnectAttempts++;
                    string error;
                    if (!OpenSerialPortLocked(desiredPortName, out error))
                    {
                        SetLinkState(LinkState.Faulted, string.Format(
                            "串口断开，第 {0} 次重连失败: {1}；将继续自动重试",
                            reconnectAttempts, FirstLine(error)));
                        return false;
                    }

                    string recovered = reconnectAttempts == 1
                        ? "串口已重新连接: " + desiredPortName
                        : string.Format("串口已重新连接: {0}（第 {1} 次重试成功）", desiredPortName, reconnectAttempts);
                    faultedTicks = 0;
                    reconnectAttempts = 0;
                    SetLinkState(LinkState.Connected, recovered);
                }

                if (data == null)
                {
                    return false;
                }

                try
                {
                    serialPort.WriteLine(data);
                    return true;
                }
                catch (Exception ex)
                {
                    CloseSerialPortLocked();
                    EnterFaultedStateLocked("发送失败，串口已断开: " + FirstLine(ex.Message));
                    return false;
                }
            }
        }

        /// <summary>异常信息只取第一行，避免把整段堆栈塞进状态栏。</summary>
        private static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "未知错误";
            }
            int newline = text.IndexOf('\n');
            return newline < 0 ? text : text.Substring(0, newline).TrimEnd('\r');
        }

        #endregion

        #region 生命周期

        private void Form1_Load(object sender, EventArgs e)
        {
            RefreshSerialPorts();
            ShowStatus("正在初始化硬件监控...");

            // 后台创建并打开 Computer（仅一次），不阻塞 UI，也避免每 5 秒 new + Open/Close
            Task.Run(() =>
            {
                try
                {
                    Computer instance = new Computer
                    {
                        IsCpuEnabled = true,
                        IsGpuEnabled = true
                    };
                    instance.Open();
                    instance.Accept(new UpdateVisitor()); // 首次遍历，填充传感器

                    lock (hardwareLock)
                    {
                        if (isClosing)
                        {
                            // 初始化期间用户已退出：FormClosing 没等到这个实例，由这里负责释放
                            instance.Close();
                            (instance as IDisposable)?.Dispose();
                            return;
                        }
                        computer = instance;
                    }
                    ShowStatus("硬件监控已初始化");
                }
                catch (Exception ex)
                {
                    ShowStatus("硬件初始化失败: " + ex.Message);
                }
            });

            updateTimer = new System.Windows.Forms.Timer
            {
                Interval = UpdateIntervalMs
            };
            updateTimer.Tick += UpdateTimer_Tick;
            updateTimer.Start();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // 1) 先拦住后台线程：之后它们不再碰 UI / 串口 / 硬件监控
            isClosing = true;

            // 2) 停定时器；在途的读取任务等它收尾（最多 2 秒），避免与下面的释放并发
            if (updateTimer != null)
            {
                updateTimer.Stop();
                updateTimer.Dispose();
                updateTimer = null;
            }
            try
            {
                updateTask?.Wait(2000);
            }
            catch (AggregateException)
            {
                // 任务内部的异常已在任务内上报
            }

            ReleaseResources();

            // 3) 清理托盘图标，避免退出后残留
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }
            if (trayMenu != null)
            {
                trayMenu.Dispose();
                trayMenu = null;
            }
        }

        /// <summary>释放串口与硬件监控；FormClosing 与 Dispose 共用，保证只执行一次。</summary>
        private void ReleaseResources()
        {
            lock (resourceLock)
            {
                if (resourcesReleased)
                {
                    return;
                }
                resourcesReleased = true;
            }

            TryCloseSerialPort();

            try
            {
                lock (hardwareLock)
                {
                    if (computer != null)
                    {
                        computer.Close();
                        // 0.9.3 的 Computer 实现 IDisposable；用 as 转换避免对接口的强依赖
                        (computer as IDisposable)?.Dispose();
                        computer = null;
                    }
                }
            }
            catch
            {
                // 关闭时的异常忽略
            }
        }

        private readonly object resourceLock = new object();
        private bool resourcesReleased;

        #endregion

        #region 定时任务

        // 上一次读取开始的时间；超过 SlowUpdateWarnSeconds 仍未结束时在状态栏提示（只提示一次）
        private DateTime updateStartedAt = DateTime.UtcNow;
        private bool slowUpdateReported;
        private const int SlowUpdateWarnSeconds = 15;

        private void UpdateTimer_Tick(object sender, EventArgs e)
        {
            // 定时器回调整体兜底：任何异常都不能冒到 UI 线程（WinForms Timer 的 Tick 异常会走 Application.ThreadException）
            try
            {
                // 上一次读取尚未完成则跳过本次，避免重入
                if (isUpdating)
                {
                    if (!slowUpdateReported
                        && (DateTime.UtcNow - updateStartedAt).TotalSeconds >= SlowUpdateWarnSeconds)
                    {
                        slowUpdateReported = true;
                        ShowStatus("读取温度耗时过长，仍在等待上一次读取完成...");
                    }
                    return;
                }

                slowUpdateReported = false;
                updateStartedAt = DateTime.UtcNow;
                isUpdating = true;
                updateTask = Task.Run(() =>
                {
                    try
                    {
                        DoUpdateAndSend();
                    }
                    catch (Exception ex)
                    {
                        // 读温失败只上报，不影响下一拍，也不碰 UI 线程
                        ShowStatus("读取温度出错: " + FirstLine(ex.Message));
                    }
                    finally
                    {
                        isUpdating = false;
                    }
                });
            }
            catch (Exception ex)
            {
                isUpdating = false;
                ShowStatus("定时任务启动失败: " + FirstLine(ex.Message));
            }
        }

        /// <summary>
        /// 刷新两张温度卡片（UI 线程）：有值显示 "xx.x"，无值显示 "--"；
        /// 颜色正常为各自高亮色，>= 65°C 转橙，>= 80°C 转红。
        /// </summary>
        private void ApplyTemperatureReadings(float? cpu, float? gpu, string readError)
        {
            cpuTempLabel.Text = cpu.HasValue ? cpu.Value.ToString("F1") : "--";
            cpuTempLabel.ForeColor = Theme.TemperatureColor(cpu, Theme.CpuAccent);
            gpuTempLabel.Text = gpu.HasValue ? gpu.Value.ToString("F1") : "--";
            gpuTempLabel.ForeColor = Theme.TemperatureColor(gpu, Theme.GpuAccent);

            if (readError != null)
            {
                labelStatus.Text = "读取温度出错: " + readError;
            }
        }

        /// <summary>
        /// 刷新"本拍发送方向"与"上次发送"（UI 线程）：发成功时用 CPU 青 / GPU 蓝，没发出去显示灰色。
        /// </summary>
        private void ApplySendResult(bool cpuTick, bool sent, string data, DateTime sentAt, float? cpu, float? gpu)
        {
            labelDirection.Text = "本拍发送  →  " + (cpuTick ? "CPU" : "GPU");
            labelDirection.ForeColor = !sent
                ? Theme.TextSecondary
                : cpuTick ? Theme.CpuAccent : Theme.GpuAccent;

            if (sent)
            {
                labelLastSent.Text = "上次发送 " + data + "  " + sentAt.ToString("HH:mm:ss");
            }

            lastCpu = cpu;
            lastGpu = gpu;
            if (trayIcon != null)
            {
                trayIcon.Text = TrayText(cpu, gpu);
            }
        }

        private void DoUpdateAndSend()
        {
            // 初始化尚未完成或失败时静默跳过（状态标签已有提示）
            Computer currentComputer = computer;
            if (currentComputer == null || isClosing)
            {
                return;
            }

            // 读温单独兜底：硬件监控抛异常时标签显示 "--"、本拍不发送，但不影响串口链路维护
            float? cpu = null;
            float? gpu = null;
            string readError = null;
            try
            {
                // 常驻 Computer：每次只刷新传感器值，不再重建实例
                currentComputer.Accept(new UpdateVisitor());

                cpu = ReadFirstTemperature(currentComputer.Hardware, HardwareType.Cpu);
                gpu = ReadFirstTemperature(
                    currentComputer.Hardware,
                    HardwareType.GpuAmd,
                    HardwareType.GpuNvidia,
                    HardwareType.GpuIntel);
            }
            catch (Exception ex)
            {
                readError = FirstLine(ex.Message);
            }

            // 先刷温度卡片（不等串口写完），读不到时显示 "--"
            BeginInvokeIfNeeded(() => ApplyTemperatureReadings(cpu, gpu, readError));

            // 每 5 秒交替发送 CPU / GPU 温度，与 ESP32 端协议一致（"CPU65.3" / "GPU55.0"）
            // 计数器与选值逻辑保持不变；重连失败/读不到温度时本拍跳过，节拍相位不变。
            bool sendCpu = (timerCounter % 2 == 0);
            float? selectedTemperature = sendCpu ? cpu : gpu;
            string dataToSend = selectedTemperature.HasValue
                ? (sendCpu ? "CPU" : "GPU") + selectedTemperature.Value.ToString("F1")
                : null;
            timerCounter++;

            if (isClosing)
            {
                return;
            }

            // 即使本拍没有数据（读不到温度）也要走一次状态机，让断开的串口按节拍重连
            bool sent = ServiceSerialLink(dataToSend);
            DateTime sentAt = DateTime.Now;
            BeginInvokeIfNeeded(() => ApplySendResult(sendCpu, sent, dataToSend, sentAt, cpu, gpu));
        }

        #endregion
    }
}
