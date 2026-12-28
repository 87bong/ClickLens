using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ClickLens
{
    internal enum MouseKind { Move, Down, Up, Wheel, HWheel }
    internal enum MouseBtn { None, Left, Right, Middle, X1, X2 }

    internal class MouseEvt
    {
        public MouseKind Kind;
        public MouseBtn Button;
        public Point Pt;
        public int Delta;         // 휠
        public bool Injected;     // 프로그램이 보낸 가짜 입력
        public bool Ours;         // 우리(ClickLens)가 보낸 입력
        public bool Handled;      // true 로 하면 입력을 막음
    }

    internal class KeyEvt
    {
        public int Vk;
        public int Scan;
        public bool Extended;
        public bool Down;
        public bool Injected;
        public bool Ours;
        public bool Handled;
    }

    /// <summary>전역 마우스/키보드 훅 (UI 스레드에서 호출됨)</summary>
    internal static class GlobalHooks
    {
        public static event Action<MouseEvt> Mouse;
        public static event Action<KeyEvt> Key;

        static IntPtr mouseHook = IntPtr.Zero, keyHook = IntPtr.Zero;
        static Native.HookProc mouseProc, keyProc; // GC 방지

        public static void Install()
        {
            if (mouseHook != IntPtr.Zero) return;
            mouseProc = MouseProc;
            keyProc = KeyProc;
            IntPtr hMod = Native.GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName);
            mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc, hMod, 0);
            keyHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, keyProc, hMod, 0);
        }

        public static void Uninstall()
        {
            if (mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(mouseHook);
            if (keyHook != IntPtr.Zero) Native.UnhookWindowsHookEx(keyHook);
            mouseHook = keyHook = IntPtr.Zero;
        }

        static IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && Mouse != null)
            {
                try
                {
                    var d = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                    var e = new MouseEvt
                    {
                        Pt = new Point(d.pt.X, d.pt.Y),
                        Injected = (d.flags & Native.LLMHF_INJECTED) != 0,
                        Ours = d.dwExtraInfo == Native.OurInputTag
                    };
                    int msg = wParam.ToInt32();
                    bool ok = true;
                    switch (msg)
                    {
                        case Native.WM_MOUSEMOVE: e.Kind = MouseKind.Move; break;
                        case Native.WM_LBUTTONDOWN: e.Kind = MouseKind.Down; e.Button = MouseBtn.Left; break;
                        case Native.WM_LBUTTONUP: e.Kind = MouseKind.Up; e.Button = MouseBtn.Left; break;
                        case Native.WM_RBUTTONDOWN: e.Kind = MouseKind.Down; e.Button = MouseBtn.Right; break;
                        case Native.WM_RBUTTONUP: e.Kind = MouseKind.Up; e.Button = MouseBtn.Right; break;
                        case Native.WM_MBUTTONDOWN: e.Kind = MouseKind.Down; e.Button = MouseBtn.Middle; break;
                        case Native.WM_MBUTTONUP: e.Kind = MouseKind.Up; e.Button = MouseBtn.Middle; break;
                        case Native.WM_XBUTTONDOWN: e.Kind = MouseKind.Down; e.Button = ((d.mouseData >> 16) & 0xFFFF) == 1 ? MouseBtn.X1 : MouseBtn.X2; break;
                        case Native.WM_XBUTTONUP: e.Kind = MouseKind.Up; e.Button = ((d.mouseData >> 16) & 0xFFFF) == 1 ? MouseBtn.X1 : MouseBtn.X2; break;
                        case Native.WM_MOUSEWHEEL: e.Kind = MouseKind.Wheel; e.Delta = (short)((d.mouseData >> 16) & 0xFFFF); break;
                        case Native.WM_MOUSEHWHEEL: e.Kind = MouseKind.HWheel; e.Delta = (short)((d.mouseData >> 16) & 0xFFFF); break;
                        default: ok = false; break;
                    }
                    if (ok)
                    {
                        Mouse(e);
                        if (e.Handled) return new IntPtr(1);
                    }
                }
                catch { }
            }
            return Native.CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        static IntPtr KeyProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && Key != null)
            {
                try
                {
                    var d = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int msg = wParam.ToInt32();
                    var e = new KeyEvt
                    {
                        Vk = (int)d.vkCode,
                        Scan = (int)d.scanCode,
                        Extended = (d.flags & Native.LLKHF_EXTENDED) != 0,
                        Down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN,
                        Injected = (d.flags & Native.LLKHF_INJECTED) != 0,
                        Ours = d.dwExtraInfo == Native.OurInputTag
                    };
                    Key(e);
                    if (e.Handled) return new IntPtr(1);
                }
                catch { }
            }
            return Native.CallNextHookEx(keyHook, nCode, wParam, lParam);
        }

        public static bool IsDown(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }
        public static bool CtrlDown { get { return IsDown(0x11); } }
        public static bool ShiftDown { get { return IsDown(0x10); } }
        public static bool AltDown { get { return IsDown(0x12); } }
        public static bool WinDown { get { return IsDown(0x5B) || IsDown(0x5C); } }
    }
}
