namespace G4.Recorders.Uia.PathFinder;

/// <summary>
/// Names the XPath engines Path Finder can test a locator with. The names match the UIA Driver Server.
/// </summary>
internal static class XpathEngines
{
    #region *** Constants    ***

    /// <summary>
    /// The original engine of the UIA Driver Server. It resolves one locator step at a time and is deprecated.
    /// </summary>
    public const string Legacy = nameof(Legacy);

    /// <summary>
    /// The G4.Uia.Xpath engine of the UIA Driver Server. It evaluates the complete locator as XPath 3.1.
    /// </summary>
    public const string Xpath3 = nameof(Xpath3);

    #endregion
}
