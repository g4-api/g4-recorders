using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.IO;
using System.Linq;
using System.Text;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(RecorderOverlaySettingsReader))]
    [TestCategory("UnitTest")]
    public sealed class RecorderOverlaySettingsTests
    {
        // Provides a complete assertions file with one condition per operator-list shape: inherited, listed and empty.
        private const string CompleteJson =
            "{\n" +
            "    \"G4\": {\n" +
            "        \"Target\": \"focused\",\n" +
            "        \"Frame\": { \"Enabled\": false, \"Color\": \"#00FF00\", \"Thickness\": 3, \"ExcludeFromCapture\": false },\n" +
            "        \"Assertions\": {\n" +
            "            \"EventName\": \"Check\",\n" +
            "            \"WaitMilliseconds\": 900,\n" +
            "            \"Operators\": [\n" +
            "                { \"Value\": \"Equal\", \"Label\": \"equals\" },\n" +
            "                { \"Value\": \"Match\" }\n" +
            "            ],\n" +
            "            \"Conditions\": [\n" +
            "                { \"Value\": \"ElementText\", \"Label\": \"Text\", \"Source\": \"Text\" },\n" +
            "                { \"Value\": \"ElementTextLength\", \"Operators\": [ \"Equal\" ] },\n" +
            "                { \"Value\": \"ElementExists\", \"RequiresExpected\": false, \"Operators\": [] },\n" +
            "                { \"Value\": \"ElementAttribute\", \"RequiresAttribute\": true }\n" +
            "            ]\n" +
            "        },\n" +
            "        \"Waits\": { \"Enabled\": false, \"EventName\": \"Hold\", \"TimeoutMilliseconds\": 900000 }\n" +
            "    }\n" +
            "}";

        // Provides an assertions file with one condition and no Waits section, so every wait value is a default.
        private const string NoWaitsJson =
            "{\n" +
            "    \"G4\": {\n" +
            "        \"Assertions\": {\n" +
            "            \"Conditions\": [ { \"Value\": \"ElementExists\", \"RequiresExpected\": false } ]\n" +
            "        }\n" +
            "    }\n" +
            "}";

        // Provides the operator list of the second condition in the complete file.
        private static readonly string[] ListedOperators = ["Equal"];

        // Provides the conditions the shipped file offers, each verified by a replay against the UIA driver.
        private static readonly string[] ShippedConditions =
        [
            "ElementText",
            "ElementTextLength",
            "ElementAttribute",
            "ElementExists",
            "ElementNotExists",
            "ElementCount"
        ];

        [TestMethod(DisplayName = "Verify that a complete assertions file is read with every value and no warning")]
        public void SettingsReadCompleteTest()
        {
            // Arrange: load the file through the JSON configuration provider the recorder uses.
            var configuration = NewConfiguration(CompleteJson);

            // Act: read the overlay settings.
            var (settings, warnings) = RecorderOverlaySettingsReader.Read(configuration);

            // Assert: the target is canonical, and the frame and assertion values are kept.
            Assert.IsEmpty(warnings);
            Assert.AreEqual(RecorderTargetModes.Focused, settings.Target);
            Assert.IsFalse(settings.Frame.Enabled);
            Assert.AreEqual("#00FF00", settings.Frame.Color);
            Assert.AreEqual(3, settings.Frame.Thickness);
            Assert.IsFalse(settings.Frame.ExcludeFromCapture);
            Assert.IsTrue(settings.Assertions.Enabled);
            Assert.AreEqual("Check", settings.Assertions.EventName);
            Assert.AreEqual(900, settings.Assertions.WaitMilliseconds);

            // Assert: a missing label shows the wire value.
            Assert.HasCount(2, settings.Assertions.Operators);
            Assert.AreEqual("Match", settings.Assertions.Operators[1].Label);

            // Assert: the wait values are kept, including a timeout of 15 minutes, which has no upper limit.
            Assert.IsFalse(settings.Waits.Enabled);
            Assert.AreEqual("Hold", settings.Waits.EventName);
            Assert.AreEqual(900000, settings.Waits.TimeoutMilliseconds);
        }

        [TestMethod(DisplayName = "Verify that a file without a Waits section offers waits with the default event " +
            "name and timeout")]
        public void SettingsReadWaitDefaultsTest()
        {
            // Arrange: a file with one condition and no Waits section.
            var configuration = NewConfiguration(NoWaitsJson);

            // Act: read the overlay settings.
            var (settings, warnings) = RecorderOverlaySettingsReader.Read(configuration);

            // Assert: waits are on with the WaitFlow event and the 10 second timeout, and nothing is reported.
            Assert.IsEmpty(warnings);
            Assert.IsTrue(settings.Waits.Enabled);
            Assert.AreEqual("WaitFlow", settings.Waits.EventName);
            Assert.AreEqual(10000, settings.Waits.TimeoutMilliseconds);
        }

        [TestMethod(DisplayName = "Verify that a wait timeout that is not a positive whole number falls back to the " +
            "default with one warning")]
        #region *** Data Set ***
        [DataRow("0")]
        [DataRow("-5")]
        [DataRow("\"soon\"")]
        #endregion
        public void SettingsReadWaitTimeoutRepairTest(string timeout)
        {
            // Arrange: a file with one condition and an unusable wait timeout.
            var json =
                "{\n" +
                "    \"G4\": {\n" +
                "        \"Assertions\": { \"Conditions\": [ { \"Value\": \"ElementText\" } ] },\n" +
                "        \"Waits\": { \"TimeoutMilliseconds\": " + timeout + " }\n" +
                "    }\n" +
                "}";
            var configuration = NewConfiguration(json);

            // Act: read the overlay settings.
            var (settings, warnings) = RecorderOverlaySettingsReader.Read(configuration);

            // Assert: the default timeout is used, waits stay on, and the repair is reported once.
            Assert.AreEqual(10000, settings.Waits.TimeoutMilliseconds);
            Assert.IsTrue(settings.Waits.Enabled);
            Assert.HasCount(1, warnings);
        }

        [TestMethod(DisplayName = "Verify that a missing operator list means every operator and an empty list " +
            "means none")]
        public void SettingsReadOperatorListsTest()
        {
            // Arrange: load conditions with an absent, a listed and an empty operator list.
            var configuration = NewConfiguration(CompleteJson);

            // Act: read the conditions.
            var conditions = RecorderOverlaySettingsReader.Read(configuration).Settings.Assertions.Conditions;

            // Assert: absent is null, listed keeps its values, and empty stays empty.
            Assert.HasCount(4, conditions);
            Assert.IsNull(conditions[0].Operators);
            Assert.AreSequenceEqual(ListedOperators, conditions[1].Operators);
            Assert.IsNotNull(conditions[2].Operators);
            Assert.IsEmpty(conditions[2].Operators);
        }

        [TestMethod(DisplayName = "Verify that condition flags default to an expected value and no attribute")]
        public void SettingsReadConditionDefaultsTest()
        {
            // Arrange: load conditions that set the flags explicitly and implicitly.
            var configuration = NewConfiguration(CompleteJson);

            // Act: read the conditions.
            var conditions = RecorderOverlaySettingsReader.Read(configuration).Settings.Assertions.Conditions;

            // Assert: the defaults apply where the file is silent, and the label falls back to the wire value.
            Assert.IsTrue(conditions[0].RequiresExpected);
            Assert.IsFalse(conditions[0].RequiresAttribute);
            Assert.AreEqual("Text", conditions[0].Source);
            Assert.IsFalse(conditions[2].RequiresExpected);
            Assert.IsTrue(conditions[3].RequiresAttribute);
            Assert.AreEqual("ElementTextLength", conditions[1].Label);
        }

        [TestMethod(DisplayName = "Verify that a missing assertions file turns assertions and waits off with one " +
            "warning and keeps the frame defaults")]
        public void SettingsReadMissingFileTest()
        {
            // Arrange: an empty configuration, as when assertions.json is missing or failed to load.
            var configuration = new ConfigurationBuilder().Build();

            // Act: read the overlay settings.
            var (settings, warnings) = RecorderOverlaySettingsReader.Read(configuration);

            // Assert: assertions and waits are off, the reason is reported once, and the frame keeps working.
            Assert.IsFalse(settings.Assertions.Enabled);
            Assert.IsFalse(settings.Waits.Enabled);
            Assert.HasCount(1, warnings);
            Assert.IsTrue(settings.Frame.Enabled);
            Assert.AreEqual(RecorderTargetModes.Hover, settings.Target);
        }

        [TestMethod(DisplayName = "Verify that unusable values are repaired and each repair is reported")]
        public void SettingsReadRepairTest()
        {
            // Arrange: a file with an unknown target, a bad color, an out-of-range thickness and wait, a bad switch,
            // and a condition without a wire value.
            var json =
                "{\n" +
                "    \"G4\": {\n" +
                "        \"Target\": \"Pointer\",\n" +
                "        \"Frame\": { \"Enabled\": \"maybe\", \"Color\": \"orange-ish\", \"Thickness\": 99 },\n" +
                "        \"Assertions\": {\n" +
                "            \"WaitMilliseconds\": 10,\n" +
                "            \"Conditions\": [ { \"Label\": \"Nameless\" }, { \"Value\": \"ElementText\" } ]\n" +
                "        }\n" +
                "    }\n" +
                "}";
            var configuration = NewConfiguration(json);

            // Act: read the overlay settings.
            var (settings, warnings) = RecorderOverlaySettingsReader.Read(configuration);

            // Assert: every value falls back or is clamped, and the usable condition remains.
            Assert.AreEqual(RecorderTargetModes.Hover, settings.Target);
            Assert.IsTrue(settings.Frame.Enabled);
            Assert.AreEqual("#00B4FF", settings.Frame.Color);
            Assert.AreEqual(20, settings.Frame.Thickness);
            Assert.AreEqual(250, settings.Assertions.WaitMilliseconds);
            Assert.HasCount(1, settings.Assertions.Conditions);
            Assert.AreEqual("ElementText", settings.Assertions.Conditions[0].Value);

            // Assert: six repairs are reported: target, switch, color, thickness, wait and the nameless condition.
            Assert.HasCount(6, warnings);
        }

        [TestMethod(DisplayName = "Verify that the shipped assertions file reads without warnings and lists only " +
            "replay-verified conditions")]
        public void SettingsReadShippedFileTest()
        {
            // Arrange: load the assertions.json that ships with the UIA recorder host.
            var path = Path.Combine(FindSourceRoot(), "G4.Recorders.Uia", "assertions.json");
            var configuration = new ConfigurationBuilder().AddJsonFile(path, optional: false).Build();

            // Act: read the overlay settings.
            var (settings, warnings) = RecorderOverlaySettingsReader.Read(configuration);

            // Assert: the file is clean, the defaults match the approved release values, and the vocabulary is G4's.
            Assert.IsEmpty(warnings);
            Assert.AreEqual(RecorderTargetModes.Hover, settings.Target);
            Assert.IsTrue(settings.Frame.Enabled);
            Assert.IsTrue(settings.Frame.ExcludeFromCapture);
            Assert.IsTrue(settings.Assertions.Enabled);
            Assert.AreEqual(1500, settings.Assertions.WaitMilliseconds);
            Assert.AreSequenceEqual(ShippedConditions, settings.Assertions.Conditions.Select(condition => condition.Value));

            // Assert: waits are offered with the WaitFlow event and the approved 10 second timeout.
            Assert.IsTrue(settings.Waits.Enabled);
            Assert.AreEqual("WaitFlow", settings.Waits.EventName);
            Assert.AreEqual(10000, settings.Waits.TimeoutMilliseconds);
        }

        [TestMethod(DisplayName = "Verify that a runtime override replaces the file values it names and keeps the rest")]
        public void ProviderSetOptionsTest()
        {
            // Arrange: a provider over the complete file.
            var provider = NewProvider(CompleteJson);
            var options = new RecorderOptionsModel
            {
                Target = "both",
                Assertions = new RecorderAssertionOptionsModel { WaitMilliseconds = 5 }
            };

            // Act: override the target and the wait only.
            var effective = provider.SetOptions(options);

            // Assert: the named values change, the wait is clamped, and the unnamed values keep the file values.
            Assert.AreEqual(RecorderTargetModes.Both, effective.Target);
            Assert.AreEqual(250, effective.Assertions.WaitMilliseconds);
            Assert.IsFalse(effective.Frame.Enabled);
            Assert.IsTrue(effective.Assertions.Enabled);
            Assert.AreEqual("Check", provider.Current.Assertions.EventName);
        }

        [TestMethod(DisplayName = "Verify that resetting the override restores the file values")]
        public void ProviderResetOptionsTest()
        {
            // Arrange: a provider with an override that turns the frame on.
            var provider = NewProvider(CompleteJson);
            provider.SetOptions(new RecorderOptionsModel { Frame = new RecorderFrameOptionsModel { Enabled = true } });

            // Act: drop the override, as the hub does when the last client disconnects.
            provider.ResetOptions();

            // Assert: the frame is off again, as the file says.
            Assert.IsFalse(provider.Current.Frame.Enabled);
            Assert.IsFalse(provider.GetOptions().Frame.Enabled);
        }

        [TestMethod(DisplayName = "Verify that a wait override sets the switch and a timeout without an upper limit, " +
            "and keeps the event name")]
        public void ProviderSetWaitOptionsTest()
        {
            // Arrange: a provider over a file without a Waits section, and an override of 20 minutes.
            var provider = NewProvider(NoWaitsJson);
            var options = new RecorderOptionsModel
            {
                Waits = new RecorderWaitOptionsModel { Enabled = false, TimeoutMilliseconds = 1200000 }
            };

            // Act: override the wait values only.
            var effective = provider.SetOptions(options);

            // Assert: both values change as sent, and the event name stays the file value.
            Assert.IsFalse(effective.Waits.Enabled);
            Assert.AreEqual(1200000, effective.Waits.TimeoutMilliseconds);
            Assert.AreEqual("WaitFlow", provider.Current.Waits.EventName);
        }

        [TestMethod(DisplayName = "Verify that a wait timeout of zero or less is rejected and changes nothing")]
        #region *** Data Set ***
        [DataRow(0)]
        [DataRow(-1)]
        #endregion
        public void ProviderRejectWaitTimeoutTest(int timeout)
        {
            // Arrange: a provider over the complete file, whose wait timeout is 900000.
            var provider = NewProvider(CompleteJson);
            var options = new RecorderOptionsModel
            {
                Target = RecorderTargetModes.Hover,
                Waits = new RecorderWaitOptionsModel { TimeoutMilliseconds = timeout }
            };

            // Act and Assert: the override fails as a whole, so neither the timeout nor the target changes.
            Assert.ThrowsExactly<ArgumentException>(() => provider.SetOptions(options));
            Assert.AreEqual(900000, provider.Current.Waits.TimeoutMilliseconds);
            Assert.AreEqual(RecorderTargetModes.Focused, provider.Current.Target);
        }

        [TestMethod(DisplayName = "Verify that an unknown target is rejected and changes nothing")]
        public void ProviderRejectTargetTest()
        {
            // Arrange: a provider over the complete file, whose target is Focused.
            var provider = NewProvider(CompleteJson);
            var options = new RecorderOptionsModel { Target = "Pointer" };

            // Act and Assert: the override fails and the target stays.
            Assert.ThrowsExactly<ArgumentException>(() => provider.SetOptions(options));
            Assert.AreEqual(RecorderTargetModes.Focused, provider.Current.Target);
        }

        [TestMethod(DisplayName = "Verify that turning assertions and waits on cannot offer a builder without conditions")]
        public void ProviderEnableWithoutConditionsTest()
        {
            // Arrange: a provider without any assertions file.
            var provider = NewProvider(json: "{}");
            var options = new RecorderOptionsModel
            {
                Assertions = new RecorderAssertionOptionsModel { Enabled = true },
                Waits = new RecorderWaitOptionsModel { Enabled = true }
            };

            // Act: ask for assertions and waits.
            var effective = provider.SetOptions(options);

            // Assert: both stay off, because there is nothing to assert or wait for.
            Assert.IsFalse(effective.Assertions.Enabled);
            Assert.IsFalse(effective.Waits.Enabled);
        }

        // Walks up from the test output folder to the src folder, which holds the recorder host project.
        private static string FindSourceRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "G4.Recorders.slnx")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new DirectoryNotFoundException("The src folder was not found.");
        }

        // Builds a configuration from JSON text through the same provider the recorder uses for its files.
        private static IConfiguration NewConfiguration(string json)
        {
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            return new ConfigurationBuilder().AddJsonStream(stream).Build();
        }

        // Creates a settings provider over JSON text with a logger that discards output.
        private static RecorderOverlaySettingsProvider NewProvider(string json)
        {
            return new RecorderOverlaySettingsProvider(NewConfiguration(json), NullLogger<RecorderOverlaySettingsProvider>.Instance);
        }
    }
}
