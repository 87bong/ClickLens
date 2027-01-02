using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClickLens
{
    /// <summary>트레이에 상주하면서 모든 기능을 연결하는 본체</summary>
    internal class TrayApp : ApplicationContext
    {
        public readonly Settings S;
        public readonly Icon AppIcon;
        public readonly Osd Osd;
        public readonly HotkeyManager Hotkeys;
        public readonly AutoClicker AutoClicker;
        public readonly Macro Macro;
        public readonly CaptureService Capture;
        public event Action StateChanged;

        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly CursorOverlay cursor;
        readonly Spotlight spot;
        readonly KeyDisplay keys;
        readonly Magnifier mag;
        readonly CheatSheetForm cheat;
        readonly Timer frame, updateTimer;
        SettingsForm settingsForm;
        UpdateForm updateForm;
        bool suspended, spotWasOn, magWasOn, cheatWasOn, exiting;

        public bool IsExiting { get { return exiting; } }
        public bool CheatSheetVisible { get { return cheat != null && !cheat.IsDisposed && cheat.Visible; } }
        bool trayHintShown;

        /// <summary>설정창을 닫고 트레이에서 계속 실행</summary>
        public void HideToTray()
        {
            if (trayHintShown) return;
            trayHintShown = true;
            tray.ShowBalloonTip(3000, AppInfo.Name + " 실행 중", "트레이(오른쪽 아래) 아이콘에서 계속 쓸 수 있어요. 완전히 끄려면 아이콘 우클릭 → 종료", ToolTipIcon.Info);
        }

        public bool SpotlightOn { get { return spot.Visible; } }
        public bool MagnifierOn { get { return mag.Visible; } }

        public TrayApp(bool startHidden)
        {
            S = Settings.Load();
            AppIcon = LoadIcon();

            cursor = new CursorOverlay(S);
            spot = new Spotlight(S);
            keys = new KeyDisplay(S);
            Osd = new Osd();
            mag = new Magnifier(S);
            cheat = new CheatSheetForm(this);
            mag.ExtraExclude = () => new[] { cursor.Handle, spot.Handle, keys.Handle, Osd.Handle, cheat != null && cheat.IsHandleCreated ? cheat.Handle : IntPtr.Zero }.Where(h => h != IntPtr.Zero).ToArray();
            Capture = new CaptureService(S, this);
            AutoClicker = new AutoClicker();
            AutoClicker.StateChanged += () =>
            {
                if (!AutoClicker.Running) Notify("자동 클릭 중지 (" + AutoClicker.Clicks + "번 클릭)");
                RaiseState();
            };
            Macro = new Macro();
            Macro.StateChanged += RaiseState;

            GlobalHooks.Mouse += OnMouse;
            GlobalHooks.Key += OnKey;
            GlobalHooks.Install();

            Hotkeys = new HotkeyManager();
            Hotkeys.ShowMeRequested += ShowSettings;

            menu = new ContextMenuStrip { Font = new Font("맑은 고딕", 9.5f) };
            menu.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
            BuildMenu();
            tray = new NotifyIcon
            {
                Icon = new Icon(AppIcon, SystemInformation.SmallIconSize),
                Text = AppInfo.Name + " v" + AppInfo.Version + " by " + AppInfo.Author,
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

            RegisterHotkeys();
            if (S.CheatSheetEnabled) cheat.ShowInactive();

            frame = new Timer { Interval = 15 };
            frame.Tick += (s, e) => FrameTick();
            frame.Start();

            SystemEvents.DisplaySettingsChanged += (s, e) => { if (spot.Visible) spot.Show(); };

            // 업데이트 확인: 시작 5초 뒤 + 6시간마다
            updateTimer = new Timer { Interval = 5000 };
            updateTimer.Tick += (s, e) =>
            {
                updateTimer.Interval = 6 * 60 * 60 * 1000;
                if (S.CheckUpdates) CheckForUpdates(false);
            };
            updateTimer.Start();

            if (S.FirstRun)
            {
                S.FirstRun = false; S.Save();
                tray.ShowBalloonTip(5000, AppInfo.Name + " 실행 중", "작업 표시줄 오른쪽 아래(트레이) 아이콘에서 모든 기능을 쓸 수 있어요.", ToolTipIcon.Info);
                ShowSettings();
            }
            else if (!startHidden) ShowSettings();
        }

        static Icon LoadIcon()
        {
            try
            {
                using (var st = typeof(TrayApp).Assembly.GetManifestResourceStream("ClickLens.app.ico"))
                    if (st != null) return new Icon(st);
            }
            catch { }
            return SystemIcons.Application;
        }

        void RaiseState()
        {
            if (StateChanged != null) StateChanged();
            if (cheat != null && !cheat.IsDisposed && cheat.Visible) cheat.Invalidate();
        }

        // ================================================================= 입력
        void OnMouse(MouseEvt e)
        {
            if (mag.Visible && e.Kind == MouseKind.Wheel && !e.Injected && GlobalHooks.CtrlDown)
            {
                mag.ChangeZoom(e.Delta);
                Notify("돋보기 " + S.MagZoom.ToString("0.##") + "배", 700);
                e.Handled = true;
                return;
            }
            cursor.OnMouse(e);
            if (S.KeysEnabled && !suspended) keys.OnMouse(e);
            Macro.OnMouse(e);
        }

        void OnKey(KeyEvt e)
        {
            if (e.Down && !e.Injected && e.Vk == 0x1B) // Esc 로 자동클릭/매크로 중지
            {
                if (AutoClicker.Running) AutoClicker.Stop();
                if (Macro.Playing) { Macro.Stop(); Notify("매크로 재생 중지"); }
            }
            if (S.KeysEnabled && !suspended) keys.OnKey(e);
            Macro.OnKey(e);
        }

        void FrameTick()
        {
            try
            {
                Point cur = Native.CursorPos();
                cursor.Tick(cur);
                if (spot.Visible) spot.Update(cur);
                if (mag.Visible) mag.Tick(cur);
                keys.Tick();
                Osd.Tick();
            }
            catch (Exception ex) { Program.LogError(ex); }
        }

        // ================================================================= 오버레이 숨김/복원 (캡처용)
        public void SuspendOverlays()
        {
            if (suspended) return;
            suspended = true;
            cursor.Suspended = true; cursor.Hide();
            keys.Clear();
            Osd.Cancel();
            spotWasOn = spot.Visible; spot.Hide();
            magWasOn = mag.Visible; mag.Hide();
            cheatWasOn = cheat != null && !cheat.IsDisposed && cheat.Visible;
            if (cheatWasOn) cheat.Hide();
        }

        public void ResumeOverlays()
        {
            if (!suspended) return;
            suspended = false;
            cursor.Suspended = false; cursor.Invalidate();
            if (spotWasOn) spot.Show();
            if (magWasOn) mag.Show();
            if (cheatWasOn && S.CheatSheetEnabled && cheat != null && !cheat.IsDisposed) cheat.ShowInactive();
        }

        public void RefreshCheatSheet()
        {
            if (cheat == null || cheat.IsDisposed) return;
            if (S.CheatSheetEnabled && !suspended)
            {
                cheat.RefreshContent();
                if (!cheat.Visible) cheat.ShowInactive();
            }
            else if (cheat.Visible) cheat.Hide();
        }

        public void SetCheatSheetEnabled(bool on)
        {
            S.CheatSheetEnabled = on;
            RefreshCheatSheet();
            S.Save();
            RaiseState();
        }

        public void ToggleCheatSheet()
        {
            SetCheatSheetEnabled(!S.CheatSheetEnabled);
            Notify("치트시트 " + OnOff(S.CheatSheetEnabled));
        }

        public void ResetCheatSheetPosition()
        {
            S.CheatSheetX = int.MinValue;
            S.CheatSheetY = int.MinValue;
            S.Save();
            RefreshCheatSheet();
        }

        public void DrawCursorEffectsForCapture(Graphics g, Rectangle vs, Point pt)
        {
            cursor.DrawForCapture(g, vs, pt);
        }

        /// <summary>설정이 바뀌었을 때 화면에 바로 반영</summary>
        public void ApplySettings()
        {
            cursor.Invalidate();
            if (spot.Visible) { spot.ApplyOpacity(); spot.Update(Native.CursorPos()); }
            if (!S.KeysEnabled) keys.Clear();
            Capture.History.TrimToMax();
            RefreshCheatSheet();
        }

        public void Notify(string text, int ms = 1500)
        {
            if (S.ShowOsd && !suspended) Osd.ShowText(text, ms);
        }

        // ================================================================= 기능 토글
        public void ToggleHighlight() { S.HighlightEnabled = !S.HighlightEnabled; cursor.Invalidate(); Notify("커서 강조 " + OnOff(S.HighlightEnabled)); Changed(); }
        public void ToggleClick() { S.ClickEnabled = !S.ClickEnabled; cursor.Invalidate(); Notify("클릭 효과 " + OnOff(S.ClickEnabled)); Changed(); }
        public void ToggleKeys() { S.KeysEnabled = !S.KeysEnabled; if (!S.KeysEnabled) keys.Clear(); Notify("키 입력 표시 " + OnOff(S.KeysEnabled)); Changed(); }

        public void ToggleSpotlight()
        {
            if (suspended) return;
            if (spot.Visible) spot.Hide(); else spot.Show();
            Notify("스포트라이트 " + OnOff(spot.Visible));
            RaiseState();
        }

        public void ToggleMagnifier()
        {
            if (suspended) return;
            if (mag.Visible) mag.Hide();
            else if (!mag.Show()) { Notify("이 PC에서는 돋보기를 사용할 수 없어요", 2500); return; }
            Notify(mag.Visible ? "돋보기 켬 · Ctrl+휠로 배율 조절" : "돋보기 끔");
            RaiseState();
        }

        public void ToggleAutoClick()
        {
            if (AutoClicker.Running) { AutoClicker.Stop(); return; }
            if (Macro.Playing || Macro.Recording) return;
            AutoClicker.Start(S);
            Notify("자동 클릭 시작 · Esc 또는 " + HotkeyText.Pretty(S.HkAutoClick) + "로 중지", 2200);
        }

        public void ToggleMacroRecord()
        {
            if (Macro.Recording)
            {
                Macro.StopRecord();
                Notify("매크로 기록 완료 · " + Macro.Events.Count + "개 동작, " + (Macro.DurationMs / 1000.0).ToString("0.0") + "초", 2500);
                return;
            }
            if (Macro.Playing || AutoClicker.Running) return;
            Macro.StartRecord(S.MacroRecordMove, S.HkMacroRec);
            Notify("● 매크로 기록 중 · 끝내려면 " + HotkeyText.Pretty(S.HkMacroRec), 2500);
        }

        public void ToggleMacroPlay()
        {
            if (Macro.Playing) { Macro.Stop(); Notify("매크로 재생 중지"); return; }
            if (Macro.Recording) return;
            if (Macro.Events.Count == 0) { Notify("기록된 매크로가 없어요 · " + HotkeyText.Pretty(S.HkMacroRec) + "로 기록하세요", 2500); return; }
            Macro.Play(S.MacroRepeat, S.MacroSpeed);
            Notify("▶ 매크로 재생 · Esc로 중지", 1800);
        }

        static string OnOff(bool b) { return b ? "켬" : "끔"; }
        void Changed() { S.Save(); RaiseState(); }

        // ================================================================= 단축키
        public void RegisterHotkeys()
        {
            Hotkeys.Clear();
            Hotkeys.Add("커서 강조", S.HkHighlight, ToggleHighlight);
            Hotkeys.Add("클릭 효과", S.HkClick, ToggleClick);
            Hotkeys.Add("스포트라이트", S.HkSpotlight, ToggleSpotlight);
            Hotkeys.Add("키 입력 표시", S.HkKeys, ToggleKeys);
            Hotkeys.Add("돋보기", S.HkMagnifier, ToggleMagnifier);
            Hotkeys.Add("화면에 그리기", S.HkDraw, Capture.StartDraw);
            Hotkeys.Add("영역 캡처", S.HkCapRegion, Capture.StartRegion);
            Hotkeys.Add("창 캡처", S.HkCapWindow, Capture.CaptureActiveWindow);
            Hotkeys.Add("전체 화면 캡처", S.HkCapFull, Capture.CaptureFullScreen);
            Hotkeys.Add("캡처 결과창 (최근 목록)", S.HkCapResult, () => Capture.OpenResultWindow());
            Hotkeys.Add("자동 클릭", S.HkAutoClick, ToggleAutoClick);
            Hotkeys.Add("매크로 기록", S.HkMacroRec, ToggleMacroRecord);
            Hotkeys.Add("매크로 재생", S.HkMacroPlay, ToggleMacroPlay);
            Hotkeys.Add("치트시트", S.HkCheatSheet, ToggleCheatSheet);
            var failed = Hotkeys.RegisterAll();
            if (cheat != null && !cheat.IsDisposed && cheat.Visible) cheat.RefreshContent();
            if (failed.Count > 0 && tray != null)
                tray.ShowBalloonTip(6000, "일부 단축키를 쓸 수 없어요",
                    "다른 프로그램이 이미 사용 중입니다. 설정 > 단축키에서 바꿔 주세요.\n" + string.Join(", ", failed), ToolTipIcon.Warning);
        }

        // ================================================================= 트레이 메뉴
        void BuildMenu()
        {
            menu.Items.Clear();
            var head = new ToolStripMenuItem(AppInfo.Name + "  v" + AppInfo.Version + "  by " + AppInfo.Author) { Enabled = false };
            menu.Items.Add(head);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(Item("커서 강조", S.HkHighlight, ToggleHighlight, S.HighlightEnabled));
            menu.Items.Add(Item("클릭 효과", S.HkClick, ToggleClick, S.ClickEnabled));
            menu.Items.Add(Item("스포트라이트", S.HkSpotlight, ToggleSpotlight, spot.Visible));
            menu.Items.Add(Item("키 입력 표시", S.HkKeys, ToggleKeys, S.KeysEnabled));
            menu.Items.Add(Item("돋보기", S.HkMagnifier, ToggleMagnifier, mag.Visible));
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(Item("화면에 그리기", S.HkDraw, Capture.StartDraw));
            var cap = new ToolStripMenuItem("캡처");
            cap.DropDownItems.Add(Item("영역 캡처", S.HkCapRegion, Capture.StartRegion));
            cap.DropDownItems.Add(Item("현재 창 캡처", S.HkCapWindow, Capture.CaptureActiveWindow));
            cap.DropDownItems.Add(Item("전체 화면 캡처", S.HkCapFull, Capture.CaptureFullScreen));
            cap.DropDownItems.Add(new ToolStripSeparator());
            cap.DropDownItems.Add(Item("캡처 결과창 (최근 목록 " + Capture.History.Items.Count + "장)", S.HkCapResult, () => Capture.OpenResultWindow()));
            cap.DropDownItems.Add(Item("캡처 폴더 열기", null, Capture.OpenFolder));
            menu.Items.Add(cap);

            menu.Items.Add(Item(AutoClicker.Running ? "자동 클릭 중지" : "자동 클릭 시작", S.HkAutoClick, ToggleAutoClick, AutoClicker.Running));
            var mac = new ToolStripMenuItem("매크로");
            mac.DropDownItems.Add(Item(Macro.Recording ? "기록 중지" : "기록 시작", S.HkMacroRec, ToggleMacroRecord, Macro.Recording));
            mac.DropDownItems.Add(Item(Macro.Playing ? "재생 중지" : "재생", S.HkMacroPlay, ToggleMacroPlay, Macro.Playing));
            menu.Items.Add(mac);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(Item("치트시트 (단축키 모음)", S.HkCheatSheet, ToggleCheatSheet, S.CheatSheetEnabled));
            menu.Items.Add(Item("설정...", null, ShowSettings));
            menu.Items.Add(Item("블로그 방문", null, OpenBlog));
            menu.Items.Add(Item("업데이트 확인", null, () => CheckForUpdates(true)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("종료", null, ExitApp));
        }

        static ToolStripMenuItem Item(string text, string hotkey, Action act, bool check = false)
        {
            var it = new ToolStripMenuItem(text) { Checked = check };
            if (!string.IsNullOrEmpty(hotkey) && (HotkeyText.Parse(hotkey) & Keys.KeyCode) != Keys.None)
                it.ShortcutKeyDisplayString = HotkeyText.Pretty(hotkey);
            it.Click += (s, e) =>
            {
                // 메뉴가 닫힌 뒤 실행 (캡처에 메뉴가 찍히지 않도록)
                var t = new Timer { Interval = 150 };
                t.Tick += (s2, e2) => { t.Stop(); t.Dispose(); try { act(); } catch (Exception ex) { Program.LogError(ex); } };
                t.Start();
            };
            return it;
        }

        public void OpenBlog() { try { Process.Start(AppInfo.BlogUrl); } catch { } }

        // ================================================================= 설정창
        public void ShowSettings() { ShowSettings(null); }

        public void ShowSettings(string tabTitle)
        {
            if (settingsForm == null || settingsForm.IsDisposed)
            {
                settingsForm = new SettingsForm(this);
                settingsForm.FormClosed += (s, e) => { S.Save(); settingsForm = null; };
                settingsForm.Show();
            }
            else
            {
                if (settingsForm.WindowState == FormWindowState.Minimized) settingsForm.WindowState = FormWindowState.Normal;
                settingsForm.Show();
            }
            if (!string.IsNullOrEmpty(tabTitle)) settingsForm.SelectPage(tabTitle);
            settingsForm.Activate();
            Native.SetForegroundWindow(settingsForm.Handle);
        }

        // ================================================================= 업데이트
        public async void CheckForUpdates(bool manual)
        {
            if (!AppInfo.UpdateConfigured)
            {
                if (manual) MessageBox.Show("업데이트 주소가 아직 설정되지 않았어요.\n(AppInfo.cs 의 UpdateJsonUrl)", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (updateForm != null) { updateForm.Activate(); return; }
            try
            {
                var info = await Updater.FetchAsync();
                S.LastUpdateCheck = DateTime.Now.Ticks;
                if (Updater.IsNewer(info.Version))
                {
                    if (!manual && S.SkipVersion == info.Version) return;
                    tray.ShowBalloonTip(5000, AppInfo.Name + " 업데이트", "새 버전 v" + info.Version.TrimStart('v', 'V') + " 이(가) 나왔어요!", ToolTipIcon.Info);
                    updateForm = new UpdateForm(info, AppIcon);
                    updateForm.FormClosed += (s, e) =>
                    {
                        if (updateForm.Choice == UpdateForm.Result.Skip) S.SkipVersion = info.Version;
                        S.Save();
                        updateForm = null;
                    };
                    updateForm.Show();
                }
                else if (manual)
                    MessageBox.Show("지금 최신 버전(v" + AppInfo.Version + ")을 쓰고 있어요.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (manual) MessageBox.Show("업데이트 정보를 가져오지 못했어요.\n인터넷 연결을 확인해 주세요.\n\n" + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ================================================================= 종료
        public void ExitApp()
        {
            if (exiting) return;
            exiting = true;
            try
            {
                AutoClicker.Stop(); Macro.Stop();
                if (Macro.Recording) Macro.StopRecord();
                S.Save();
                frame.Stop(); updateTimer.Stop();
                GlobalHooks.Uninstall();
                Hotkeys.Dispose();
                if (settingsForm != null) settingsForm.Close();
                if (cheat != null && !cheat.IsDisposed) cheat.Dispose();
                Capture.Dispose();
                cursor.Dispose(); spot.Dispose(); keys.Dispose(); Osd.Dispose(); mag.Dispose();
                tray.Visible = false; tray.Dispose();
            }
            catch { }
            ExitThread();
        }
    }

    /// <summary>Windows 시작 시 자동 실행 (레지스트리 Run 키)</summary>
    internal static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool Enabled
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    {
                        var v = k == null ? null : k.GetValue(AppInfo.Name) as string;
                        return v != null && v.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue(AppInfo.Name, "\"" + Application.ExecutablePath + "\" /tray");
                        else k.DeleteValue(AppInfo.Name, false);
                    }
                }
                catch { }
            }
        }
    }
}
