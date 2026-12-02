using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Declares the Win32 calls and constants the recorder overlay windows use.
    /// </summary>
    /// <remarks>
    /// The overlays work in physical pixels, like the hover snapshots they follow, so every position call here takes
    /// physical screen coordinates. The calls are made from the overlay UI thread, except
    /// <see cref="GetForegroundWindow"/>, which the input hooks also call.
    /// </remarks>
    internal static class OverlayNativeMethods
    {
        #region *** Constants    ***
        // Inserts a window above all non-topmost windows and keeps it there.
        internal static readonly IntPtr HwndTopmost = new(-1);

        // Selects the per-monitor DPI awareness (version 2) for the overlay thread, so window positions are physical.
        internal static readonly IntPtr PerMonitorAwareV2 = new(-4);

        // Gives a window class the soft drop shadow, which separates a borderless window from what lies behind it.
        internal const int CsDropShadow = 0x00020000;

        // Selects the DWM attribute that sets the window border color (Windows 11 and later).
        internal const int DwmaBorderColor = 34;

        // Selects the DWM attribute that rounds or squares the window corners (Windows 11 and later).
        internal const int DwmaWindowCornerPreference = 33;

        // Selects both margins for EmSetMargins.
        internal const int EcLeftAndRightMargin = 0x0003;

        // Sets the left and right inner margins of an edit control.
        internal const int EmSetMargins = 0x00D3;

        // Selects a range of characters in an edit control.
        internal const int EmSetSel = 0x00B1;

        // Tells a hit test that the point is on the title bar, so Windows moves the window when the user drags it.
        internal const int HtCaption = 2;

        // Tells a hit test that the point is in the client area.
        internal const int HtClient = 1;

        // Tells a hit test to pass the point to the window below in the same thread, such as the parent form.
        internal const int HtTransparent = -1;

        // Makes a layered window use one constant alpha value.
        internal const uint LwaAlpha = 0x02;

        // Tells Windows not to activate a window when the user clicks it.
        internal const int MaNoActivate = 3;

        // Keeps the window position unchanged while activating nothing.
        internal const uint SwpNoActivate = 0x0010;

        // Shows the window as part of the position change.
        internal const uint SwpShowWindow = 0x0040;

        // Identifies the left mouse button for GetAsyncKeyState.
        internal const int VkLeftButton = 0x01;

        // Identifies the middle mouse button for GetAsyncKeyState.
        internal const int VkMiddleButton = 0x04;

        // Identifies the right mouse button for GetAsyncKeyState.
        internal const int VkRightButton = 0x02;

        // Hides a window from every screen capture (Windows 10 version 2004 and later).
        internal const uint WdaExcludeFromCapture = 0x11;

        // Lets a window take part in screen capture again.
        internal const uint WdaNone = 0x00;

        // Notifies a window that the DPI of its monitor changed.
        internal const int WmDpiChanged = 0x02E0;

        // Notifies a window that its horizontal scrollbar moved.
        internal const int WmHScroll = 0x0114;

        // Marks the first keyboard message, a key going down.
        internal const int WmKeyFirst = 0x0100;

        // Marks the last keyboard message.
        internal const int WmKeyLast = 0x0109;

        // Notifies a window that it lost the keyboard focus.
        internal const int WmKillFocus = 0x0008;

        // Asks a window whether a click activates it.
        internal const int WmMouseActivate = 0x0021;

        // Marks the first mouse message, a pointer move (WM_MOUSEMOVE).
        internal const int WmMouseFirst = 0x0200;

        // Marks the last mouse message.
        internal const int WmMouseLast = 0x020E;

        // Asks a window which part of it lies under a screen point.
        internal const int WmNcHitTest = 0x0084;

        // Asks a window to paint its invalid area.
        internal const int WmPaint = 0x000F;

        // Notifies a window that it received the keyboard focus.
        internal const int WmSetFocus = 0x0007;

        // Notifies a window that one of its timers elapsed; an edit control scrolls a drag selection with one.
        internal const int WmTimer = 0x0113;

        // Notifies a window that its vertical scrollbar moved.
        internal const int WmVScroll = 0x0115;

        // Makes a window layered, which a click-through window needs.
        internal const int WsExLayered = 0x00080000;

        // Keeps a window from becoming the foreground window when the user clicks it.
        internal const int WsExNoActivate = 0x08000000;

        // Keeps a window out of the taskbar and the Alt+Tab list.
        internal const int WsExToolWindow = 0x00000080;

        // Keeps a window above all non-topmost windows.
        internal const int WsExTopmost = 0x00000008;

        // Lets clicks pass through a layered window to the window below it.
        internal const int WsExTransparent = 0x00000020;
        #endregion

        #region *** Methods      ***
        // Sets a DWM attribute of a window, such as its corner style; returns an HRESULT.
        [DllImport("dwmapi.dll")]
        internal static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int dwAttribute,
            ref int pvAttribute,
            int cbAttribute
        );

        // Reads the state of a key or mouse button at the moment of the call, independent of any message queue.
        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int vKey);

        // Retrieves the effective DPI of a monitor.
        [DllImport("shcore.dll")]
        internal static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        // Retrieves the window that currently receives keyboard input.
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        // Retrieves the cursor position in physical screen coordinates.
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetPhysicalCursorPos(out NativePoint point);

        /// <summary>
        /// Gets the scale of the monitor that shows a point, where 1.0 is 96 DPI.
        /// </summary>
        /// <param name="point">A point in physical screen coordinates.</param>
        /// <returns>The monitor scale, or 1.0 when the DPI cannot be read.</returns>
        internal static float GetScale(Point point)
        {
            // Resolve the monitor under the point, or the nearest one, and read its effective DPI.
            const uint MonitorDefaultToNearest = 2;
            var monitor = MonitorFromPoint(new NativePoint { X = point.X, Y = point.Y }, MonitorDefaultToNearest);
            var result = GetDpiForMonitor(hmonitor: monitor, dpiType: 0, dpiX: out var dpiX, dpiY: out _);

            // Fall back to 100% scaling when the DPI is unavailable.
            return result == 0 && dpiX > 0 ? dpiX / 96f : 1f;
        }

        /// <summary>
        /// Gets the screen point a mouse or hit-test message carries in its last argument.
        /// </summary>
        /// <param name="lParam">The last argument of the message.</param>
        /// <returns>The point in screen coordinates.</returns>
        /// <remarks>
        /// The low and high words are read as signed values, because a desktop can extend left of or above the primary
        /// monitor, where the coordinates are negative.
        /// </remarks>
        internal static Point GetScreenPoint(IntPtr lParam)
        {
            // Split the argument into its low and high 16-bit words and keep their signs.
            var value = (long)lParam;
            var x = unchecked((short)value);
            var y = unchecked((short)(value >> 16));

            return new Point(x, y);
        }

        // Hides the caret of a window until ShowCaret; the calls nest. Fails when the window owns no caret.
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool HideCaret(IntPtr hWnd);

        // Retrieves the monitor that contains a point, or the nearest monitor.
        [DllImport("user32.dll")]
        internal static extern IntPtr MonitorFromPoint(NativePoint pt, uint dwFlags);

        // Sends a message to a window and waits for its answer.
        [DllImport("user32.dll")]
        internal static extern IntPtr SendMessage(
            IntPtr hWnd,
            int msg,
            IntPtr wParam,
            IntPtr lParam
        );

        // Brings a window to the foreground; allowed while this process received the last input.
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(IntPtr hWnd);

        // Sets the opacity of a layered window.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        // Sets the DPI awareness of the calling thread and returns the previous context.
        [DllImport("user32.dll")]
        internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

        // Includes a window in screen capture or excludes it.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        // Moves, sizes and orders a window in physical pixels without the WinForms DPI scaling.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);

        // Applies a visual style class to a window, such as the dark scrollbars of DarkMode_Explorer; two null names
        // restore the default style. Returns an HRESULT.
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        internal static extern int SetWindowTheme(
            IntPtr hwnd,
            string pszSubAppName,
            string pszSubIdList
        );

        // Shows the caret of a window that HideCaret hid.
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowCaret(IntPtr hWnd);

        /// <summary>
        /// Tests whether any mouse button is held at this moment.
        /// </summary>
        /// <returns><see langword="true"/> when the left, right or middle button is down.</returns>
        internal static bool TestMouseButtonDown()
        {
            // Read the high bit of each button state, which is set while the button is down.
            var isLeftDown = GetAsyncKeyState(VkLeftButton) < 0;
            var isRightDown = GetAsyncKeyState(VkRightButton) < 0;
            var isMiddleDown = GetAsyncKeyState(VkMiddleButton) < 0;
            return isLeftDown || isRightDown || isMiddleDown;
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// A point in physical screen coordinates.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct NativePoint
        {
            /// <summary>
            /// The horizontal coordinate.
            /// </summary>
            public int X;

            /// <summary>
            /// The vertical coordinate.
            /// </summary>
            public int Y;
        }
        #endregion
    }
}
