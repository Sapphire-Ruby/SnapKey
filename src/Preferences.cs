using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Globalization;
using Forms = System.Windows.Forms;

namespace SnapKey
{
    internal sealed class Preferences
    {
        internal bool Preview = true, Thirds, Wrap;
        internal int Trigger = 0x14;
        internal int Cancel = 27;
        internal Zone Landing = Zone.Keep;
        // Ratios are integer weights, not rounded percentages.
        internal int[] Ratios = {1,1,1,1,1,1,1};
        internal Dictionary<Zone,int> Keys = new Dictionary<Zone,int> {
            { Zone.TopLeft,'Q' }, { Zone.TopRight,'E' }, { Zone.Left,'A' }, { Zone.Right,'D' },
            { Zone.BottomLeft,'Z' }, { Zone.BottomRight,'C' }, { Zone.Maximize,'S' },
            { Zone.ThirdLeft,'1' }, { Zone.ThirdCenter,'2' }, { Zone.ThirdRight,'3' }
        };
        internal int[] Cross = {'A','D','W','S'};
        internal bool[] Twice = {true,true,true,true};

        internal Preferences Copy()
        {
            var other = (Preferences)MemberwiseClone();
            other.Keys = new Dictionary<Zone,int>(Keys);
            other.Ratios = (int[])Ratios.Clone();
            other.Cross = (int[])Cross.Clone();
            other.Twice = (bool[])Twice.Clone();
            return other;
        }

        internal bool Active(Zone z) { return Thirds || z < Zone.ThirdLeft || z == Zone.Maximize; }
        internal Zone ForKey(int key)
        {
            foreach (var kv in Keys) if (kv.Value == key && Active(kv.Key)) return kv.Key;
            return Zone.Keep;
        }
        internal string MoveLabel(int i)
        {
            return Bindings.Label(Cross[i]) + (Twice[i] && Cross[i] != 0 ? " ×2" : "");
        }
        internal string Error()
        {
            if (!Bindings.Triggers.Contains(Trigger)) return "请选择有效的触发键。";
            if (!Enum.IsDefined(typeof(Zone), Landing)) return "请选择跨屏后的窗口位置。";
            if (Ratios.Length != 7 || Ratios.Any(n => n < 1 || n > 999))
                return "比例各项需要填写 1 到 999 的整数。";
            var used = new Dictionary<int,string>();
            if (!Bindings.Allowed(Cancel) || Cancel == Trigger) return "请选择有效的取消键。";
            used[Cancel] = "取消";
            used[27] = "取消";
            foreach (var kv in Keys)
            {
                int key = kv.Value;
                if (key == 0) continue;
                string name = Bindings.Name(kv.Key);
                string issue = CheckKey(key,name,used);
                if (issue != null) return issue;
                used[key] = name;
            }
            var doubled = new Dictionary<int,string>();
            for (int i = 0; i < 4; ++i)
            {
                int key = Cross[i];
                if (key == 0) continue;
                string name = "向" + Bindings.Directions[i] + "跨屏";
                if (key == Cancel || key == 27) return name + "不能使用取消键。";
                string issue = CheckKey(key,name,Twice[i] ? doubled : used);
                if (issue != null) return issue;
                if (Twice[i]) doubled[key] = name;
                else used[key] = name;
            }
            // Identical single and double bindings are intentional for a zone and a move,
            // but not for two separate directions (two singles would run on the first tap).
            foreach (int key in doubled.Keys)
                for (int i=0; i<4; ++i)
                    if (!Twice[i] && key == Cross[i]) return Bindings.Label(key) + " 已用于另一个跨屏方向。";
            return null;
        }

        private string CheckKey(int key, string name, Dictionary<int,string> used)
        {
            if (key == Trigger || !Bindings.Allowed(key)) return name + "的按键无效或与触发键相同。";
            string other;
            if (used.TryGetValue(key,out other)) return Bindings.Label(key) + " 同时分配给“" + other + "”和“" + name + "”。";
            if (Trigger == Bindings.CtrlAlt && key == 46) return "Ctrl + Alt + Delete 由 Windows 保留。";
            return null;
        }

