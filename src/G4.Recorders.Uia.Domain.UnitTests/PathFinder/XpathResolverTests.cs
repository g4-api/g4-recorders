using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

using G4.Recorders.Uia.Domain.Extensions;
using G4.Recorders.Uia.PathFinder;
using G4.Xpath.Core;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using UIAutomationClient;

using static System.Windows.Automation.AutomationProperties;

namespace G4.Recorders.Uia.Domain.UnitTests.PathFinder;

[TestClass]
[TestCategory(nameof(XpathResolver))]
[TestCategory("UnitTest")]
public sealed class XpathResolverTests
{
    // The title of the window this class opens. The locators under test start at this window.
    private const string FixtureTitle = "Path Finder Engines Fixture";

    // The UI Automation name of the Test Lab window, which the local sweep reads when the app is open.
    private const string TestLabTitle = "UI Automation Test Lab main window";

    // The dispatcher of the fixture window. Shutting it down closes the window and ends its thread.
    private static Dispatcher s_dispatcher;

    [ClassInitialize]
    public static void Setup(TestContext context)
    {
        // Open the window on its own STA thread, because WPF needs one and the test threads are MTA.
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() => OpenFixture(ready))
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        // Wait until UI Automation can see the window, so no test starts on an empty tree.
        var isReady = ready.Wait(timeout: TimeSpan.FromSeconds(30));
        Assert.IsTrue(isReady, message: "The fixture window did not open.");
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        // End the message loop of the fixture, which closes its window.
        s_dispatcher?.InvokeShutdown();
    }

    [TestMethod(DisplayName = "Verify that every locator the recorder generates for the fixture resolves to " +
        "its own element.")]
    #region *** Data Set ***
    [DataRow(XpathEngines.Legacy)]
    [DataRow(XpathEngines.Xpath3)]
    #endregion
    public void ResolveRecordedLocatorsTest(string engine)
    {
        // Arrange: find the fixture window on the desktop.
        var automation = new CUIAutomation8();
        var window = FindWindow(automation, title: FixtureTitle);

        // Act: record a locator for each element of the window and resolve it with the engine.
        var failures = FindUnresolvedLocators(automation, window, engine);

        // Assert: every recorded locator leads back to the element it was recorded for.
        Assert.IsEmpty(failures, message: string.Join(separator: Environment.NewLine, failures));
    }

    [TestMethod(DisplayName = "Verify that every locator the recorder generates for the UI Automation Test Lab " +
        "resolves to its own element.")]
    [TestCategory("LocalOnly")]
    #region *** Data Set ***
    [DataRow(XpathEngines.Legacy)]
    [DataRow(XpathEngines.Xpath3)]
    #endregion
    public void ResolveTestLabLocatorsTest(string engine)
    {
        // Arrange: find the Test Lab window. The app is not part of this repository, so it must be open already.
        var automation = new CUIAutomation8();
        var window = FindWindow(automation, title: TestLabTitle);
        if (window == null)
        {
            Assert.Inconclusive(message: "Open the UI Automation Test Lab app to run this test.");
        }

        // Act: record a locator for each element of the window and resolve it with the engine.
        var failures = FindUnresolvedLocators(automation, window, engine);

        // Assert: every recorded locator leads back to the element it was recorded for.
        Assert.IsEmpty(failures, message: string.Join(separator: Environment.NewLine, failures));
    }

    [TestMethod(DisplayName = "Verify that the Xpath3 engine resolves a grouped position, which the original " +
        "engine cannot read.")]
    public void ResolveGroupedPositionTest()
    {
        // Arrange: select the last button of the whole window, a form only complete XPath supports.
        var automation = new CUIAutomation8();
        var xpath = $"(/Desktop/Window[@Name='{FixtureTitle}']//Button[@Name='Other'])[last()]";

        // Act: resolve the locator with the Xpath3 engine.
        var element = XpathResolver.Resolve(automation, xpath, engine: XpathEngines.Xpath3);

        // Assert: the match is the button of the third group.
        Assert.IsNotNull(element);
        Assert.AreEqual(expected: "other3", actual: element.CurrentAutomationId);
    }

    [TestMethod(DisplayName = "Verify that the Xpath3 engine reports a locator that is not valid XPath.")]
    public void ResolveInvalidXpathTest()
    {
        // Arrange: leave a predicate open, which the XPath compiler rejects.
        var automation = new CUIAutomation8();

        // Act and assert: the engine names the fault, so Path Finder can show it.
        Assert.ThrowsExactly<InvalidSelectorException>(
            () => XpathResolver.Resolve(automation, xpath: "//Button[", engine: XpathEngines.Xpath3)
        );
    }

    [TestMethod(DisplayName = "Verify that an unknown engine name selects the original engine.")]
    public void ResolveUnknownEngineTest()
    {
        // Arrange: a locator both engines resolve, and an engine name Path Finder does not have.
        var automation = new CUIAutomation8();
        var xpath = $"/Desktop/Window[@Name='{FixtureTitle}']";

        // Act: resolve the locator with the unknown name and with the original engine.
        var actual = XpathResolver.Resolve(automation, xpath, engine: "Unknown");
        var expected = XpathResolver.Resolve(automation, xpath, engine: XpathEngines.Legacy);

        // Assert: both lookups return the fixture window.
        Assert.IsNotNull(actual);
        Assert.AreNotEqual(notExpected: 0, actual: automation.CompareElements(actual, expected));
    }

    // Finds a top-level window by its exact title, or returns null when no such window is open.
    private static IUIAutomationElement FindWindow(CUIAutomation8 automation, string title)
    {
        // Match on the name only, because the title is unique among the windows these tests read.
        var condition = automation.CreatePropertyCondition(
            propertyId: UIA_PropertyIds.UIA_NamePropertyId,
            value: title
        );

        var root = automation.GetRootElement();

        return root.FindFirst(scope: TreeScope.TreeScope_Children, condition);
    }

    // Records a locator for every element below the window and returns one line for each locator
    // the engine does not resolve back to its element.
    private static List<string> FindUnresolvedLocators(
        CUIAutomation8 automation,
        IUIAutomationElement window,
        string engine
    )
    {
        // Read the whole window, so repeated names and nested containers are all covered.
        var elements = window.FindAll(
            scope: TreeScope.TreeScope_Descendants,
            condition: automation.CreateTrueCondition()
        );
        var failures = new List<string>();

        for (var i = 0; i < elements.Length; i++)
        {
            // Record the element the way the recorder does for a user action.
            var element = elements.GetElement(i);
            var locator = automation.NewAncestorChain(element).ResolveLocator();

            // Replay the locator. Replay it once more after a miss, because a busy application can fail
            // a single UI Automation read while the other tests of this project run beside it.
            var isSame = TestLocator(automation, element, locator, engine)
                || TestLocator(automation, element, locator, engine);
            if (isSame)
            {
                continue;
            }

            // Skip an element that changed while it was replayed, such as a running clock, because its
            // recorded locator no longer describes it.
            var isChanged = automation.NewAncestorChain(element).ResolveLocator() != locator;
            if (!isChanged)
            {
                failures.Add(locator);
            }
        }

        return failures;
    }

    // Tests whether the engine resolves the locator to the element it was recorded for.
    private static bool TestLocator(
        CUIAutomation8 automation,
        IUIAutomationElement element,
        string locator,
        string engine
    )
    {
        // Compare through UI Automation, because two lookups return two objects for one element.
        var match = XpathResolver.Resolve(automation, xpath: locator, engine);

        return match != null && automation.CompareElements(element, match) != 0;
    }

    // Opens the fixture window on the calling thread and runs its message loop until shutdown.
    private static void OpenFixture(ManualResetEventSlim ready)
    {
        // Build three groups with the same control names, so the recorder must add positions.
        var groups = Enumerable.Range(start: 1, count: 3).Select(NewGroup);
        var panel = new StackPanel();
        foreach (var group in groups)
        {
            panel.Children.Add(group);
        }

        // Keep the window off the taskbar and out of focus, so a test run does not disturb the desktop.
        var window = new Window
        {
            Title = FixtureTitle,
            Content = panel,
            Width = 320,
            Height = 360,
            ShowActivated = false,
            ShowInTaskbar = false
        };
        window.ContentRendered += (_, _) => ready.Set();

        // Publish the dispatcher before the loop starts, so cleanup can always stop it.
        s_dispatcher = window.Dispatcher;
        window.Show();
        Dispatcher.Run();
    }

    // Creates one group of the fixture: two buttons and a text box, named the same in every group.
    private static GroupBox NewGroup(int number)
    {
        // Give each control an id of its own, so a test can tell the groups apart.
        var save = new Button
        {
            Content = "Save"
        };
        var other = new Button
        {
            Content = "Other"
        };
        var input = new TextBox();
        SetAutomationId(element: save, value: $"save{number}");
        SetAutomationId(element: other, value: $"other{number}");
        SetAutomationId(element: input, value: $"input{number}");

        var panel = new StackPanel();
        panel.Children.Add(save);
        panel.Children.Add(other);
        panel.Children.Add(input);

        return new GroupBox
        {
            Header = "Group",
            Content = panel
        };
    }
}
