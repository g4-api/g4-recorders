using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Drawing;

using G4.Recorders.Uia.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayTheme))]
    [TestCategory("UnitTest")]
    public sealed class OverlayThemeTests
    {
        [TestMethod(DisplayName = "Verify that the G4 palette uses the colors of the G4 designer theme")]
        public void ThemeG4PaletteTest()
        {
            // Act: read the G4 palette.
            var palette = OverlayTheme.G4;

            // Assert: every role carries its theme token, and muted text is the readable step above the theme gray.
            Assert.IsFalse(palette.IsHighContrast);
            Assert.AreEqual("#00B4FF", ColorTranslator.ToHtml(palette.Accent));
            Assert.AreEqual("#050508", ColorTranslator.ToHtml(palette.AccentText));
            Assert.AreEqual("#0A0A14", ColorTranslator.ToHtml(palette.Background));
            Assert.AreEqual("#607080", ColorTranslator.ToHtml(palette.Border));
            Assert.AreEqual("#445264", ColorTranslator.ToHtml(palette.BorderSoft));
            Assert.AreEqual("#FF5C5C", ColorTranslator.ToHtml(palette.Fails));
            Assert.AreEqual("#00E676", ColorTranslator.ToHtml(palette.Passes));
            Assert.AreEqual("#050508", ColorTranslator.ToHtml(palette.Header));
            Assert.AreEqual("#1A1A2A", ColorTranslator.ToHtml(palette.HighlightBackground));
            Assert.AreEqual("#8796A6", ColorTranslator.ToHtml(palette.MutedText));
            Assert.AreEqual("#0077B6", ColorTranslator.ToHtml(palette.SelectionBackground));
            Assert.AreEqual("#FFFFFF", ColorTranslator.ToHtml(palette.SelectionText));
            Assert.AreEqual("#11111C", ColorTranslator.ToHtml(palette.Surface));
            Assert.AreEqual("#FFFFFF", ColorTranslator.ToHtml(palette.Text));

            // Assert: the highlighted row keeps the one text color, and electric blue is the accent only.
            Assert.AreEqual(palette.Text, palette.HighlightText);
            Assert.AreNotEqual(palette.Accent, palette.Border);
            Assert.AreNotEqual(palette.Accent, palette.HighlightBackground);
        }

        [TestMethod(DisplayName = "Verify that High Contrast selects the system colors and the default selects the G4 " +
            "palette")]
        public void ThemeSelectPaletteTest()
        {
            // Act: ask for the palette with High Contrast off and on.
            var regular = OverlayTheme.GetPalette(isHighContrast: false);
            var highContrast = OverlayTheme.GetPalette(isHighContrast: true);

            // Assert: High Contrast off returns the shared G4 palette.
            Assert.AreSame(OverlayTheme.G4, regular);

            // Assert: High Contrast on maps every role to a system color, so the user's contrast theme is kept.
            Assert.IsTrue(highContrast.IsHighContrast);
            Assert.AreEqual(SystemColors.Highlight, highContrast.Accent);
            Assert.AreEqual(SystemColors.HighlightText, highContrast.AccentText);
            Assert.AreEqual(SystemColors.Window, highContrast.Background);
            Assert.AreEqual(SystemColors.WindowText, highContrast.Border);
            Assert.AreEqual(SystemColors.WindowText, highContrast.BorderSoft);
            Assert.AreEqual(SystemColors.WindowText, highContrast.Fails);
            Assert.AreEqual(SystemColors.WindowText, highContrast.Passes);
            Assert.AreEqual(SystemColors.Window, highContrast.Header);
            Assert.AreEqual(SystemColors.Highlight, highContrast.HighlightBackground);
            Assert.AreEqual(SystemColors.HighlightText, highContrast.HighlightText);
            Assert.AreEqual(SystemColors.GrayText, highContrast.MutedText);
            Assert.AreEqual(SystemColors.Highlight, highContrast.SelectionBackground);
            Assert.AreEqual(SystemColors.HighlightText, highContrast.SelectionText);
            Assert.AreEqual(SystemColors.Window, highContrast.Surface);
            Assert.AreEqual(SystemColors.WindowText, highContrast.Text);
        }
    }
}
