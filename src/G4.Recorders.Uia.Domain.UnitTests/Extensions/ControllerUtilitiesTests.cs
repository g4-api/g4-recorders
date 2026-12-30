using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Common.Domain.Extensions;

using System;
using System.IO;

namespace G4.Recorders.Uia.Domain.UnitTests.Extensions
{
    [TestClass]
    [TestCategory(nameof(ControllerUtilities))]
    [TestCategory("UnitTest")]
    public sealed class ControllerUtilitiesTests
    {
        [TestMethod(DisplayName = "Verify that every recorder banner prints when the output is not a console window.")]
        #region *** Data Set ***
        [DataRow(nameof(ControllerUtilities.WriteAndroidAsciiLogo))]
        [DataRow(nameof(ControllerUtilities.WriteChromiumAsciiLogo))]
        [DataRow(nameof(ControllerUtilities.WriteSapAsciiLogo))]
        [DataRow(nameof(ControllerUtilities.WriteSwingAsciiLogo))]
        [DataRow(nameof(ControllerUtilities.WriteUiaAsciiLogo))]
        #endregion
        public void WriteAsciiLogoWithoutConsoleTest(string methodName)
        {
            // Arrange: the test host runs with a piped output, which is the case that stopped the recorders at startup.
            Assert.IsTrue(
                condition: Console.IsOutputRedirected,
                message: "The test needs a redirected output."
            );

            var writeLogo = typeof(ControllerUtilities)
                .GetMethod(name: methodName)
                .CreateDelegate<Action<string>>();
            var output = Console.Out;
            using var writer = new StringWriter();

            try
            {
                // Act: capture the banner instead of the console.
                Console.SetOut(writer);
                writeLogo("1.2.3.4");
            }
            finally
            {
                // Give the output back, so later tests report through the real writer.
                Console.SetOut(output);
            }

            // Assert: the banner is complete, including the version the pipeline stamps into it.
            Assert.Contains(substring: "Version: 1.2.3.4", value: writer.ToString());
        }
    }
}
