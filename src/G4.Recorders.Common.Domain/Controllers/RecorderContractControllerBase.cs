using G4.Recorders.Common.Domain.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

using Swashbuckle.AspNetCore.Annotations;

using System;
using System.Linq;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain.Controllers
{
    // Serves the REST routes of the shared recorder contract that are identical on every recorder family: the
    // capabilities report, screenshot-point conversion, and the recording lifecycle. A recorder host derives one
    // controller from this class and gives it the family's route prefix; the actions and their wording are
    // written once here. The routes mirror the recorder's MCP tools, so a client reaches the same operations
    // over either transport. Family-specific routes stay on the host's own controller. The repository is read
    // through the shared contract, the recordings repository runs recorder-side recordings, and the input
    // repository performs clicks and keys on the target surface.
    [ApiController]
    public abstract class RecorderContractControllerBase(
        IRecorderRepository<object> repository,
        IRecorderRecordingRepository recordings,
        IRecorderInputRepository input) : ControllerBase
    {
        #region *** Methods      ***
        [HttpPost("convert")]
        [SwaggerOperation(Summary = Catalog.ConvertScreenshotPoint.Summary, Description = Catalog.ConvertScreenshotPoint.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.ConvertScreenshotPoint.Responses.Ok,
            type: typeof(RecorderScreenshotPointModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.ConvertScreenshotPoint.Responses.BadRequest,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status501NotImplemented,
            description: Catalog.Common.NotImplemented,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public IActionResult ConvertScreenshotPoint(
            [FromQuery(Name = "imageNumber")]
            [SwaggerParameter(description: Catalog.ConvertScreenshotPoint.Parameters.ImageNumber)]
            int imageNumber,

            [FromQuery(Name = "x")]
            [SwaggerParameter(description: Catalog.ConvertScreenshotPoint.Parameters.X)]
            int x,

            [FromQuery(Name = "y")]
            [SwaggerParameter(description: Catalog.ConvertScreenshotPoint.Parameters.Y)]
            int y)
        {
            try
            {
                // Read the current metrics only; the conversion needs the capture size and origin, never the pixels.
                var metrics = repository.GetScreenshot(metricsOnly: true);

                return Ok(RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber, x, y));
            }
            catch (NotImplementedException exception)
            {
                // A recorder that serves no screenshot has no layout to convert against.
                return NewNotImplementedResult(controller: this, name: "screenshot", exception);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                // Report an image number or pixel outside the layout as the caller's mistake, with the valid range.
                return BadRequest(new GenericErrorModel(HttpContext)
                    .AddError(name: exception.ParamName, value: exception.Message));
            }
        }

        [HttpGet("capabilities")]
        [SwaggerOperation(Summary = Catalog.GetCapabilities.Summary, Description = Catalog.GetCapabilities.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.GetCapabilities.Responses.Ok,
            type: typeof(RecorderCapabilitiesModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public IActionResult GetCapabilities()
        {
            // Report the input tools only while they are served, so the report matches the MCP tool listing. Input
            // counts as available only when the recorder also performs it: a recorder that lists the input tools
            // without having solved them names them as not implemented.
            var capabilities = repository.GetCapabilities();
            var isInputSolved = !RecorderToolNames.Input.Overlaps(other: capabilities.NotImplementedTools);
            capabilities.Input = input.Enabled && isInputSolved;
            capabilities.Tools = [.. capabilities.Tools.Where(tool => input.Enabled || !RecorderToolNames.Input.Contains(tool))];

            return Ok(capabilities);
        }

        [HttpGet("recordings/{id}")]
        [SwaggerOperation(Summary = Catalog.GetRecordingStatus.Summary, Description = Catalog.GetRecordingStatus.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.GetRecordingStatus.Responses.Ok,
            type: typeof(RecorderRecordingModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status404NotFound,
            description: Catalog.GetRecordingStatus.Responses.NotFound,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public IActionResult GetRecordingStatus(
            [SwaggerParameter(description: Catalog.GetRecordingStatus.Parameters.Id)]
            string id)
        {
            // An unknown identifier is an ordinary outcome: answer 404 with a body instead of failing.
            var recording = recordings.GetStatus(id);

            return recording == null
                ? NotFound(NewNotFoundError(controller: this, id))
                : Ok(recording);
        }

        [HttpPost("click")]
        [SwaggerOperation(Summary = Catalog.InvokePointerClick.Summary, Description = Catalog.InvokePointerClick.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.Common.InputOk,
            type: typeof(RecorderInputResultModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.InvokePointerClick.Responses.BadRequest,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status403Forbidden,
            description: Catalog.Common.InputForbidden,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status501NotImplemented,
            description: Catalog.Common.NotImplemented,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public Task<IActionResult> InvokePointerClickAsync(
            [FromQuery(Name = "x")]
            [SwaggerParameter(description: Catalog.InvokePointerClick.Parameters.X)]
            int x,

            [FromQuery(Name = "y")]
            [SwaggerParameter(description: Catalog.InvokePointerClick.Parameters.Y)]
            int y,

            [FromQuery(Name = "button")]
            [SwaggerParameter(description: Catalog.InvokePointerClick.Parameters.Button)]
            string button,

            [FromQuery(Name = "count")]
            [SwaggerParameter(description: Catalog.InvokePointerClick.Parameters.Count)]
            int count,

            CancellationToken cancellationToken)
        {
            var click = new RecorderPointerClickModel { Button = button, Count = count, X = x, Y = y };

            return InvokeInputAsync(controller: this, invoke: () => input.InvokePointerClickAsync(click, cancellationToken));
        }

        [HttpPost("drag")]
        [SwaggerOperation(Summary = Catalog.InvokePointerDrag.Summary, Description = Catalog.InvokePointerDrag.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.Common.InputOk,
            type: typeof(RecorderInputResultModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status403Forbidden,
            description: Catalog.Common.InputForbidden,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status501NotImplemented,
            description: Catalog.Common.NotImplemented,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public Task<IActionResult> InvokePointerDragAsync(
            [FromQuery(Name = "fromX")]
            [SwaggerParameter(description: Catalog.InvokePointerDrag.Parameters.FromX)]
            int fromX,

            [FromQuery(Name = "fromY")]
            [SwaggerParameter(description: Catalog.InvokePointerDrag.Parameters.FromY)]
            int fromY,

            [FromQuery(Name = "toX")]
            [SwaggerParameter(description: Catalog.InvokePointerDrag.Parameters.ToX)]
            int toX,

            [FromQuery(Name = "toY")]
            [SwaggerParameter(description: Catalog.InvokePointerDrag.Parameters.ToY)]
            int toY,

            CancellationToken cancellationToken)
        {
            var from = new RecorderPointModel { XPos = fromX, YPos = fromY };
            var to = new RecorderPointModel { XPos = toX, YPos = toY };

            return InvokeInputAsync(controller: this, invoke: () => input.InvokePointerDragAsync(from, to, cancellationToken));
        }

        [HttpPost("scroll")]
        [SwaggerOperation(Summary = Catalog.InvokePointerScroll.Summary, Description = Catalog.InvokePointerScroll.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.Common.InputOk,
            type: typeof(RecorderInputResultModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.InvokePointerScroll.Responses.BadRequest,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status403Forbidden,
            description: Catalog.Common.InputForbidden,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status501NotImplemented,
            description: Catalog.Common.NotImplemented,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public Task<IActionResult> InvokePointerScrollAsync(
            [FromQuery(Name = "x")]
            [SwaggerParameter(description: Catalog.InvokePointerScroll.Parameters.X)]
            int x,

            [FromQuery(Name = "y")]
            [SwaggerParameter(description: Catalog.InvokePointerScroll.Parameters.Y)]
            int y,

            [FromQuery(Name = "notches")]
            [SwaggerParameter(description: Catalog.InvokePointerScroll.Parameters.Notches)]
            int notches,

            CancellationToken cancellationToken)
        {
            var point = new RecorderPointModel { XPos = x, YPos = y };

            return InvokeInputAsync(controller: this, invoke: () => input.InvokePointerScrollAsync(point, notches, cancellationToken));
        }

        [HttpPost("keys")]
        [SwaggerOperation(Summary = Catalog.SendKeyboardKeys.Summary, Description = Catalog.SendKeyboardKeys.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.Common.InputOk,
            type: typeof(RecorderInputResultModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.SendKeyboardKeys.Responses.BadRequest,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status403Forbidden,
            description: Catalog.Common.InputForbidden,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status501NotImplemented,
            description: Catalog.Common.NotImplemented,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public Task<IActionResult> SendKeyboardKeysAsync(
            [FromBody]
            [SwaggerRequestBody(description: Catalog.SendKeyboardKeys.Parameters.Chord)]
            RecorderKeyboardKeysModel chord,
            CancellationToken cancellationToken)
        {
            return InvokeInputAsync(controller: this, invoke: () => input.SendKeyboardKeysAsync(keys: chord?.Keys, cancellationToken));
        }

        [HttpPost("text")]
        [SwaggerOperation(Summary = Catalog.SendKeyboardText.Summary, Description = Catalog.SendKeyboardText.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.Common.InputOk,
            type: typeof(RecorderInputResultModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.SendKeyboardText.Responses.BadRequest,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status403Forbidden,
            description: Catalog.Common.InputForbidden,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status501NotImplemented,
            description: Catalog.Common.NotImplemented,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public Task<IActionResult> SendKeyboardTextAsync(
            [FromBody]
            [SwaggerRequestBody(description: Catalog.SendKeyboardText.Parameters.Typing)]
            RecorderKeyboardTextModel typing,
            CancellationToken cancellationToken)
        {
            return InvokeInputAsync(controller: this, invoke: () => input.SendKeyboardTextAsync(text: typing?.Text, cancellationToken));
        }

        [HttpPost("recordings")]
        [SwaggerOperation(Summary = Catalog.StartRecording.Summary, Description = Catalog.StartRecording.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.StartRecording.Responses.Ok,
            type: typeof(RecorderRecordingModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status400BadRequest,
            description: Catalog.StartRecording.Responses.BadRequest,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status409Conflict,
            description: Catalog.StartRecording.Responses.Conflict,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public async Task<IActionResult> StartRecordingAsync(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
            [SwaggerRequestBody(description: Catalog.StartRecording.Parameters.Settings)]
            RecorderRecordingSettingsModel settings,
            CancellationToken cancellationToken)
        {
            try
            {
                // Open the recording; the repository owns the stream and releases it when the start fails.
                return Ok(await recordings.StartAsync(settings, cancellationToken).ConfigureAwait(false));
            }
            catch (InvalidOperationException exception)
            {
                // A recording is already open on this recorder; the message names it.
                return Conflict(new GenericErrorModel(HttpContext)
                    .AddError(name: "recording", value: exception.Message));
            }
            catch (ArgumentException exception)
            {
                // The recorder rejected the options the client sent; nothing was started.
                return BadRequest(new GenericErrorModel(HttpContext)
                    .AddError(name: "settings", value: exception.Message));
            }
        }

        [HttpPost("recordings/{id}/stop")]
        [SwaggerOperation(Summary = Catalog.StopRecording.Summary, Description = Catalog.StopRecording.Description)]
        [SwaggerResponse(StatusCodes.Status200OK,
            description: Catalog.StopRecording.Responses.Ok,
            type: typeof(RecorderRecordingModel),
            contentTypes: MediaTypeNames.Application.Json)]
        [SwaggerResponse(StatusCodes.Status404NotFound,
            description: Catalog.StopRecording.Responses.NotFound,
            type: typeof(GenericErrorModel),
            contentTypes: MediaTypeNames.Application.Json)]
        public async Task<IActionResult> StopRecordingAsync(
            [SwaggerParameter(description: Catalog.StopRecording.Parameters.Id)]
            string id)
        {
            // Let the stop finish even when the caller disconnects, so the recorder never keeps capturing unowned.
            var recording = await recordings.StopAsync(id).ConfigureAwait(false);

            return recording == null
                ? NotFound(NewNotFoundError(controller: this, id))
                : Ok(recording);
        }

        // Runs one input action and maps its expected failures: a bad argument is the caller's mistake (400), and
        // switched-off input tools are a refusal the caller cannot fix by changing the request (403).
        private static async Task<IActionResult> InvokeInputAsync(RecorderContractControllerBase controller, Func<Task<RecorderInputResultModel>> invoke)
        {
            try
            {
                return controller.Ok(await invoke().ConfigureAwait(false));
            }
            catch (ArgumentException exception)
            {
                var error = new GenericErrorModel(controller.HttpContext).AddError(name: exception.ParamName ?? "input", value: exception.Message);

                return controller.BadRequest(error);
            }
            catch (InvalidOperationException exception)
            {
                var error = new GenericErrorModel(controller.HttpContext).AddError(name: "input", value: exception.Message);

                return controller.StatusCode(StatusCodes.Status403Forbidden, error);
            }
            catch (NotImplementedException exception)
            {
                return NewNotImplementedResult(controller, name: "input", exception);
            }
        }

        // Builds the 501 answer for an operation the recorder lists but has not solved on its target surface yet,
        // so a client can tell "not built for this recorder" from a bad request and from a refusal.
        private static ObjectResult NewNotImplementedResult(ControllerBase controller, string name, NotImplementedException exception)
        {
            var error = new GenericErrorModel(controller.HttpContext).AddError(name, value: exception.Message);

            return controller.StatusCode(StatusCodes.Status501NotImplemented, error);
        }

        // Builds the 404 body for an identifier the recorder does not know, so a client can tell a wrong
        // identifier from a missing route.
        private static GenericErrorModel NewNotFoundError(ControllerBase controller, string id)
        {
            return new GenericErrorModel(controller.HttpContext)
                .AddError(name: "id", value: $"Recording '{id}' was not found.");
        }
        #endregion

        #region *** Nested Types ***
        // Holds the published wording of every shared route, one entry per action in member order. The text is a
        // published wire contract: clients read it in the recorder's OpenAPI document.
        private static class Catalog
        {
            // Holds wording reused by several routes; entries alias these constants instead of copying the text.
            public static class Common
            {
                public const string InputForbidden = "The recorder's input tools are switched off in its settings.";
                public const string NotImplemented = "The recorder lists this operation but has not solved it on its target surface yet.";
                public const string InputOk = "The action was performed; flushed tells whether the recorder handled its events.";
                public const string PointX = "The horizontal target-surface coordinate, as the convert route returns it.";
                public const string PointY = "The vertical target-surface coordinate, as the convert route returns it.";
                public const string Id = "The recording id the start route returned.";
                public const string NotFound = "The recorder does not know this recording id.";
            }

            // Wording of the route that converts a pixel picked on a screenshot image.
            public static class ConvertScreenshotPoint
            {
                public const string Summary = "Convert a screenshot point";
                public const string Description = "Converts one pixel picked on a screenshot image into a pixel on " +
                    "the source capture and on the recorder's target surface, from the recorder's current metrics. " +
                    "The caller supplies no dimensions, origin, scale, or DPI.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string ImageNumber = "The one-based number of the screenshot image the pixel was picked on.";
                    public const string X = "The horizontal pixel on that image.";
                    public const string Y = "The vertical pixel on that image.";
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The image number is not part of the current layout, or the " +
                        "pixel lies outside that image.";
                    public const string Ok = "The pixel on the source capture and on the target surface.";
                }
            }

            // Wording of the route that reports what the recorder supports.
            public static class GetCapabilities
            {
                public const string Summary = "Get the recorder capabilities";
                public const string Description = "Returns the recorder family, what its screenshots show, the " +
                    "coordinate space of its pointer tools, the tools it serves, and whether it can record on its own.";

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string Ok = "The recorder capabilities.";
                }
            }

            // Wording of the route that reads a recording's status.
            public static class GetRecordingStatus
            {
                public const string Summary = "Get a recording's status";
                public const string Description = "Returns the state of a recording and how many events it has " +
                    "captured. A stopped recording also carries its events.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Id = Common.Id;
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string NotFound = Common.NotFound;
                    public const string Ok = "The recording.";
                }
            }

            // Wording of the route that clicks a pointer button.
            public static class InvokePointerClick
            {
                public const string Summary = "Click the pointer";
                public const string Description = "Clicks one pointer button at a point on the recorder's target " +
                    "surface. The recorder performs a real click, so applications react to it and an open " +
                    "recording captures it.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Button = "The button: left, right, or middle. Defaults to left.";
                    public const string Count = "The number of presses: 1 for a click, 2 for a double click. Defaults to 1.";
                    public const string X = Common.PointX;
                    public const string Y = Common.PointY;
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The button is unknown or the count is not 1 or 2; nothing was clicked.";
                }
            }

            // Wording of the route that drags the pointer.
            public static class InvokePointerDrag
            {
                public const string Summary = "Drag the pointer";
                public const string Description = "Presses the left button at one point, moves the pointer in " +
                    "steps, and releases the button at another point.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string FromX = "The horizontal target-surface coordinate where the button is pressed.";
                    public const string FromY = "The vertical target-surface coordinate where the button is pressed.";
                    public const string ToX = "The horizontal target-surface coordinate where the button is released.";
                    public const string ToY = "The vertical target-surface coordinate where the button is released.";
                }
            }

            // Wording of the route that turns the wheel.
            public static class InvokePointerScroll
            {
                public const string Summary = "Scroll the wheel";
                public const string Description = "Moves the pointer to a point and turns the wheel there, so the " +
                    "window under the pointer scrolls.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Notches = "The wheel notches: positive scrolls up, negative scrolls down.";
                    public const string X = Common.PointX;
                    public const string Y = Common.PointY;
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The notch count is zero; nothing was scrolled.";
                }
            }

            // Wording of the route that presses a key chord.
            public static class SendKeyboardKeys
            {
                public const string Summary = "Press a key chord";
                public const string Description = "Presses one keyboard chord: every key goes down in the given " +
                    "order and comes up in reverse. The keys reach the window that has the input focus.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Chord = "The chord: keys lists the key names in press order, for example " +
                        "Ctrl then A. Names are the ones G4 user32 keyboard actions use, or a single character.";
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The chord is empty or names an unknown key; nothing was pressed.";
                }
            }

            // Wording of the route that types text.
            public static class SendKeyboardText
            {
                public const string Summary = "Type text";
                public const string Description = "Types text as real key presses on the active keyboard layout, " +
                    "so an open recording captures it. A line break types Enter and a tab types Tab. The text " +
                    "reaches the window that has the input focus.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Typing = "The text to type, in text.";
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The text is empty or holds a character the active layout " +
                        "cannot type; nothing was typed.";
                }
            }

            // Wording of the route that starts a recording.
            public static class StartRecording
            {
                public const string Summary = "Start a recording";
                public const string Description = "Starts a recording on this recorder and returns its id. The " +
                    "recorder captures every user action on its target surface until the recording is stopped. " +
                    "Only one recording can be open at a time.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Settings = "Optional values for this recording: options carries recorder " +
                        "options in the recorder's own shape. Omit the body to record with the configured values.";
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string BadRequest = "The recorder rejected the options; nothing was started.";
                    public const string Conflict = "A recording is already open on this recorder.";
                    public const string Ok = "The open recording, with the id the status and stop routes take.";
                }
            }

            // Wording of the route that stops a recording.
            public static class StopRecording
            {
                public const string Summary = "Stop a recording";
                public const string Description = "Stops a recording and returns the raw events it captured, after " +
                    "the recorder delivered the events captured before the stop. Stopping a stopped recording " +
                    "returns the same result again.";

                // Parameter wording, one constant per action parameter.
                public static class Parameters
                {
                    public const string Id = Common.Id;
                }

                // Response wording, one constant per status.
                public static class Responses
                {
                    public const string NotFound = Common.NotFound;
                    public const string Ok = "The stopped recording with its events.";
                }
            }
        }
        #endregion
    }
}
