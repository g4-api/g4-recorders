using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace G4.Recorders.Common.Domain.Extensions
{
    /// <summary>
    /// Provides utility methods for controllers in the G4 application.
    /// </summary>
    public static class ControllerUtilities
    {
        /// <summary>
        /// Writes the G4 ChromiumRecorder ASCII logo to the console, including the specified version number.
        /// </summary>
        /// <param name="version">The version number to display in the logo.</param>
        public static void WriteChromiumAsciiLogo(string version)
        {
            var logo = new string[]
            {
                "   ____ _                         _                 ____           _            ",
                "  / ___| |__  _ __ ___  _ __ ___ (_)_   _ _ __ ___ |  _ \\ ___  ___| | __       ",
                " | |   | '_ \\| '__/ _ \\| '_ ` _ \\| | | | | '_ ` _ \\| |_) / _ \\/ _ \\ |/ /  ",
                " | |___| | | | | | (_) | | | | | | | |_| | | | | | |  __/  __/  __/   <         ",
                "  \\____|_| |_|_|  \\___/|_| |_| |_|_|\\__,_|_| |_| |_|_|   \\___|\\___|_|\\_\\ ",
                "                                                                                ",
                "                                                 G4 - Chromium Recorder        ",
                "                                                                                ",
                "  Version: " + version + "                                                      ",
                "  Project: https://github.com/g4-api/uia-peek                                   ",
                "                                                                                "
             };

            // Print through the shared writer so every recorder also starts without a console window.
            WriteLogo(logo);
        }

        /// <summary>
        /// Writes the G4 Android Recorder ASCII logo to the console, including the specified version number.
        /// </summary>
        /// <param name="version">The version number to display in the logo.</param>
        public static void WriteAndroidAsciiLogo(string version)
        {
            // Compose the banner with the release version the pipeline stamps into Program.cs.
            var logo = new string[]
            {
                "     _              _           _     _      ",
                "    / \\   _ __   __| |_ __ ___ (_) __| |     ",
                "   / _ \\ | '_ \\ / _` | '__/ _ \\| |/ _` |     ",
                "  / ___ \\| | | | (_| | | | (_) | | (_| |     ",
                " /_/   \\_\\_| |_|\\__,_|_|  \\___/|_|\\__,_|     ",
                "                                             ",
                "            G4 - Android Recorder            ",
                "            Powered by Android Accessibility ",
                "                                             ",
                "  Version: " + version + "                   ",
                "  Project: https://github.com/g4-api/g4-recorders",
                "                                             "
             };

            // Print through the shared writer so every recorder also starts without a console window.
            WriteLogo(logo);
        }

        /// <summary>
        /// Writes the G4 SapRecorder ASCII logo to the console, including the specified version number.
        /// </summary>
        /// <param name="version">The version number to display in the logo.</param>
        public static void WriteSapAsciiLogo(string version)
        {
            var logo = new string[]
            {
                "  ____              ____           _          ",
                " / ___|  __ _ _ __ |  _ \\ ___  ___| | __     ",
                " \\___ \\ / _` | '_ \\| |_) / _ \\/ _ \\ |/ /     ",
                "  ___) | (_| | |_) |  __/  __/  __/   <      ",
                " |____/ \\__,_| .__/|_|   \\___|\\___|_|\\_\\     ",
                "             |_|                              ",
                "            G4 - SAP Recorder                 ",
                "            Powered by SAP GUI Scripting      ",
                "                                              ",
                "  Version: " + version + "                    ",
                "  Project: https://github.com/g4-api/g4-recorders",
                "                                              "
             };

            // Print through the shared writer so every recorder also starts without a console window.
            WriteLogo(logo);
        }

        /// <summary>
        /// Writes the G4 SwingRecorder ASCII logo to the console, including the specified version number.
        /// </summary>
        /// <param name="version">The version number to display in the logo.</param>
        public static void WriteSwingAsciiLogo(string version)
        {
            // Compose the banner with the release version the pipeline stamps into Program.cs.
            string[] logo =
            [
                "  ____          _                  ",
                " / ___|_      _(_)_ __   __ _      ",
                " \\___ \\ \\ /\\ / / | '_ \\ / _` |     ",
                "  ___) \\ V  V /| | | | | (_| |     ",
                " |____/ \\_/\\_/ |_|_| |_|\\__, |     ",
                "                        |___/      ",
                "            G4 - Swing Recorder    ",
                "            Powered by Jemmy       ",
                "                                   ",
                "  Version: " + version,
                "  Project: https://github.com/g4-api/g4-recorders",
                "                                   "
            ];

            // Print through the shared writer so every recorder also starts without a console window.
            WriteLogo(logo);
        }

        /// <summary>
        /// Writes the G4 UiaRecorder ASCII logo to the console, including the specified version number.
        /// </summary>
        /// <param name="version">The version number to display in the logo.</param>
        public static void WriteUiaAsciiLogo(string version)
        {
            var logo = new string[]
            {
                "  _   _ _       ____           _              ",
                " | | | (_) __ _|  _ \\ ___  ___| | __         ",
                " | | | | |/ _` | |_) / _ \\/ _ \\ |/ /        ",
                " | |_| | | (_| |  __/  __/  __/   <           ",
                "  \\___/|_|\\__,_|_|   \\___|\\___|_|\\_\\    ",
                "                                              ",
                "            G4 - UIA Recorder                ",
                "            Powered by IUIAutomation          ",
                "                                              ",
                "  Version: " + version + "                    ",
                "  Project: https://github.com/g4-api/uia-peek ",
                "                                              "
             };

            // Print through the shared writer so every recorder also starts without a console window.
            WriteLogo(logo);
        }

        /// <summary>
        /// Retrieves the local endpoint's IP address.
        /// </summary>
        /// <returns>The IP address of the local endpoint.</returns>
        /// <exception cref="KeyNotFoundException">Thrown when the local endpoint IP address is not found.</exception>
        public static string GetLocalEndpoint()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                var ip = host.AddressList
                    .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork);

                if (ip != null && !string.IsNullOrEmpty(ip.ToString()))
                {
                    return ip.ToString();
                }

                throw new KeyNotFoundException("No valid IP address found.");
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Creates a standardized ping payload with current host and runtime metadata.
        /// </summary>
        /// <returns>A recorder ping payload with status, message, and system details.</returns>
        public static RecorderPingModel NewPingResponse()
        {
            return new RecorderPingModel
            {
                FrameworkDescription = RuntimeInformation.FrameworkDescription,
                HostName = Dns.GetHostName(),
                IpAddress = GetLocalEndpoint(),
                MachineName = Environment.MachineName,
                Message = "Pong",
                OperatingSystem = RuntimeInformation.OSDescription,
                OsArchitecture = RuntimeInformation.OSArchitecture.ToString(),
                ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                Status = "OK",
                UtcTimestamp = DateTime.UtcNow
            };
        }

        // Prints a banner, and clears the screen first only when there is a screen to clear.
        private static void WriteLogo(string[] logo)
        {
            // Skip the clearing for a file or a pipe, because Windows then fails it and the recorder would not start.
            if (!Console.IsOutputRedirected)
            {
                Console.Clear();
            }

            // Use UTF-8 so the banner and the log lines after it render unchanged.
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine(string.Join("\n", logo));
        }
    }
}
