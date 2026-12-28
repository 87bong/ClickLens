using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>
    /// 전역 단축키 등록 + 다른 인스턴스에서 보낸 "창 보여줘" 메시지 수신용 숨김 창
    /// </summary>
    internal class HotkeyManager : NativeWindow, IDisposable
    {
        public static readonly int WM_SHOWME = Native.RegisterWindowMessage(AppInfo.Name + "_ShowMe_7F3A");

        class Entry { public string Name; public string Keys; public Action Action; public bool Registered; }

        readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        int nextId = 1;
        bool suspended;
        public event Action ShowMeRequested;

        public HotkeyManager()
        {
            CreateHandle(new CreateParams { Caption = AppInfo.Name + " MessageWindow", Style = Native.WS_POPUP, X = -32000, Y = -32000, Width = 1, Height = 1 });
        }

        public void Clear()
        {
            foreach (var kv in entries) if (kv.Value.Registered) Native.UnregisterHotKey(Handle, kv.Key);
            entries.Clear();
            suspended = false;
        }

        public void Add(string name, string keys, Action action)
        {
            entries[nextId++] = new Entry { Name = name, Keys = keys, Action = action };
        }

        /// <summary>모두 등록하고, 실패(다른 프로그램과 충돌)한 이름 목록을 돌려줌</summary>
        public List<string> RegisterAll()
        {
            var failed = new List<string>();
            foreach (var kv in entries)
            {
                var e = kv.Value;
                if (e.Registered) { Native.UnregisterHotKey(Handle, kv.Key); e.Registered = false; }
                Keys k = HotkeyText.Parse(e.Keys);
                Keys code = k & System.Windows.Forms.Keys.KeyCode;
                if (code == System.Windows.Forms.Keys.None) continue;
                uint mods = Native.MOD_NOREPEAT;
                if ((k & System.Windows.Forms.Keys.Control) != 0) mods |= Native.MOD_CONTROL;
                if ((k & System.Windows.Forms.Keys.Alt) != 0) mods |= Native.MOD_ALT;
                if ((k & System.Windows.Forms.Keys.Shift) != 0) mods |= Native.MOD_SHIFT;
                e.Registered = Native.RegisterHotKey(Handle, kv.Key, mods, (uint)code);
                if (!e.Registered) failed.Add(e.Name + " (" + HotkeyText.Pretty(e.Keys) + ")");
            }
            return failed;
        }

        /// <summary>단축키 입력칸을 편집하는 동안 잠시 해제</summary>
        public void Suspend()
        {
            if (suspended) return;
            suspended = true;
            foreach (var kv in entries) if (kv.Value.Registered) { Native.UnregisterHotKey(Handle, kv.Key); kv.Value.Registered = false; }
        }

        public void Resume()
        {
            if (!suspended) return;
            suspended = false;
            RegisterAll();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                Entry e;
                if (entries.TryGetValue(m.WParam.ToInt32(), out e) && e.Action != null)
                {
                    try { e.Action(); } catch (Exception ex) { Program.LogError(ex); }
                }
                return;
            }
            if (m.Msg == WM_SHOWME && WM_SHOWME != 0)
            {
                if (ShowMeRequested != null) ShowMeRequested();
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Clear();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
