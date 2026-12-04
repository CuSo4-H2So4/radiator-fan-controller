namespace CPUwenduhuoqu
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            // 窗体不经过 FormClosing 就被释放时（如 Application.Exit），托盘图标/定时器/串口也要在这里释放，
            // 否则会在托盘留下"幽灵图标"、串口句柄到进程结束才归还
            if (disposing)
            {
                isClosing = true;
                if (trayIcon != null)
                {
                    trayIcon.Visible = false;
                }
                if (updateTimer != null)
                {
                    updateTimer.Stop();
                    updateTimer.Dispose();
                    updateTimer = null;
                }
                ReleaseResources();
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        #region Windows 窗体设计器生成的代码

        /// <summary>
        /// 深色主题小窗：标题 + 连接状态胶囊 / CPU、GPU 并排大号温度 / 本次发送方向 / 串口选择与连接 / 状态栏。
        /// 固定像素布局（AutoScaleMode.None），窗口不放大、不缩放。
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.labelTitle = new System.Windows.Forms.Label();
            this.panelStatus = new CPUwenduhuoqu.RoundedPanel();
            this.labelConnectionStatus = new System.Windows.Forms.Label();
            this.cpuCard = new CPUwenduhuoqu.RoundedPanel();
            this.labelCpuCaption = new System.Windows.Forms.Label();
            this.cpuTempLabel = new System.Windows.Forms.Label();
            this.labelCpuUnit = new System.Windows.Forms.Label();
            this.gpuCard = new CPUwenduhuoqu.RoundedPanel();
            this.labelGpuCaption = new System.Windows.Forms.Label();
            this.gpuTempLabel = new System.Windows.Forms.Label();
            this.labelGpuUnit = new System.Windows.Forms.Label();
            this.labelDirection = new System.Windows.Forms.Label();
            this.labelLastSent = new System.Windows.Forms.Label();
            this.comboBoxSerialPorts = new System.Windows.Forms.ComboBox();
            this.buttonRefreshPorts = new System.Windows.Forms.Button();
            this.buttonConnect = new System.Windows.Forms.Button();
            this.labelStatus = new System.Windows.Forms.Label();
            this.toolTip = new System.Windows.Forms.ToolTip(this.components);
            this.panelStatus.SuspendLayout();
            this.cpuCard.SuspendLayout();
            this.gpuCard.SuspendLayout();
            this.SuspendLayout();
            //
            // labelTitle
            //
            this.labelTitle.Font = new System.Drawing.Font("Microsoft YaHei UI", 11.25F, System.Drawing.FontStyle.Bold);
            this.labelTitle.ForeColor = CPUwenduhuoqu.Theme.TextPrimary;
            this.labelTitle.Location = new System.Drawing.Point(16, 12);
            this.labelTitle.Name = "labelTitle";
            this.labelTitle.Size = new System.Drawing.Size(280, 26);
            this.labelTitle.TabIndex = 0;
            this.labelTitle.Text = "压风散热 · 风扇控制器";
            this.labelTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // panelStatus
            //
            this.panelStatus.Controls.Add(this.labelConnectionStatus);
            this.panelStatus.CornerRadius = 13;
            this.panelStatus.FillColor = CPUwenduhuoqu.Theme.StateDisconnectedBackground;
            this.panelStatus.BorderColor = CPUwenduhuoqu.Theme.ControlBorder;
            this.panelStatus.Location = new System.Drawing.Point(312, 12);
            this.panelStatus.Name = "panelStatus";
            this.panelStatus.Size = new System.Drawing.Size(112, 26);
            this.panelStatus.TabIndex = 1;
            this.toolTip.SetToolTip(this.panelStatus, "串口连接状态：绿色已连接 / 灰色未连接 / 红色断开，自动重连中");
            //
            // labelConnectionStatus
            //
            this.labelConnectionStatus.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelConnectionStatus.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold);
            this.labelConnectionStatus.ForeColor = CPUwenduhuoqu.Theme.StateDisconnected;
            this.labelConnectionStatus.Location = new System.Drawing.Point(0, 0);
            this.labelConnectionStatus.Name = "labelConnectionStatus";
            this.labelConnectionStatus.Size = new System.Drawing.Size(112, 26);
            this.labelConnectionStatus.TabIndex = 0;
            this.labelConnectionStatus.Text = "● 未连接";
            this.labelConnectionStatus.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // cpuCard
            //
            this.cpuCard.Controls.Add(this.labelCpuCaption);
            this.cpuCard.Controls.Add(this.cpuTempLabel);
            this.cpuCard.Controls.Add(this.labelCpuUnit);
            this.cpuCard.Location = new System.Drawing.Point(16, 48);
            this.cpuCard.Name = "cpuCard";
            this.cpuCard.Size = new System.Drawing.Size(200, 104);
            this.cpuCard.TabIndex = 2;
            //
            // labelCpuCaption
            //
            this.labelCpuCaption.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold);
            this.labelCpuCaption.ForeColor = CPUwenduhuoqu.Theme.CpuAccent;
            this.labelCpuCaption.Location = new System.Drawing.Point(12, 8);
            this.labelCpuCaption.Name = "labelCpuCaption";
            this.labelCpuCaption.Size = new System.Drawing.Size(100, 20);
            this.labelCpuCaption.TabIndex = 0;
            this.labelCpuCaption.Text = "CPU";
            //
            // cpuTempLabel
            //
            this.cpuTempLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 30F, System.Drawing.FontStyle.Bold);
            this.cpuTempLabel.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.cpuTempLabel.Location = new System.Drawing.Point(10, 28);
            this.cpuTempLabel.Name = "cpuTempLabel";
            this.cpuTempLabel.Size = new System.Drawing.Size(136, 64);
            this.cpuTempLabel.TabIndex = 1;
            this.cpuTempLabel.Text = "--";
            this.cpuTempLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // labelCpuUnit
            //
            this.labelCpuUnit.Font = new System.Drawing.Font("Microsoft YaHei UI", 11.25F);
            this.labelCpuUnit.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.labelCpuUnit.Location = new System.Drawing.Point(146, 62);
            this.labelCpuUnit.Name = "labelCpuUnit";
            this.labelCpuUnit.Size = new System.Drawing.Size(44, 26);
            this.labelCpuUnit.TabIndex = 2;
            this.labelCpuUnit.Text = "°C";
            //
            // gpuCard
            //
            this.gpuCard.Controls.Add(this.labelGpuCaption);
            this.gpuCard.Controls.Add(this.gpuTempLabel);
            this.gpuCard.Controls.Add(this.labelGpuUnit);
            this.gpuCard.Location = new System.Drawing.Point(224, 48);
            this.gpuCard.Name = "gpuCard";
            this.gpuCard.Size = new System.Drawing.Size(200, 104);
            this.gpuCard.TabIndex = 3;
            //
            // labelGpuCaption
            //
            this.labelGpuCaption.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold);
            this.labelGpuCaption.ForeColor = CPUwenduhuoqu.Theme.GpuAccent;
            this.labelGpuCaption.Location = new System.Drawing.Point(12, 8);
            this.labelGpuCaption.Name = "labelGpuCaption";
            this.labelGpuCaption.Size = new System.Drawing.Size(100, 20);
            this.labelGpuCaption.TabIndex = 0;
            this.labelGpuCaption.Text = "GPU";
            //
            // gpuTempLabel
            //
            this.gpuTempLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 30F, System.Drawing.FontStyle.Bold);
            this.gpuTempLabel.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.gpuTempLabel.Location = new System.Drawing.Point(10, 28);
            this.gpuTempLabel.Name = "gpuTempLabel";
            this.gpuTempLabel.Size = new System.Drawing.Size(136, 64);
            this.gpuTempLabel.TabIndex = 1;
            this.gpuTempLabel.Text = "--";
            this.gpuTempLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // labelGpuUnit
            //
            this.labelGpuUnit.Font = new System.Drawing.Font("Microsoft YaHei UI", 11.25F);
            this.labelGpuUnit.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.labelGpuUnit.Location = new System.Drawing.Point(146, 62);
            this.labelGpuUnit.Name = "labelGpuUnit";
            this.labelGpuUnit.Size = new System.Drawing.Size(44, 26);
            this.labelGpuUnit.TabIndex = 2;
            this.labelGpuUnit.Text = "°C";
            //
            // labelDirection
            //
            this.labelDirection.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold);
            this.labelDirection.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.labelDirection.Location = new System.Drawing.Point(16, 160);
            this.labelDirection.Name = "labelDirection";
            this.labelDirection.Size = new System.Drawing.Size(200, 22);
            this.labelDirection.TabIndex = 4;
            this.labelDirection.Text = "本拍发送  →  CPU";
            this.labelDirection.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.toolTip.SetToolTip(this.labelDirection, "每 5 秒一拍，CPU / GPU 温度交替发送给 ESP32；这一拍没发出去（未连接 / 读不到温度）时显示灰色");
            //
            // labelLastSent
            //
            this.labelLastSent.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            this.labelLastSent.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.labelLastSent.Location = new System.Drawing.Point(224, 160);
            this.labelLastSent.Name = "labelLastSent";
            this.labelLastSent.Size = new System.Drawing.Size(200, 22);
            this.labelLastSent.TabIndex = 5;
            this.labelLastSent.Text = "尚未发送";
            this.labelLastSent.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            //
            // comboBoxSerialPorts
            //
            this.comboBoxSerialPorts.BackColor = CPUwenduhuoqu.Theme.ControlBackground;
            this.comboBoxSerialPorts.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxSerialPorts.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.comboBoxSerialPorts.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            this.comboBoxSerialPorts.ForeColor = CPUwenduhuoqu.Theme.TextPrimary;
            this.comboBoxSerialPorts.FormattingEnabled = true;
            this.comboBoxSerialPorts.Location = new System.Drawing.Point(16, 190);
            this.comboBoxSerialPorts.Name = "comboBoxSerialPorts";
            this.comboBoxSerialPorts.Size = new System.Drawing.Size(200, 25);
            this.comboBoxSerialPorts.TabIndex = 6;
            this.toolTip.SetToolTip(this.comboBoxSerialPorts, "ESP32 所在的串口（USB 或蓝牙），115200 8N1");
            //
            // buttonRefreshPorts
            //
            this.buttonRefreshPorts.BackColor = CPUwenduhuoqu.Theme.ControlBackground;
            this.buttonRefreshPorts.FlatAppearance.BorderColor = CPUwenduhuoqu.Theme.ControlBorder;
            this.buttonRefreshPorts.FlatAppearance.MouseDownBackColor = CPUwenduhuoqu.Theme.ControlPressed;
            this.buttonRefreshPorts.FlatAppearance.MouseOverBackColor = CPUwenduhuoqu.Theme.ControlHover;
            this.buttonRefreshPorts.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.buttonRefreshPorts.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            this.buttonRefreshPorts.ForeColor = CPUwenduhuoqu.Theme.TextPrimary;
            this.buttonRefreshPorts.Location = new System.Drawing.Point(224, 189);
            this.buttonRefreshPorts.Name = "buttonRefreshPorts";
            this.buttonRefreshPorts.Size = new System.Drawing.Size(88, 27);
            this.buttonRefreshPorts.TabIndex = 7;
            this.buttonRefreshPorts.Text = "刷新";
            this.buttonRefreshPorts.UseVisualStyleBackColor = false;
            this.buttonRefreshPorts.Click += new System.EventHandler(this.buttonRefreshPorts_Click);
            //
            // buttonConnect
            //
            this.buttonConnect.BackColor = CPUwenduhuoqu.Theme.ControlBackground;
            this.buttonConnect.FlatAppearance.BorderColor = CPUwenduhuoqu.Theme.ControlBorder;
            this.buttonConnect.FlatAppearance.MouseDownBackColor = CPUwenduhuoqu.Theme.ControlPressed;
            this.buttonConnect.FlatAppearance.MouseOverBackColor = CPUwenduhuoqu.Theme.ControlHover;
            this.buttonConnect.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.buttonConnect.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold);
            this.buttonConnect.ForeColor = CPUwenduhuoqu.Theme.CpuAccent;
            this.buttonConnect.Location = new System.Drawing.Point(320, 189);
            this.buttonConnect.Name = "buttonConnect";
            this.buttonConnect.Size = new System.Drawing.Size(104, 27);
            this.buttonConnect.TabIndex = 8;
            this.buttonConnect.Text = "连接";
            this.buttonConnect.UseVisualStyleBackColor = false;
            this.buttonConnect.Click += new System.EventHandler(this.buttonConnect_Click);
            this.toolTip.SetToolTip(this.buttonConnect, "连上后若串口断开会自动重连（前 3 次每 5 秒，之后每 30 秒）");
            //
            // labelStatus
            //
            this.labelStatus.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            this.labelStatus.ForeColor = CPUwenduhuoqu.Theme.TextSecondary;
            this.labelStatus.Location = new System.Drawing.Point(16, 228);
            this.labelStatus.Name = "labelStatus";
            this.labelStatus.Size = new System.Drawing.Size(408, 40);
            this.labelStatus.TabIndex = 9;
            this.labelStatus.Text = "";
            //
            // Form1
            //
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.BackColor = CPUwenduhuoqu.Theme.WindowBackground;
            this.ClientSize = new System.Drawing.Size(440, 280);
            this.Controls.Add(this.labelStatus);
            this.Controls.Add(this.buttonConnect);
            this.Controls.Add(this.buttonRefreshPorts);
            this.Controls.Add(this.comboBoxSerialPorts);
            this.Controls.Add(this.labelLastSent);
            this.Controls.Add(this.labelDirection);
            this.Controls.Add(this.gpuCard);
            this.Controls.Add(this.cpuCard);
            this.Controls.Add(this.panelStatus);
            this.Controls.Add(this.labelTitle);
            this.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            this.ForeColor = CPUwenduhuoqu.Theme.TextPrimary;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Name = "Form1";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "风扇控制器";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Form1_FormClosing);
            this.panelStatus.ResumeLayout(false);
            this.cpuCard.ResumeLayout(false);
            this.gpuCard.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Label labelTitle;
        private CPUwenduhuoqu.RoundedPanel panelStatus;
        private System.Windows.Forms.Label labelConnectionStatus;
        private CPUwenduhuoqu.RoundedPanel cpuCard;
        private System.Windows.Forms.Label labelCpuCaption;
        private System.Windows.Forms.Label cpuTempLabel;
        private System.Windows.Forms.Label labelCpuUnit;
        private CPUwenduhuoqu.RoundedPanel gpuCard;
        private System.Windows.Forms.Label labelGpuCaption;
        private System.Windows.Forms.Label gpuTempLabel;
        private System.Windows.Forms.Label labelGpuUnit;
        private System.Windows.Forms.Label labelDirection;
        private System.Windows.Forms.Label labelLastSent;
        private System.Windows.Forms.ComboBox comboBoxSerialPorts;
        private System.Windows.Forms.Button buttonRefreshPorts;
        private System.Windows.Forms.Button buttonConnect;
        private System.Windows.Forms.Label labelStatus;
        private System.Windows.Forms.ToolTip toolTip;
    }
}