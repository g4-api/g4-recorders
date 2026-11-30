namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Names what the builder records: an assertion or a wait.
    /// </summary>
    /// <remarks>
    /// Each value is also the event type the recorder broadcasts for the step, so a client tells an assertion from a
    /// wait by the event type and never by the configurable event name. The chip offers one part per enabled mode, in
    /// the order of the values below.
    /// </remarks>
    internal static class OverlayBuilderModes
    {
        #region *** Constants    ***
        /// <summary>
        /// Records an assertion: replay checks the condition once.
        /// </summary>
        internal const string Assertion = "Assertion";

        /// <summary>
        /// Records a wait: replay holds until the condition is met or the timeout ends.
        /// </summary>
        internal const string Wait = "Wait";
        #endregion
    }
}
