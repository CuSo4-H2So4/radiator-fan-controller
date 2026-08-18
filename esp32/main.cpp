#include <Arduino.h>
#include "BluetoothSerial.h"
#include <Adafruit_GFX.h>
#include <Adafruit_SSD1306.h>

// ===================== 引脚定义（保持不变） =====================
const int PWM_PIN = 5;              // 风扇 PWM 输出引脚
const int PWM_RESOLUTION = 8;       // LEDC 分辨率 8bit，占空比范围 0~255
const int buttonPins[] = {12, 13, 14, 15, 16};   // 5 个按键 GPIO（INPUT_PULLDOWN）
const int BUTTON_COUNT = sizeof(buttonPins) / sizeof(buttonPins[0]);

// ===================== 模式定义 =====================
enum FanMode : int {
    MODE_QUIET      = 1,   // 静音：转速 = 温度 x 0.5
    MODE_NORMAL     = 2,   // 标准：转速 = 温度 x 0.7
    MODE_HIGH_SPEED = 3,   // 高转速：转速 = 温度 x 1.0
    MODE_MANUAL     = 4    // 手动：占空比完全由按键控制
};

// ===================== 蓝牙与 OLED =====================
BluetoothSerial SerialBT;

#define SCREEN_WIDTH 128      // OLED 宽度（像素）
#define SCREEN_HEIGHT 64      // OLED 高度（像素）
#define OLED_RESET    -1      // 未使用复位引脚
Adafruit_SSD1306 display(SCREEN_WIDTH, SCREEN_HEIGHT, &Wire, OLED_RESET);

// ===================== 运行状态 =====================
int frequency = 15000;        // PWM 频率（Hz）
int dutyCycle = 50;           // 占空比（0-100 表示 0-100%）
int mode = MODE_NORMAL;       // 当前模式
const char* modeName = "Normal";  // 当前模式名称（供 OLED 显示）

// 最近一次温度与 30 秒窗口内的峰值
float cpuValue = 0.0;         // 最近一次 CPU 温度
float gpuValue = 0.0;         // 最近一次 GPU 温度
float maxCpuValue = 0.0;      // 30 秒窗口内 CPU 峰值
float maxGpuValue = 0.0;      // 30 秒窗口内 GPU 峰值

// 30 秒窗口定时
unsigned long lastUpdateTime = 0;
const unsigned long UPDATE_INTERVAL = 30000;   // 30 秒

// OLED 刷新节流：500ms 内最多绘制一次，且仅在内容变化时重绘，避免闪烁
unsigned long lastDisplayTime = 0;
const unsigned long DISPLAY_INTERVAL = 500;
bool displayDirty = true;                 // 内容是否可能已变化
String lastDisplayContent;                // 上次绘制的内容快照

// 按键状态
bool buttonStates[] = {false, false, false, false, false};
unsigned long buttonPressTimes[] = {0, 0, 0, 0, 0};
const unsigned long LONG_PRESS_MS = 1000; // 长按阈值（毫秒）
const unsigned long DEBOUNCE_MS = 50;     // 按键消抖时间（毫秒）：机械按钮弹跳一般 5~20ms，取 50 保险
bool lastDebounceStates[] = {false, false, false, false, false};
unsigned long lastDebounceTimes[] = {0, 0, 0, 0, 0};

// ===================== 函数声明 =====================
int percentToDuty(int percent);
void writeDuty();
void changeFrequency(int newFrequency);
void processSerialInput();
void parseBluetoothData(const String& data);
int processBluetoothValue(float value);
void updatePWM();
void handleButtonPress(int buttonIndex);
void handleButtonLongPress(int buttonIndex);
void modeDisplay();
String buildDisplayContent();
void updateDisplay();

// ===================== PWM 相关 =====================
// 将 0-100 的百分比占空比映射到 8bit（0-255），先钳制边界再映射，保证映射正确
int percentToDuty(int percent) {
    percent = constrain(percent, 0, 100);
    return map(percent, 0, 100, 0, 255);
}

// 把当前 dutyCycle（0-100%）写入 LEDC（新版 API：ledcWrite 按引脚寻址）
void writeDuty() {
    ledcWrite(PWM_PIN, percentToDuty(dutyCycle));
}

// 修改 PWM 频率（新版 API：ledcChangeFrequency），下限 200Hz，改后重新写入占空比
void changeFrequency(int newFrequency) {
    frequency = max(newFrequency, 200);
    ledcChangeFrequency(PWM_PIN, frequency, PWM_RESOLUTION);
    writeDuty();
}

