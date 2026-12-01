using System.Collections.Generic;

namespace G4.Recorders.Common.Domain.Models.Mcp
{
    /// <summary>
    /// Represents the <c>result</c> payload of a <c>tools/call</c> response.
    /// </summary>
    /// <remarks>
    /// Carries model-facing MCP content blocks plus optional structured data. Most recorder tools provide a text
    /// rendering of the structured result; screenshot calls provide image content while keeping only compact
    /// coordinate-space metadata in <see cref="StructuredContent"/>.
    /// </remarks>
    public class McpToolCallResultModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the content blocks rendered by MCP clients, including text and images.
        /// </summary>
        public IEnumerable<McpToolCallContentModel> Content { get; set; } = [];

        /// <summary>
        /// Gets or sets the tool's raw result object, for programmatic callers.
        /// </summary>
        /// <summary>
        /// Gets or sets a value indicating whether the tool ran but reports a failure the caller can act on.
        /// </summary>
        /// <remarks>
        /// Null on success, so the member is omitted from the response. <c>true</c> marks an expected outcome such as
        /// an unknown recording identifier, which is a tool result and not a protocol error.
        /// </remarks>
        public bool? IsError { get; set; }

        public object StructuredContent { get; set; }
        #endregion
    }
}
