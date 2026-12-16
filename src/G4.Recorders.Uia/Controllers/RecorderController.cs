using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain;
using G4.Recorders.Uia.Domain;
using G4.Recorders.Common.Domain.Overlays;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

using System;
using System.Net.Mime;

namespace G4.Recorders.Uia.Controllers
{
    [ApiController]
    [Route("/api/v4/g4/recorders/uia/[controller]")]
    [SwaggerTag(description: "Utilities for peeking UI Automation elements and returning ancestor chains for debugging and inspection.")]
    public class RecorderController(
        IUiaRecorderRepository repository,
        IRecorderCursorPositionProvider cursorPositionProvider,
        RecorderOverlaySettingsProvider overlaySettingsProvider) : ControllerBase
    {
        [HttpGet("assertions")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(Summary = Catalog.GetAssertions.Summary, Description = Catalog.GetAssertions.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.GetAssertions.Responses.Ok,
            type: typeof(RecorderAssertionSettingsModel),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult GetAssertions()
        {
            // Return the vocabulary in effect, so a client can show or map the conditions and operators it records.
            return Ok(overlaySettingsProvider.Current.Assertions);
        }

        [HttpGet("options")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(Summary = Catalog.GetOptions.Summary, Description = Catalog.GetOptions.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.GetOptions.Responses.Ok,
            type: typeof(RecorderOptionsModel),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult GetOptions()
        {
            return Ok(overlaySettingsProvider.GetOptions());
        }

        [HttpGet("waits")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(Summary = Catalog.GetWaits.Summary, Description = Catalog.GetWaits.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.GetWaits.Responses.Ok,
            type: typeof(RecorderWaitSettingsModel),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult GetWaits()
        {
            // Return the wait settings in effect, so a client can map the wait events it records.
            return Ok(overlaySettingsProvider.Current.Waits);
        }

        [HttpPut("options")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(Summary = Catalog.SetOptions.Summary, Description = Catalog.SetOptions.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.SetOptions.Responses.Ok,
            type: typeof(RecorderOptionsModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.SetOptions.Responses.BadRequest,
            type: typeof(ProblemDetails),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult SetOptions(
            [FromBody]
            [SwaggerRequestBody(description: Catalog.SetOptions.Parameters.Options)]
            RecorderOptionsModel options)
        {
            try
            {
                // Replace the override and answer with the options in effect.
                return Ok(overlaySettingsProvider.SetOptions(options));
            }
            catch (ArgumentException exception)
            {
                // Reject an unknown target or a wait timeout of zero or less without changing anything.
                return Problem(detail: exception.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        }

        [HttpGet("observe")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(
            Summary = "Capture the virtual desktop",
            Description = "Captures the full virtual desktop as a base64 PNG, along with its coordinate-space " +
                "metrics. Set metricsOnly to skip the actual pixel capture and return only the metrics."
        )]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: "The captured image (unless metricsOnly) and its coordinate-space metadata.",
            type: typeof(RecorderScreenshotModel),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult GetScreenshot(
            [FromQuery(Name = "metricsOnly")]
            [SwaggerParameter(description: "When true, skips the pixel capture and returns only virtual-desktop bounds.")]
            bool metricsOnly)
        {
            return Ok(repository.GetScreenshot(metricsOnly));
        }

        [HttpPost("point")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(
            Summary = "Move the physical cursor",
            Description = "Physically moves the desktop cursor to the given physical screen coordinates and " +
                "returns the position it actually settled at."
        )]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: "The cursor position read back after the move.",
            type: typeof(RecorderPointModel),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult MovePointer(
            [FromQuery(Name = "x")]
            [SwaggerParameter(description: "The horizontal physical screen coordinate to move the cursor to.")]
            int x,

            [FromQuery(Name = "y")]
            [SwaggerParameter(description: "The vertical physical screen coordinate to move the cursor to.")]
            int y)
        {
            return Ok(repository.MovePointer(x, y));
        }

        [HttpGet("element")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(
            Summary = "Get the UIA element chain at screen coordinates",
            Description = "Resolves the UI Automation element from supplied coordinates, focus, or the current cursor position and returns its ancestor chain for inspection."
        )]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: "Ancestor chain successfully resolved.",
            type: typeof(object),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status500InternalServerError,
            description: "Unexpected error while resolving the UIA tree.",
            type: typeof(object),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult GetElementChain(
            [FromQuery(Name = "x")]
            [SwaggerParameter(description: "The X screen coordinate in pixels (device-independent if applicable).")]
            int? x,

            [FromQuery(Name = "y")]
            [SwaggerParameter(description: "The Y screen coordinate in pixels (device-independent if applicable).")]
            int? y,

            [FromQuery(Name = "focused")]
            [SwaggerParameter(description: "If true and both coordinates are missing, peek the currently focused " +
                "UI element. Coordinates take precedence when either x or y is supplied.")]
            bool focused)
        {
            // Normalize optional query values once so UIA and Chromium expose identical selection behavior.
            var request = RecorderPeekRequestResolver.Resolve(x, y, focused);

            // Honor any supplied coordinate and use zero for its missing axis before focus is considered.
            if (request.Mode == RecorderPeekMode.Coordinates)
            {
                return Ok(repository.GetElementChain(request.X, request.Y));
            }

            // Resolve keyboard focus only when both coordinate values were omitted and focus was requested.
            if (request.Mode == RecorderPeekMode.Focused)
            {
                return Ok(repository.GetElementChain());
            }

            // Sample the physical cursor only for the final no-coordinate, no-focus fallback.
            if (!cursorPositionProvider.GetCurrent(out var point))
            {
                return Problem(
                    detail: "The current physical cursor position is unavailable.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            // Resolve the sampled point through the existing coordinate path so chain construction remains canonical.
            return Ok(repository.GetElementChain(point.XPos, point.YPos));
        }

        [HttpPost("ground")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(
            Summary = "Ground a coordinate against the UIA tree",
            Description = "Physically moves the cursor to the given coordinates, resolves the UI Automation " +
                "element at the settled cursor position, and - unless skipOffset is set - resolves the pointer's " +
                "pixel offset from that element's top-left corner in one atomic call."
        )]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: "Ancestor chain successfully resolved, with Offset populated unless skipped.",
            type: typeof(object),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult ResolveGroundedElement(
            [FromQuery(Name = "x")]
            [SwaggerParameter(description: "The horizontal physical screen coordinate to ground against.")]
            int x,

            [FromQuery(Name = "y")]
            [SwaggerParameter(description: "The vertical physical screen coordinate to ground against.")]
            int y,

            [FromQuery(Name = "skipOffset")]
            [SwaggerParameter(description: "When true, skips offset computation and leaves the returned chain's offset null.")]
            bool skipOffset)
        {
            return Ok(repository.ResolveGroundedElement(x, y, skipOffset));
        }

        [HttpPost("focus")]
        #region *** OpenApi Documentation ***
        [SwaggerOperation(
            Summary = "Bring a window to the foreground",
            Description = "Best-effort attempt to restore and focus a running process's top-level window before a " +
                "screen-dependent operation runs. Reports the match/focus outcome rather than throwing when the " +
                "target cannot be found, is ambiguous, or could not be focused."
        )]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: "The match and focus outcome.",
            type: typeof(RecorderWindowFocusModel),
            contentTypes: MediaTypeNames.Application.Json)]
        #endregion
        public IActionResult SetWindowFocus(
            [FromQuery(Name = "windowTitle")]
            [SwaggerParameter(description: "A case-insensitive substring to match against a running process's window title.")]
            string windowTitle,

            [FromQuery(Name = "processName")]
            [SwaggerParameter(description: "An exact process name to match. Combined with windowTitle as an AND when both are supplied.")]
            string processName)
        {
            return Ok(repository.SetWindowFocus(windowTitle, processName));
        }

        #region *** Nested Types ***
        // Holds the published OpenAPI wording of the overlay routes, one entry per action. The text is wire contract:
        // clients read it in the Swagger document. The older routes above keep their inline wording.
        private static class Catalog
        {
            // Wording of the route that returns the assertion vocabulary.
            public static class GetAssertions
            {
                public const string Summary = "Get the assertion vocabulary";
                public const string Description = "Returns the assertion settings in effect: whether the chip is " +
                    "offered, the event name, the dwell wait, and the configured conditions and operators. The " +
                    "recorder sends condition and operator values verbatim; a client maps them to its own vocabulary.";

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string Ok = "The assertion settings in effect.";
                }
            }

            // Wording of the route that returns the overlay options in effect.
            public static class GetOptions
            {
                public const string Summary = "Get the overlay options";
                public const string Description = "Returns the overlay options in effect: the target, the frame " +
                    "switch, the assertion switch, the dwell wait, the wait switch and the suggested wait timeout, " +
                    "after any runtime override.";

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string Ok = "The overlay options in effect.";
                }
            }

            // Wording of the route that returns the wait settings.
            public static class GetWaits
            {
                public const string Summary = "Get the wait settings";
                public const string Description = "Returns the wait settings in effect: whether the wait chip is " +
                    "offered, the event name a wait is broadcast with, and the timeout in milliseconds the builder " +
                    "suggests. Waits use the conditions and operators of the assertion vocabulary.";

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string Ok = "The wait settings in effect.";
                }
            }

            // Wording of the route that overrides the overlay options.
            public static class SetOptions
            {
                public const string Summary = "Override the overlay options";
                public const string Description = "Overrides the overlay options for every connected client. Every " +
                    "field is optional and a missing field keeps the recorder file value; each request replaces the " +
                    "previous override. The override is dropped when the last client disconnects.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Options = "The overlay options: target (Hover, Focused or Both), " +
                        "frame.enabled, assertions.enabled, assertions.waitMilliseconds, waits.enabled and " +
                        "waits.timeoutMilliseconds (greater than zero, no upper limit).";
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The target is not Hover, Focused or Both, or the wait timeout " +
                        "is zero or less; nothing changed.";
                    public const string Ok = "The overlay options in effect after the change.";
                }
            }
        }
        #endregion
    }
}
