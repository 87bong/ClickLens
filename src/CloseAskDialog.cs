using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>"트레이로 최소화할까요, 종료할까요?" 질문창</summary>
    internal class CloseAskDialog : Form
    {
        int result; // 0=취소, 1=트레이, 2=종료
        readonly CheckBox remember;

        CloseAskDialog(Icon icon)
        {
            Text = AppInfo.Name;
            Icon = icon;
            Font = new Font("맑은 고딕", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 190);
            BackColor = Color.White;

            var title = new Label { Text = "창을 닫을까요?", Font = new Font("맑은 고딕", 13f, FontStyle.Bold), AutoSize = true, Location = new Point(20, 16) };
            var desc = new Label
            {
                Text = "트레이로 최소화하면 단축키와 기능을 계속 쓸 수 있어요.",
                AutoSize = true, Location = new Point(22, 52), ForeColor = Color.FromArgb(100, 100, 115)
            };
            var btnTray = new Button { Text = "트레이로 최소화", Size = new Size(140, 34), Location = new Point(20, 88), FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(61, 123, 255), ForeColor = Color.White, Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold) };
            btnTray.FlatAppearance.BorderSize = 0;
            var btnExit = new Button { Text = "완전히 종료", Size = new Size(120, 34), Location = new Point(168, 88), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(240, 243, 250) };
            btnExit.FlatAppearance.BorderColor = Color.FromArgb(200, 205, 220);
            var btnCancel = new Button { Text = "취소", Size = new Size(110, 34), Location = new Point(296, 88), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(240, 243, 250) };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(200, 205, 220);
            remember = new CheckBox { Text = "다시 묻지 않기  (설정 > 일반에서 바꿀 수 있어요)", AutoSize = true, Location = new Point(22, 142), ForeColor = Color.FromArgb(90, 90, 105) };

            btnTray.Click += (s, e) => { result = 1; Close(); };
            btnExit.Click += (s, e) => { result = 2; Close(); };
            btnCancel.Click += (s, e) => { result = 0; Close(); };
            Controls.AddRange(new Control[] { title, desc, btnTray, btnExit, btnCancel, remember });
            AcceptButton = btnTray;
            CancelButton = btnCancel;
        }

        /// <summary>0=취소, 1=트레이, 2=종료</summary>
        public static int Ask(Form owner, out bool rememberChoice)
        {
            using (var d = new CloseAskDialog(owner.Icon))
            {
                d.ShowDialog(owner);
                rememberChoice = d.result != 0 && d.remember.Checked;
                return d.result;
            }
        }
    }
}
