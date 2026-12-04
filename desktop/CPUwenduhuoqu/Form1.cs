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
            InitializeComponent();
            SetupTrayIcon();
            this.Resize += Form1_Resize;
        }

        #region 系统托盘（最小化到托盘）

        private void SetupTrayIcon()
        {
            trayIcon = new System.Windows.Forms.NotifyIcon();
            trayIcon.Icon = LoadTrayIcon();
            trayIcon.Text = "CPU温度监控（双击恢复）";
            trayIcon.Visible = true;

            trayMenu = new System.Windows.Forms.ContextMenuStrip();
            trayMenu.Items.Add("显示主窗口", null, (s, e) => ShowFromTray());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, (s, e) => ExitFromTray());
            trayIcon.ContextMenuStrip = trayMenu;

            trayIcon.DoubleClick += (s, e) => ShowFromTray();
        }

        /// <summary>
        /// 托盘图标：优先用程序自身图标。注意 ExtractAssociatedIcon 取不到图标时不抛异常而是返回 null，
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

        // 最小化时隐藏窗口，只留托盘图标
        private void Form1_Resize(object sender, EventArgs e)
        {
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.Hide();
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
            trayIcon.Visible = false;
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

        private void SetConnectionStatus(bool connected)
        {
            BeginInvokeIfNeeded(() =>
            {
                labelConnectionStatus.Text = connected ? "Connected" : "Disconnected";
                labelConnectionStatus.ForeColor = connected ? Color.Green : Color.Red;
            });
        }

        #endregion

        #region 串口管理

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

        private void buttonConnect_Click(object sender, EventArgs e)
        {
            if (comboBoxSerialPorts.SelectedItem == null)
            {
                SetConnectionStatus(false);
                ShowStatus("请先在列表中选择串口");
                return;
            }

            string portName = comboBoxSerialPorts.SelectedItem.ToString();
            try
            {
                lock (serialLock)
                {
                    CloseSerialPortLocked();

                    SerialPort port = new SerialPort(portName)
                    {
                        BaudRate = 115200,
                        DataBits = 8,
                        Parity = Parity.None,
                        StopBits = StopBits.One,
                        // 与 ESP32 端协议一致：数据以换行符结尾
                        NewLine = "\n",
                        WriteTimeout = 1000
                    };
                    // 先赋值给字段再 Open：Open 期间就可能触发 ErrorReceived，回调里要能找到这个实例
                    serialPort = port;
                    port.ErrorReceived += SerialPort_ErrorReceived;
                    port.Open();
                }
                SetConnectionStatus(true);
                ShowStatus("串口已连接: " + portName);
            }
            catch (Exception ex)
            {
                TryCloseSerialPort();
                SetConnectionStatus(false);
                ShowStatus("连接失败: " + ex.Message);
            }
        }

        /// <summary>
        /// 串口异常（如设备被拔出）。运行在串口库的后台事件线程上：
        /// 这里只记录标志，不在本线程里 Close —— SerialPort.Close 要等事件线程自己退出，
        /// 在回调线程里关闭会卡死；真正的关闭交给 UI 线程或定时器工作线程。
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

        /// <summary>
        /// 仅在串口已连接时发送数据；未连接时返回 false（不报错）。
        /// 发送失败视为串口断开，自动关闭并更新状态标签。
        /// </summary>
        private bool SendDataToSerialPort(string data)
        {
            lock (serialLock)
            {
                // 串口事件线程报告的异常：此刻不在回调线程里，可以安全关闭
                if (pendingSerialError != null)
                {
                    SerialErrorReceivedEventArgs error = pendingSerialError;
                    CloseSerialPortLocked();
                    ShowStatus("串口异常断开: " + error.EventType);
                }

                SerialPort port = serialPort;
                if (port == null || !port.IsOpen)
                {
                    // 未连接：标记为断开
                    SetConnectionStatus(false);
                    return false;
                }

                try
                {
                    port.WriteLine(data);
                    return true;
                }
                catch (Exception ex)
                {
                    CloseSerialPortLocked();
                    ShowStatus("发送失败，串口已断开: " + ex.Message);
                }
            }

            SetConnectionStatus(false);
            return false;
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

        private void UpdateTimer_Tick(object sender, EventArgs e)
        {
            // 上一次读取尚未完成则跳过本次，避免重入
            if (isUpdating)
            {
                return;
            }

            isUpdating = true;
            updateTask = Task.Run(() =>
            {
                try
                {
                    DoUpdateAndSend();
                }
                catch (Exception ex)
                {
                    ShowStatus("读取温度出错: " + ex.Message);
                }
                finally
                {
                    isUpdating = false;
                }
            });
        }

        /// <summary>格式化温度标签：有值显示 "xx.x °C"，无值显示 "--"。</summary>
        private static string FormatTemperatureLabel(string prefix, float? temperature)
        {
            return temperature.HasValue
                ? prefix + temperature.Value.ToString("F1") + " °C"
                : prefix + "--";
        }

        private void DoUpdateAndSend()
        {
            // 初始化尚未完成或失败时静默跳过（状态标签已有提示）
            Computer currentComputer = computer;
            if (currentComputer == null || isClosing)
            {
                return;
            }

            // 常驻 Computer：每次只刷新传感器值，不再重建实例
            currentComputer.Accept(new UpdateVisitor());

            float? cpu = ReadFirstTemperature(currentComputer.Hardware, HardwareType.Cpu);
            float? gpu = ReadFirstTemperature(
                currentComputer.Hardware,
                HardwareType.GpuAmd,
                HardwareType.GpuNvidia,
                HardwareType.GpuIntel);

            // 更新温度标签；读不到时显示 "--"
            BeginInvokeIfNeeded(() =>
            {
                cpuTempLabel.Text = FormatTemperatureLabel("CPU Temp: ", cpu);
                gpuTempLabel.Text = FormatTemperatureLabel("GPU Temp: ", gpu);
            });

            // 每 5 秒交替发送 CPU / GPU 温度，与 ESP32 端协议一致（"CPU65.3" / "GPU55.0"）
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

            if (dataToSend != null && SendDataToSerialPort(dataToSend))
            {
                BeginInvokeIfNeeded(() => labelLastSent.Text = "Last sent: " + dataToSend);
            }
        }

        #endregion
    }
}
