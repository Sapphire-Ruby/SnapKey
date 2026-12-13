using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace SnapKey
{
    // No text capture. Only the configured shortcuts are consumed. The hook lives on
    // a separate dispatcher so painting, DWM and other applications never block it.
    internal sealed class Hotkeys : IDisposable
    {
        private delegate IntPtr Hook(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError=true)] private static extern IntPtr SetWindowsHookEx(int id, Hook proc, IntPtr module, uint thread);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr msg, IntPtr data);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

        private readonly Hook callback;
        private readonly KeyState state;
        private readonly Thread thread;
        private readonly ManualResetEventSlim ready = new ManualResetEventSlim();
        private Dispatcher worker;
        private IntPtr handle;
        private int failure;

        internal Hotkeys(Preferences config, Action<Gesture, bool> notify)
        {
            state = new KeyState(config, notify, delegate { Tap(config.Trigger); }, Desktop.GetForegroundWindow);
            callback = OnKey;
            thread = new Thread(Run) { IsBackground = true, Name = "SnapKey hotkeys" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.Wait();
            ready.Dispose();
            if (failure != 0) throw new Win32Exception(failure);
        }

        private void Run()
        {
            worker = Dispatcher.CurrentDispatcher;
            handle = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
            if (handle == IntPtr.Zero) failure = Marshal.GetLastWin32Error();
            ready.Set();
            if (handle == IntPtr.Zero) return;
            try { Dispatcher.Run(); }
            finally { UnhookWindowsHookEx(handle); }
        }

        private static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        private IntPtr OnKey(int code, IntPtr msg, IntPtr data)
        {
            if (code >= 0 && (Marshal.ReadInt32(data, 8) & 0x10) == 0)
            {
                int key = Marshal.ReadInt32(data);
                bool up = msg.ToInt32() == 0x101 || msg.ToInt32() == 0x105;
                if (key >= 0 && key < 256)
                {
                    int mask = (Down(0x12) ? 1 : 0) | (Down(0x11) ? 2 : 0) |
                        (Down(0x10) ? 4 : 0) | (Down(0x5b) || Down(0x5c) ? 8 : 0);
                    if (state.Handle(key, up, mask)) return new IntPtr(1);
                }
            }
            return CallNextHookEx(handle, code, msg, data);
        }

        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint key, uint mode);
        private static void Tap(int key)
        {
            byte scan = (byte)MapVirtualKey((uint)key,0);
            uint flags = key == 45 || key == 93 ? 1u : 0u;
            keybd_event((byte)key, scan, flags, UIntPtr.Zero);
            keybd_event((byte)key, scan, flags | 2u, UIntPtr.Zero);
        }

        public void Dispose()
        {
            if (worker != null && !worker.HasShutdownStarted)
            {
                worker.BeginInvokeShutdown(DispatcherPriority.Send);
                thread.Join(1000);
            }
        }
    }
}
