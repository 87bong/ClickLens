using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>모든 설정값. 필드 이름 그대로 ini 파일에 저장됩니다.</summary>
    internal class Settings
    {
        // ---- 일반 ----
        public bool FirstRun = true;
        public bool CheckUpdates = true;
        public bool ShowOsd = true;
        public int CloseAction = 0;                  // 설정창 닫을 때: 0=물어보기, 1=트레이로, 2=종료
        public string SkipVersion = "";
        public long LastUpdateCheck = 0;

        // ---- 커서 강조 ----
        public bool HighlightEnabled = true;
        public int HighlightStyle = 0;               // 0=채운 원, 1=테두리 원
        public Color HighlightColor = Color.FromArgb(255, 255, 216, 0);
        public int HighlightOpacity = 40;            // %
        public int HighlightRadius = 28;
        public int HighlightRingWidth = 4;
        public bool HighlightPressColor = true;      // 버튼 누르는 동안 클릭 색으로

        // ---- 클릭 효과 ----
        public bool ClickEnabled = true;
        public Color ClickLeftColor = Color.FromArgb(255, 255, 59, 48);
        public Color ClickRightColor = Color.FromArgb(255, 45, 124, 255);
        public Color ClickMiddleColor = Color.FromArgb(255, 52, 199, 89);
        public int ClickRadius = 42;
        public int ClickDuration = 450;              // ms

        // ---- 스포트라이트 ----
        public int SpotlightRadius = 170;
        public int SpotlightDarkness = 65;           // %

        // ---- 키 입력 표시 ----
        public bool KeysEnabled = false;
        public int KeysMode = 0;                     // 0=모든 키, 1=조합키/특수키만
        public bool KeysShowMouse = true;
        public int KeysPosition = 0;                 // 0=아래 가운데, 1=아래 왼쪽, 2=아래 오른쪽, 3=위 가운데
        public int KeysFontSize = 22;
        public int KeysDuration = 1800;              // ms

        // ---- 돋보기 ----
        public int MagSize = 320;
        public double MagZoom = 2.0;
        public bool MagSmooth = false;

        // ---- 그리기 ----
        public Color DrawColor = Color.FromArgb(255, 255, 59, 48);
        public int DrawWidth = 4;

        // ---- 캡처 ----
        public int CaptureAfterAction = 0;           // 0=캡처 결과창 열기, 1=바로 저장+복사
        public bool CaptureResultAutoSave = false;   // 결과창 열 때도 폴더에 자동 저장
        public int CaptureHistoryMax = 50;           // 최근 캡처 목록 최대 보관 (메모리)
        public string CaptureFolder = "";
        public int CaptureFormat = 0;                // 0=PNG, 1=JPG
        public bool CaptureClipboard = true;
        public bool CaptureCursor = true;
        public bool CaptureHighlight = true;         // 캡처 시 커서 강조·클릭 효과 함께 찍기
        public int CaptureMaxWidth = 0;              // 0=원본
        public int CaptureDelay = 0;                 // 초
        public bool WatermarkEnabled = false;
        public string WatermarkText = "blog.naver.com/10hsb04";
        public int WatermarkPos = 3;                 // 0=왼쪽위,1=오른쪽위,2=왼쪽아래,3=오른쪽아래
        public int WatermarkOpacity = 70;

        // ---- 자동 클릭 ----
        public int AcButton = 0;                     // 0=왼쪽,1=오른쪽,2=가운데
        public bool AcDouble = false;
        public int AcInterval = 100;                 // ms
        public int AcCount = 0;                      // 0=무한
        public bool AcFixed = false;
        public int AcX = 0, AcY = 0;

        // ---- 매크로 ----
        public bool MacroRecordMove = true;
        public int MacroRepeat = 1;                  // 0=무한
        public double MacroSpeed = 1.0;

        // ---- 치트시트 (단축키 모음창) ----
        public bool CheatSheetEnabled = true;        // 기본 켜짐 (익숙해지면 X나 설정/단축키로 끄기)
        public int CheatSheetTheme = 0;              // 0=다크 반투명, 1=라이트 반투명
        public int CheatSheetOpacity = 86;           // % (30~98)
        public bool CheatSheetClickThrough = false;  // 클릭 통과 (작업 방해 안 함)
        public bool CheatSheetCollapsed = false;     // 접기 상태
        public bool CheatSheetHideEmpty = true;      // 단축키 비워둔 항목 자동 숨김
        public int CheatSheetX = int.MinValue;       // int.MinValue = 기본 위치 (오른쪽 아래)
        public int CheatSheetY = int.MinValue;
        public string CheatSheetOrder = "highlight,click,spotlight,keys,magnifier,draw,cap_region,cap_window,cap_full,cap_result,autoclick,macro_rec,macro_play,cheatsheet";
        public string CheatSheetHidden = "";         // 숨긴 항목 키 (쉼표 구분)

        // ---- 단축키 ----
        public string HkHighlight = "Ctrl+Alt+H";
        public string HkClick = "Ctrl+Alt+C";
        public string HkSpotlight = "Ctrl+Alt+S";
        public string HkKeys = "Ctrl+Alt+K";
        public string HkMagnifier = "Ctrl+Alt+M";
        public string HkDraw = "Ctrl+Alt+D";
        public string HkCapRegion = "Ctrl+Alt+A";
        public string HkCapWindow = "Ctrl+Alt+W";
        public string HkCapFull = "Ctrl+Alt+F";
        public string HkCapResult = "Ctrl+Alt+V";
        public string HkAutoClick = "Ctrl+Alt+X";
        public string HkMacroRec = "Ctrl+Alt+R";
        public string HkMacroPlay = "Ctrl+Alt+P";
        public string HkCheatSheet = "Ctrl+Alt+OemQuestion"; // Ctrl+Alt+/

        // ===================================================================

        public static string FilePath { get; private set; }
        public static string DataDir { get; private set; }

        public string EffectiveCaptureFolder
        {
            get
            {
                if (!string.IsNullOrEmpty(CaptureFolder)) return CaptureFolder;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), AppInfo.Name);
            }
        }

        /// <summary>exe 옆에 쓸 수 있으면 포터블(exe 옆), 아니면 AppData 에 저장</summary>
        static void ResolvePath()
        {
            if (FilePath != null) return;
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string portable = Path.Combine(exeDir, AppInfo.Name + ".ini");
            bool ok = false;
            try
            {
                if (File.Exists(portable)) { using (File.Open(portable, FileMode.Open, FileAccess.ReadWrite)) { } ok = true; }
                else
                {
                    string test = Path.Combine(exeDir, ".write_test");
                    File.WriteAllText(test, "x"); File.Delete(test); ok = true;
                }
            }
            catch { ok = false; }
            if (ok) { DataDir = exeDir; FilePath = portable; }
            else
            {
                DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Name);
                try { Directory.CreateDirectory(DataDir); }
                catch { DataDir = Path.Combine(Path.GetTempPath(), AppInfo.Name); try { Directory.CreateDirectory(DataDir); } catch { } }
                FilePath = Path.Combine(DataDir, AppInfo.Name + ".ini");
            }
        }

        public static Settings Load()
        {
            ResolvePath();
            var s = new Settings();
            if (!File.Exists(FilePath)) return s;
            try
            {
                var type = typeof(Settings);
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || line.StartsWith(";") || line.StartsWith("[")) continue;
                    string key = line.Substring(0, eq).Trim(), val = line.Substring(eq + 1).Trim();
                    var f = type.GetField(key, BindingFlags.Public | BindingFlags.Instance);
                    if (f == null) continue;
                    try { f.SetValue(s, FromString(f.FieldType, val)); } catch { }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            ResolvePath();
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("; " + AppInfo.Name + " 설정 파일");
                sb.AppendLine("[Settings]");
                foreach (var f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    sb.AppendLine(f.Name + "=" + ToString(f.GetValue(this)));
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(true));
            }
            catch { }
        }

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        static string ToString(object v)
        {
            if (v == null) return "";
            if (v is Color) { var c = (Color)v; return "#" + c.ToArgb().ToString("X8"); }
            if (v is double) return ((double)v).ToString(CultureInfo.InvariantCulture);
            if (v is bool) return (bool)v ? "1" : "0";
            return Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\r", "").Replace("\n", "\\n");
        }

        static object FromString(Type t, string s)
        {
            if (t == typeof(string)) return s.Replace("\\n", "\n");
            if (t == typeof(bool)) return s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase);
            if (t == typeof(int)) return int.Parse(s, CultureInfo.InvariantCulture);
            if (t == typeof(long)) return long.Parse(s, CultureInfo.InvariantCulture);
            if (t == typeof(double)) return double.Parse(s, CultureInfo.InvariantCulture);
            if (t == typeof(Color)) return Color.FromArgb(int.Parse(s.TrimStart('#'), NumberStyles.HexNumber));
            throw new NotSupportedException();
        }

        /// <summary>색에 투명도(%) 적용</summary>
        public static Color WithOpacity(Color c, int percent)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, percent * 255 / 100)), c.R, c.G, c.B);
        }
    }

    /// <summary>"Ctrl+Alt+H" 형식 단축키 문자열 처리</summary>
    internal static class HotkeyText
    {
        public static Keys Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return Keys.None;
            Keys result = Keys.None;
            foreach (var raw in s.Split('+'))
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                switch (p.ToLowerInvariant())
                {
                    case "ctrl": case "control": result |= Keys.Control; break;
                    case "alt": result |= Keys.Alt; break;
                    case "shift": result |= Keys.Shift; break;
                    default:
                        Keys k;
                        if (Enum.TryParse(p, true, out k)) result |= k;
                        else if (p.Length == 1 && char.IsDigit(p[0])) result |= (Keys)Enum.Parse(typeof(Keys), "D" + p);
                        break;
                }
            }
            return result;
        }

        public static string Format(Keys k)
        {
            Keys code = k & Keys.KeyCode;
            if (code == Keys.None || IsModifier(code)) return "";
            var sb = new StringBuilder();
            if ((k & Keys.Control) != 0) sb.Append("Ctrl+");
            if ((k & Keys.Alt) != 0) sb.Append("Alt+");
            if ((k & Keys.Shift) != 0) sb.Append("Shift+");
            sb.Append(code.ToString());
            return sb.ToString();
        }

        /// <summary>사람이 읽기 좋은 표시 (D1 → 1 등)</summary>
        public static string Pretty(string s)
        {
            Keys k = Parse(s);
            if ((k & Keys.KeyCode) == Keys.None) return "(없음)";
            var sb = new StringBuilder();
            if ((k & Keys.Control) != 0) sb.Append("Ctrl+");
            if ((k & Keys.Alt) != 0) sb.Append("Alt+");
            if ((k & Keys.Shift) != 0) sb.Append("Shift+");
            sb.Append(KeyNames.Name(k & Keys.KeyCode));
            return sb.ToString();
        }

        public static bool IsModifier(Keys code)
        {
            return code == Keys.ControlKey || code == Keys.LControlKey || code == Keys.RControlKey ||
                   code == Keys.ShiftKey || code == Keys.LShiftKey || code == Keys.RShiftKey ||
                   code == Keys.Menu || code == Keys.LMenu || code == Keys.RMenu ||
                   code == Keys.LWin || code == Keys.RWin;
        }
    }

    /// <summary>키 이름 표시용</summary>
    internal static class KeyNames
    {
        static readonly Dictionary<Keys, string> map = new Dictionary<Keys, string>
        {
            { Keys.Return, "Enter" }, { Keys.Space, "Space" }, { Keys.Back, "Backspace" }, { Keys.Tab, "Tab" },
            { Keys.Escape, "Esc" }, { Keys.Delete, "Del" }, { Keys.Insert, "Ins" }, { Keys.Home, "Home" },
            { Keys.End, "End" }, { Keys.PageUp, "PgUp" }, { Keys.PageDown, "PgDn" },
            { Keys.Up, "↑" }, { Keys.Down, "↓" }, { Keys.Left, "←" }, { Keys.Right, "→" },
            { Keys.CapsLock, "CapsLock" }, { Keys.PrintScreen, "PrtSc" }, { Keys.Pause, "Pause" },
            { Keys.NumLock, "NumLock" }, { Keys.Scroll, "ScrollLock" }, { Keys.Apps, "Menu" },
            { Keys.OemSemicolon, ";" }, { Keys.Oemplus, "=" }, { Keys.Oemcomma, "," }, { Keys.OemMinus, "-" },
            { Keys.OemPeriod, "." }, { Keys.OemQuestion, "/" }, { Keys.Oemtilde, "`" }, { Keys.OemOpenBrackets, "[" },
            { Keys.OemPipe, "\\" }, { Keys.OemCloseBrackets, "]" }, { Keys.OemQuotes, "'" }, { Keys.OemBackslash, "\\" },
            { Keys.Multiply, "Num *" }, { Keys.Add, "Num +" }, { Keys.Subtract, "Num -" }, { Keys.Divide, "Num /" },
            { Keys.Decimal, "Num ." }, { Keys.HanguelMode, "한/영" }, { Keys.HanjaMode, "한자" },
            { Keys.LWin, "Win" }, { Keys.RWin, "Win" }, { Keys.VolumeUp, "Vol+" }, { Keys.VolumeDown, "Vol-" },
            { Keys.VolumeMute, "Mute" },
        };

        public static string Name(Keys code)
        {
            string s;
            if (map.TryGetValue(code, out s)) return s;
            if (code >= Keys.D0 && code <= Keys.D9) return ((char)('0' + (code - Keys.D0))).ToString();
            if (code >= Keys.NumPad0 && code <= Keys.NumPad9) return "Num " + (code - Keys.NumPad0);
            return code.ToString();
        }

        /// <summary>그냥 '글자'로 취급할 키인지 (연속 입력을 이어서 보여줌)</summary>
        public static string CharOf(Keys code, bool shift)
        {
            if (code >= Keys.A && code <= Keys.Z) { char c = (char)('a' + (code - Keys.A)); return (shift ? char.ToUpper(c) : c).ToString(); }
            if (shift) return null;
            if (code >= Keys.D0 && code <= Keys.D9) return ((char)('0' + (code - Keys.D0))).ToString();
            if (code >= Keys.NumPad0 && code <= Keys.NumPad9) return ((char)('0' + (code - Keys.NumPad0))).ToString();
            switch (code)
            {
                case Keys.Space: return " ";
                case Keys.OemSemicolon: return ";";
                case Keys.Oemplus: return "=";
                case Keys.Oemcomma: return ",";
                case Keys.OemMinus: return "-";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.OemQuotes: return "'";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
            }
            return null;
        }
    }
}
