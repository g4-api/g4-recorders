using System.Collections.Generic;

namespace G4.Recorders.Common.Domain.Models
{
    /// <summary>
    /// Describes what one recorder supports, so a client or the Hub can adapt without knowing the recorder family.
    /// </summary>
    /// <remarks>
    /// Recorders implement the shared recorder contract with their own means and may support only part of it. This
    /// report is the one place a caller reads that from: the tool list matches the recorder's MCP <c>tools/list</c>,
    /// and the surface and coordinate space say what a screenshot shows and which pixels the pointer tools accept.
    /// </remarks>
    public class RecorderCapabilitiesModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the coordinate space of the pixels the pointer and grounding tools accept and return.
        /// </summary>
        /// <remarks>One of the <see cref="RecorderCoordinateSpaces"/> values.</remarks>
        public string CoordinateSpace { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the recorder serves the input tools: click, drag, scroll,
        /// press keys, and type text.
        /// </summary>
        /// <remarks>
        /// <c>false</c> when the recorder has no input device or its settings switch the input tools off; the
        /// input tools are then missing from <see cref="Tools"/> as well.
        /// </remarks>
        public bool Input { get; set; }

        /// <summary>
        /// Gets or sets the recorder family, for example <c>uia</c> or <c>sap</c>.
        /// </summary>
        /// <remarks>Matches the family segment of the recorder's routes.</remarks>
        public string Kind { get; set; }

        /// <summary>
        /// Gets or sets the listed tools the recorder has not solved on its target surface yet.
        /// </summary>
        /// <remarks>
        /// Every recorder lists the same tools. A tool named here answers "not implemented" when it is called, so a
        /// client reads this list instead of calling each tool to find out. Empty for a recorder that serves them all.
        /// </remarks>
        public IReadOnlyList<string> NotImplementedTools { get; set; } = [];

        /// <summary>
        /// Gets or sets the operating system the recorder runs on, as its ping reports it.
        /// </summary>
        public string OperatingSystem { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the recorder can start, stop, and report a recording on its own.
        /// </summary>
        /// <remarks>
        /// A recorder-side recording returns the raw captured events; turning events into a flow stays with the Hub.
        /// </remarks>
        public bool Recording { get; set; }

        /// <summary>
        /// Gets or sets what a screenshot of this recorder shows.
        /// </summary>
        /// <remarks>One of the <see cref="RecorderSurfaces"/> values.</remarks>
        public string Surface { get; set; }

        /// <summary>
        /// Gets or sets the names of the tools the recorder serves, in ordinal order.
        /// </summary>
        public IReadOnlyList<string> Tools { get; set; } = [];
        #endregion
    }

    /// <summary>
    /// Names the coordinate spaces a recorder can report in <see cref="RecorderCapabilitiesModel.CoordinateSpace"/>.
    /// </summary>
    public static class RecorderCoordinateSpaces
    {
        #region *** Constants    ***
        /// <summary>
        /// Physical device pixels of the whole virtual desktop, the space Windows recorders work in.
        /// </summary>
        /// <summary>
        /// Names the coordinate space of an Android device screen, in device pixels.
        /// </summary>
        public const string DeviceScreenPixels = "device-screen-pixels";

        /// <summary>
        /// Names the coordinate space of a Java application, in the units of its screen. Java 9 and later divide the
        /// pixels by the scale of the display, and Java 8 uses the pixels.
        /// </summary>
        public const string JavaScreenUnits = "java-screen-units";

        public const string PhysicalDesktopDevicePixels = "physical-desktop-device-pixels";

        /// <summary>
        /// Names the coordinate space of a browser viewport, in CSS pixels.
        /// </summary>
        public const string ViewportCssPixels = "viewport-css-pixels";
        #endregion
    }

    /// <summary>
    /// Names the target surfaces a recorder can report in <see cref="RecorderCapabilitiesModel.Surface"/>.
    /// </summary>
    public static class RecorderSurfaces
    {
        #region *** Constants    ***
        /// <summary>
        /// The whole virtual desktop of the machine the recorder runs on.
        /// </summary>
        /// <summary>
        /// Names the viewport of a browser page as the target surface.
        /// </summary>
        public const string BrowserViewport = "browser-viewport";

        public const string Desktop = "desktop";

        /// <summary>
        /// Names the screen of a device as the target surface.
        /// </summary>
        public const string DeviceScreen = "device-screen";
        #endregion
    }
}
