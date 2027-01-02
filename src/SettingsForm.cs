using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>설정창 (왼쪽 메뉴 + 오른쪽 페이지). 바꾸면 바로 적용됩니다.</summary>
    internal class SettingsForm : Form
    {
        readonly TrayApp app;
        readonly Settings S;
        readonly ListBox nav;
        readonly Panel host;
        readonly List<Page> pages = new List<Page>();
        readonly List<Action> refreshers = new List<Action>();
        bool refreshing;
        static readonly Color Accent = Color.FromArgb(61, 123, 255);

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            S = app.S;
            Text = AppInfo.Name + " 설정  ·  v" + AppInfo.Version + "  by " + AppInfo.Author;
            Icon = app.AppIcon;
            Font = new Font("맑은 고딕", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(800, 580);
            MinimumSize = new Size(640, 420);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;

            var sidebar = new Panel { Dock = DockStyle.Left, Width = 178, BackColor = Color.FromArgb(244, 246, 250) };
            nav = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 36, IntegralHeight = false,
                BackColor = Color.FromArgb(244, 246, 250), Font = new Font("맑은 고딕", 10f)
            };
            nav.DrawItem += DrawNavItem;
            nav.SelectedIndexChanged += (s, e) => ShowPage(nav.SelectedIndex);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.FromArgb(236, 240, 247) };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(222, 226, 236) });
            footer.Controls.Add(new Label
            {
                Text = "Made by " + AppInfo.Author,
                Location = new Point(14, 10), AutoSize = true,
                Font = new Font("맑은 고딕", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(70, 75, 90)
            });
            var footerLink = new LinkLabel
            {
                Text = AppInfo.BlogDisplay,
                Location = new Point(13, 29), AutoSize = true,
                Font = new Font("맑은 고딕", 8.2f),
                LinkColor = Accent, ActiveLinkColor = Accent,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            footerLink.LinkClicked += (s, e) => app.OpenBlog();
            footer.Controls.Add(footerLink);

            sidebar.Controls.Add(nav);
            sidebar.Controls.Add(footer);

            host = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            Controls.Add(host);
            Controls.Add(sidebar);

            BuildPages();
            foreach (var p in pages) { nav.Items.Add(p.Title); host.Controls.Add(p); p.Visible = false; }
            nav.SelectedIndex = 0;

            app.StateChanged += RefreshAll;
            FormClosed += (s, e) => app.StateChanged -= RefreshAll;
            FormClosing += OnClosingAsk;
        }

        void DrawNavItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Color.White : nav.BackColor)) e.Graphics.FillRectangle(b, e.Bounds);
            if (sel) using (var b = new SolidBrush(Accent)) e.Graphics.FillRectangle(b, e.Bounds.X, e.Bounds.Y + 6, 4, e.Bounds.Height - 12);
            TextRenderer.DrawText(e.Graphics, nav.Items[e.Index].ToString(), sel ? new Font(nav.Font, FontStyle.Bold) : nav.Font,
                new Rectangle(e.Bounds.X + 18, e.Bounds.Y, e.Bounds.Width - 18, e.Bounds.Height),
                sel ? Accent : Color.FromArgb(50, 50, 60), TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i;
        }

        public void SelectPage(string title)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i].Title == title) { nav.SelectedIndex = i; return; }
            }
        }

        void Changed()
        {
            if (refreshing) return;
            app.ApplySettings();
            S.Save();
        }

        void RefreshAll()
        {
            if (IsDisposed) return;
            refreshing = true;
            try { foreach (var r in refreshers) r(); }
            finally { refreshing = false; }
        }

        // =====================================================================
        // 페이지 구성
        // =====================================================================
        void BuildPages()
        {
            string[] onoff = null;

            // ---------------- 일반 ----------------
            var p = NewPage("일반");
            p.Header(AppInfo.Name + "  v" + AppInfo.Version, "발표 · 강의 · 블로그 작성을 돕는 마우스 도우미");
            p.Check("Windows 시작 시 자동 실행", () => Startup.Enabled, v => Startup.Enabled = v);
            p.Check("시작할 때 새 버전 확인", () => S.CheckUpdates, v => S.CheckUpdates = v);
            p.Check("켜기/끄기 상태를 화면에 잠깐 표시", () => S.ShowOsd, v => S.ShowOsd = v);
            p.Combo("설정창을 닫을 때", new[] { "매번 물어보기", "트레이로 최소화", "프로그램 종료" }, () => S.CloseAction, v => S.CloseAction = v);
            p.Buttons(Tuple.Create<string, Action>("지금 업데이트 확인", () => app.CheckForUpdates(true)),
                      Tuple.Create<string, Action>("블로그 방문", app.OpenBlog));
            p.Section("빠른 켜기/끄기");
            p.Check("커서 강조", () => S.HighlightEnabled, v => S.HighlightEnabled = v);
            p.Check("클릭 효과", () => S.ClickEnabled, v => S.ClickEnabled = v);
            p.Check("키 입력 표시", () => S.KeysEnabled, v => S.KeysEnabled = v);
            p.Toggle("스포트라이트", () => app.SpotlightOn, app.ToggleSpotlight);
            p.Toggle("돋보기", () => app.MagnifierOn, app.ToggleMagnifier);
            p.Note("트레이(작업 표시줄 오른쪽 아래) 아이콘을 우클릭하면 모든 기능을 바로 쓸 수 있어요.\r\n설정은 실행 파일 옆 ClickLens.ini 에 자동 저장됩니다.");

            // ---------------- 커서 강조 ----------------
            p = NewPage("커서 강조");
            p.Header("커서 강조", "마우스 커서 주변에 원을 그려 어디를 가리키는지 잘 보이게 합니다.  단축키 " + HotkeyText.Pretty(S.HkHighlight));
            p.Check("사용", () => S.HighlightEnabled, v => S.HighlightEnabled = v);
            p.Combo("모양", new[] { "채운 원", "테두리 원" }, () => S.HighlightStyle, v => S.HighlightStyle = v);
            p.ColorPick("색상", () => S.HighlightColor, v => S.HighlightColor = v);
            p.Num("진하기", 10, 100, () => S.HighlightOpacity, v => S.HighlightOpacity = v, "%");
            p.Num("크기 (반지름)", 8, 150, () => S.HighlightRadius, v => S.HighlightRadius = v, "px");
            p.Num("테두리 두께", 1, 20, () => S.HighlightRingWidth, v => S.HighlightRingWidth = v, "px");
            p.Check("버튼을 누르는 동안 클릭 색으로 바꾸기", () => S.HighlightPressColor, v => S.HighlightPressColor = v);

            // ---------------- 클릭 효과 ----------------
            p = NewPage("클릭 효과");
            p.Header("클릭 효과", "클릭할 때마다 퍼지는 원을 보여줍니다.  단축키 " + HotkeyText.Pretty(S.HkClick));
            p.Check("사용", () => S.ClickEnabled, v => S.ClickEnabled = v);
            p.ColorPick("왼쪽 클릭 색", () => S.ClickLeftColor, v => S.ClickLeftColor = v);
            p.ColorPick("오른쪽 클릭 색", () => S.ClickRightColor, v => S.ClickRightColor = v);
            p.ColorPick("휠 클릭 색", () => S.ClickMiddleColor, v => S.ClickMiddleColor = v);
            p.Num("퍼지는 크기", 15, 200, () => S.ClickRadius, v => S.ClickRadius = v, "px");
            p.Num("지속 시간", 150, 2000, () => S.ClickDuration, v => S.ClickDuration = v, "ms");

            // ---------------- 스포트라이트 ----------------
            p = NewPage("스포트라이트");
            p.Header("스포트라이트", "화면을 어둡게 하고 커서 주변만 밝게 비춥니다.  단축키 " + HotkeyText.Pretty(S.HkSpotlight));
            p.Toggle("스포트라이트", () => app.SpotlightOn, app.ToggleSpotlight);
            p.Num("밝은 영역 반지름", 40, 800, () => S.SpotlightRadius, v => S.SpotlightRadius = v, "px");
            p.Num("어둡기", 10, 95, () => S.SpotlightDarkness, v => S.SpotlightDarkness = v, "%");
            p.Note("발표 중 화면의 특정 부분에 시선을 모을 때 좋아요. 켠 상태에서도 클릭은 그대로 됩니다.");

            // ---------------- 키 입력 표시 ----------------
            p = NewPage("키 입력 표시");
            p.Header("키 입력 표시", "누른 키(단축키)를 화면 아래에 보여줍니다. 강의·튜토리얼 녹화에 좋아요.  단축키 " + HotkeyText.Pretty(S.HkKeys));
            p.Check("사용", () => S.KeysEnabled, v => S.KeysEnabled = v);
            p.Combo("표시할 키", new[] { "모든 키 (타이핑 포함)", "단축키·특수키만" }, () => S.KeysMode, v => S.KeysMode = v);
            p.Check("마우스 클릭도 표시", () => S.KeysShowMouse, v => S.KeysShowMouse = v);
            p.Combo("위치", new[] { "아래 가운데", "아래 왼쪽", "아래 오른쪽", "위 가운데" }, () => S.KeysPosition, v => S.KeysPosition = v);
            p.Num("글자 크기", 10, 72, () => S.KeysFontSize, v => S.KeysFontSize = v, "px");
            p.Num("표시 시간", 500, 8000, () => S.KeysDuration, v => S.KeysDuration = v, "ms");
            p.Note("⚠ 비밀번호를 입력할 때는 꺼 두세요. 화면에 그대로 보입니다.");

            // ---------------- 돋보기 ----------------
            p = NewPage("돋보기");
            p.Header("돋보기", "커서 주변을 크게 확대해서 보여줍니다.  단축키 " + HotkeyText.Pretty(S.HkMagnifier));
            p.Toggle("돋보기", () => app.MagnifierOn, app.ToggleMagnifier);
            p.Num("크기", 120, 900, () => S.MagSize, v => S.MagSize = v, "px");
            p.Dbl("배율", 1.25, 8, 0.25, () => S.MagZoom, v => S.MagZoom = v, "배");
            p.Note("돋보기가 켜진 상태에서 Ctrl + 마우스 휠로 배율을 바꿀 수 있어요.");

            // ---------------- 그리기 ----------------
            p = NewPage("화면에 그리기");
            p.Header("화면에 그리기", "화면을 멈추고 그 위에 펜·도형·화살표·글자·번호·모자이크를 그립니다.  단축키 " + HotkeyText.Pretty(S.HkDraw));
            p.ColorPick("기본 색", () => S.DrawColor, v => S.DrawColor = Color.FromArgb(255, v));
            p.Num("기본 굵기", 1, 30, () => S.DrawWidth, v => S.DrawWidth = v, "px");
            p.Buttons(Tuple.Create<string, Action>("그리기 시작", () => DelayRun(app.Capture.StartDraw)));
            p.Note("그리기 중 단축키\r\n" +
                   "  P 펜   H 형광펜   R 사각형   E 원   A 화살표   T 글자   N 번호   M 모자이크\r\n" +
                   "  1~6 색 바꾸기   [ ] 또는 마우스 휠: 굵기   Shift: 정사각형/정원\r\n" +
                   "  Ctrl+Z 되돌리기   Del 모두 지우기   W 화이트보드   K 칠판\r\n" +
                   "  S 영역 골라서 캡처   Ctrl+S 화면 저장   Ctrl+C 복사   Tab 도구막대 숨김   Esc 닫기");

            // ---------------- 캡처 ----------------
            p = NewPage("캡처");
            p.Header("캡처", "블로그용 스크린샷을 찍고 편집·목록 관리합니다.  영역 " + HotkeyText.Pretty(S.HkCapRegion) +
                     "  ·  창 " + HotkeyText.Pretty(S.HkCapWindow) + "  ·  전체 " + HotkeyText.Pretty(S.HkCapFull) +
                     "  ·  결과창 " + HotkeyText.Pretty(S.HkCapResult));
            p.Combo("캡처 후 동작", new[] { "결과창 열기 (편집 · 목록)", "바로 저장 + 복사" }, () => S.CaptureAfterAction, v => S.CaptureAfterAction = v);
            p.Check("결과창 열 때도 폴더에 자동 저장", () => S.CaptureResultAutoSave, v => S.CaptureResultAutoSave = v);
            p.Num("최근 캡처 목록 보관", 10, 100, () => S.CaptureHistoryMax, v => S.CaptureHistoryMax = v, "장  (메모리 보관 · 종료 시 초기화)");
            p.Folder("저장 폴더", () => S.EffectiveCaptureFolder, v => S.CaptureFolder = v, app.Capture.OpenFolder);
            p.Combo("파일 형식", new[] { "PNG (선명함)", "JPG (용량 작음)" }, () => S.CaptureFormat, v => S.CaptureFormat = v);
            p.Check("클립보드에도 복사 (블로그 글쓰기에 바로 붙여넣기)", () => S.CaptureClipboard, v => S.CaptureClipboard = v);
            p.Check("마우스 커서도 같이 찍기", () => S.CaptureCursor, v => S.CaptureCursor = v);
            p.Check("커서 강조 효과도 같이 찍기", () => S.CaptureHighlight, v => S.CaptureHighlight = v);
            int[] widths = { 0, 700, 900, 1200, 1600 };
            p.Combo("가로 크기 줄이기", new[] { "원본 그대로", "700px", "900px", "1200px", "1600px" },
                () => Math.Max(0, Array.IndexOf(widths, S.CaptureMaxWidth)), v => S.CaptureMaxWidth = widths[v]);
            int[] delays = { 0, 3, 5, 10 };
            p.Combo("캡처 지연", new[] { "바로", "3초 뒤", "5초 뒤", "10초 뒤" },
                () => Math.Max(0, Array.IndexOf(delays, S.CaptureDelay)), v => S.CaptureDelay = delays[v]);
            p.Section("워터마크");
            p.Check("캡처에 워터마크 넣기", () => S.WatermarkEnabled, v => S.WatermarkEnabled = v);
            p.TextField("문구", () => S.WatermarkText, v => S.WatermarkText = v);
            p.Combo("위치", new[] { "왼쪽 위", "오른쪽 위", "왼쪽 아래", "오른쪽 아래" }, () => S.WatermarkPos, v => S.WatermarkPos = v);
            p.Num("진하기", 10, 100, () => S.WatermarkOpacity, v => S.WatermarkOpacity = v, "%");
            p.Buttons(Tuple.Create<string, Action>("영역 캡처", () => DelayRun(app.Capture.StartRegion)),
                      Tuple.Create<string, Action>("전체 화면 캡처", () => DelayRun(app.Capture.CaptureFullScreen)),
                      Tuple.Create<string, Action>("캡처 결과창 열기", () => app.Capture.OpenResultWindow()),
                      Tuple.Create<string, Action>("폴더 열기", app.Capture.OpenFolder));
            p.Note("영역 캡처에서 드래그하면 원하는 부분, 그냥 클릭하면 그 창(또는 화면) 전체가 찍혀요.\r\n" +
                   "그리기 모드에서 화살표·번호·모자이크를 넣은 다음 S 키로 영역을 고르면 설명용 이미지를 바로 만들 수 있어요.");

            // ---------------- 자동 클릭 ----------------
            p = NewPage("자동 클릭");
            p.Header("자동 클릭", "정해진 간격으로 마우스를 자동으로 클릭합니다.  시작/중지 " + HotkeyText.Pretty(S.HkAutoClick) + "  ·  Esc로도 중지");
            p.Combo("버튼", new[] { "왼쪽", "오른쪽", "가운데(휠)" }, () => S.AcButton, v => S.AcButton = v);
            p.Combo("클릭 방식", new[] { "한 번 클릭", "더블 클릭" }, () => S.AcDouble ? 1 : 0, v => S.AcDouble = v == 1);
            p.Num("간격", 1, 3600000, () => S.AcInterval, v => S.AcInterval = v, "ms  (1000 = 1초)");
            p.Num("반복 횟수", 0, 10000000, () => S.AcCount, v => S.AcCount = v, "번  (0 = 멈출 때까지)");
            p.Check("정해진 위치에서 클릭", () => S.AcFixed, v => S.AcFixed = v);
            p.PointPick("클릭 위치", () => new Point(S.AcX, S.AcY), pt => { S.AcX = pt.X; S.AcY = pt.Y; S.AcFixed = true; });
            p.Toggle("자동 클릭", () => app.AutoClicker.Running, app.ToggleAutoClick, "시작", "중지");

            // ---------------- 매크로 ----------------
            p = NewPage("매크로");
            p.Header("매크로", "마우스·키보드 동작을 기록했다가 그대로 다시 실행합니다.  기록 " + HotkeyText.Pretty(S.HkMacroRec) +
                     "  ·  재생 " + HotkeyText.Pretty(S.HkMacroPlay) + "  ·  Esc로 중지");
            p.Check("마우스 이동도 기록", () => S.MacroRecordMove, v => S.MacroRecordMove = v);
            p.Num("반복 횟수", 0, 100000, () => S.MacroRepeat, v => S.MacroRepeat = v, "번  (0 = 멈출 때까지)");
            p.Dbl("재생 속도", 0.25, 5, 0.25, () => S.MacroSpeed, v => S.MacroSpeed = v, "배");
            p.Status(() => app.Macro.Recording ? "● 기록 중..." : app.Macro.Playing ? "▶ 재생 중..." :
                app.Macro.Events.Count == 0 ? "기록된 매크로 없음" :
                "기록된 동작 " + app.Macro.Events.Count + "개  ·  길이 " + (app.Macro.DurationMs / 1000.0).ToString("0.0") + "초");
            p.Toggle("기록", () => app.Macro.Recording, app.ToggleMacroRecord, "기록 시작", "기록 중지");
            p.Toggle("재생", () => app.Macro.Playing, app.ToggleMacroPlay, "재생", "재생 중지");
            p.Buttons(Tuple.Create<string, Action>("파일로 저장...", SaveMacro), Tuple.Create<string, Action>("불러오기...", LoadMacro));
            p.Note("기록을 시작하면 이 창은 그대로 두고 다른 프로그램에서 동작하면 됩니다.\r\n끝나면 같은 단축키를 한 번 더 누르세요.");

            // ---------------- 단축키 ----------------
            p = NewPage("단축키");
            p.Header("단축키", "입력칸을 클릭하고 원하는 키 조합을 누르세요. Backspace = 사용 안 함");
            p.Hotkey("커서 강조", () => S.HkHighlight, v => S.HkHighlight = v);
            p.Hotkey("클릭 효과", () => S.HkClick, v => S.HkClick = v);
            p.Hotkey("스포트라이트", () => S.HkSpotlight, v => S.HkSpotlight = v);
            p.Hotkey("키 입력 표시", () => S.HkKeys, v => S.HkKeys = v);
            p.Hotkey("돋보기", () => S.HkMagnifier, v => S.HkMagnifier = v);
            p.Hotkey("화면에 그리기", () => S.HkDraw, v => S.HkDraw = v);
            p.Hotkey("영역 캡처", () => S.HkCapRegion, v => S.HkCapRegion = v);
            p.Hotkey("현재 창 캡처", () => S.HkCapWindow, v => S.HkCapWindow = v);
            p.Hotkey("전체 화면 캡처", () => S.HkCapFull, v => S.HkCapFull = v);
            p.Hotkey("캡처 결과창 (최근 목록)", () => S.HkCapResult, v => S.HkCapResult = v);
            p.Hotkey("자동 클릭 시작/중지", () => S.HkAutoClick, v => S.HkAutoClick = v);
            p.Hotkey("매크로 기록 시작/중지", () => S.HkMacroRec, v => S.HkMacroRec = v);
            p.Hotkey("매크로 재생/중지", () => S.HkMacroPlay, v => S.HkMacroPlay = v);
            p.Hotkey("치트시트 표시/숨김", () => S.HkCheatSheet, v => S.HkCheatSheet = v);
            p.Buttons(Tuple.Create<string, Action>("기본값으로 되돌리기", ResetHotkeys));

            // ---------------- 치트시트 ----------------
            p = NewPage("치트시트");
            p.Header("치트시트", "자주 쓰는 단축키를 화면에 반투명하게 띄워 둡니다.  표시/숨김 " + HotkeyText.Pretty(S.HkCheatSheet));
            p.Check("치트시트 창 표시 (익숙해지면 꺼 두세요)", () => S.CheatSheetEnabled, v => app.SetCheatSheetEnabled(v));
            p.Combo("테마", new[] { "다크 반투명", "라이트 반투명" }, () => S.CheatSheetTheme, v => S.CheatSheetTheme = v);
            p.Num("불투명도", 30, 98, () => S.CheatSheetOpacity, v => S.CheatSheetOpacity = v, "%  (낮을수록 투명)");
            p.Check("클릭 통과 (마우스 클릭이 통과되어 작업 방해 안 함)", () => S.CheatSheetClickThrough, v => S.CheatSheetClickThrough = v);
            p.Check("단축키가 비어 있는 항목은 자동 숨김", () => S.CheatSheetHideEmpty, v => S.CheatSheetHideEmpty = v);
            p.Section("표시할 항목 및 순서");
            p.CheatSheetEditor();
            p.Buttons(Tuple.Create<string, Action>("기본 위치로 옮기기", () => app.ResetCheatSheetPosition()));
            p.Note("치트시트 제목 줄을 드래그해 화면 어디든 옮길 수 있어요. 클릭 통과를 켜면 마우스 방해 없이 띄워 둘 수 있으며, 위치를 옮길 때는 클릭 통과를 잠깐 꺼 주세요.");

            // ---------------- 정보 ----------------
            p = NewPage("정보");
            p.Header(AppInfo.Name, "버전 " + AppInfo.Version + "  ·  만든이 " + AppInfo.Author);
            p.Link("블로그", AppInfo.BlogUrl);
            p.Link("다운로드 / 안내 글", AppInfo.PostUrl);
            p.Link("GitHub (오픈소스)", AppInfo.GitHubUrl);
            p.Buttons(Tuple.Create<string, Action>("업데이트 확인", () => app.CheckForUpdates(true)),
                      Tuple.Create<string, Action>("설정 폴더 열기", OpenSettingsFolder));
            p.Note("새 버전이 나오면 프로그램이 자동으로 알려드려요.\r\n문의·건의는 블로그에 댓글로 남겨 주세요.");
            GC.KeepAlive(onoff);
        }

        static void OpenSettingsFolder()
        {
            try
            {
                if (!string.IsNullOrEmpty(Settings.FilePath) && System.IO.File.Exists(Settings.FilePath))
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + Settings.FilePath + "\"");
                else if (!string.IsNullOrEmpty(Settings.DataDir))
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + Settings.DataDir + "\"");
            }
            catch { }
        }

        // =====================================================================
        // 닫기(X) 눌렀을 때: 트레이로 / 종료 / 물어보기
        // =====================================================================
        void OnClosingAsk(object sender, FormClosingEventArgs e)
        {
            if (app.IsExiting || e.CloseReason != CloseReason.UserClosing) return;
            int action = S.CloseAction;
            if (action == 0)
            {
                bool remember;
                action = CloseAskDialog.Ask(this, out remember);
                if (action == 0) { e.Cancel = true; return; } // 취소
                if (remember) { S.CloseAction = action; S.Save(); }
            }
            if (action == 2)
            {
                e.Cancel = true;
                BeginInvoke(new Action(app.ExitApp));
            }
            else app.HideToTray();
        }

        Page NewPage(string title)
        {
            var p = new Page(this, title);
            pages.Add(p);
            return p;
        }

        static void DelayRun(Action a)
        {
            var t = new Timer { Interval = 200 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); a(); };
            t.Start();
        }

        void SaveMacro()
        {
            if (app.Macro.Events.Count == 0) { MessageBox.Show(this, "먼저 매크로를 기록해 주세요.", AppInfo.Name); return; }
            using (var d = new SaveFileDialog { Filter = "ClickLens 매크로 (*.clmacro)|*.clmacro", FileName = "매크로.clmacro" })
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    try { app.Macro.Save(d.FileName); } catch (Exception ex) { MessageBox.Show(this, ex.Message, AppInfo.Name); }
                }
        }

        void LoadMacro()
        {
            using (var d = new OpenFileDialog { Filter = "ClickLens 매크로 (*.clmacro)|*.clmacro|모든 파일|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    try { app.Macro.Load(d.FileName); RefreshAll(); }
                    catch (Exception ex) { MessageBox.Show(this, "불러오지 못했어요.\r\n" + ex.Message, AppInfo.Name); }
                }
        }

        void ResetHotkeys()
        {
            var d = new Settings();
            S.HkHighlight = d.HkHighlight; S.HkClick = d.HkClick; S.HkSpotlight = d.HkSpotlight; S.HkKeys = d.HkKeys;
            S.HkMagnifier = d.HkMagnifier; S.HkDraw = d.HkDraw; S.HkCapRegion = d.HkCapRegion; S.HkCapWindow = d.HkCapWindow;
            S.HkCapFull = d.HkCapFull; S.HkCapResult = d.HkCapResult; S.HkAutoClick = d.HkAutoClick; S.HkMacroRec = d.HkMacroRec; S.HkMacroPlay = d.HkMacroPlay; S.HkCheatSheet = d.HkCheatSheet;
            S.Save();
            app.RegisterHotkeys();
            app.RefreshCheatSheet();
            RefreshAll();
        }

        // =====================================================================
        // 페이지 = 위에서 아래로 줄을 쌓는 스크롤 패널
        // =====================================================================
        class Page : Panel
        {
            public readonly string Title;
            readonly SettingsForm f;
            int y = 20;
            const int L = 28, C = 210, RowH = 36;

            public Page(SettingsForm form, string title)
            {
                f = form; Title = title;
                Dock = DockStyle.Fill; AutoScroll = true; BackColor = Color.White;
                Padding = new Padding(0, 0, 0, 20);
            }

            Label Lbl(string text, int x, int yy, int w = C - L - 8)
            {
                var l = new Label { Text = text, Location = new Point(x, yy + 7), AutoSize = false, Size = new Size(w, 22), ForeColor = Color.FromArgb(50, 50, 60) };
                Controls.Add(l);
                return l;
            }

            void Reg(Action r) { f.refreshers.Add(r); r(); }

            public void Header(string title, string desc)
            {
                Controls.Add(new Label { Text = title, Font = new Font("맑은 고딕", 15f, FontStyle.Bold), AutoSize = true, Location = new Point(L - 2, y), ForeColor = Color.FromArgb(25, 25, 35) });
                y += 38;
                var d = new Label { Text = desc, AutoSize = false, Size = new Size(560, 40), Location = new Point(L, y), ForeColor = Color.FromArgb(110, 110, 125) };
                Controls.Add(d);
                y += 48;
            }

            public void Section(string text)
            {
                y += 8;
                Controls.Add(new Label { Text = text, Font = new Font("맑은 고딕", 10.5f, FontStyle.Bold), AutoSize = true, Location = new Point(L, y), ForeColor = Accent });
                y += 30;
            }

            public void Note(string text)
            {
                y += 6;
                var sz = TextRenderer.MeasureText(text, f.Font, new Size(560, 0), TextFormatFlags.WordBreak);
                Controls.Add(new Label { Text = text, AutoSize = false, Size = new Size(580, sz.Height + 10), Location = new Point(L, y), ForeColor = Color.FromArgb(110, 110, 125) });
                y += sz.Height + 16;
            }

            public void Check(string text, Func<bool> get, Action<bool> set)
            {
                var cb = new CheckBox { Text = text, AutoSize = true, Location = new Point(L, y + 6) };
                cb.CheckedChanged += (s, e) => { if (f.refreshing) return; set(cb.Checked); f.Changed(); f.RefreshAll(); };
                Controls.Add(cb);
                Reg(() => cb.Checked = get());
                y += RowH - 4;
            }

            public void Toggle(string name, Func<bool> isOn, Action toggle, string onText = "켜기", string offText = "끄기")
            {
                Lbl(name, L, y);
                var b = MakeButton("", C, y + 2, 120);
                var state = Lbl("", C + 132, y, 200);
                b.Click += (s, e) => { toggle(); f.RefreshAll(); };
                Reg(() =>
                {
                    bool on = isOn();
                    b.Text = on ? offText : onText;
                    state.Text = on ? "● 실행 중" : "";
                    state.ForeColor = Color.FromArgb(40, 170, 90);
                });
                y += RowH + 4;
            }

            public void Status(Func<string> text)
            {
                var l = Lbl("", L, y, 560);
                l.Font = new Font("맑은 고딕", 10f, FontStyle.Bold);
                Reg(() => l.Text = text());
                y += RowH;
            }

            public void Num(string label, int min, int max, Func<int> get, Action<int> set, string unit = "")
            {
                Lbl(label, L, y);
                var n = new NumericUpDown { Minimum = min, Maximum = max, Location = new Point(C, y + 4), Width = 110, TextAlign = HorizontalAlignment.Right };
                n.ValueChanged += (s, e) => { if (f.refreshing) return; set((int)n.Value); f.Changed(); };
                Controls.Add(n);
                if (unit.Length > 0) Lbl(unit, C + 118, y, 260);
                Reg(() => n.Value = Math.Max(min, Math.Min(max, get())));
                y += RowH;
            }

            public void Dbl(string label, double min, double max, double step, Func<double> get, Action<double> set, string unit = "")
            {
                Lbl(label, L, y);
                var n = new NumericUpDown { Minimum = (decimal)min, Maximum = (decimal)max, Increment = (decimal)step, DecimalPlaces = 2, Location = new Point(C, y + 4), Width = 110, TextAlign = HorizontalAlignment.Right };
                n.ValueChanged += (s, e) => { if (f.refreshing) return; set((double)n.Value); f.Changed(); };
                Controls.Add(n);
                if (unit.Length > 0) Lbl(unit, C + 118, y, 200);
                Reg(() => n.Value = (decimal)Math.Max(min, Math.Min(max, get())));
                y += RowH;
            }

            public void Combo(string label, string[] items, Func<int> get, Action<int> set)
            {
                Lbl(label, L, y);
                var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(C, y + 4), Width = 220 };
                c.Items.AddRange(items);
                c.SelectedIndexChanged += (s, e) => { if (f.refreshing || c.SelectedIndex < 0) return; set(c.SelectedIndex); f.Changed(); };
                Controls.Add(c);
                Reg(() => c.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, get())));
                y += RowH;
            }

            public void TextField(string label, Func<string> get, Action<string> set)
            {
                Lbl(label, L, y);
                var t = new TextBox { Location = new Point(C, y + 4), Width = 330 };
                t.TextChanged += (s, e) => { if (f.refreshing) return; set(t.Text); f.Changed(); };
                Controls.Add(t);
                Reg(() => { if (t.Text != get()) t.Text = get(); });
                y += RowH;
            }

            public void ColorPick(string label, Func<Color> get, Action<Color> set)
            {
                Lbl(label, L, y);
                var b = new Button { Location = new Point(C, y + 3), Size = new Size(110, 28), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
                b.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 210);
                b.Click += (s, e) =>
                {
                    using (var d = new ColorDialog { Color = Color.FromArgb(255, get()), FullOpen = true })
                        if (d.ShowDialog(f) == DialogResult.OK)
                        {
                            set(Color.FromArgb(255, d.Color)); f.Changed(); f.RefreshAll();
                        }
                };
                Controls.Add(b);
                var hex = Lbl("", C + 118, y, 120);
                Reg(() =>
                {
                    var c = Color.FromArgb(255, get());
                    b.BackColor = c;
                    hex.Text = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
                });
                y += RowH;
            }

            public void Folder(string label, Func<string> get, Action<string> set, Action open)
            {
                Lbl(label, L, y);
                var t = new TextBox { Location = new Point(C, y + 4), Width = 260, ReadOnly = true, BackColor = Color.FromArgb(248, 248, 250) };
                Controls.Add(t);
                var b1 = MakeButton("변경", C + 268, y + 2, 60);
                var b2 = MakeButton("열기", C + 332, y + 2, 60);
                b1.Click += (s, e) =>
                {
                    using (var d = new FolderBrowserDialog { SelectedPath = get(), Description = "캡처를 저장할 폴더" })
                        if (d.ShowDialog(f) == DialogResult.OK) { set(d.SelectedPath); f.Changed(); f.RefreshAll(); }
                };
                b2.Click += (s, e) => open();
                Reg(() => t.Text = get());
                y += RowH + 2;
            }

            public void PointPick(string label, Func<Point> get, Action<Point> set)
            {
                Lbl(label, L, y);
                var info = Lbl("", C, y, 130);
                var b = MakeButton("위치 지정 (3초 뒤)", C + 136, y + 2, 150);
                b.Click += (s, e) =>
                {
                    int left = 3;
                    b.Enabled = false; b.Text = "커서를 옮기세요... " + left;
                    var t = new Timer { Interval = 1000 };
                    t.Tick += (s2, e2) =>
                    {
                        left--;
                        if (left > 0) { b.Text = "커서를 옮기세요... " + left; return; }
                        t.Stop(); t.Dispose();
                        set(Native.CursorPos()); f.Changed();
                        b.Enabled = true; b.Text = "위치 지정 (3초 뒤)";
                        f.RefreshAll();
                    };
                    t.Start();
                };
                Reg(() => { var p = get(); info.Text = "X " + p.X + ",  Y " + p.Y; });
                y += RowH + 2;
            }

            public void Hotkey(string label, Func<string> get, Action<string> set)
            {
                Lbl(label, L, y);
                var t = new TextBox { Location = new Point(C, y + 4), Width = 200, ReadOnly = true, BackColor = Color.White, Cursor = Cursors.Hand, ShortcutsEnabled = false };
                t.Enter += (s, e) => { f.app.Hotkeys.Suspend(); t.BackColor = Color.FromArgb(232, 240, 255); };
                t.Leave += (s, e) => { t.BackColor = Color.White; f.app.RegisterHotkeys(); f.RefreshAll(); };
                t.KeyDown += (s, e) =>
                {
                    e.SuppressKeyPress = true; e.Handled = true;
                    Keys code = e.KeyCode;
                    if ((code == Keys.Back || code == Keys.Delete) && e.Modifiers == Keys.None) { set(""); t.Text = HotkeyText.Pretty(""); f.S.Save(); f.app.RefreshCheatSheet(); return; }
                    if (HotkeyText.IsModifier(code) || code == Keys.Tab) return;
                    bool fkey = code >= Keys.F1 && code <= Keys.F24;
                    if (e.Modifiers == Keys.None && !fkey) { t.Text = "Ctrl/Alt/Shift와 함께 눌러 주세요"; return; }
                    string s2 = HotkeyText.Format(e.Modifiers | code);
                    set(s2); t.Text = HotkeyText.Pretty(s2); f.S.Save(); f.app.RefreshCheatSheet();
                };
                Controls.Add(t);
                Reg(() => t.Text = HotkeyText.Pretty(get()));
                y += RowH;
            }

            public void CheatSheetEditor()
            {
                var clb = new CheckedListBox
                {
                    Location = new Point(L, y + 2), Size = new Size(372, 212),
                    CheckOnClick = false, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle,
                    BackColor = Color.White
                };
                Controls.Add(clb);

                var currentKeys = new List<CheatSheetItem>();
                bool syncingList = false;

                Action reload = () =>
                {
                    syncingList = true;
                    try
                    {
                        string keepKey = (clb.SelectedIndex >= 0 && clb.SelectedIndex < currentKeys.Count)
                            ? currentKeys[clb.SelectedIndex].Key : null;
                        currentKeys = CheatSheetCatalog.GetOrdered(f.S);
                        var hidden = CheatSheetCatalog.GetHidden(f.S);
                        clb.BeginUpdate();
                        clb.Items.Clear();
                        int selIdx = -1;
                        for (int i = 0; i < currentKeys.Count; i++)
                        {
                            var it = currentKeys[i];
                            string txt = it.Label + "  (" + HotkeyText.Pretty(it.GetHotkey(f.S)) + ")";
                            clb.Items.Add(txt, !hidden.Contains(it.Key));
                            if (keepKey != null && it.Key == keepKey) selIdx = i;
                        }
                        if (selIdx >= 0) clb.SelectedIndex = selIdx;
                        else if (clb.Items.Count > 0) clb.SelectedIndex = 0;
                        clb.EndUpdate();
                    }
                    finally { syncingList = false; }
                };

                clb.ItemCheck += (s, e) =>
                {
                    if (syncingList || f.refreshing || e.Index < 0 || e.Index >= currentKeys.Count) return;
                    var hidden = CheatSheetCatalog.GetHidden(f.S);
                    string key = currentKeys[e.Index].Key;
                    if (e.NewValue == CheckState.Unchecked) hidden.Add(key);
                    else hidden.Remove(key);
                    CheatSheetCatalog.SaveHidden(f.S, hidden);
                    f.S.Save();
                    f.app.RefreshCheatSheet();
                };

                Action<int> move = delta =>
                {
                    int idx = clb.SelectedIndex;
                    int next = idx + delta;
                    if (idx < 0 || next < 0 || next >= currentKeys.Count) return;
                    var tmp = currentKeys[idx];
                    currentKeys[idx] = currentKeys[next];
                    currentKeys[next] = tmp;
                    CheatSheetCatalog.SaveOrder(f.S, currentKeys);
                    f.S.Save();
                    reload();
                    clb.SelectedIndex = next;
                    f.app.RefreshCheatSheet();
                };

                int bx = L + 386, bw = 148, by = y + 2;
                var bUp = MakeButton("▲ 위로", bx, by, bw); by += 36;
                var bDown = MakeButton("▼ 아래로", bx, by, bw); by += 44;
                var bAll = MakeButton("모두 선택", bx, by, bw); by += 36;
                var bNone = MakeButton("모두 해제", bx, by, bw); by += 44;
                var bReset = MakeButton("순서 · 선택 초기화", bx, by, bw);

                bUp.Click += (s, e) => move(-1);
                bDown.Click += (s, e) => move(1);
                bAll.Click += (s, e) =>
                {
                    f.S.CheatSheetHidden = "";
                    f.S.Save();
                    reload();
                    f.app.RefreshCheatSheet();
                };
                bNone.Click += (s, e) =>
                {
                    CheatSheetCatalog.SaveHidden(f.S, new HashSet<string>(CheatSheetCatalog.All.Select(x => x.Key)));
                    f.S.Save();
                    reload();
                    f.app.RefreshCheatSheet();
                };
                bReset.Click += (s, e) =>
                {
                    var d = new Settings();
                    f.S.CheatSheetOrder = d.CheatSheetOrder;
                    f.S.CheatSheetHidden = d.CheatSheetHidden;
                    f.S.Save();
                    reload();
                    f.app.RefreshCheatSheet();
                };

                Reg(reload);
                y += 224;
            }

            public void Link(string label, string url)
            {
                Lbl(label, L, y);
                var l = new LinkLabel { Text = url, AutoSize = true, Location = new Point(C, y + 7) };
                l.LinkClicked += (s, e) => { try { System.Diagnostics.Process.Start(url); } catch { } };
                Controls.Add(l);
                y += RowH;
            }

            public void Buttons(params Tuple<string, Action>[] items)
            {
                int x = L;
                y += 4;
                foreach (var it in items)
                {
                    int w = Math.Max(100, TextRenderer.MeasureText(it.Item1, f.Font).Width + 30);
                    var b = MakeButton(it.Item1, x, y, w);
                    var act = it.Item2;
                    b.Click += (s, e) => { act(); f.RefreshAll(); };
                    x += w + 8;
                }
                y += RowH + 8;
            }

            Button MakeButton(string text, int x, int yy, int w)
            {
                var b = new Button { Text = text, Location = new Point(x, yy), Size = new Size(w, 30), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(240, 243, 250), Cursor = Cursors.Hand };
                b.FlatAppearance.BorderColor = Color.FromArgb(200, 205, 220);
                Controls.Add(b);
                return b;
            }
        }
    }
}
