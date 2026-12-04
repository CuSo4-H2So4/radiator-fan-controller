using System;
using System.Windows.Forms;

namespace CPUwenduhuoqu // CPU温度获取
{
    static class Program
    {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            // 启用应用程序的视觉样式
            Application.EnableVisualStyles();
            // 设置应用程序兼容的文本呈现方式
            Application.SetCompatibleTextRenderingDefault(false);

            // UI 线程未捕获的异常不再直接杀进程：窗口最小化到托盘后进程若被杀，
            // 托盘会留下幽灵图标且 ESP32 不再收到温度。这里兜底提示并让程序继续运行。
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ShowFatalError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowFatalError(e.ExceptionObject as Exception);
            // 运行主窗体
            Application.Run(new Form1());
        }

        private static void ShowFatalError(Exception exception)
        {
            string message = exception == null ? "未知错误" : exception.Message;
            System.Diagnostics.Debug.WriteLine("Unhandled error: " + exception);
            MessageBox.Show("程序遇到未处理的错误，已尽量继续运行：\n\n" + message,
                "风扇控制器", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
