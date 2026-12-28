using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>
    /// GitHub 에 올려둔 version.json 을 읽어서 새 버전이 있는지 확인
    /// </summary>
    internal static class Updater
    {
        public class Info
        {
            public string Version = "";
            public string DownloadUrl = "";
            public string Notes = "";
            public string Date = "";
        }

        public static async Task<Info> FetchAsync()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = AppInfo.Name + "/" + AppInfo.Version;
                wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                string url = AppInfo.UpdateJsonUrl + (AppInfo.UpdateJsonUrl.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;
                string json = await wc.DownloadStringTaskAsync(new Uri(url));
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                Func<string, string> get = k => { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; };
                return new Info
                {
                    Version = get("version").Trim(),
                    DownloadUrl = get("download_url").Trim(),
                    Notes = get("notes"),
                    Date = get("date")
                };
            }
        }

        public static Version Parse(string v)
        {
            v = (v ?? "").Trim().TrimStart('v', 'V');
            Version r;
            if (!System.Version.TryParse(v.Contains(".") ? v : v + ".0", out r)) return new Version(0, 0);
            return r;
        }

        public static bool IsNewer(string remote)
        {
            return Parse(remote) > Parse(AppInfo.Version);
        }
    }

    /// <summary>"새 버전이 나왔어요" 알림창</summary>
    internal class UpdateForm : Form
    {
        public enum Result { Later, Download, Skip }
        public Result Choice = Result.Later;

        public UpdateForm(Updater.Info info, Icon icon)
        {
            Text = AppInfo.Name + " 업데이트 알림";
            Icon = icon;
            Font = new Font("맑은 고딕", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 330);
            TopMost = true;
            ShowInTaskbar = true;

            var title = new Label
            {
                Text = "새 버전이 나왔어요!",
                Font = new Font("맑은 고딕", 15f, FontStyle.Bold),
                AutoSize = true, Location = new Point(20, 16)
            };
            var ver = new Label
            {
                Text = "최신 버전  v" + info.Version.TrimStart('v', 'V') + (string.IsNullOrEmpty(info.Date) ? "" : "  (" + info.Date + ")") +
                       "\r\n현재 버전  v" + AppInfo.Version,
                AutoSize = true, Location = new Point(22, 56), ForeColor = Color.FromArgb(70, 70, 80)
            };
            var notesLabel = new Label { Text = "바뀐 점", AutoSize = true, Location = new Point(22, 102), Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold) };
            var notes = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Text = string.IsNullOrWhiteSpace(info.Notes) ? "(변경 내용 없음)" : info.Notes.Replace("\r\n", "\n").Replace("\n", "\r\n"),
                Location = new Point(22, 124), Size = new Size(416, 140), BackColor = Color.White
            };
            var btnDown = new Button { Text = "다운로드 페이지 열기", Size = new Size(160, 34), Location = new Point(22, 280) };
            var btnLater = new Button { Text = "나중에", Size = new Size(110, 34), Location = new Point(196, 280) };
            var btnSkip = new Button { Text = "이 버전 건너뛰기", Size = new Size(122, 34), Location = new Point(316, 280) };
            btnDown.Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold);
            btnDown.BackColor = Color.FromArgb(61, 123, 255); btnDown.ForeColor = Color.White; btnDown.FlatStyle = FlatStyle.Flat;
            btnDown.FlatAppearance.BorderSize = 0;

            btnDown.Click += (s, e) =>
            {
                Choice = Result.Download;
                string url = string.IsNullOrWhiteSpace(info.DownloadUrl) ? AppInfo.BlogUrl : info.DownloadUrl;
                try { Process.Start(url); } catch { }
                Close();
            };
            btnLater.Click += (s, e) => { Choice = Result.Later; Close(); };
            btnSkip.Click += (s, e) => { Choice = Result.Skip; Close(); };

            Controls.AddRange(new Control[] { title, ver, notesLabel, notes, btnDown, btnLater, btnSkip });
            AcceptButton = btnDown;
            CancelButton = btnLater;
            notes.TabStop = false;
            focusTarget = btnDown;
        }

        readonly Control focusTarget;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            focusTarget.Focus();
        }
    }
}
