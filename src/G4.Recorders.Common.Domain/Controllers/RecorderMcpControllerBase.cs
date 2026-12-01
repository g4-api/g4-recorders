using G4.Recorders.Common.Domain.Models.Mcp;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

using System;
using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain.Controllers
{
    [ApiController]
    public abstract class RecorderMcpControllerBase(IRecorderMcpRepository repository) : ControllerBase
    {
        #region *** Constants    ***
        // Spaces the heartbeat comments of the event stream; frequent enough to survive proxies and load balancers.
        private static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(15);
        #endregion

        #region *** Methods      ***
        [HttpGet]
        [SwaggerOperation(Summary = Catalog.Get.Summary, Description = Catalog.Get.Description)]
        [SwaggerResponse(StatusCodes.Status200OK, description: Catalog.Get.Responses.Ok, contentTypes: Catalog.Common.EventStream)]
        public async Task Get(CancellationToken token)
        {
            // Send the headers strict event-stream clients require, and switch off buffering and compression on
            // any proxy in between.
            Response.StatusCode = StatusCodes.Status200OK;
            Response.ContentType = Catalog.Common.EventStream;
            Response.Headers.CacheControl = "no-cache";
            Response.Headers.Connection = "keep-alive";
            Response.Headers["X-Accel-Buffering"] = "no";
            Response.Headers.ContentEncoding = "identity";

            // Start the response and send a first comment at once, so the client marks the stream as open.
            await Response.StartAsync(token).ConfigureAwait(false);
            await Response.WriteAsync(text: ": connected\n\n", token).ConfigureAwait(false);
            await Response.Body.FlushAsync(token).ConfigureAwait(false);

            try
            {
                // Keep the stream alive with comment frames until the client leaves or the host stops.
                while (!token.IsCancellationRequested && !HttpContext.RequestAborted.IsCancellationRequested)
                {
                    await Task.Delay(delay: Heartbeat, token).ConfigureAwait(false);
                    await Response.WriteAsync(text: ": heartbeat\n\n", token).ConfigureAwait(false);
                    await Response.Body.FlushAsync(token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // The client disconnected or the host is stopping; both end the stream normally.
            }
            finally
            {
                // Complete the response cleanly when the client is still there to read the end of the stream.
                if (!HttpContext.RequestAborted.IsCancellationRequested)
                {
                    await Response.CompleteAsync().ConfigureAwait(false);
                }
            }
        }

        [HttpPost]
        [SwaggerOperation(Summary = Catalog.Post.Summary, Description = Catalog.Post.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.Post.Responses.Ok,
            type: typeof(McpResponseModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status202Accepted, description: Catalog.Post.Responses.Accepted)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.Post.Responses.BadRequest,
            type: typeof(object),
            contentTypes: MediaTypeNames.Application.Json)]
        public async Task<IActionResult> Post(
            [FromBody, Required]
            [SwaggerParameter(description: Catalog.Post.Parameters.Request)]
            McpRequestModel mcpRequest,
            CancellationToken token)
        {
            // Run a tool call without blocking the request thread; stopping a recording waits for the recorder
            // to deliver its last events.
            if (mcpRequest.Method == "tools/call")
            {
                var response = await repository
                    .CallToolAsync(mcpRequest.Parameters, mcpRequest.Id, cancellationToken: token)
                    .ConfigureAwait(false);

                return Ok(response);
            }

            // Dispatch the remaining JSON-RPC methods; a notification is acknowledged without a body.
            return mcpRequest.Method switch
            {
                "initialize" => Ok(repository.Initialize(mcpRequest.Id)),
                "notifications/initialized" => Accepted(),
                "tools/list" => Ok(repository.FindTools(mcpRequest.Id)),
                _ => BadRequest(new { error = $"Unknown method '{mcpRequest.Method}'" })
            };
        }
        #endregion

        #region *** Nested Types ***
        // Holds the published wording of the tool endpoint every recorder serves the same way. The text is a
        // published wire contract: clients read it in the recorder's OpenAPI document.
        private static class Catalog
        {
            public static class Common
            {
                public const string EventStream = "text/event-stream";
            }

            public static class Get
            {
                public const string Summary = "Establish SSE stream";
                public const string Description = "Opens a text/event-stream channel that carries heartbeats, for " +
                    "clients that require one before they send requests.";

                public static class Responses
                {
                    public const string Ok = "SSE stream established.";
                }
            }

            public static class Post
            {
                public const string Summary = "Handle MCP JSON-RPC requests";
                public const string Description = "Dispatches the initialize, notifications/initialized, tools/list " +
                    "and tools/call JSON-RPC methods against the recorder's tool catalog. A tool the recorder has not " +
                    "solved yet answers with a tool result flagged as an error.";

                public static class Parameters
                {
                    public const string Request = "The JSON-RPC request payload: method, id, and params.";
                }

                public static class Responses
                {
                    public const string Accepted = "Initialization notification acknowledged.";
                    public const string BadRequest = "Unknown or unsupported JSON-RPC method.";
                    public const string Ok = "Initialize result, tool catalog, or tool invocation result.";
                }
            }
        }
        #endregion
    }
}
