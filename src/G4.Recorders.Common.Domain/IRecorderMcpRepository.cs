using G4.Recorders.Common.Domain.Models.Mcp;

using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents the MCP JSON-RPC side of a recorder: the handshake, the tool listing, and tool calls.
    /// </summary>
    /// <remarks>
    /// Every recorder family serves the same protocol over the same contract, so the Hub's recorder leg can forward
    /// a request to any recorder without knowing its family or its tools.
    /// </remarks>
    public interface IRecorderMcpRepository
    {
        #region *** Methods      ***
        /// <summary>
        /// Runs one tool from the recorder's catalog.
        /// </summary>
        /// <param name="parameters">The MCP <c>tools/call</c> parameters: the tool <c>name</c> and its <c>arguments</c>.</param>
        /// <param name="id">The JSON-RPC request identifier, echoed on the response.</param>
        /// <returns>The tool result, or a JSON-RPC error for an unknown tool; never throws for an unknown name.</returns>
        McpResponseModel CallTool(JsonElement parameters, object id);

        /// <summary>
        /// Runs one tool from the recorder's catalog without blocking the caller's thread.
        /// </summary>
        /// <remarks>
        /// The complete form of <see cref="CallTool"/>: stopping a recording waits for the recorder to deliver its
        /// last events, so a host that serves requests asynchronously calls this one.
        /// </remarks>
        /// <param name="parameters">The MCP <c>tools/call</c> parameters: the tool <c>name</c> and its <c>arguments</c>.</param>
        /// <param name="id">The JSON-RPC request identifier, echoed on the response.</param>
        /// <param name="cancellationToken">Stops a tool that supports it; a recording stop always completes.</param>
        /// <returns>The tool result, or a JSON-RPC error for an unknown tool; never throws for an unknown name.</returns>
        Task<McpResponseModel> CallToolAsync(JsonElement parameters, object id, CancellationToken cancellationToken);

        /// <summary>
        /// Lists the tools this recorder serves.
        /// </summary>
        /// <param name="id">The JSON-RPC request identifier, echoed on the response.</param>
        /// <returns>The tool catalog.</returns>
        McpResponseModel FindTools(object id);

        /// <summary>
        /// Answers the MCP initialize handshake.
        /// </summary>
        /// <param name="id">The JSON-RPC request identifier, echoed on the response.</param>
        /// <returns>The protocol version, the server identity, and its capabilities.</returns>
        McpResponseModel Initialize(object id);
        #endregion
    }
}
