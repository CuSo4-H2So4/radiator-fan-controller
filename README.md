# DIY 压风式散热器 · 风扇调速系统

一个压风式散热器（笔记本外接散热）的 DIY 项目：ESP32 读取电脑 CPU/GPU 温度并控制风扇，桌面端负责采集温度并通过串口发给 ESP32。

- **ESP32 端**：接收温度 → OLED 显示 → 4 种模式（静音/常规/高速/手动）自动或手动控风扇 PWM
- **桌面端**（C# WinForms）：LibreHardwareMonitor 读 CPU/GPU 温度 → 每 5 秒交替通过串口发送给 ESP32；支持最小化到系统托盘

## 功能

- 桌面端每 5 秒交替发送 `CPU65.3` / `GPU55.0` 格式的温度数据（USB 串口 115200 或蓝牙）
- ESP32 端 30 秒窗口峰值自动调速：静音（Quiet）/ 常规（Normal）/ 高速（HighSpeed）三档 + 手动（Manual）
- 5 个实体按键切换模式，带 **50ms 软件消抖**（防一次按下多次触发）
- OLED 实时显示模式 / 占空比 / 频率 / 当前温度
- 桌面端最小化到系统托盘，双击图标恢复，右键可退出
- 桌面端读不到温度时显示 `--`；串口状态三态显示（已连接 / 未连接 / 断开重连中）
- 串口断开后自动重连：前 3 次每 5 秒一次，之后每 30 秒一次；连上后继续按节拍发送
- 桌面端深色界面：CPU（青）/ GPU（蓝）大号温度，指示本拍发送的是 CPU 还是 GPU；托盘悬停显示实时温度

> 桌面端界面在 Linux 上只做过 mono 编译与无头冒烟，视觉效果以 Windows 真机为准。

## 硬件接线

| 引脚 | 用途 |
|------|------|
| GPIO 5 | 风扇 PWM 输出（LEDC） |
| GPIO 12/13/14/15/16 | 5 个按键（INPUT_PULLDOWN） |
| I2C | OLED SSD1306 |

> 按键接法：一端接对应 GPIO，另一端接 3.3V（按下为高电平）。

## 目录结构

```
├── esp32/                 # ESP32 固件源码
│   ├── main.cpp           # 主程序（PlatformIO / Arduino IDE 均可编译）
│   └── platformio.ini     # PlatformIO 工程配置
└── desktop/               # 桌面端（C# WinForms, .NET Framework 4.7.2）
    └── CPUwenduhuoqu/
        ├── Form1.cs       # 主窗体（温度读取 + 串口发送 + 托盘）
        ├── DarkTheme.cs   # 深色主题配色 + 圆角卡片控件 + 托盘图标绘制
        └── ...
```

## 编译

### ESP32 端

**方式一：PlatformIO**（推荐）

```bash
cd esp32
pio run -t upload
```

依赖库：`Adafruit GFX Library@^1.11.9`、`Adafruit SSD1306@^2.5.10`（platformio.ini 已声明）。

**方式二：Arduino IDE**

新建 sketch，把 `esp32/main.cpp` 内容复制进去（或直接用仓库里的 `sketch` 结构），板卡选 `ESP32 Dev Module`，上传前在「工具 → 开发板」里选好 ESP32 核心（2.x 均可）。

> 若上传报 `Serial data stream stopped`，先拔插 USB 重试，再考虑降波特率。

### 桌面端

用 Visual Studio 2022 打开 `desktop/CPUwenduhuoqu/CPUwenduhuoqu.sln`，NuGet 还原后直接生成。

依赖（packages.config）：

- LibreHardwareMonitorLib 0.9.3（[MPL-2.0](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)）
- HidSharp 2.1.0（[Apache-2.0](https://github.com/cloudpaddle/hidsharp)）
- System.CodeDom 8.0.0、System.Management 8.0.0

Windows 10/11 自带 .NET Framework 4.8 运行环境，生成的 exe 可直接分发（连同输出目录里的 dll）。

## 串口协议

桌面端 → ESP32：`CPU65.3\n` / `GPU55.0\n`（每 5 秒交替），115200 8N1。

## License

MIT