// 根据当前模式把温度换算成占空比（0-100%）
int processBluetoothValue(float value) {
    int result;
    switch (mode) {
        case MODE_QUIET:      result = (int)(value * 0.5); break;
        case MODE_NORMAL:     result = (int)(value * 0.7); break;
        case MODE_HIGH_SPEED: result = (int)(value * 1.0); break;
        case MODE_MANUAL:     result = dutyCycle;          break; // 手动模式不受温度驱动
        default:              result = (int)value;         break;
    }
    return constrain(result, 0, 100);
}

// ===================== 数据接收 =====================
// 同时监听蓝牙串口与 USB 串口（USB 直连调试也能收到温度数据）
void processSerialInput() {
    if (SerialBT.available()) {
        String line = SerialBT.readStringUntil('\n');
        if (line.length() > 0) {
            parseBluetoothData(line);
        }
    }
    if (Serial.available()) {
        String line = Serial.readStringUntil('\n');
        if (line.length() > 0) {
            parseBluetoothData(line);
        }
    }
}

// 解析温度数据："CPU65.3\n" / "GPU55.0\n"，同时累计 30 秒窗口峰值
void parseBluetoothData(const String& data) {
    String line = data;
    line.trim();   // 兼容 Windows 端可能附带的 \r

    if (line.startsWith("CPU")) {
        float value = line.substring(3).toFloat();
        cpuValue = value;
        if (value > maxCpuValue) {
            maxCpuValue = value;   // 更新窗口内 CPU 峰值
        }
        displayDirty = true;
    } else if (line.startsWith("GPU")) {
        float value = line.substring(3).toFloat();
        gpuValue = value;
        if (value > maxGpuValue) {
            maxGpuValue = value;   // 更新窗口内 GPU 峰值
        }
        displayDirty = true;
    }
}

// ===================== 30 秒窗口更新 PWM =====================
// 用 30 秒窗口内的 CPU/GPU 峰值驱动风扇，窗口结束后清零峰值重新累计
void updatePWM() {
    // 手动模式：用户手动设定的占空比绝不能被定时器覆盖，仅清零峰值
    if (mode == MODE_MANUAL) {
        maxCpuValue = 0.0;
        maxGpuValue = 0.0;
        return;
    }

    float maxValue = max(maxCpuValue, maxGpuValue);   // 窗口内最高温度
    dutyCycle = processBluetoothValue(maxValue);
    writeDuty();

    // 窗口结束，清零峰值，开启新的 30 秒窗口
    maxCpuValue = 0.0;
    maxGpuValue = 0.0;

    Serial.print("Duty Cycle updated to: ");
    Serial.println(dutyCycle);
    SerialBT.print("Duty Cycle updated to: ");
    SerialBT.println(dutyCycle);
    displayDirty = true;
}

// ===================== 按键处理 =====================
void handleButtonPress(int buttonIndex) {
    switch (buttonIndex) {
        case 0: // 切换模式（1->2->3->4->1）
            mode = (mode % 4) + 1;
            break;
        case 1: // 频率 +200Hz
            changeFrequency(frequency + 200);
            break;
        case 2: // 频率 -200Hz（下限 200Hz）
            changeFrequency(frequency - 200);
            break;
        case 3: // 手动模式：占空比 +10%
            if (mode == MODE_MANUAL) {
                dutyCycle = constrain(dutyCycle + 10, 0, 100);
                writeDuty();
            }
            break;
        case 4: // 手动模式：占空比 -10%
            if (mode == MODE_MANUAL) {
                dutyCycle = constrain(dutyCycle - 10, 0, 100);
                writeDuty();
            }
            break;
    }

    updatePWM();    // 立即按新模式/新频率应用一次（手动模式不会覆盖占空比）
    modeDisplay();  // 更新模式显示
}

void handleButtonLongPress(int buttonIndex) {
    // 长按处理逻辑，可根据需要扩展（当前无需求）
    (void)buttonIndex;
}

// ===================== OLED 显示 =====================
// 更新当前模式的显示名称，并标记显示内容已变化
void modeDisplay() {
    switch (mode) {
        case MODE_QUIET:      modeName = "Quiet";     break;
        case MODE_NORMAL:     modeName = "Normal";    break;
        case MODE_HIGH_SPEED: modeName = "HighSpeed"; break;
        case MODE_MANUAL:     modeName = "Manual";    break;
        default:              modeName = "Normal";    break;
    }
    displayDirty = true;
}

