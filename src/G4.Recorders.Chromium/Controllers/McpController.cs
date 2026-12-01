using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Controllers;

using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

namespace G4.Recorders.Chromium.Controllers
{
    [Route("/api/v4/g4/recorders/chromium/mcp")]
    [SwaggerTag(description: Catalog.Tag)]
    public class McpController(IRecorderMcpRepository repository) : RecorderMcpControllerBase(repository)
    {
        #region *** Nested Types ***
        // Holds the published wording of this controller's tag. The actions and their wording are inherited from
        // the shared base, so this class only places them under the Chromium recorder's route prefix. The text is a
        // published wire contract: clients read it in the recorder's OpenAPI document.
        private static class Catalog
        {
            public const string Tag = "Exposes the shared recorder tool catalog over MCP JSON-RPC. Every tool is " +
                "listed; a tool this recorder has not solved on a browser page yet answers with a tool error.";
        }
        #endregion
    }
}
