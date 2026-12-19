using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Forms = System.Windows.Forms;
using Draw = System.Drawing;

namespace SnapKey
{
    internal static class Program
    {
        internal static readonly string Options = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnapKey", "preferences.txt");

        [STAThread]
        private static void Main(string[] args)
        {
            bool paused = Array.IndexOf(args, "--paused") >= 0;
            bool hidden = Array.IndexOf(args, "--tray") >= 0;
            // Keep WPF out of the tray process, including the JIT of this entry point.
            if (Array.IndexOf(args, "--panel") >= 0)
            {
                if (Console.IsInputRedirected && Console.IsOutputRedirected) PanelSession.Run(!paused);
                return;
            }

            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SnapKey.Reopen.2026", out first))
            {
                if (!first) { if (!hidden) signal.Set(); return; }
                using (var host = new TrayHost(signal, !paused, Options))
                {
                    if (!hidden) host.ShowPanel();
                    Forms.Application.Run();
                }
            }
        }
    }

    // The background thread and both message loops sleep until an event arrives.
    // The settings process only lives while the user has the panel open.
    internal sealed class TrayHost : IDisposable
    {
        private readonly Forms.Control dispatcher = new Forms.Control();
        private readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
        private readonly Forms.ToolStripMenuItem pause = new Forms.ToolStripMenuItem();
        private readonly RegisteredWaitHandle reopen;
        private readonly string options;
        private Preferences prefs = new Preferences();
        private Process child;
        private Overlay overlay;
        private Hotkeys keys;
        private bool enabled, editing, exiting, pendingPreferences;
        private bool openPending;

        internal bool Active { get { return keys != null; } }
        internal bool Editing { get { return editing; } }
        internal bool Enabled { get { return enabled; } }
        internal TrayHost(EventWaitHandle signal, bool startEnabled, string options)
        {
            this.options = options;
            dispatcher.CreateControl();
            tray.Icon = Draw.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            tray.Text = "SnapKey v0.3.0  ·  单手分屏";
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开 SnapKey", null, delegate { ShowPanel(); });
            pause.Click += delegate { Toggle(); };
            menu.Items.Add(pause);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出程序", null, delegate { Exit(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowPanel(); };
            tray.Visible = true;
            reopen = ThreadPool.RegisterWaitForSingleObject(signal, delegate { Post(ShowPanel); }, null, -1, false);
            enabled = startEnabled;
            Reload();
        }

        private void Post(Action action)
        {
            if (exiting) return;
            try { dispatcher.BeginInvoke(action); }
            catch (InvalidOperationException) { /* Dispatcher was disposed during shutdown. */ }
        }

        private void Tip(string message)
        {
            if (!exiting) tray.ShowBalloonTip(2500, "SnapKey", message, Forms.ToolTipIcon.Info);
        }

        private void Reload()
        {
            pendingPreferences = false;
            try { prefs = Preferences.Load(options); }
            catch (Exception e) { Tip("未能读取新设置，暂用原来的配置。"+e.Message); }
            UpdateHook();
        }

        internal void Toggle()
        {
            enabled = !enabled;
            UpdateHook();
        }

        private void UpdateHook()
        {
            if (keys != null)
            {
                keys.Dispose();
                keys = null;
            }
            if (overlay != null) overlay.Hide();
            if (enabled && !editing && !exiting)
            {
                try { keys = new Hotkeys(prefs, Dispatch); }
                catch (Win32Exception e) { enabled = false; Tip("无法启用快捷键。"+e.Message); }
            }
            pause.Text = enabled ? "暂停快捷键" : "启用快捷键";
            Send(enabled ? "on" : "off");
        }

        private void Dispatch(Gesture g, bool done)
        {
            Post(delegate { Handle(g,done); });
        }

        private async void Handle(Gesture g, bool done)
        {
            if (exiting || !Active || prefs != g.Config) return;
            if (g.Cancelled || !g.HasAction || g.Window != Desktop.GetForegroundWindow())
            {
                if (overlay != null) overlay.Hide();
                return;
            }
            Draw.Rectangle rect;
            if (!done && prefs.Preview && Desktop.Plan(g,out rect) == null)
            {
                if (overlay == null) overlay = new Overlay();
                overlay.Present(rect);
                return;
            }
            if (overlay != null) overlay.Hide();
            if (done)
            {
                var error = await Desktop.Apply(g,true);
                if (error != null) Tip(error);
            }
        }

        // Anonymous pipes carry only these fixed commands. Preferences are saved
        // atomically by the panel, then the tray reloads the same user file.
        internal void ShowPanel()
        {
            if (exiting) return;
            if (child != null)
            {
                if (!Send("show")) openPending = true;
                return;
            }
            var process = new Process();
            process.StartInfo = new ProcessStartInfo(Forms.Application.ExecutablePath,
                enabled ? "--panel" : "--panel --paused") {
                UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true, RedirectStandardOutput=true
            };
            process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                Post(delegate { Receive(process, e.Data); });
            };
            try
            {
                process.Start();
                child = process;
                process.BeginOutputReadLine();
            }
            catch (Exception e)
            {
                process.Dispose();
                child = null;
                Tip("面板打开失败。"+e.Message);
            }
        }

        private bool Send(string command)
        {
            if (child == null) return false;
            try
            {
                if (child.HasExited) return false;
                child.StandardInput.WriteLine(command);
                child.StandardInput.Flush();
                return true;
            }
            catch (IOException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private void Receive(Process source, string command)
        {
            if (exiting || source != child) return;
            if (command == null)
            {
                // EOF is also delivered when the editor crashes. Never leave the
                // keyboard suspended merely because the settings window vanished.
                child.Dispose();
                child = null;
                if (editing) { editing=false; Reload(); }
                if (openPending) { openPending=false; ShowPanel(); }
                return;
            }
            Control(command);
        }

        internal void Control(string command)
        {
            switch (command)
            {
                case "toggle": Toggle(); break;
                case "edit": editing=true; UpdateHook(); break;
                case "resume":
                    editing=false;
                    if (pendingPreferences) Reload();
                    else UpdateHook();
                    break;
                case "saved":
                    if (editing) pendingPreferences=true;
                    else Reload();
                    break;
                case "quit": Exit(); break;
            }
        }

        private void Exit()
        {
            exiting=true;
            Forms.Application.ExitThread();
        }

        public void Dispose()
        {
            exiting=true;
            reopen.Unregister(null);
            if (keys!=null) keys.Dispose();
            if (overlay!=null) overlay.Dispose();
            if (child!=null)
            {
                Send("close");
                child.Dispose();
                child=null;
            }
            tray.Visible=false;
            tray.ContextMenuStrip.Dispose();
            tray.Icon.Dispose();
            tray.Dispose();
            dispatcher.Dispose();
        }
    }
}
