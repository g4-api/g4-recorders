using System;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Carries a request for the live value of the framed element.
    /// </summary>
    /// <remarks>
    /// The builder numbers every request; the overlay host reads the value in the background and answers with the same
    /// number, so a late answer for a condition the user already changed is ignored.
    /// </remarks>
    /// <param name="requestNumber">The number that pairs the answer with this request.</param>
    /// <param name="source">The property source to read, or null when an attribute is read.</param>
    /// <param name="attribute">The attribute to read, or null when a source is read.</param>
    internal sealed class AssertionValueRequestEventArgs(int requestNumber, string source, string attribute) : EventArgs
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the attribute to read, or null when a source is read.
        /// </summary>
        internal string Attribute { get; } = attribute;

        /// <summary>
        /// Gets the number that pairs the answer with this request.
        /// </summary>
        internal int RequestNumber { get; } = requestNumber;

        /// <summary>
        /// Gets the property source to read, or null when an attribute is read.
        /// </summary>
        internal string Source { get; } = source;
        #endregion
    }
}