// 生成显示内容快照，用于判断内容是否变化
String buildDisplayContent() {
    String s;
    s += "M:";  s += modeName;
    s += " F:"; s += dutyCycle;
    s += " Hz:"; s += frequency;
    s += " C:"; s += String(cpuValue, 1);
    s += " G:"; s += String(gpuValue, 1);
    return s;
}

// OLED 刷新：节流（500ms）+ 内容变化检测，避免每轮 loop 清屏重绘造成的闪烁
void updateDisplay() {
    unsigned long now = millis();
    if (now - lastDisplayTime < DISPLAY_INTERVAL) {
        return;   // 未到节流时间，跳过本次绘制
    }
    lastDisplayTime = now;

    String content = buildDisplayContent();
    if (content == lastDisplayContent && !displayDirty) {
        return;   // 内容无变化，无需重绘
    }

    display.clearDisplay();
    display.setCursor(0, 0);

    display.print(F("Mode: "));
    display.println(modeName);
    display.println();

    display.print(F("Fan Speed: "));
    display.print(dutyCycle);
    display.println(F("%"));
    display.println();

    display.print(F("Frequency: "));
    display.print(frequency);
    display.println(F("Hz"));
    display.println();

    display.print(F("CPU:"));
    display.print(String(cpuValue, 1));
    display.print(F("  GPU:"));
    display.println(String(gpuValue, 1));

    display.display();

    lastDisplayContent = content;
    displayDirty = false;
}

// ===================== 初始化与主循环 =====================
void setup() {
    Serial.begin(115200);                          // USB 串口（直连调试）
    SerialBT.begin("ESP32_Bluetooth");             // 蓝牙名称

    // 新版 LEDC API：ledcAttach 绑定引脚、频率与分辨率（旧版 ledcSetup/ledcAttachPin 已废弃）
    if (!ledcAttach(PWM_PIN, frequency, PWM_RESOLUTION)) {
        Serial.println(F("LEDC attach failed"));
    }
    writeDuty();                                   // 写入初始占空比

    // 配置按键引脚（常开式，使用内置下拉电阻）
    for (int i = 0; i < BUTTON_COUNT; i++) {
        pinMode(buttonPins[i], INPUT_PULLDOWN);
    }

    // 初始化 OLED 显示屏（I2C 地址 0x3C）
    if (!display.begin(SSD1306_SWITCHCAPVCC, 0x3C)) {
        Serial.println(F("SSD1306 allocation failed"));
        for (;;);
    }
    display.clearDisplay();
    display.setTextSize(1);
    display.setTextColor(SSD1306_WHITE);
    display.setCursor(0, 0);
    display.print(F("Initializing..."));
    display.display();

    Serial.println("The device started, now you can pair it with Bluetooth!");

    modeDisplay();   // 更新模式显示
}

void loop() {
    unsigned long currentMillis = millis();

    // 监听蓝牙 + USB 串口数据
    processSerialInput();

    // 按键检测：先软件消抖（机械按钮弹跳），状态稳定超过 DEBOUNCE_MS 才采信，
    // 再按按下沿记录时间、松开时按长按/短按分发——避免一次物理按下触发多次
    for (int i = 0; i < BUTTON_COUNT; i++) {
        bool pressed = digitalRead(buttonPins[i]) == HIGH;
        if (pressed != lastDebounceStates[i]) {
            lastDebounceStates[i] = pressed;
            lastDebounceTimes[i] = currentMillis;
        }
        // 状态还在抖动窗口内，本次循环不采信
        if (currentMillis - lastDebounceTimes[i] < DEBOUNCE_MS) {
            continue;
        }
        bool stablePressed = lastDebounceStates[i];
        if (stablePressed && !buttonStates[i]) {
            buttonPressTimes[i] = currentMillis;   // 记录稳定按下的时刻
            buttonStates[i] = true;
        } else if (!stablePressed && buttonStates[i]) {
            if (currentMillis - buttonPressTimes[i] >= LONG_PRESS_MS) {
                handleButtonLongPress(i);
            } else {
                handleButtonPress(i);
            }
            buttonStates[i] = false;
        }
    }

    // 每 30 秒用窗口峰值更新一次 PWM（手动模式自动跳过，不覆盖手动占空比）
    if (currentMillis - lastUpdateTime >= UPDATE_INTERVAL) {
        updatePWM();
        lastUpdateTime = currentMillis;
    }

    // 节流刷新 OLED（500ms / 内容变化时）
    updateDisplay();
}
