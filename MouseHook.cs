using System.Runtime.InteropServices;

namespace Mousecope;

internal sealed class MouseHook : IDisposable
{
    private readonly NativeMethods.LowLevelMouseProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private bool _disposed;

    /// <summary>
    /// Invoked on mouse wheel events with the wheel delta (&gt;0 up, &lt;0 down).
    /// Return true to suppress the scroll event from reaching other apps.
    /// </summary>
    public Func<int, bool>? MouseWheelHandler { get; set; }

    public MouseHook()
    {
        _proc = HookCallback;
        IntPtr moduleHandle = NativeMethods.GetModuleHandle(null);
        _hookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _proc, moduleHandle, 0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam == (IntPtr)NativeMethods.WM_MOUSEWHEEL)
        {
            var hookStruct = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
            int delta = (short)((hookStruct.mouseData >> 16) & 0xFFFF);
            if (delta != 0 && MouseWheelHandler != null && MouseWheelHandler(delta))
            {
                return (IntPtr)1;
            }
        }

        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hookId != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }
}
