using System;
using System.Collections.Generic;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Swing.Domain;
using G4.Recorders.Swing.Domain.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

using Swing.DriverServer.Domain;
using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Controllers;

[ApiController]
[Route("/api/v4/g4/recorders/swing/[controller]")]
[SwaggerTag(description: Catalog.Tag)]
public class RecorderController(ISwingRecorderRepository repository) : ControllerBase
{
    #region *** Methods      ***
    [HttpGet("applications")]
    #region *** OpenApi Documentation ***
    [SwaggerOperation(
        Summary = Catalog.GetApplications.Summary,
        Description = Catalog.GetApplications.Description
    )]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        description: Catalog.GetApplications.Responses.Ok,
        type: typeof(IReadOnlyList<SwingApplicationModel>),
        contentTypes: MediaTypeNames.Application.Json
    )]
    #endregion
    public async Task<IActionResult> GetApplicationsAsync(CancellationToken cancellationToken)
    {
        return Ok(await repository.GetApplicationsAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpGet("element")]
    #region *** OpenApi Documentation ***
    [SwaggerOperation(
        Summary = Catalog.GetElementChain.Summary,
        Description = Catalog.GetElementChain.Description
    )]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        description: Catalog.GetElementChain.Responses.Ok,
        type: typeof(SwingChainModel),
        contentTypes: MediaTypeNames.Application.Json
    )]
    [SwaggerResponse(
        StatusCodes.Status503ServiceUnavailable,
        description: Catalog.GetElementChain.Responses.ServiceUnavailable,
        type: typeof(ProblemDetails),
        contentTypes: MediaTypeNames.Application.Json
    )]
    #endregion
    public async Task<IActionResult> GetElementChainAsync(
        [FromQuery(Name = "x")]
        [SwaggerParameter(description: Catalog.GetElementChain.Parameters.X)]
        int? x,
        [FromQuery(Name = "y")]
        [SwaggerParameter(description: Catalog.GetElementChain.Parameters.Y)]
        int? y,
        [FromQuery(Name = "focused")]
        [SwaggerParameter(description: Catalog.GetElementChain.Parameters.Focused)]
        bool focused,
        CancellationToken cancellationToken
    )
    {
        // Give a place precedence over the focus, as every recorder does.
        var request = RecorderPeekRequestResolver.Resolve(x, y, focused);

        try
        {
            var chain = await repository
                .GetElementChainAsync(request, cancellationToken)
                .ConfigureAwait(false);

            return Ok(chain);
        }
        catch (Exception e) when (e is InvalidOperationException or SwingDriverException)
        {
            // Without a recorded application that answers, the client can only try again later.
            return Problem(detail: e.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpPost("application")]
    #region *** OpenApi Documentation ***
    [SwaggerOperation(
        Summary = Catalog.StartApplication.Summary,
        Description = Catalog.StartApplication.Description
    )]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        description: Catalog.StartApplication.Responses.Ok,
        type: typeof(int),
        contentTypes: MediaTypeNames.Application.Json
    )]
    [SwaggerResponse(
        StatusCodes.Status400BadRequest,
        description: Catalog.StartApplication.Responses.BadRequest,
        type: typeof(ProblemDetails),
        contentTypes: MediaTypeNames.Application.Json
    )]
    [SwaggerResponse(
        StatusCodes.Status409Conflict,
        description: Catalog.StartApplication.Responses.Conflict,
        type: typeof(ProblemDetails),
        contentTypes: MediaTypeNames.Application.Json
    )]
    #endregion
    public async Task<IActionResult> StartApplicationAsync(
        [FromBody] NewSessionModel driverParameters,
        CancellationToken cancellationToken
    )
    {
        try
        {
            // A REST client has no connection, so its recording goes on until it is stopped.
            var processId = await repository.StartAsync(
                driverParameters,
                connectionId: null,
                cancellationToken
            ).ConfigureAwait(false);

            return Ok(processId);
        }
        catch (InvalidOperationException e)
        {
            // The recorder is in use, so the same request works after the other recording ended.
            return Problem(detail: e.Message, statusCode: StatusCodes.Status409Conflict);
        }
        catch (SwingDriverException e)
        {
            // The options name no application that can be recorded.
            return Problem(detail: e.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpDelete("application/{processId:int}")]
    #region *** OpenApi Documentation ***
    [SwaggerOperation(
        Summary = Catalog.StopApplication.Summary,
        Description = Catalog.StopApplication.Description
    )]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        description: Catalog.StopApplication.Responses.Ok,
        type: typeof(bool),
        contentTypes: MediaTypeNames.Application.Json
    )]
    #endregion
    public async Task<IActionResult> StopApplicationAsync(int processId)
    {
        return Ok(await repository.StopAsync(processId).ConfigureAwait(false));
    }
    #endregion

    #region *** Nested Types ***
    // Holds the published wording of the controller and every action, one entry per action in method order. The text
    // is a wire contract: clients read it on the Swagger page and in the OpenAPI document.
    private static class Catalog
    {
        public const string Tag = "Chooses the Java Swing application to record, and describes its controls.";

        // Wording of GET applications.
        public static class GetApplications
        {
            public const string Summary = "List the running Swing applications";
            public const string Description = "Lists the running Java applications with windows, so a person can " +
                "choose the one to record. The window titles are filled in on Windows only.";

            // Response wording, one constant per status.
            public static class Responses
            {
                public const string Ok = "The applications, ordered by process.";
            }
        }

        // Wording of GET element.
        public static class GetElementChain
        {
            public const string Summary = "Get the Swing element chain";
            public const string Description = "Describes the control at a place, with the focus, or under the mouse, " +
                "together with the controls around it. Any supplied coordinate takes precedence and a missing axis " +
                "defaults to zero. Works while an application is recorded.";

            // Parameter wording, one constant per query parameter.
            public static class Parameters
            {
                public const string X = "The optional horizontal screen coordinate, in the units of Java.";
                public const string Y = "The optional vertical screen coordinate, in the units of Java.";
                public const string Focused = "If true and both coordinates are missing, describe the control with " +
                    "the focus. Coordinates take precedence when either axis is supplied.";
            }

            // Response wording, one constant per status.
            public static class Responses
            {
                public const string Ok = "The chain, or an empty chain beside all windows of the application.";
                public const string ServiceUnavailable = "No application is recorded, or it does not answer.";
            }
        }

        // Wording of POST application.
        public static class StartApplication
        {
            public const string Summary = "Start recording a Swing application";
            public const string Description = "Starts an application or attaches to a running one, as the " +
                "swing:options capability says, and records all windows of its process. One application is recorded " +
                "at a time.";

            // Response wording, one constant per status.
            public static class Responses
            {
                public const string Ok = "Recording started. The value is the process of the application.";
                public const string BadRequest = "The options are not valid, or the application is not available.";
                public const string Conflict = "Another application is recorded already.";
            }
        }

        // Wording of DELETE application.
        public static class StopApplication
        {
            public const string Summary = "Stop recording a Swing application";
            public const string Description = "Sends the last events and ends the recording. An application that the " +
                "recorder started ends too, and one it attached to goes on.";

            // Response wording, one constant per status.
            public static class Responses
            {
                public const string Ok = "True when this process was recorded; false otherwise.";
            }
        }
    }
    #endregion
}
