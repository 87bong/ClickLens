using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>SendInput 도우미 (우리 입력 표시를 붙여서 보냄)</summary>
    internal static class InputSender
    {
        static readonly int size = Marshal.SizeOf(typeof(Native.INPUT));

        static void SendMouse(uint flags, uint data = 0)
        {
            var inp = new Native.INPUT { type = Native.INPUT_MOUSE };
            inp.U.mi = new Native.MOUSEINPUT { dwFlags = flags, mouseData = data, dwExtraInfo = Native.OurInputTag };
            Native.SendInput(1, new[] { inp }, size);
        }

        public static void MouseButton(MouseBtn b, bool down)
        {
            switch (b)
            {
                case MouseBtn.Left: SendMouse(down ? Native.MOUSEEVENTF_LEFTDOWN : Native.MOUSEEVENTF_LEFTUP); break;
                case MouseBtn.Right: SendMouse(down ? Native.MOUSEEVENTF_RIGHTDOWN : Native.MOUSEEVENTF_RIGHTUP); break;
                case MouseBtn.Middle: SendMouse(down ? Native.MOUSEEVENTF_MIDDLEDOWN : Native.MOUSEEVENTF_MIDDLEUP); break;
                case MouseBtn.X1: SendMouse(down ? Native.MOUSEEVENTF_XDOWN : Native.MOUSEEVENTF_XUP, 1); break;
                case MouseBtn.X2: SendMouse(down ? Native.MOUSEEVENTF_XDOWN : Native.MOUSEEVENTF_XUP, 2); break;
            }
        }

        public static void Wheel(int delta, bool horizontal)
        {
            SendMouse(horizontal ? Native.MOUSEEVENTF_HWHEEL : Native.MOUSEEVENTF_WHEEL, unchecked((uint)delta));
        }

        public static void Key(int vk, int scan, bool extended, bool down)
        {
            var inp = new Native.INPUT { type = Native.INPUT_KEYBOARD };
            uint flags = 0;
            if (extended) flags |= Native.KEYEVENTF_EXTENDEDKEY;
            if (!down) flags |= Native.KEYEVENTF_KEYUP;
            inp.U.ki = new Native.KEYBDINPUT { wVk = (ushort)vk, wScan = (ushort)scan, dwFlags = flags, dwExtraInfo = Native.OurInputTag };
            Native.SendInput(1, new[] { inp }, size);
        }

        /// <summary>stop 이 켜지면 바로 깨어나는 대기</summary>
        public static bool Wait(Stopwatch sw, long untilMs, Func<bool> stop)
        {
            while (true)
            {
                if (stop()) return false;
                long left = untilMs - sw.ElapsedMilliseconds;
                if (left <= 0) return true;
                Thread.Sleep((int)Math.Min(left, 15));
            }
        }
    }

    // =====================================================================
    // 자동 클릭
    // =====================================================================
    internal class AutoClicker
    {
        Thread thread;
        volatile bool stop;
        readonly SynchronizationContext ui;
        public event Action StateChanged;
        public int Clicks { get; private set; }

        public AutoClicker() { ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext(); }

        public bool Running { get { return thread != null; } }

        public void Start(Settings s)
        {
            if (Running) return;
            int interval = Math.Max(1, s.AcInterval), count = Math.Max(0, s.AcCount);
            var btn = s.AcButton == 1 ? MouseBtn.Right : s.AcButton == 2 ? MouseBtn.Middle : MouseBtn.Left;
            bool dbl = s.AcDouble, fixedPos = s.AcFixed;
            int fx = s.AcX, fy = s.AcY;
            stop = false; Clicks = 0;
            thread = new Thread(() =>
            {
                Native.timeBeginPeriod(1);
                try
                {
                    var sw = Stopwatch.StartNew();
                    long next = 0;
                    while (!stop && (count == 0 || Clicks < count))
                    {
                        if (fixedPos) Native.SetCursorPos(fx, fy);
                        InputSender.MouseButton(btn, true); InputSender.MouseButton(btn, false);
                        if (dbl) { Thread.Sleep(30); InputSender.MouseButton(btn, true); InputSender.MouseButton(btn, false); }
                        Clicks++;
                        next += interval;
                        if (!InputSender.Wait(sw, next, () => stop)) break;
                    }
                }
                finally
                {
                    Native.timeEndPeriod(1);
                    ui.Post(_ => { thread = null; if (StateChanged != null) StateChanged(); }, null);
                }
            }) { IsBackground = true, Name = "AutoClicker" };
            thread.Start();
            if (StateChanged != null) StateChanged();
        }

        public void Stop() { stop = true; }
    }

    // =====================================================================
    // 매크로 (기록 / 재생 / 저장)
    // =====================================================================
    internal class MacroEvent
    {
        public const byte Move = 0, MDown = 1, MUp = 2, Wheel = 3, HWheel = 4, KDown = 5, KUp = 6;
        public int Delay;   // 이전 이벤트로부터 ms
        public byte Type;
        public int X, Y, Data, Flags;
    }

    internal class Macro
    {
        public List<MacroEvent> Events = new List<MacroEvent>();
        public bool Recording { get; private set; }
        public bool Playing { get { return thread != null; } }
        public event Action StateChanged;

        readonly SynchronizationContext ui;
        readonly Stopwatch recClock = new Stopwatch();
        long lastTime, lastMove;
        bool recordMove;
        readonly HashSet<int> recKeys = new HashSet<int>();
        HashSet<int> trimVks;
        Thread thread;
        volatile bool stop;

        public Macro() { ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext(); }

        public int DurationMs { get { return Events.Sum(e => e.Delay); } }

        void Raise() { if (StateChanged != null) StateChanged(); }

        // ---------------- 기록 ----------------
        public void StartRecord(bool withMove, string hotkey)
        {
            if (Playing || Recording) return;
            Events = new List<MacroEvent>();
            recKeys.Clear();
            recordMove = withMove;
            Keys hk = HotkeyText.Parse(hotkey);
            trimVks = new HashSet<int> { (int)(hk & Keys.KeyCode), 0x10, 0x11, 0x12, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5 };
            recClock.Restart(); lastTime = 0; lastMove = -100;
            Recording = true;
            Raise();
        }

        public void StopRecord()
        {
            if (!Recording) return;
            Recording = false;
            // 중지 단축키를 누른 키 입력은 빼기
            while (Events.Count > 0)
            {
                var e = Events[Events.Count - 1];
                if ((e.Type == MacroEvent.KDown || e.Type == MacroEvent.KUp) && trimVks.Contains(e.Data)) Events.RemoveAt(Events.Count - 1);
                else break;
            }
            if (Events.Count > 0) Events[0].Delay = Math.Min(Events[0].Delay, 300);
            Raise();
        }

        void Add(byte type, int x, int y, int data, int flags = 0)
        {
            long now = recClock.ElapsedMilliseconds;
            Events.Add(new MacroEvent { Delay = (int)(now - lastTime), Type = type, X = x, Y = y, Data = data, Flags = flags });
            lastTime = now;
        }

        public void OnMouse(MouseEvt e)
        {
            if (!Recording || e.Injected) return;
            switch (e.Kind)
            {
                case MouseKind.Move:
                    if (!recordMove) return;
                    long now = recClock.ElapsedMilliseconds;
                    if (now - lastMove < 12) return;
                    lastMove = now;
                    Add(MacroEvent.Move, e.Pt.X, e.Pt.Y, 0); break;
                case MouseKind.Down: Add(MacroEvent.MDown, e.Pt.X, e.Pt.Y, (int)e.Button); break;
                case MouseKind.Up: Add(MacroEvent.MUp, e.Pt.X, e.Pt.Y, (int)e.Button); break;
                case MouseKind.Wheel: Add(MacroEvent.Wheel, e.Pt.X, e.Pt.Y, e.Delta); break;
                case MouseKind.HWheel: Add(MacroEvent.HWheel, e.Pt.X, e.Pt.Y, e.Delta); break;
            }
        }

        public void OnKey(KeyEvt e)
        {
            if (!Recording || e.Injected) return;
            if (e.Down)
            {
                recKeys.Add(e.Vk);
                Add(MacroEvent.KDown, 0, 0, e.Vk, (e.Extended ? 1 : 0) | (e.Scan << 8));
            }
            else
            {
                if (!recKeys.Remove(e.Vk)) return; // 기록 시작 전에 누른 키(시작 단축키)의 떼기는 무시
                Add(MacroEvent.KUp, 0, 0, e.Vk, (e.Extended ? 1 : 0) | (e.Scan << 8));
            }
        }

        // ---------------- 재생 ----------------
        public void Play(int repeat, double speed)
        {
            if (Playing || Recording || Events.Count == 0) return;
            var evs = Events.ToList();
            speed = Math.Max(0.1, Math.Min(10, speed));
            stop = false;
            thread = new Thread(() =>
            {
                var keys = new HashSet<int>();
                var btns = new HashSet<MouseBtn>();
                Native.timeBeginPeriod(1);
                try
                {
                    for (int r = 0; (repeat <= 0 || r < repeat) && !stop; r++)
                    {
                        var sw = Stopwatch.StartNew();
                        double t = 0;
                        foreach (var e in evs)
                        {
                            t += e.Delay / speed;
                            if (!InputSender.Wait(sw, (long)t, () => stop)) break;
                            switch (e.Type)
                            {
                                case MacroEvent.Move: Native.SetCursorPos(e.X, e.Y); break;
                                case MacroEvent.MDown: Native.SetCursorPos(e.X, e.Y); InputSender.MouseButton((MouseBtn)e.Data, true); btns.Add((MouseBtn)e.Data); break;
                                case MacroEvent.MUp: Native.SetCursorPos(e.X, e.Y); InputSender.MouseButton((MouseBtn)e.Data, false); btns.Remove((MouseBtn)e.Data); break;
                                case MacroEvent.Wheel: Native.SetCursorPos(e.X, e.Y); InputSender.Wheel(e.Data, false); break;
                                case MacroEvent.HWheel: Native.SetCursorPos(e.X, e.Y); InputSender.Wheel(e.Data, true); break;
                                case MacroEvent.KDown: InputSender.Key(e.Data, e.Flags >> 8, (e.Flags & 1) != 0, true); keys.Add(e.Data); break;
                                case MacroEvent.KUp: InputSender.Key(e.Data, e.Flags >> 8, (e.Flags & 1) != 0, false); keys.Remove(e.Data); break;
                            }
                        }
                    }
                }
                finally
                {
                    // 눌린 채로 남은 키/버튼 정리
                    foreach (var k in keys) InputSender.Key(k, 0, false, false);
                    foreach (var b in btns) InputSender.MouseButton(b, false);
                    Native.timeEndPeriod(1);
                    ui.Post(_ => { thread = null; Raise(); }, null);
                }
            }) { IsBackground = true, Name = "MacroPlayer" };
            thread.Start();
            Raise();
        }

        public void Stop() { stop = true; }

        // ---------------- 파일 ----------------
        const string Header = "CLICKLENS-MACRO 1";

        public void Save(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header);
            sb.AppendLine("# delay,type,x,y,data,flags  (type: 0이동 1버튼누름 2버튼뗌 3휠 4가로휠 5키누름 6키뗌)");
            foreach (var e in Events)
                sb.AppendLine(string.Join(",", e.Delay, e.Type, e.X, e.Y, e.Data, e.Flags));
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        public void Load(string path)
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0 || !lines[0].StartsWith("CLICKLENS-MACRO")) throw new InvalidDataException("매크로 파일 형식이 아닙니다.");
            var list = new List<MacroEvent>();
            foreach (var line in lines.Skip(1))
            {
                if (line.StartsWith("#") || string.IsNullOrWhiteSpace(line)) continue;
                var p = line.Split(',').Select(x => int.Parse(x.Trim(), CultureInfo.InvariantCulture)).ToArray();
                if (p.Length < 6) continue;
                list.Add(new MacroEvent { Delay = p[0], Type = (byte)p[1], X = p[2], Y = p[3], Data = p[4], Flags = p[5] });
            }
            Events = list;
            Raise();
        }
    }
}
