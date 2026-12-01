using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Controllers;

using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

namespace G4.Recorders.Chromium.Controllers
{
    [Route("/api/v4/g4/recorders/chromium/recorder")]
    [SwaggerTag(description: Catalog.Tag)]
    public class RecorderContractController(
        IRecorderRepository<object> repository,
        IRecorderRecordingRepository recordings,
        IRecorderInputRepository input) : RecorderContractControllerBase(repository, recordings, input)
    {
        #region *** Nested Types ***
        // Holds the published wording of this controller's tag. The actions and their wording are inherited from
        // the shared base, so this class only places them under the Chromium recorder's route prefix. The text is a
        // published wire contract: clients read it in the recorder's OpenAPI document.
        private static class Catalog
        {
            public const string Tag = "The routes every recorder family serves the same way: the capabilities " +
                "report, screenshot-point conversion, input, and the recording lifecycle. This recorder answers 501 " +
                "for the operations it has not solved on a browser page yet; the capabilities report names them.";
        }
        #endregion
    }
}
