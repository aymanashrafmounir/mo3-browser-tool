using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Switcher
{
    // Custom chrome has no system caption to constrain maximization.
    internal sealed class WindowWorkArea
    {
        const int GetMinMaxInfo = 0x0024;
        const int SettingChange = 0x001A;
        const int DisplayChange = 0x007E;
        const int DpiChanged = 0x02E0;
        const uint Nearest = 2;
        const uint KeepZOrderAndFocus = 0x0004 | 0x0010;
        readonly Window window;
        HwndSource source;
        bool pending;

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Monitor
        {
            public int Size;
            public Bounds Display, Work;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Limits
        {
            public int ReservedX, ReservedY;
            public int Width, Height, X, Y;
            public int MinWidth, MinHeight, MaxWidth, MaxHeight;
        }

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetMonitorInfo(IntPtr handle, ref Monitor info);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr handle, out Bounds bounds);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);

        internal WindowWorkArea(Window owner)
        {
            window = owner;
            owner.SourceInitialized += (s,e) =>
            {
                source = HwndSource.FromHwnd(new WindowInteropHelper(owner).Handle);
                source.AddHook(HandleMessage);
            };
            owner.Loaded += (s,e) => Schedule();
            owner.StateChanged += (s,e) => Schedule();
            owner.Closed += (s,e) =>
            {
                if (source != null && !source.IsDisposed) source.RemoveHook(HandleMessage);
                source = null;
            };
        }

        static bool ReadMonitor(IntPtr handle, out Monitor monitor)
        {
            monitor = new Monitor { Size = Marshal.SizeOf(typeof(Monitor)) };
            return GetMonitorInfo(MonitorFromWindow(handle, Nearest), ref monitor)
                && monitor.Work.Right > monitor.Work.Left && monitor.Work.Bottom > monitor.Work.Top;
        }

        IntPtr HandleMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            Monitor monitor;
            if (message == GetMinMaxInfo && lParam != IntPtr.Zero && ReadMonitor(handle, out monitor))
            {
                var info = (Limits)Marshal.PtrToStructure(lParam, typeof(Limits));
                // WM_GETMINMAXINFO uses monitor-relative coordinates in device pixels.
                info.X = monitor.Work.Left - monitor.Display.Left;
                info.Y = monitor.Work.Top - monitor.Display.Top;
                info.Width = monitor.Work.Right - monitor.Work.Left;
                info.Height = monitor.Work.Bottom - monitor.Work.Top;
                Marshal.StructureToPtr(info, lParam, false);
                handled = true;
            }
            if (message == SettingChange || message == DisplayChange || message == DpiChanged) Schedule();
            return IntPtr.Zero;
        }

        // The first maximize can precede SourceInitialized. Wait for WPF to finish
        // applying a state or DPI change before checking the actual outer bounds.
        void Schedule()
        {
            if (pending || source == null) return;
            pending = true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Constrain));
        }

        void Constrain()
        {
            pending = false;
            if (source == null || source.IsDisposed || window.WindowState != WindowState.Maximized) return;
            var handle = source.Handle;
            Monitor monitor;
            Bounds actual;
            if (!ReadMonitor(handle, out monitor) || !GetWindowRect(handle, out actual)) return;
            var area = monitor.Work;
            if (actual.Left == area.Left && actual.Top == area.Top &&
                actual.Right == area.Right && actual.Bottom == area.Bottom) return;
            SetWindowPos(handle, IntPtr.Zero, area.Left, area.Top,
                area.Right - area.Left, area.Bottom - area.Top, KeepZOrderAndFocus);
        }
    }
}
