using G4.Recorders.Uia.Domain;
using G4.Uia.Xpath;
using G4.Xpath.Core;

using UIAutomationClient;

namespace G4.Recorders.Uia.PathFinder
{
    /// <summary>
    /// Resolves a locator from the desktop with one of the two XPath engines of the UIA Driver Server.
    /// </summary>
    /// <remarks>
    /// The original engine resolves the recorder's XPath-like syntax one hierarchy segment at a time.
    /// The Xpath3 engine hands the complete locator to the G4.Uia.Xpath library.
    /// </remarks>
    internal static class XpathResolver
    {
        /// <summary>
        /// Resolves an XPath from the desktop with the selected engine.
        /// </summary>
        /// <param name="automation">The UI Automation client whose desktop the search starts from.</param>
        /// <param name="xpath">The locator to resolve.</param>
        /// <param name="engine">One of the <see cref="XpathEngines"/> names. Any other value selects the original engine.</param>
        /// <returns>The resolved element, or <c>null</c> when the locator matches nothing.</returns>
        /// <exception cref="InvalidSelectorException">The Xpath3 engine rejected the locator.</exception>
        public static IUIAutomationElement Resolve(
            CUIAutomation8 automation,
            string xpath,
            string engine
        )
        {
            // Keep the original engine for every value except the Xpath3 name, so its results never change.
            if (engine != XpathEngines.Xpath3)
            {
                return Resolve(rootElement: automation.GetRootElement(), xpath);
            }

            // Stop at the first match, the element the driver returns for a single-element lookup.
            var isFound = automation.TryFindByXpath(xpath, match: out var match);

            return isFound
                ? match
                : null;
        }

        /// <summary>
        /// Resolves an XPath from the supplied UIA root.
        /// </summary>
        /// <param name="rootElement">The element from which resolution begins.</param>
        /// <param name="xpath">The XPath-like locator to resolve.</param>
        /// <returns>The resolved element, or <c>null</c> when any segment cannot be resolved.</returns>
        public static IUIAutomationElement Resolve(IUIAutomationElement rootElement, string xpath)
        {
            var hierarchy = UiaXpath.GetHierarchy(xpath);
            var outputElement = rootElement;

            foreach (var pathSegment in hierarchy)
            {
                outputElement = FindElement(outputElement, pathSegment);
                if (outputElement == null)
                {
                    return null;
                }
            }

            return outputElement;
        }

        // Finds one segment, applying a position to the exact condition result when supplied.
        private static IUIAutomationElement FindElement(
            IUIAutomationElement rootElement,
            string pathSegment)
        {
            if (rootElement == null)
            {
                return null;
            }

            var condition = XpathParser.ConvertToCondition(pathSegment);
            if (condition == null)
            {
                return null;
            }

            var scope = pathSegment.StartsWith('/')
                ? TreeScope.TreeScope_Descendants
                : TreeScope.TreeScope_Children;
            var position = UiaXpath.GetPositionSelection(
                pathSegment: pathSegment,
                matchCount: int.MaxValue
            );

            if (!position.HasPosition)
            {
                return rootElement.FindFirst(scope, condition);
            }

            if (position.Index < 0)
            {
                return null;
            }

            var elements = rootElement.FindAll(scope, condition);
            position = UiaXpath.GetPositionSelection(
                pathSegment: pathSegment,
                matchCount: elements?.Length ?? 0
            );

            return position.Index < 0
                ? null
                : elements.GetElement(position.Index);
        }
    }
}
