using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Uia.Domain.Models;
using G4.Recorders.Uia.Domain.Overlays;

using UIAutomationClient;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(UiaElementPropertyReader))]
    [TestCategory("UnitTest")]
    public sealed class UiaElementPropertyReaderTests
    {
        // Provides the serializer settings the recorder hub uses: camel case, with null properties left out.
        private static readonly JsonSerializerOptions HubJsonOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        [TestMethod(DisplayName = "Verify that the reader returns the live name, class and control type of an element")]
        public void ReaderSourcesTest()
        {
            // Arrange: read the desktop root, which every interactive session exposes.
            var element = new CUIAutomation8().GetRootElement();

            // Act: read three sources and one attribute name.
            var name = UiaElementPropertyReader.Read(element, UiaPropertySources.Name, attribute: null);
            var controlType = UiaElementPropertyReader.Read(element, UiaPropertySources.ControlType, attribute: null);
            var enabled = UiaElementPropertyReader.Read(element, UiaPropertySources.IsEnabled, attribute: null);
            var className = UiaElementPropertyReader.Read(element, source: null, attribute: "ClassName");

            // Assert: the values match the element, with Booleans in the lowercase driver form.
            Assert.AreEqual(element.CurrentName, name);
            Assert.AreEqual("Pane", controlType);
            Assert.AreEqual("true", enabled);
            Assert.AreEqual(element.CurrentClassName, className);
        }

        [TestMethod(DisplayName = "Verify that the text length matches the text and unknown names read nothing")]
        public void ReaderTextLengthTest()
        {
            // Arrange: read the desktop root.
            var element = new CUIAutomation8().GetRootElement();

            // Act: read the text, its length, and a source that does not exist.
            var text = UiaElementPropertyReader.Read(element, UiaPropertySources.Text, attribute: null);
            var length = UiaElementPropertyReader.Read(element, UiaPropertySources.TextLength, attribute: null);
            var unknown = UiaElementPropertyReader.Read(element, source: "Colour", attribute: null);

            // Assert: the length is the character count of the text, and a typo yields no value.
            Assert.AreEqual(text.Length.ToString(CultureInfo.InvariantCulture), length);
            Assert.IsNull(unknown);
        }

        [TestMethod(DisplayName = "Verify that nothing is read without an element or without a source")]
        public void ReaderNothingToReadTest()
        {
            // Act: read with a missing element and with neither a source nor an attribute.
            var withoutElement = UiaElementPropertyReader.Read(element: null, UiaPropertySources.Name, attribute: null);
            var withoutSource = UiaElementPropertyReader.Read(new CUIAutomation8().GetRootElement(), source: " ", attribute: null);

            // Assert: both reads yield no value instead of failing.
            Assert.IsNull(withoutElement);
            Assert.IsNull(withoutSource);
            Assert.IsFalse(UiaElementPropertyReader.TestPassword(element: null));
        }

        [TestMethod(DisplayName = "Verify that the trigger element is the flagged node, or the last node of the path")]
        public void ReaderTriggerElementTest()
        {
            // Arrange: a root-first path whose middle node is flagged, and one without any flag.
            var root = new CUIAutomation8().GetRootElement();
            var flagged = new UiaChainModel
            {
                Path = [new UiaNodeModel(), new UiaNodeModel { Element = root, IsTriggerElement = true }, new UiaNodeModel()]
            };
            var unflagged = new UiaChainModel { Path = [new UiaNodeModel(), new UiaNodeModel { Element = root }] };

            // Act: resolve both trigger elements and the element of an empty chain.
            var fromFlag = UiaElementPropertyReader.GetTriggerElement(flagged);
            var fromLast = UiaElementPropertyReader.GetTriggerElement(unflagged);
            var fromEmpty = UiaElementPropertyReader.GetTriggerElement(new UiaChainModel());

            // Assert: the flag wins, the last node is the fallback, and an empty chain has no element.
            Assert.AreSame(root, fromFlag);
            Assert.AreSame(root, fromLast);
            Assert.IsNull(fromEmpty);
        }

        [TestMethod(DisplayName = "Verify that an assertion event serializes with camel-case fields and omits " +
            "absent ones")]
        public void AssertionEventShapeTest()
        {
            // Arrange: an assertion without attribute and without actual value, as for a password field.
            var assertionEvent = new UiaEventModel
            {
                Chain = new UiaChainModel { Locator = "/Desktop/Window[@Name='App']/Edit[@Name='Password']" },
                Event = "Assert",
                Timestamp = 1757618366611,
                Type = "Assertion",
                Value = new RecorderAssertionValueModel { Condition = "ElementText", Operator = "Equal", Expected = "" }
            };

            // Act: serialize the event with the recorder's hub settings.
            var json = JsonSerializer.Serialize(new { Value = assertionEvent }, HubJsonOptions);
            using var document = JsonDocument.Parse(json);
            var value = document.RootElement.GetProperty("value").GetProperty("value");

            // Assert: the fields arrive verbatim, an empty expected value is kept, and absent fields are left out.
            Assert.AreEqual("Assertion", document.RootElement.GetProperty("value").GetProperty("type").GetString());
            Assert.AreEqual("ElementText", value.GetProperty("condition").GetString());
            Assert.AreEqual("Equal", value.GetProperty("operator").GetString());
            Assert.AreEqual(string.Empty, value.GetProperty("expected").GetString());
            Assert.IsFalse(value.TryGetProperty("actual", out _));
            Assert.IsFalse(value.TryGetProperty("attribute", out _));
        }
    }
}