        // Version 0.1 only wrote preview and thirds. Missing fields inherit defaults.
        internal static Preferences Load(string path)
        {
            var cfg = new Preferences();
            if (!File.Exists(path)) return cfg;
            var data = new Dictionary<string,string>();
            foreach (string line in File.ReadAllLines(path))
            {
                int equals = line.IndexOf('=');
                if (equals > 0) data[line.Substring(0,equals)] = line.Substring(equals+1).Trim();
            }
            Func<string,int,int> number = (name, fallback) =>
                data.ContainsKey(name) ? Int32.Parse(data[name],CultureInfo.InvariantCulture) : fallback;
            cfg.Preview = !data.ContainsKey("preview") || data["preview"] != "off";
            cfg.Thirds = data.ContainsKey("thirds") && data["thirds"] == "on";
            cfg.Wrap = data.ContainsKey("wrap") && data["wrap"] == "on";
            cfg.Trigger = number("trigger",cfg.Trigger);
            cfg.Cancel = number("cancel",cfg.Cancel);
            cfg.Landing = (Zone)number("landing",0);
            foreach (Zone z in cfg.Keys.Keys.ToArray()) cfg.Keys[z] = number("zone."+z,cfg.Keys[z]);
            for (int i=0;i<4;++i)
            {
                cfg.Cross[i] = number("move."+(Direction)i, cfg.Cross[i]);
                cfg.Twice[i] = number("double."+(Direction)i,1) == 1;
            }
            for (int i=0;i<7;++i) cfg.Ratios[i] = number("ratio."+i,1);
            var error = cfg.Error();
            if (error != null) throw new InvalidDataException(error);
            return cfg;
        }
        internal void Save(string path)
        {
            var issue = Error();
            if (issue != null) throw new InvalidDataException(issue);
            var lines = new List<string> {
                "version=2","preview="+(Preview ? "on":"off"), "thirds="+(Thirds ? "on":"off"),
                "trigger="+Trigger,"cancel="+Cancel,"landing="+(int)Landing, "wrap="+(Wrap ? "on":"off")
            };
            foreach (var kv in Keys) lines.Add("zone."+kv.Key+"="+kv.Value);
            for (int i=0;i<4;++i)
            {
                lines.Add("move."+(Direction)i+"="+Cross[i]);
                lines.Add("double."+(Direction)i+"="+(Twice[i] ? "1":"0"));
            }
            for (int i=0;i<7;++i) lines.Add("ratio."+i+"="+Ratios[i]);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllLines(temp,lines,new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal static class Bindings
    {
        internal const int CtrlAlt = 256, CtrlShift = 257, AltShift = 258;
        internal static readonly int[] Triggers = new[] { 20,162,163,164,165,160,161,CtrlAlt,CtrlShift,AltShift,145,45,93 }
            .Concat(Enumerable.Range(112,24)).ToArray();
        internal static readonly string[] Directions = {"左","右","上","下"};
        internal static readonly Zone[] Positions = {Zone.TopLeft,Zone.TopRight,Zone.Left,Zone.Right,
            Zone.BottomLeft,Zone.BottomRight,Zone.Maximize,Zone.ThirdLeft,Zone.ThirdCenter,Zone.ThirdRight};
        internal static string Name(Zone zone)
        {
            switch (zone)
            {
                case Zone.Keep: return "保持原布局";
                case Zone.Left: return "左侧";
                case Zone.Right: return "右侧";
                case Zone.TopLeft: return "左上角";
                case Zone.TopRight: return "右上角";
                case Zone.BottomLeft: return "左下角";
                case Zone.BottomRight: return "右下角";
                case Zone.ThirdLeft: return "左栏";
                case Zone.ThirdCenter: return "中栏";
                case Zone.ThirdRight: return "右栏";
                case Zone.Maximize: return "最大化";
                default: throw new ArgumentOutOfRangeException("zone");
            }
        }
        internal static bool Allowed(int key)
        {
            return key == 8 || key == 9 || key == 13 || key == 27 || (key >= 32 && key <= 40)
                || key == 45 || key == 46 || key >= 48 && key <= 57 || key >= 65 && key <= 90 ||
                key >= 96 && key <= 135 || key >= 186 && key <= 192 || key >= 219 && key <= 222;
        }
        internal static string Label(int key)
        {
            if (key >= 48 && key <= 90) return ((char)key).ToString();
            if (key >= 96 && key <= 105) return "Num"+(key-96);
            if (key >= 160 && key <= 165) return new[] {"左 Shift","右 Shift","左 Ctrl","右 Ctrl","左 Alt","右 Alt"}[key-160];
            if (key >= 186 && key <= 192) return new[] {";","=",",","-",".","/","~"}[key-186];
            if (key >= 219 && key <= 222) return new[] {"[","\\","]","'"}[key-219];
            switch (key)
            {
                case 0: return "未设";
                case 8: return "退格";
                case 13: return "Enter";
                case 20: return "CapsLock";
                case 27: return "Esc";
                case 33: return "PgUp";
                case 34: return "PgDn";
                case 37: return "←";
                case 38: return "↑";
                case 39: return "→";
                case 40: return "↓";
                case 45: return "Ins";
                case 46: return "Del";
                case 93: return "菜单键";
                case 106: return "Num*";
                case 107: return "Num+";
                case 108: return "分隔";
                case 109: return "Num-";
                case 110: return "Num.";
                case 111: return "Num/";
                case 145: return "ScrollLock";
                case CtrlAlt: return "Ctrl + Alt";
                case CtrlShift: return "Ctrl + Shift";
                case AltShift: return "Alt + Shift";
                default: return ((Forms.Keys)key).ToString();
            }
        }
        internal static int Modifiers(int trigger)
        {
            switch (trigger)
            {
                case 160: case 161: return 4;
                case 162: case 163: return 2;
                case 164: case 165: return 1;
                case CtrlAlt: return 3;
                case CtrlShift: return 6;
                case AltShift: return 5;
                default: return 0;
            }
        }

        [DllImport("user32.dll",SetLastError=true)]
        private static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        internal static string Occupied(Preferences cfg)
        {
            int mask = Modifiers(cfg.Trigger);
            if (mask == 0) return null;
            foreach (int key in cfg.Keys.Where(kv=>cfg.Active(kv.Key)).Select(kv=>kv.Value)
                .Concat(cfg.Cross).Distinct().Where(k=>k!=0))
            {
                const int probeId = 0x4b56;
                if (!RegisterHotKey(IntPtr.Zero,probeId,mask,key))
                    return Label(cfg.Trigger)+" + "+Label(key)+" 已被系统或其他程序注册，或当前不可用。";
                UnregisterHotKey(IntPtr.Zero,probeId);
            }
            return null;
        }
    }
}
