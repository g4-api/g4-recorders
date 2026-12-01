using G4.Recorders.Windows.Domain;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace G4.Recorders.Uia.Domain.UnitTests
{
    [TestClass]
    [TestCategory(nameof(WindowsKeyboardMap))]
    [TestCategory("UnitTest")]
    [OSCondition(OperatingSystems.Windows)]
    public sealed class WindowsKeyboardMapTests
    {
        [TestMethod(DisplayName = "Verify that named keys resolve to their virtual keys without regard to case")]
        #region *** Data Set ***
        [DataRow("Ctrl", 0xA2, false)]
        [DataRow("ctrl", 0xA2, false)]
        [DataRow("Shift", 0xA0, false)]
        [DataRow("LShift", 0xA0, false)]
        [DataRow("RShift", 0xA1, false)]
        [DataRow("Alt", 0xA4, false)]
        [DataRow("Enter", 0x0D, false)]
        [DataRow("Spacebar", 0x20, false)]
        [DataRow(" ", 0x20, false)]
        [DataRow("F1", 0x70, false)]
        [DataRow("F12", 0x7B, false)]
        [DataRow("Del", 0x2E, true)]
        [DataRow("Left", 0x25, true)]
        [DataRow("PgDn", 0x22, true)]
        [DataRow("Win", 0x5B, true)]
        [DataRow("RWin", 0x5C, true)]
        #endregion
        public void TryResolveKeyNamedKeyTest(string name, int expectedVirtualKey, bool expectedExtended)
        {
            // Act: resolve a key of the shared vocabulary.
            var isResolved = WindowsKeyboardMap.TryResolveKey(name, out var key);

            // Assert: the key maps to its virtual key, and navigation and Windows keys carry the extended flag.
            Assert.IsTrue(isResolved);
            Assert.AreEqual(expectedVirtualKey, key.VirtualKey);
            Assert.AreEqual(expectedExtended, key.Extended);
        }

        [TestMethod(DisplayName = "Verify that letters and digits resolve to their layout-independent virtual keys")]
        #region *** Data Set ***
        [DataRow("a", 0x41)]
        [DataRow("A", 0x41)]
        [DataRow("z", 0x5A)]
        [DataRow("0", 0x30)]
        [DataRow("9", 0x39)]
        #endregion
        public void TryResolveKeyAlphanumericTest(string name, int expectedVirtualKey)
        {
            // Act: resolve a single letter or digit.
            var isResolved = WindowsKeyboardMap.TryResolveKey(name, out var key);

            // Assert: both cases of a letter share one key, so a chord works on any keyboard layout.
            Assert.IsTrue(isResolved);
            Assert.AreEqual(expectedVirtualKey, key.VirtualKey);
            Assert.IsFalse(key.Extended);
        }

        [TestMethod(DisplayName = "Verify that punctuation, unknown names, and blank names are left to the caller")]
        #region *** Data Set ***
        [DataRow("?")]
        [DataRow("Control")]
        [DataRow("F13")]
        [DataRow("ab")]
        [DataRow("")]
        [DataRow(null)]
        #endregion
        public void TryResolveKeyUnresolvedTest(string name)
        {
            // Act: resolve a name outside the layout-independent vocabulary.
            var isResolved = WindowsKeyboardMap.TryResolveKey(name, out var key);

            // Assert: the map reports it unresolved and returns no key, so the device asks the layout or rejects it.
            Assert.IsFalse(isResolved);
            Assert.AreEqual(0, key.VirtualKey);
        }
    }
}
