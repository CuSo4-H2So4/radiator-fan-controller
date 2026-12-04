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

        private void InitializeComponent()
        {
            this.cpuTempLabel = new System.Windows.Forms.Label();
            this.gpuTempLabel = new System.Windows.Forms.Label();
            this.comboBoxSerialPorts = new System.Windows.Forms.ComboBox();
            this.buttonConnect = new System.Windows.Forms.Button();
            this.labelConnectionStatus = new System.Windows.Forms.Label();
            this.buttonRefreshPorts = new System.Windows.Forms.Button();
            this.labelLastSent = new System.Windows.Forms.Label();
            this.labelStatus = new System.Windows.Forms.Label();
            this.SuspendLayout();

            // cpuTempLabel
            this.cpuTempLabel.AutoSize = true;
            this.cpuTempLabel.Location = new System.Drawing.Point(12, 10);
            this.cpuTempLabel.Name = "cpuTempLabel";
            this.cpuTempLabel.Size = new System.Drawing.Size(78, 12);
            this.cpuTempLabel.TabIndex = 0;
            this.cpuTempLabel.Text = "CPU Temp: --";

            // gpuTempLabel
            this.gpuTempLabel.AutoSize = true;
            this.gpuTempLabel.Location = new System.Drawing.Point(12, 34);
            this.gpuTempLabel.Name = "gpuTempLabel";
            this.gpuTempLabel.Size = new System.Drawing.Size(78, 12);
            this.gpuTempLabel.TabIndex = 1;
            this.gpuTempLabel.Text = "GPU Temp: --";

            // labelLastSent
            this.labelLastSent.AutoSize = true;
            this.labelLastSent.Location = new System.Drawing.Point(12, 58);
            this.labelLastSent.Name = "labelLastSent";
            this.labelLastSent.Size = new System.Drawing.Size(83, 12);
            this.labelLastSent.TabIndex = 2;
            this.labelLastSent.Text = "Last sent: --";

            // comboBoxSerialPorts
            this.comboBoxSerialPorts.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxSerialPorts.FormattingEnabled = true;
            this.comboBoxSerialPorts.Location = new System.Drawing.Point(12, 82);
            this.comboBoxSerialPorts.Name = "comboBoxSerialPorts";
            this.comboBoxSerialPorts.Size = new System.Drawing.Size(121, 20);
            this.comboBoxSerialPorts.TabIndex = 3;

            // buttonRefreshPorts
            this.buttonRefreshPorts.Location = new System.Drawing.Point(139, 80);
            this.buttonRefreshPorts.Name = "buttonRefreshPorts";
            this.buttonRefreshPorts.Size = new System.Drawing.Size(60, 23);
            this.buttonRefreshPorts.TabIndex = 4;
            this.buttonRefreshPorts.Text = "Refresh";
            this.buttonRefreshPorts.UseVisualStyleBackColor = true;
            this.buttonRefreshPorts.Click += new System.EventHandler(this.buttonRefreshPorts_Click);

            // buttonConnect
            this.buttonConnect.Location = new System.Drawing.Point(205, 80);
            this.buttonConnect.Name = "buttonConnect";
            this.buttonConnect.Size = new System.Drawing.Size(75, 23);
            this.buttonConnect.TabIndex = 5;
            this.buttonConnect.Text = "Connect";
            this.buttonConnect.UseVisualStyleBackColor = true;
            this.buttonConnect.Click += new System.EventHandler(this.buttonConnect_Click);

            // labelConnectionStatus
            this.labelConnectionStatus.AutoSize = true;
            this.labelConnectionStatus.ForeColor = System.Drawing.Color.Red;
            this.labelConnectionStatus.Location = new System.Drawing.Point(286, 85);
            this.labelConnectionStatus.Name = "labelConnectionStatus";
            this.labelConnectionStatus.Size = new System.Drawing.Size(65, 12);
            this.labelConnectionStatus.TabIndex = 6;
            this.labelConnectionStatus.Text = "Disconnected";

            // labelStatus
            this.labelStatus.AutoSize = true;
            this.labelStatus.ForeColor = System.Drawing.SystemColors.GrayText;
            this.labelStatus.Location = new System.Drawing.Point(12, 112);
            this.labelStatus.Name = "labelStatus";
            this.labelStatus.Size = new System.Drawing.Size(0, 12);
            this.labelStatus.TabIndex = 7;
            this.labelStatus.Text = "";

            // Form1
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(420, 138);
            this.Controls.Add(this.labelStatus);
            this.Controls.Add(this.labelLastSent);
            this.Controls.Add(this.buttonRefreshPorts);
            this.Controls.Add(this.labelConnectionStatus);
            this.Controls.Add(this.buttonConnect);
            this.Controls.Add(this.comboBoxSerialPorts);
            this.Controls.Add(this.gpuTempLabel);
            this.Controls.Add(this.cpuTempLabel);
            this.Name = "Form1";
            this.Text = "Hardware Monitor";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Form1_FormClosing);
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label cpuTempLabel;
        private System.Windows.Forms.Label gpuTempLabel;
        private System.Windows.Forms.ComboBox comboBoxSerialPorts;
        private System.Windows.Forms.Button buttonConnect;
        private System.Windows.Forms.Label labelConnectionStatus;
        private System.Windows.Forms.Button buttonRefreshPorts;
        private System.Windows.Forms.Label labelLastSent;
        private System.Windows.Forms.Label labelStatus;
    }
}
