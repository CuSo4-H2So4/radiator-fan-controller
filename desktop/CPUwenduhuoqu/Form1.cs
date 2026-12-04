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
        private SerialPort serialPort;
        private System.Windows.Forms.Timer updateTimer;

        // 系统托盘：最小化时隐藏窗口，只留托盘图标
        private System.Windows.Forms.NotifyIcon trayIcon;
        private System.Windows.Forms.ContextMenuStrip trayMenu;

        // 交替发送计数器：偶数拍发 CPU，奇数拍发 GPU
        private int timerCounter = 0;

        // 防止上一次读取尚未完成时定时器重入
        private volatile bool isUpdating = false;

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
            try
            {
                // 优先用程序自身图标，失败则退回系统默认图标
                trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                trayIcon.Icon = SystemIcons.Application;
            }
            trayIcon.Text = "CPU温度监控（双击恢复）";
            trayIcon.Visible = true;

            trayMenu = new System.Windows.Forms.ContextMenuStrip();
            trayMenu.Items.Add("显示主窗口", null, (s, e) => ShowFromTray());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, (s, e) => ExitFromTray());
            trayIcon.ContextMenuStrip = trayMenu;

            trayIcon.DoubleClick += (s, e) => ShowFromTray();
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
            this.Show();
            this.WindowState = FormWindowState.Normal;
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
            TryCloseSerialPort();

            if (comboBoxSerialPorts.SelectedItem == null)
            {
                SetConnectionStatus(false);
                ShowStatus("请先在列表中选择串口");
                return;
            }

            try
            {
                serialPort = new SerialPort(comboBoxSerialPorts.SelectedItem.ToString())
                {
                    BaudRate = 115200,
                    DataBits = 8,
                    Parity = Parity.None,
                    StopBits = StopBits.One,
                    // 与 ESP32 端协议一致：数据以换行符结尾
                    NewLine = "\n",
                    WriteTimeout = 1000
                };
                serialPort.ErrorReceived += SerialPort_ErrorReceived;
                serialPort.Open();
                SetConnectionStatus(true);
                ShowStatus("串口已连接: " + serialPort.PortName);
            }
            catch (Exception ex)
            {
                TryCloseSerialPort();
                SetConnectionStatus(false);
                ShowStatus("连接失败: " + ex.Message);
            }
        }

        /// <summary>串口异常（如设备被拔出）时标记断开。</summary>
        private void SerialPort_ErrorReceived(object sender, SerialErrorReceivedEventArgs e)
        {
            TryCloseSerialPort();
            SetConnectionStatus(false);
            ShowStatus("串口异常断开: " + e.EventType);
        }

        private void TryCloseSerialPort()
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
            }
        }

        /// <summary>
        /// 仅在串口已连接时发送数据；未连接时返回 false（不报错）。
        /// 发送失败视为串口断开，自动关闭并更新状态标签。
        /// </summary>
        private bool SendDataToSerialPort(string data)
        {
            if (serialPort == null || !serialPort.IsOpen)
            {
                // 下次发送前自动检测：未连接则标记为断开
                SetConnectionStatus(false);
                return false;
            }

            try
            {
                serialPort.WriteLine(data);
                return true;
            }
            catch (Exception ex)
            {
                TryCloseSerialPort();
                SetConnectionStatus(false);
                ShowStatus("发送失败，串口已断开: " + ex.Message);
                return false;
            }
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
                    computer = instance;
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
            // 清理托盘图标，避免退出后残留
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

            updateTimer?.Stop();
            updateTimer?.Dispose();

            TryCloseSerialPort();

            try
            {
                if (computer != null)
                {
                    computer.Close();
                    // 0.9.3 的 Computer 实现 IDisposable；用 as 转换避免对接口的强依赖
                    (computer as IDisposable)?.Dispose();
                    computer = null;
                }
            }
            catch
            {
                // 关闭时的异常忽略
            }
        }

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
            Task.Run(() =>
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
            if (computer == null)
            {
                return;
            }

            // 常驻 Computer：每次只刷新传感器值，不再重建实例
            computer.Accept(new UpdateVisitor());

            float? cpu = ReadFirstTemperature(computer.Hardware, HardwareType.Cpu);
            float? gpu = ReadFirstTemperature(
                computer.Hardware,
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

            if (dataToSend != null && SendDataToSerialPort(dataToSend))
            {
                BeginInvokeIfNeeded(() => labelLastSent.Text = "Last sent: " + dataToSend);
            }
        }

        #endregion
    }
}
