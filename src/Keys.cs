using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace SnapKey
{
    // No text capture. Only the configured shortcuts are consumed. The hook lives on
    // a dedicated message loop so painting and other applications never block it.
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
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeMessage
        {
            public IntPtr Window;
            public uint Id;
            public UIntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X, Y;
            public uint Reserved;
        }
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern bool PeekMessageW(out NativeMessage msg, IntPtr hwnd, uint first, uint last, uint flags);
        [DllImport("user32.dll")] private static extern int GetMessageW(out NativeMessage msg, IntPtr hwnd, uint first, uint last);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref NativeMessage msg);
        [DllImport("user32.dll")] private static extern bool PostThreadMessageW(uint thread, uint message, IntPtr w, IntPtr l);
        private uint threadId;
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
            threadId=GetCurrentThreadId();
            NativeMessage message;
            // Create this thread's native queue before signalling the startup event.
            PeekMessageW(out message, IntPtr.Zero,0,0,0);
            handle = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
            if (handle == IntPtr.Zero) failure = Marshal.GetLastWin32Error();
            ready.Set();
            if (handle == IntPtr.Zero) return;
            try
            {
                while (GetMessageW(out message, IntPtr.Zero,0,0)>0)
                    DispatchMessageW(ref message);
            }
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
            if (!thread.IsAlive) return;
            PostThreadMessageW(threadId,0x0012,IntPtr.Zero,IntPtr.Zero); // WM_QUIT
            thread.Join(1000);
        }
    }
}
