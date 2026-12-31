using System;
using System.Collections.Generic;
using System.Linq;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Swing.Domain.Models;

using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain;

/// <summary>
/// Converts the steps of the agent into the event contract that every G4 recorder shares.
/// </summary>
/// <remarks>
/// The agent already names a step after the G4 plugin that repeats it, so the conversion only changes the shape.
/// </remarks>
public static class SwingEventFactory
{
    #region *** Constants    ***
    // Names the framework of every node, so clients can tell Swing nodes from UIA, SAP and DOM nodes.
    private const string FrameworkId = "Swing";
    #endregion

    #region *** Methods      ***
    /// <summary>
    /// Converts a described control into a chain.
    /// </summary>
    /// <param name="step">The description. Null when no control was found.</param>
    /// <param name="processId">The process of the application.</param>
    /// <returns>The chain, which is empty when there is no control.</returns>
    public static SwingChainModel NewChain(SwingStepModel step, int processId)
    {
        // A place beside all windows gives the empty chain, as on every other recorder.
        if (step?.Nodes is not { Length: > 0 })
        {
            return new SwingChainModel();
        }

        // The agent sends the window first and the control last, which is the order of the contract.
        var nodes = step.Nodes.Select(i => NewNode(i, processId)).ToList();
        nodes[0].IsTopWindow = true;

        // Keep the other locators on the trigger, so a client can repair a flow without the application.
        var trigger = nodes[^1];
        trigger.IsTriggerElement = true;
        trigger.Properties["locators"] = step.Locators ?? [];

        return new SwingChainModel
        {
            Locator = step.Locators?.FirstOrDefault() ?? string.Empty,
            Path = nodes,
            Point = NewCenterPoint(trigger.Bounds),
            TopWindow = nodes[0],
            Trigger = step.Name ?? string.Empty
        };
    }

    /// <summary>
    /// Converts a recorded step into an event.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="processId">The process of the application.</param>
    /// <returns>The event.</returns>
    public static SwingEventModel NewEvent(SwingStepModel step, int processId)
    {
        // Require the step here, because an event without one has no meaning.
        ArgumentNullException.ThrowIfNull(argument: step);

        return new SwingEventModel
        {
            Chain = NewChain(step, processId),
            Event = step.Name,
            Timestamp = step.Time,
            Type = step.Type,

            // A click has no value, and clients expect an object also then.
            Value = step.Value ?? []
        };
    }

    // Finds the words a person uses for the control. What the user typed into a field is never its name.
    private static string GetDisplayName(SwingNodeModel node)
    {
        // Prefer what the user sees on the screen. The name comes last, because only the developer knows it.
        string[] names =
        [
            GetVisibleText(node),
            node.Label,
            node.Tooltip,
            node.Name
        ];

        return names.FirstOrDefault(i => !string.IsNullOrWhiteSpace(i)) ?? string.Empty;
    }

    // Returns the text that belongs to the control itself. The content of a field belongs to the user and stays out.
    private static string GetVisibleText(SwingNodeModel node)
    {
        return node.Editable == true
            ? null
            : node.Text;
    }

    // Returns the center of a rectangle in whole pixels.
    private static RecorderPointModel NewCenterPoint(RecorderNodeModel<object>.BoundsRectangle bounds)
    {
        return new RecorderPointModel
        {
            XPos = (int)Math.Round(bounds.Left + (bounds.Width / 2), MidpointRounding.AwayFromZero),
            YPos = (int)Math.Round(bounds.Top + (bounds.Height / 2), MidpointRounding.AwayFromZero)
        };
    }

    // Converts one control. The members that only UIA knows stay empty.
    private static SwingChainNodeModel NewNode(SwingNodeModel node, int processId)
    {
        return new SwingChainNodeModel
        {
            AutomationId = node.Name ?? string.Empty,
            Bounds = new RecorderNodeModel<object>.BoundsRectangle
            {
                Height = node.Height,
                Left = node.X,
                Top = node.Y,
                Width = node.Width
            },
            ClassName = node.ClassName,
            ControlType = node.Type,
            FrameworkId = FrameworkId,
            Machine = new RecorderNodeModel<object>.MachineDataModel(),
            Name = GetDisplayName(node),
            Patterns = [],
            ProcessId = processId,
            Properties = NewProperties(node)
        };
    }

    // Collects what else is known, without the empty members and without the text of a field.
    private static Dictionary<string, object> NewProperties(SwingNodeModel node)
    {
        var properties = new Dictionary<string, object>
        {
            ["column"] = node.Column,
            ["editable"] = node.Editable,
            ["enabled"] = node.Enabled,
            ["id"] = node.Id,
            ["index"] = node.Index,
            ["label"] = node.Label,
            ["name"] = node.Name,
            ["selected"] = node.Selected,
            ["text"] = GetVisibleText(node),
            ["tooltip"] = node.Tooltip
        };

        return properties
            .Where(i => i.Value is not null)
            .ToDictionary(i => i.Key, i => i.Value);
    }
    #endregion
}
