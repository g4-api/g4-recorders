using System.Collections.Generic;
using System.Text.Json;

using G4.Recorders.Swing.Domain;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain.UnitTests;

[TestClass]
public class SwingEventFactoryTests
{
    [TestMethod(DisplayName = "Verify that a click without a value has an empty object, " +
        "and that its text names a button.")]
    public void NewClickTest()
    {
        // Arrange: a click on a button.
        var button = new SwingNodeModel
        {
            Name = "save",
            Text = "Save order",
            Type = "JButton"
        };
        var step = NewStep(button);
        step.Locators =
        [
            "//JButton[@name='save']"
        ];
        step.Name = "InvokeClick";
        step.Type = "Mouse";
        step.Value = null;

        // Act: convert it.
        var recordingEvent = SwingEventFactory.NewEvent(step, processId: 42);

        // Assert: clients always find an object, and the button is named by its visible text.
        Assert.AreEqual("{}", JsonSerializer.Serialize(recordingEvent.Value));
        Assert.AreEqual("Save order", recordingEvent.Chain.Path[1].Name);
    }

    [TestMethod(DisplayName = "Verify that no control gives the empty chain.")]
    public void NewEmptyChainTest()
    {
        // Act: convert a place beside all windows.
        var chain = SwingEventFactory.NewChain(step: null, processId: 42);

        // Assert: the same empty chain as on the other recorders.
        Assert.IsEmpty(chain.Path);
        Assert.AreEqual(string.Empty, chain.Locator);
        Assert.IsNull(chain.TopWindow);
    }

    [TestMethod(DisplayName = "Verify that a step becomes an event of the shared contract, with the window first.")]
    public void NewEventTest()
    {
        // Arrange: a text typed into a field with a label.
        var step = NewStep(new SwingNodeModel
        {
            Editable = true,
            Height = 20,
            Label = "User",
            Name = "user",
            Text = "secret of the user",
            Type = "JTextField",
            Width = 101,
            X = 10,
            Y = 30
        });

        // Act: convert it.
        var recordingEvent = SwingEventFactory.NewEvent(step, processId: 42);

        // Assert: the event repeats the step.
        Assert.AreEqual("SendKeys", recordingEvent.Event);
        Assert.AreEqual("Keyboard", recordingEvent.Type);
        Assert.AreEqual(1234, recordingEvent.Timestamp);
        Assert.AreEqual("{\"text\":\"anna\"}", JsonSerializer.Serialize(recordingEvent.Value));

        // Assert: the chain runs from the window to the control.
        var chain = recordingEvent.Chain;
        Assert.AreEqual("//JTextField[@name='user']", chain.Locator);
        Assert.HasCount(2, chain.Path);
        Assert.IsTrue(chain.Path[0].IsTopWindow);
        Assert.AreSame(chain.Path[0], chain.TopWindow);
        Assert.IsTrue(chain.Path[1].IsTriggerElement);
        Assert.AreEqual(61, chain.Point.XPos);
        Assert.AreEqual(40, chain.Point.YPos);

        // Assert: the label names the field, and its text is nowhere.
        Assert.AreEqual("User", chain.Path[1].Name);
        Assert.AreEqual("user", chain.Path[1].AutomationId);
        Assert.AreEqual(42, chain.Path[1].ProcessId);
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(recordingEvent));
    }

    // Creates a step on a control inside a window.
    private static SwingStepModel NewStep(SwingNodeModel control)
    {
        var window = new SwingNodeModel
        {
            Text = "Orders",
            Type = "JFrame"
        };

        return new SwingStepModel
        {
            Locators =
            [
                "//JTextField[@name='user']",
                "//JTextField[1]"
            ],
            Name = "SendKeys",
            Nodes =
            [
                window,
                control
            ],
            Time = 1234,
            Type = "Keyboard",
            Value = new Dictionary<string, JsonElement>
            {
                ["text"] = JsonSerializer.SerializeToElement("anna")
            }
        };
    }
}
