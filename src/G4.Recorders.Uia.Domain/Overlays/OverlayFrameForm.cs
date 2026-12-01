using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The click-through, never-activating frame drawn around the targeted element.
    /// </summary>
    /// <remarks>
    /// The window covers the frame's outer bounds and clips itself to a ring, so the element inside stays visible and
    /// clickable. It is layered and transparent to input, so clicks and hover hit-testing pass to the application below
    /// and are recorded as usual. The overlay UI thread owns the instance; positions are physical pixels set with
    /// <c>SetWindowPos</c>, and DPI change notifications are ignored so WinForms never rescales the frame.
    /// </remarks>
    internal sealed class OverlayFrameForm : Form
    {
        #region *** Fields       ***
        // Holds the last outer bounds, so an unchanged target does not reshape the window on every tick.
        private Rectangle _bounds;

        // Holds the last thickness, which shapes the ring together with the bounds.
        private int _thickness;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayFrameForm"/> class as a hidden, borderless window.
        /// </summary>
        public OverlayFrameForm()
        {
            // Configure a bare window the overlay positions itself, outside the taskbar and DPI scaling.
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
        }
        #endregion

        #region *** Properties   ***
        /// <inheritdoc />
        protected override CreateParams CreateParams
        {
            get
            {
                // Make the window layered and transparent to input, never activated, and out of Alt+Tab.
                var parameters = base.CreateParams;
                parameters.ExStyle |= OverlayNativeMethods.WsExLayered |
                    OverlayNativeMethods.WsExTransparent |
                    OverlayNativeMethods.WsExNoActivate |
                    OverlayNativeMethods.WsExToolWindow |
                    OverlayNativeMethods.WsExTopmost;
                return parameters;
            }
        }

        /// <inheritdoc />
        protected override bool ShowWithoutActivation => true;
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Shows the frame around an element, or moves it there when it is already shown.
        /// </summary>
        /// <param name="element">The element bounds in physical pixels.</param>
        /// <param name="thickness">The frame thickness in physical pixels.</param>
        /// <param name="color">The frame color.</param>
        internal void ShowFrame(Rectangle element, int thickness, Color color)
        {
            // Paint the ring in the configured color.
            BackColor = color;

            // Reshape the ring only when the element or the thickness changed, because a region change repaints.
            var outer = OverlayPlacement.NewFrameBounds(element, thickness);
            var isShapeChanged = outer.Size != _bounds.Size || thickness != _thickness;
            if (isShapeChanged)
            {
                Region?.Dispose();
                Region = NewRingRegion(size: outer.Size, thickness);
            }

            // Show the window at its bounds first, because the first WinForms show applies the stored bounds.
            _bounds = outer;
            _thickness = thickness;
            if (!Visible)
            {
                Bounds = outer;
                Show();
            }

            // Place the window in physical pixels without activating it.
            OverlayNativeMethods.SetWindowPos(
                hWnd: Handle,
                hWndInsertAfter: OverlayNativeMethods.HwndTopmost,
                x: outer.X,
                y: outer.Y,
                cx: outer.Width,
                cy: outer.Height,
                uFlags: OverlayNativeMethods.SwpNoActivate | OverlayNativeMethods.SwpShowWindow);
        }

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            // Give the layered window full opacity, because a layered window without attributes is never drawn.
            base.OnHandleCreated(e);
            OverlayNativeMethods.SetLayeredWindowAttributes(
                hwnd: Handle,
                crKey: 0,
                bAlpha: byte.MaxValue,
                dwFlags: OverlayNativeMethods.LwaAlpha);
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Never activate on a click and never let WinForms rescale the frame when it moves to another monitor.
            if (m.Msg == OverlayNativeMethods.WmMouseActivate)
            {
                m.Result = OverlayNativeMethods.MaNoActivate;
                return;
            }

            if (m.Msg == OverlayNativeMethods.WmDpiChanged)
            {
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }

        // Creates the ring region: the outer rectangle minus the inner element rectangle.
        private static Region NewRingRegion(Size size, int thickness)
        {
            // Exclude the element area so only the frame line is painted and hit-tested.
            var region = new Region(new Rectangle(Point.Empty, size));
            var innerWidth = Math.Max(0, size.Width - (thickness * 2));
            var innerHeight = Math.Max(0, size.Height - (thickness * 2));
            region.Exclude(new Rectangle(thickness, thickness, innerWidth, innerHeight));
            return region;
        }
        #endregion
    }
}
