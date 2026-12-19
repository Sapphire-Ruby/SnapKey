using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace SnapKey
{
    // Only a direct user click can change the current user's sign-in setting.
    // Configuration resets and the tray process never write to the Run key.
    internal sealed class LoginStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Entry = "SnapKey";
        private readonly string keyPath, command;

        internal LoginStart() : this(RunKey, Assembly.GetExecutingAssembly().Location) { }

        internal LoginStart(string keyPath, string executable)
        {
            this.keyPath = keyPath;
            command = "\"" + Path.GetFullPath(executable) + "\" --tray";
        }

        private static string Read(RegistryKey key)
        {
            object raw = key == null ? null : key.GetValue(Entry,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return null;
            string value=raw as string;
            if (String.IsNullOrEmpty(value) || value[0]!='"' || !value.EndsWith("\" --tray",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("存在同名的其他启动项，未改动它。");
            string file=value.Substring(1,value.Length-9);
            if (file.Contains("\"") || !Path.IsPathRooted(file))
                throw new InvalidOperationException("启动项格式异常，未改动它。");
            string name=Path.GetFileNameWithoutExtension(file);
            Version version;
            if (!String.Equals(Path.GetExtension(file),".exe",StringComparison.OrdinalIgnoreCase) ||
                !(String.Equals(name,Entry,StringComparison.OrdinalIgnoreCase) ||
                (name.StartsWith("SnapKey-v",StringComparison.OrdinalIgnoreCase) &&
                    Version.TryParse(name.Substring(9),out version))))
                throw new InvalidOperationException("启动项属于其他程序，未改动它。");
            return value;
        }

        internal bool Enabled(out bool differentVersion)
        {
            using (var key=Registry.CurrentUser.OpenSubKey(keyPath))
            {
                string value=Read(key);
                bool current=String.Equals(command,value,StringComparison.OrdinalIgnoreCase);
                differentVersion=value!=null && !current;
                return current;
            }
        }

        internal void Set(bool enable)
        {
            if (enable && command.Length>260) throw new InvalidOperationException("请将 SnapKey 移到路径较短的文件夹后重试。");
            using (var key=Registry.CurrentUser.CreateSubKey(keyPath))
            {
                if (key==null) throw new IOException("无法打开当前用户的启动项。");
                string before = Read(key);
                if (enable) key.SetValue(Entry,command,RegistryValueKind.String);
                else if (String.Equals(before,command,StringComparison.OrdinalIgnoreCase)) key.DeleteValue(Entry,false);
                else if (before!=null) throw new InvalidOperationException("启动项已由其他版本更改，请重新打开面板。");
            }
        }
    }
}
